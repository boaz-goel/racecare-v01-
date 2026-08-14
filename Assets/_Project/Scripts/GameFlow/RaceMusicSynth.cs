using UnityEngine;
using RacingProject.Track;

namespace RacingProject.GameFlow
{
    [RequireComponent(typeof(AudioSource))]
    public class RaceMusicSynth : MonoBehaviour
    {
        private const float Bpm = 132f;
        private const float Gain = 0.16f;
        private const float Swing = 0.14f;

        private static readonly float[] Roots = { 82.41f, 65.41f, 98.0f, 73.42f };
        private static readonly float[] Penta = { 1f, 1.189f, 1.335f, 1.498f, 1.782f, 2f };
        private static readonly int[] MotifA = { 0, -1, 2, 3, -1, 3, 2, 1 };
        private static readonly int[] MotifB = { 4, -1, 3, 2, -1, 1, 2, 0 };

        private float _sr = 48000f;
        private double _t;
        private System.Random _rng = new System.Random(11);
        private volatile float _level;
        private float _targetLevel;
        private volatile float _speed01, _boost01, _keyShift = 1f;
        private LapTracker _lap;
        private Vehicle.VehicleController _player;
        private Vehicle.EnergyBattery _battery;
        private bool _finishedCuePlayed;

        public static void EnsureInRace()
        {
            if (Object.FindAnyObjectByType<RaceMusicSynth>() != null) return;
            var go = new GameObject("RaceMusic");
            go.AddComponent<AudioSource>();
            go.AddComponent<RaceMusicSynth>();
        }

        private AudioSource _srcRef;
        private bool _realStems;
        private bool _realSingle;

        // 4-layer stem system (AUDIO_DIRECTION §2 vertical layering)
        private AudioSource[] _stemSources;
        private float[] _stemTargetVol;
        private float[] _stemCurrentVol;
        private const int LAYER_COUNT = 4;

        public static RaceMusicSynth Instance { get; private set; }
        public float SecondsPerBar => 4f * 60f / Bpm;
        public float TimeToNextBar
        {
            get
            {
                double bar = SecondsPerBar;
                double phase = _t % bar;
                return (float)(bar - phase);
            }
        }

        private void Awake()
        {
            Instance = this;
            _sr = AudioSettings.outputSampleRate;
            _srcRef = GetComponent<AudioSource>();
        }

        private void SetupStemLayers(AudioClip l0)
        {
            _stemSources = new AudioSource[LAYER_COUNT];
            _stemTargetVol = new float[LAYER_COUNT];
            _stemCurrentVol = new float[LAYER_COUNT];

            string[] names = { "race_L0", "race_L1", "race_L2", "race_L3" };
            for (int i = 0; i < LAYER_COUNT; i++)
            {
                var clip = i == 0 ? l0 : Resources.Load<AudioClip>("Audio/Music/" + names[i]);
                if (clip == null)
                {
                    Debug.LogWarning($"[Music] Missing stem {names[i]} — layer {i} silent");
                    continue;
                }

                AudioSource src;
                if (i == 0)
                {
                    src = _srcRef;
                }
                else
                {
                    var child = new GameObject($"MusicStem_L{i}");
                    child.transform.SetParent(transform);
                    src = child.AddComponent<AudioSource>();
                }
                src.clip = clip;
                src.loop = true;
                src.spatialBlend = 0f;
                src.volume = 0f;
                src.priority = 0; // highest priority — music must never get dropped on mobile
                src.Play();
                _stemSources[i] = src;
            }
            Debug.Log("[Music] 4-layer stem system active");
        }

