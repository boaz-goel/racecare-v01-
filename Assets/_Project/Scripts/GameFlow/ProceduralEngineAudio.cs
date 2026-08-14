using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE ENGINE v7 — SYNTHESIZED FROM RPM, not stretched from a recording.
    ///
    /// WHY (Boaz 2026-08-06: "sounds very artificial, nowhere near the effect I want"):
    /// v6 played ONE 56 Hz idle loop and pitched it up to ×1.75. Two things were wrong.
    ///  1. The industry rule is a sample per ~500 RPM, because a sample stretched further
    ///     than that stops sounding like an engine and starts sounding like tape speed.
    ///     v6 stretched one idle across the whole rev range — and `engine_high.wav`, the
    ///     only clip with real top-end timbre, was never loaded at all.
    ///  2. There was no RPM. See EngineRpmModel — that is the bigger of the two.
    ///
    /// HOW THIS ONE WORKS (the standard procedural model, see AUDIO_DIRECTION §4 "procedural
    /// SFX in C# are welcome"): an engine's sound is the sum of ENGINE ORDERS — sinusoids at
    /// integer and half-integer multiples of the crankshaft rotation frequency. Half-integers
    /// exist because a four-stroke cylinder fires every SECOND revolution, which is also why
    /// the dominant order is cylinders/2 (order 4 for the V8 this game wants). So:
    ///
    ///     crankHz  = rpm / 60
    ///     order k  = a sine at crankHz * k, weighted
    ///     + noise  (intake/exhaust rush, level rises with load)
    ///     + soft clip (an engine is a distorted sound; this is where the grit comes from)
    ///     + a resonant low-pass whose cutoff opens with revs (the "engine opening up")
    ///
    /// Because the harmonics are GENERATED at the current crank frequency, there is no
    /// stretch limit and no crossfade seam: every RPM is exactly right by construction.
    /// Zero allocation in the audio callback (TEST_LAB §6 zero-alloc law).
    ///
    /// Lives on its OWN child GameObject: Unity forbids a second AudioSource beside an
    /// OnAudioFilterRead component, and that exact conflict corrupted the race music on
    /// device once already (see RaceMusicSynth, 2026-08-03).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ProceduralEngineAudio : MonoBehaviour
    {
        // ── engine character ──────────────────────────────────────────────────────────
        private const float IdleRpm    = 850f;
        private const float RedlineRpm = 7200f;
        private const int   Cylinders  = 8;      // firing order = Cylinders / 2 = 4

        /// <summary>Engine orders. Halves carry the lopey V8 character; 4 is the firing
        /// order (the engine's "note"); 8 is its octave, the hard edge at high revs.</summary>
        private static readonly float[] Orders  = { 0.5f, 1f, 1.5f, 2f, 2.5f, 3f, 4f, 5f, 6f, 8f };
        private static readonly float[] Weights = { 0.25f, 0.45f, 0.18f, 0.60f, 0.12f, 0.30f, 1.00f, 0.20f, 0.28f, 0.35f };

        // ── wiring ────────────────────────────────────────────────────────────────────
        private VehicleController _vehicle;
        private readonly EngineRpmModel _rpmModel = new EngineRpmModel();
        public EngineRpmModel Rpm => _rpmModel;

        /// <summary>The player's model, so the HUD shows the gear it can actually hear.</summary>
        public static EngineRpmModel PlayerRpm { get; private set; }

        // ── audio-thread parameters (written on the main thread, read in the callback) ──
        private volatile float _crankHzTarget = IdleRpm / 60f;
        private volatile float _loadTarget;      // 0..1 throttle/load — drives grit + noise
        private volatile float _rpm01Target;
        private volatile float _gain;
        private volatile float _cutTarget = 1f;  // 1 normally, dips through a gear change

        // ── DSP state ─────────────────────────────────────────────────────────────────
        private readonly float[] _phase = new float[Orders.Length];
        private float _sr = 48000f, _invSr = 1f / 48000f, _nyquist = 24000f;
        private float _glide = 0.001f;
        private float _crankSm = IdleRpm / 60f, _loadSm, _rpm01Sm, _cutSm = 1f;
        private float _svLow, _svBand;           // state-variable filter
        private float _noiseLp;                  // one-pole on the noise layer
        private float _invWeight = 1f;
        private uint _rng = 0x9E3779B9u;

        private float _volume = 0.85f;
        private bool _isBot;

        public static void Ensure(GameObject car)
        {
            if (car == null) return;
            if (car.GetComponentInChildren<ProceduralEngineAudio>() != null) return;

            var host = new GameObject("EngineSynth");
            host.transform.SetParent(car.transform, false);
            var synth = host.AddComponent<ProceduralEngineAudio>();
            synth._vehicle = car.GetComponent<VehicleController>();
            synth._isBot = car.name.StartsWith("Bot_");
        }

        private void Awake()
        {
            if (_vehicle == null) _vehicle = GetComponentInParent<VehicleController>();

            _sr = AudioSettings.outputSampleRate;
            if (_sr < 8000f) _sr = 48000f;
            _invSr = 1f / _sr;
            _nyquist = _sr * 0.5f;
            // ~20 ms parameter glide — long enough to kill zipper noise on rev changes,
            // short enough that a gear change still lands as an event.
            _glide = 1f - Mathf.Exp(-1f / (0.020f * _sr));

            float total = 0f;
            foreach (float w in Weights) total += w;
            _invWeight = 1f / total;

            // Player engine is the star of the mix; bots stay quiet and far (same balance
            // v6 settled on after Boaz's "barely hear the engine", 2026-08-04).
            _volume = _isBot ? 0.14f : 0.85f;

            var src = GetComponent<AudioSource>();
            src.clip = null;                       // the filter IS the source
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = _isBot ? 0.92f : 0.10f;
            src.minDistance = 4f;
            src.maxDistance = 45f;
            src.dopplerLevel = 0f;                 // pitch is ours; Doppler would fight it
            src.priority = _isBot ? 200 : 32;
            src.Play();

            if (!_isBot) PlayerRpm = _rpmModel;
        }

        private void OnDestroy()
        {
            if (PlayerRpm == _rpmModel) PlayerRpm = null;
        }

        private void Update()
        {
            if (_vehicle == null) { _gain = 0f; return; }

            float max = _vehicle.Data != null ? _vehicle.Data.maxSpeed : 80f;
            float speed01 = Mathf.Clamp01(_vehicle.CurrentSpeed / Mathf.Max(8f, max));
            float throttle = Mathf.Clamp01(Mathf.Abs(_vehicle.InputThrottle));

            _rpmModel.Tick(speed01, throttle, Time.deltaTime);

            float rpm = Mathf.Lerp(IdleRpm, RedlineRpm, _rpmModel.Rpm01);
            _crankHzTarget = rpm / 60f;
            _rpm01Target = _rpmModel.Rpm01;
            _loadTarget = Mathf.Lerp(0.25f, 1f, throttle);

            // The torque cut: through a gear change the engine is briefly unloaded, so it
            // goes quiet and dull for ~0.16 s. That silence is what makes the shift audible.
            _cutTarget = Mathf.Lerp(1f, 0.42f, _rpmModel.ShiftCut01);

            _gain = _volume * AudioDirector.EngineLevel;
        }

        /// <summary>Parabolic sine over a 0..1 phase, with the standard error-correction
        /// term. Phase-inverted relative to sin(2πp), which is inaudible. Cheap enough to
        /// run ten of them per sample on a mid-range phone.</summary>
        private static float Sine01(float p)
        {
            float t = p * 2f - 1f;
            float y = 4f * t * (1f - Mathf.Abs(t));
            return 0.225f * (y * Mathf.Abs(y) - y) + y;
        }

        /// <summary>xorshift32 — no allocation, unlike System.Random on the audio thread.</summary>
        private float Noise()
        {
            _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5;
            return _rng * 4.6566129e-10f - 1f;   // uint → −1..1
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float gain = _gain;
            if (gain <= 0.0001f)
            {
                for (int i = 0; i < data.Length; i++) data[i] = 0f;
                return;
            }

            float crankTarget = _crankHzTarget;
            float loadTarget = _loadTarget;
            float rpmTarget = _rpm01Target;
            float cutTarget = _cutTarget;
            float glide = _glide;
            int frames = data.Length / channels;

            for (int n = 0; n < frames; n++)
            {
                // per-sample glide on every parameter — a stepped rev is instantly audible
                _crankSm += (crankTarget - _crankSm) * glide;
                _loadSm  += (loadTarget  - _loadSm)  * glide;
                _rpm01Sm += (rpmTarget   - _rpm01Sm) * glide;
                _cutSm   += (cutTarget   - _cutSm)   * glide;

                // ── engine orders ──
                // Upper orders come in with revs and load: an engine at idle is dull, an
                // engine on the limiter is bright. This is the timbre change a stretched
                // sample fundamentally cannot produce.
                float bright = Mathf.Lerp(0.22f, 1f, _rpm01Sm * _loadSm);
                float sum = 0f;
                for (int k = 0; k < Orders.Length; k++)
                {
                    float f = _crankSm * Orders[k];
                    if (f >= _nyquist) continue;             // never alias
                    float ph = _phase[k] + f * _invSr;
                    if (ph >= 1f) ph -= (int)ph;
                    _phase[k] = ph;
                    float w = Orders[k] <= 4f ? Weights[k] : Weights[k] * bright;
                    sum += w * Sine01(ph);
                }
                sum *= _invWeight;

                // ── soft clip: where the grit lives ──
                // Drive rises with load, so lifting off cleans the tone up and getting on
                // it hardens — the audible difference between coasting and pulling.
                float drive = Mathf.Lerp(1.6f, 4.2f, _loadSm);
                float h = (sum * drive) / (1f + Mathf.Abs(sum * drive));

                // ── intake / exhaust rush ──
                float nz = Noise();
                _noiseLp += (nz - _noiseLp) * Mathf.Lerp(0.05f, 0.30f, _rpm01Sm);
                h += _noiseLp * Mathf.Lerp(0.05f, 0.22f, _rpm01Sm * _loadSm);

                // ── resonant low-pass: the body, opening up with revs ──
                float cutoff = Mathf.Lerp(320f, 3400f, _rpm01Sm * _rpm01Sm);
                float fc = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(cutoff, _nyquist * 0.45f) * _invSr);
                _svLow += fc * _svBand;
                float hp = h - _svLow - 0.55f * _svBand;
                _svBand += fc * hp;
                float outp = _svLow;

                outp *= gain * _cutSm;
                if (outp > 1f) outp = 1f; else if (outp < -1f) outp = -1f;

                int b = n * channels;
                for (int c = 0; c < channels; c++) data[b + c] = outp;
            }
        }
    }
}
