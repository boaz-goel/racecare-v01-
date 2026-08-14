using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE ENGINE v6 — the DIMMER (Boaz's model, done right).
    ///
    /// ONE continuous engine source, pitched and swelled smoothly by the throttle
    /// like turning a dimmer up — NOT a crossfade between stitched clips. The v5
    /// 3-tier crossfade was rejected because the "high" clip was itself an RPM
    /// SWEEP: looped, you heard the same acceleration repeat, and the timbre steps
    /// between tiers broke the "one continuous sound" feel.
    ///
    /// The fix that makes a dimmer actually work: the base loop must be DEAD STEADY
    /// with no internal acceleration, or the loop is audible. So the source is a
    /// long (6 s) rock-steady idle cut from ONE real engine (Maserati GranTurismo
    /// V8 idle, CC0 — see CREDITS.md). Throttle then glides its pitch + volume over
    /// a MODERATE range — enough to read as "accelerating", not so wide it chipmunks
    /// (Boaz: the dimmer needn't be extreme, just sell the acceleration effect).
    ///
    /// Stays silent (with a warning) if the loop is missing — no synth fallback, so
    /// a missing asset is never hidden. See AudioAssets.cs.
    /// </summary>
    public class EngineLoopAudio : MonoBehaviour
    {
        [SerializeField] private VehicleController _vehicle;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.65f;

        // The dimmer's reach. Pitch glides idlePitch -> fullPitch with rev; volume
        // idleVol -> 1. Moderate pitch span = acceleration feel without chipmunk.
        private const float IdlePitch = 0.90f;
        private const float FullPitch = 1.75f;
        private const float IdleVol   = 0.45f;

        private AudioSource _engine, _wheels;
        private bool _hasRealAudio;
        private float _rev;
        private float _spatial = 0.12f;

        /// <summary>
        /// Which engine plays. v7 (procedural, ProceduralEngineAudio) is the default after
        /// Boaz rejected v6 as artificial on 2026-08-06; v6 stays reachable so the two can
        /// be compared back to back rather than argued about. Set before a race loads.
        /// </summary>
        public enum Mode { ProceduralV7, SampleDimmerV6 }

        private const string ModePref = "engine_audio_mode";

        public static Mode ActiveMode
        {
            get => (Mode)PlayerPrefs.GetInt(ModePref, (int)Mode.ProceduralV7);
            set { PlayerPrefs.SetInt(ModePref, (int)value); PlayerPrefs.Save(); }
        }

        public static void Ensure(GameObject car)
        {
            if (car == null) return;

            if (ActiveMode == Mode.ProceduralV7)
            {
                ProceduralEngineAudio.Ensure(car);
                return;
            }

            if (car.GetComponent<EngineLoopAudio>() != null) return;
            var audio = car.AddComponent<EngineLoopAudio>();
            audio._vehicle = car.GetComponent<VehicleController>();
        }

        private AudioSource MakeSrc(AudioClip clip, bool loop)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = _spatial;
            src.minDistance = 4f;
            src.maxDistance = 45f;
            src.volume = 0f;
            src.dopplerLevel = 0f; // pitch is driven manually; Doppler would fight it
            if (loop && clip != null) src.Play();
            return src;
        }

        private void Awake()
        {
            if (_vehicle == null) _vehicle = GetComponent<VehicleController>();

            bool isBot = name.StartsWith("Bot_");
            // Player engine is the star of the mix — pushed up so it sits clearly above the
            // music bed (Boaz 2026-08-04: "barely hear the engine"). Bots stay quiet + far.
            _volume  = isBot ? 0.14f : 0.85f;
            _spatial = isBot ? 0.92f : 0.10f;

            // The dimmer base: one long, dead-steady idle loop.
            var roar = AudioAssets.Load("engine idle (dimmer base)", "Audio/Engine/engine_low");
            if (roar == null)
            {
                Debug.LogWarning("[AUDIO] engine loop missing — engine silent (no synth fallback).");
                enabled = false;
                return;
            }
            _hasRealAudio = true;
            _engine = MakeSrc(roar, true);

            if (!isBot)
            {
                var w = AudioAssets.Load("wheel roll", "Audio/Engine/wheel_roll");
                if (w != null) _wheels = MakeSrc(w, true);
            }
        }

        private void Update()
        {
            if (_vehicle == null || !_hasRealAudio) return;

            float max = _vehicle.Data != null ? _vehicle.Data.maxSpeed : 80f;
            float speed01  = Mathf.Clamp01(_vehicle.CurrentSpeed / Mathf.Max(8f, max));
            float throttle = Mathf.Abs(_vehicle.InputThrottle);

            // Rev = the dimmer knob. Throttle SLAMS it up (near-instant attack) so the
            // engine opens up the moment you touch the gas; speed sustains it. Fast up,
            // slower spool-down — the smoothing is what makes the glide continuous.
            float targetRev = Mathf.Clamp01(throttle * 0.85f + speed01 * 0.45f);
            _rev = Mathf.MoveTowards(_rev, targetRev,
                Time.deltaTime * (targetRev > _rev ? 9f : 2.5f));

            // ONE source, glided smoothly — the acceleration effect, no stitching.
            _engine.pitch  = Mathf.Lerp(IdlePitch, FullPitch, _rev);
            _engine.volume = Mathf.Lerp(IdleVol, 1f, _rev) * _volume * AudioDirector.EngineLevel;

            if (_wheels != null)
            {
                _wheels.volume = speed01 * speed01 * 0.4f * _volume * AudioDirector.EngineLevel;
                _wheels.pitch  = 0.9f + speed01 * 0.5f;
            }
        }
    }
}