        private void Start()
        {
            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;
            var car = GameObject.Find("PlayerCar");
            _player = car != null ? car.GetComponent<Vehicle.VehicleController>() : null;
            _battery = car != null ? car.GetComponent<Vehicle.EnergyBattery>() : null;

            // NEW (2026-08-03): prefer the single techno race track Boaz approved. The old
            // 4-stem adaptive system (race_L0-L3) only works with sync-locked stems, which
            // ElevenLabs full tracks are not — so play music_race as one driving loop.
            // Falls back to the old stems, then to procedural, if it is ever missing.
            var raceTrack = Resources.Load<AudioClip>("Audio/Music/music_race");
            if (raceTrack != null)
            {
                // On a CHILD object, NOT this GameObject: RaceMusicSynth implements
                // OnAudioFilterRead (the synth fallback), and Unity forbids a second
                // AudioSource on a GameObject that has an OnAudioFilterRead component —
                // that conflict was corrupting the race music on device (2026-08-03).
                var trackGo = new GameObject("RaceMusicTrack");
                trackGo.transform.SetParent(transform, false);
                _singleTrack = trackGo.AddComponent<AudioSource>();
                _singleTrack.clip = raceTrack;
                _singleTrack.loop = true;
                _singleTrack.spatialBlend = 0f;
                _singleTrack.volume = 0f;   // Update() fades it in on the countdown
                _singleTrack.playOnAwake = false;
                _singleTrack.priority = 0;  // never voice-stolen on mobile
                _singleTrack.Play();
                // THE DOUBLED-MUSIC BUG (Boaz 2026-08-05: "two sounds during the race").
                // OnAudioFilterRead below bails out on `_realStems || _realSingle`, but this
                // branch only ever set `_singleTrack` — so the procedural chiptune fallback
                // kept synthesizing at full level UNDERNEATH music_race for the whole race.
                _realSingle = true;
                return;
            }

            // Legacy 4-layer adaptive stem system
            var l0 = Resources.Load<AudioClip>("Audio/Music/race_L0");
            if (l0 != null)
            {
                SetupStemLayers(l0);
                _realStems = true;
            }
            else
            {
                Debug.LogWarning("[Music] no race music found — falling back to procedural");
            }
        }

        private AudioSource _singleTrack;

        // Play a music cue clip once from Resources/Audio/Music/. Fire-and-forget.
        // NOTE: no HideAndDontSave — object must be destroyed on scene transition so
        // the menu cue doesn't bleed into the race.
        public static void PlayCue(string clipName)
        {
            var clip = Resources.Load<AudioClip>("Audio/Music/" + clipName);
            if (clip == null) { Debug.LogWarning($"[Music] Cue not found: {clipName}"); return; }
            var go = new GameObject("MusicCue_" + clipName);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0f;
            src.volume = 0.75f;
            src.priority = 64; // higher than default so it doesn't get killed on mobile
            src.Play();
            Object.Destroy(go, clip.length + 0.5f);
        }

        /// <summary>
        /// The handover (Boaz 2026-08-05): the menu bed runs unbroken from launch, and the
        /// race track takes over THE MOMENT THE COUNTDOWN STARTS — not when the lights go
        /// green. RaceCountdownHud calls this on its first ticking frame.
        ///
        /// Race music then runs unbroken to the finish: it is never stopped, never
        /// restarted, and `loop` is sample-accurate, so there is no hole anywhere in the
        /// race. (AudioDirector ducking still dips it briefly on nitro/crash — that is a
        /// level dip, not a gap.)
        /// </summary>
        public static void BeginForCountdown()
        {
            EnsureInRace();
            MenuMusicSynth.StopForRace();
            if (Instance != null) Instance._armed = true;
        }

        private bool _armed;

        private void Update()
        {
            bool finished = _lap != null && _lap.RaceFinished;
            // Armed at countdown start. Also self-arms whenever the gate is open, which
            // covers scenes that have no RaceCountdownHud at all (free drive, test tracks) —
            // those never lock the gate, so they behave exactly as they did before.
            if (!_armed && !RaceStartGate.IsLocked) _armed = true;
            // Before the handover the race bed stays silent so it never doubles with the
            // menu bed; after the finish it fades out for the results cue.
            _targetLevel = (_armed && !finished) ? 1f : 0f;
            _level = Mathf.MoveTowards(_level, _targetLevel, Time.deltaTime * (finished ? 0.5f : 3f));

            // Play the victory sting once when the race ends (cue_results was deleted in
            // the 2026-08-03 audio reset; music_victory is the new techno finish sting).
            if (finished && !_finishedCuePlayed)
            {
                _finishedCuePlayed = true;
                PlayCue("music_victory");
            }

            // Feed speed/boost for all modes
            if (_player != null)
            {
                float max = _player.Data != null ? _player.Data.maxSpeed : 80f;
                float s = Mathf.Clamp01(_player.CurrentSpeed / Mathf.Max(8f, max));
                _speed01 = Mathf.MoveTowards(_speed01, s, Time.deltaTime * 0.8f);
            }
            _boost01 = Mathf.MoveTowards(_boost01,
                _battery != null && _battery.BurstActive ? 1f : 0f, Time.deltaTime * 2.5f);
            bool finalLap = _lap != null && !_lap.RaceFinished &&
                            _lap.CurrentLap >= _lap.TotalLaps - 1;
            _keyShift = Mathf.MoveTowards(_keyShift, finalLap ? 1.1225f : 1f, Time.deltaTime * 0.4f);

            // Single techno track: fade with the race-active level (down during the
            // countdown and after the finish, up while racing) so it doesn't play over
            // the results cue.
            if (_singleTrack != null)
            {
                // × MusicLevel so nitro/crash briefly dip the music (AudioDirector ducking).
                // Music is a background BED, deliberately under the engine (Boaz 2026-08-04:
                // the 0.55 mix masked the engine and got grating fast). The engine is the star.
                _singleTrack.volume = 0.32f * _level * AudioDirector.MusicLevel;
                return;
            }

            if (_realStems)
            {
                UpdateStemVolumes();
                return;
            }

            if (_realSingle)
            {
                if (_srcRef != null) _srcRef.volume = _level * 0.6f;
                return;
            }
        }

        private void UpdateStemVolumes()
        {
            if (_stemSources == null) return;

            float sp = _speed01;
            float bo = _boost01;

            // AUDIO_DIRECTION §2 vertical layer thresholds
            _stemTargetVol[0] = 1f;                                       // L0: always
            _stemTargetVol[1] = Mathf.Clamp01((sp - 0.35f) / 0.15f);     // L1: speed > 40%
            _stemTargetVol[2] = Mathf.Clamp01((sp - 0.65f) / 0.15f);     // L2: speed > 75%
            _stemTargetVol[3] = bo;                                       // L3: boost active

            float fadeSpeed = Time.deltaTime * 1.5f; // ~0.7s fade = roughly 1 bar at 132 BPM

            for (int i = 0; i < LAYER_COUNT; i++)
            {
                if (_stemSources[i] == null) continue;
                _stemCurrentVol[i] = Mathf.MoveTowards(_stemCurrentVol[i], _stemTargetVol[i], fadeSpeed);
                _stemSources[i].volume = _stemCurrentVol[i] * _level * 0.7f;

                // Final-lap key lift via pitch shift
                _stemSources[i].pitch = _keyShift;
            }
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (_realStems || _realSingle || _level <= 0.001f) return;
            float dt = 1f / _sr;
            double beatLen = 60.0 / Bpm;
            double sixLen = beatLen * 0.25;
            float key = _keyShift;
            float sp = _speed01, bo = _boost01;
            float l1 = Mathf.Clamp01((sp - 0.35f) / 0.15f);
            float l2 = Mathf.Clamp01((sp - 0.65f) / 0.15f);
            float l3 = bo;

            for (int i = 0; i < data.Length; i += channels)
            {
                _t += dt;
                double beats = _t / beatLen;
                int bar = (int)(beats / 4.0);
                int barInPhrase = bar % 8;
                bool fillBar = barInPhrase == 7;
                int chord = (bar % 4);
                int beatInBar = (int)(beats % 4.0);
                double beatPos = beats % 1.0;
                float kt = (float)(beatPos * beatLen);

                double sixRaw = _t / sixLen;
                int six = (int)(sixRaw % 4.0);
                double sixPos = sixRaw % 1.0;
                if (six % 2 == 1) sixPos = System.Math.Max(0.0, sixPos - Swing);

                float root = Roots[chord] * key;
                float s = 0f;

                s += Mathf.Exp(-kt * 30f) * Mathf.Sin(2f * Mathf.PI * (95f - kt * 300f) * kt) * 1.1f;
                s += Mathf.Exp(-kt * 220f) * 0.25f;

                if (beatInBar == 1 || beatInBar == 3 || (fillBar && beatInBar >= 2))
                {
                    float st = fillBar && beatInBar >= 2 ? (float)(sixPos * sixLen) : kt;
                    if (st < 0.1f)
                    {
                        float ramp = fillBar ? 0.35f + 0.65f * (float)(beats % 4.0) / 4f : 1f;
                        s += ((float)(_rng.NextDouble() * 2 - 1) * 0.42f
                              + Mathf.Sin(2f * Mathf.PI * 190f * st) * 0.3f)
                             * Mathf.Exp(-st * 40f) * ramp;
                    }
                }

                float hatGate = l1;
                if (hatGate > 0.01f)
                {
                    double hatClock = l3 > 0.5f ? sixRaw : _t / (beatLen * 0.5);
                    float ht = (float)((hatClock % 1.0) * (l3 > 0.5f ? sixLen : beatLen * 0.5));
                    bool open = ((int)(hatClock % 2.0)) == 1 && l3 < 0.5f;
                    float dec = open ? 9f : 70f;
                    if (ht < (open ? 0.2f : 0.05f))
                        s += (float)(_rng.NextDouble() * 2 - 1) * Mathf.Exp(-ht * dec)
                             * (open ? 0.16f : 0.11f) * hatGate;
                }

                float pump = Mathf.Clamp01((float)beatPos * 3.2f);
                float bMult = six switch { 0 => 1f, 1 => 1f, 2 => 2f, _ => 1.5f };
                float bf = root * bMult;
                float bph = bf * (float)_t;
                float sawSoft = (2f * (bph - Mathf.Floor(bph + 0.5f))) * 0.5f
                              + Mathf.Sin(2f * Mathf.PI * bph) * 0.5f;
                s += sawSoft * Mathf.Exp(-(float)sixPos * 5f) * 0.3f * pump;

                float padF = root * 2f;
                s += (Mathf.Sin(2f * Mathf.PI * padF * (float)_t)
                    + Mathf.Sin(2f * Mathf.PI * padF * 1.5f * (float)_t) * 0.6f
                    + Mathf.Sin(2f * Mathf.PI * padF * 2f * (float)_t) * 0.35f)
                    * (0.05f + 0.03f * l3) * pump;

                if (l2 > 0.01f)
                {
                    double eiRaw = _t / (beatLen * 0.5);
                    int step = (int)(eiRaw % 8.0);
                    double eiPos = eiRaw % 1.0;
                    int[] motif = (bar % 2 == 0) ? MotifA : MotifB;
                    int deg = motif[step];
                    if (deg >= 0)
                    {
                        float lf = root * 4f * Penta[deg];
                        float vib = 1f + Mathf.Sin((float)_t * 33f) * 0.007f;
                        s += Mathf.Sin(2f * Mathf.PI * lf * vib * (float)_t)
                             * Mathf.Exp(-(float)eiPos * 5f) * 0.17f * l2 * pump;
                    }
                }

                if (barInPhrase == 0 && beatInBar == 0 && kt < 0.5f)
                    s += (float)(_rng.NextDouble() * 2 - 1) * Mathf.Exp(-kt * 6f) * 0.2f;

                if (fillBar && l3 > 0.3f)
                {
                    float rise = (float)((beats % 4.0) / 4.0);
                    s += (float)(_rng.NextDouble() * 2 - 1) * rise * rise * 0.18f * l3;
                }

                float v = s * Gain * _level;
                for (int c = 0; c < channels; c++)
                    data[i + c] += v;
            }
        }
    }
}
