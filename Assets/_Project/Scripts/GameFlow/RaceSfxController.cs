using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE RACE SFX FAMILY (AUDIO_DIRECTION §4) — every juice event gets its sound,
    /// all synthesized in code at load (no files, zero mid-race allocation):
    ///  • drift: tire chirp → rolling scrub loop (pitch follows drift angle) → release chirp
    ///  • boost tier charged: rising 3-note arp, higher tier = higher final note
    ///  • boost fired: thump + whoosh
    ///  • hard crash: crunch + comedy spring "boing" — funny, never gory
    ///  • near-miss (<2.2m at speed): whip-whoosh + tiny crowd "oooh"
    ///  • checkpoint: bright two-note chime · finish: fanfare burst
    /// Family rules honored: one shared brightness/softclip character, ±5% pitch
    /// randomization on repeats, pooled AudioSources, small voice cap.
    /// PLAYER ONLY — PlayerSkinApplier adds this to PlayerCar at race start.
    /// </summary>
    public class RaceSfxController : MonoBehaviour
    {
        private const int Rate = 22050;
        private const int Pool = 6;

        private VehicleController _vc;
        private EnergyBattery _battery;
        private LapTracker _lap;
        private AudioSource[] _pool;
        private int _poolIdx;
        private AudioSource _scrub;

        private AudioClip _chirpIn, _chirpOut, _scrubLoop, _thumpWhoosh, _crashCrunch,
            _nearMiss, _chime, _fanfare, _announcerFinish;
        private AudioClip[] _tierArps;

        private bool _wasDrifting, _wasBurst, _wasFinished;
        private float _prevEnergy, _prevHitCd, _nearMissCooldown;
        private Transform[] _rivals;
        private float _rivalScanAt;

        private void Start()
        {
#pragma warning disable CS0162
            _vc = GetComponent<VehicleController>();
            _battery = GetComponent<EnergyBattery>();
            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;

            _pool = new AudioSource[Pool];
            for (int i = 0; i < Pool; i++)
            {
                _pool[i] = gameObject.AddComponent<AudioSource>();
                _pool[i].playOnAwake = false;
                _pool[i].spatialBlend = 0f;
            }
            _scrub = gameObject.AddComponent<AudioSource>();
            _scrub.loop = true;
            _scrub.playOnAwake = false;
            _scrub.volume = 0f;

            // NO SYNTH FALLBACK (Boaz 2026-08-03: "remove all these sounds, no remnant").
            // Every clip is a real AI-generated file in one unified electronic tone. If a
            // file is missing it plays SILENCE, never a synthesized tone — Play() guards
            // null. AudioAssets.Load warns with the exact missing path.
            _chirpIn     = AudioAssets.Load("drift chirp in",   "Audio/SFX/sfx_chirp_in");
            _chirpOut    = AudioAssets.Load("drift chirp out",  "Audio/SFX/sfx_chirp_out");
            _scrubLoop   = AudioAssets.Load("drift scrub loop", "Audio/SFX/sfx_scrub_loop");
            _thumpWhoosh = AudioAssets.Load("boost fired",      "Audio/SFX/boost_cosmic");
            _crashCrunch = AudioAssets.Load("hard crash",       "Audio/SFX/sfx_crash");
            _nearMiss    = AudioAssets.Load("near miss",        "Audio/SFX/sfx_near_miss");
            _chime       = AudioAssets.Load("checkpoint chime", "Audio/SFX/sfx_chime");
            _fanfare     = AudioAssets.Load("finish fanfare",   "Audio/SFX/sfx_fanfare");
            _announcerFinish = AudioAssets.Load("announcer finish", "Audio/Voice/Announcer_Finish_Line");
            _tierArps = new[]
            {
                AudioAssets.Load("arp 1", "Audio/SFX/sfx_arp_1"),
                AudioAssets.Load("arp 2", "Audio/SFX/sfx_arp_2"),
                AudioAssets.Load("arp 3", "Audio/SFX/sfx_arp_3"),
            };
            _scrub.clip = _scrubLoop;

            // The old probe checked ONE path and reported for all ten clips — which is how
            // "using synthesized fallback" stayed in the log for months meaning nothing.
            // AudioAssets now warns per clip, naming the exact path it wanted.

            foreach (var cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
                cp.Passed += OnCheckpoint;

            if (_battery != null) _prevEnergy = _battery.Energy01;
#pragma warning restore CS0162
        }

        private void OnDestroy()
        {
            foreach (var cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
                cp.Passed -= OnCheckpoint;
        }

        private void OnCheckpoint(Checkpoint cp, Collider other)
        {
            if (other == null || other.transform.root != transform.root) return;
            Play(_chime, 0.5f);
        }

        private void Play(AudioClip clip, float vol)
        {
            if (clip == null || AudioDirector.SfxMuted) return; // missing asset or muted = silence
            var src = _pool[_poolIdx];
            _poolIdx = (_poolIdx + 1) % Pool;
            src.pitch = Random.Range(0.95f, 1.05f); // ±5% — repeats never robotic
            src.PlayOneShot(clip, vol);
        }

        private void Update()
        {
            if (_vc == null) return;

            // ---- drift: chirp in → scrub loop (pitch by angle) → chirp out ----
            bool drifting = _vc.IsDrifting;
            if (drifting && !_wasDrifting) { Play(_chirpIn, 0.45f); _scrub.Play(); }
            if (!drifting && _wasDrifting) { Play(_chirpOut, 0.35f); _scrub.Stop(); }
            if (drifting)
            {
                _scrub.volume = Mathf.Lerp(_scrub.volume, 0.28f, 8f * Time.deltaTime);
                _scrub.pitch = 0.85f + Mathf.Clamp01(_vc.DriftAmount) * 0.5f;
            }
            _wasDrifting = drifting;

            if (_battery != null)
            {
                // ---- boost tiers: energy charging past 1/3, 2/3, full ----
                float e = _battery.Energy01;
                float[] tiers = { 0.334f, 0.667f, 0.999f };
                for (int t = 0; t < 3; t++)
                    if (_prevEnergy < tiers[t] && e >= tiers[t])
                        Play(_tierArps[t], 0.4f);
                _prevEnergy = e;

                // ---- boost fired ----
                if (_battery.BurstActive && !_wasBurst)
                {
                    Play(_thumpWhoosh, 0.75f);
                    AudioDirector.Duck(0.45f, 0.55f, 0.12f, 0.6f); // music+engine dip so the blast punches
                }
                _wasBurst = _battery.BurstActive;

                // ---- hard crash: the battery's hit cooldown just (re)armed ----
                if (_battery.HitCooldownRemaining > _prevHitCd + 0.1f)
                {
                    Play(_crashCrunch, 0.7f);
                    AudioDirector.Duck(0.5f, 0.6f, 0.08f, 0.4f); // quick dip on impact
                }
                _prevHitCd = _battery.HitCooldownRemaining;
            }

            // ---- near-miss: rival within 2.2m at speed, no contact, 3s cooldown ----
            _nearMissCooldown -= Time.deltaTime;
            if (Time.time > _rivalScanAt) // rescan rarely — grids don't change mid-race
            {
                _rivalScanAt = Time.time + 5f;
                var all = FindObjectsByType<VehicleController>(FindObjectsSortMode.None);
                _rivals = new Transform[all.Length];
                for (int i = 0; i < all.Length; i++)
                    _rivals[i] = all[i] != _vc ? all[i].transform : null;
            }
            if (_nearMissCooldown <= 0f && _rivals != null && _vc.CurrentSpeed > 14f)
            {
                foreach (var r in _rivals)
                {
                    if (r == null) continue;
                    if ((r.position - transform.position).sqrMagnitude < 2.2f * 2.2f)
                    {
                        Play(_nearMiss, 0.5f);
                        _nearMissCooldown = 3f;
                        break;
                    }
                }
            }

            // ---- finish ----
            if (_lap != null && _lap.RaceFinished && !_wasFinished)
            {
                Play(_fanfare, 0.7f);
                if (_announcerFinish != null) Play(_announcerFinish, 0.85f);
                _wasFinished = true;
            }
        }

        /// <summary>The synth kitchen — one shared character (soft-clipped, bright-
        /// but-round) so every sound is family (§4: shared brightness, one palette).</summary>
        private static class Sfx
        {
            private static AudioClip Bake(string name, float[] d)
            {
                for (int i = 0; i < d.Length; i++)
                    d[i] = Mathf.Clamp(d[i] * 1.15f / (1f + Mathf.Abs(d[i])), -1f, 1f); // softclip
                var c = AudioClip.Create(name, d.Length, 1, Rate, false);
                c.SetData(d, 0);
                return c;
            }

            public static AudioClip Chirp(float f0, float f1, float sec)
            {
                int n = (int)(Rate * sec);
                var d = new float[n];
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n;
                    ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t) / Rate;
                    d[i] = Mathf.Sin(ph) * (1f - t) * 0.6f;
                }
                return Bake("chirp", d);
            }

            public static AudioClip ScrubLoop()
            {
                int n = Rate / 2;
                var d = new float[n];
                var rng = new System.Random(3);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (w - lp) * 0.3f; // gritty band = rubber on tarmac
                    d[i] = lp * 0.8f;
                }
                int f = Rate / 60;
                for (int i = 0; i < f; i++)
                {
                    float k = (float)i / f;
                    d[i] = d[i] * k + d[n - f + i] * (1f - k);
                }
                return Bake("scrub", d);
            }

            public static AudioClip Arp(float baseF)
            {
                int note = (int)(Rate * 0.09f);
                var d = new float[note * 3];
                for (int k = 0; k < 3; k++)
                {
                    float f = baseF * Mathf.Pow(1.335f, k); // rising perfect-4ths
                    for (int i = 0; i < note; i++)
                    {
                        float env = Mathf.Exp(-i / (Rate * 0.045f));
                        d[k * note + i] = (Mathf.Sin(2f * Mathf.PI * f * i / Rate)
                                           + 0.4f * Mathf.Sin(2f * Mathf.PI * f * 2f * i / Rate)) * env * 0.5f;
                    }
                }
                return Bake("arp", d);
            }

            public static AudioClip ThumpWhoosh()
            {
                int n = (int)(Rate * 0.5f);
                var d = new float[n];
                var rng = new System.Random(5);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n;
                    if (t < 0.12f) // the thump — 70Hz drop
                        d[i] += Mathf.Sin(2f * Mathf.PI * (70f - 40f * (t / 0.12f)) * i / Rate)
                                * (1f - t / 0.12f) * 0.9f;
                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (w - lp) * Mathf.Lerp(0.05f, 0.4f, t); // opening filter = whoosh
                    d[i] += lp * Mathf.Sin(Mathf.PI * t) * 0.7f;
                }
                return Bake("boost", d);
            }

            public static AudioClip CrashComedy()
            {
                int n = (int)(Rate * 0.8f);
                var d = new float[n];
                var rng = new System.Random(11);
                for (int i = 0; i < Rate / 12; i++) // the crunch
                    d[i] = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-i / (Rate * 0.02f)) * 0.9f;
                int boingAt = (int)(Rate * 0.18f);
                for (int i = boingAt; i < n; i++) // the sad little spring
                {
                    float t = (float)(i - boingAt) / Rate;
                    float f = 260f + 60f * Mathf.Sin(2f * Mathf.PI * 9f * t) * Mathf.Exp(-t * 3f);
                    d[i] += Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 4f) * 0.45f;
                }
                return Bake("crash", d);
            }

            public static AudioClip NearMiss()
            {
                int n = (int)(Rate * 0.6f);
                var d = new float[n];
                var rng = new System.Random(17);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n;
                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (w - lp) * (0.5f - 0.4f * t);
                    d[i] = lp * Mathf.Sin(Mathf.PI * Mathf.Min(t * 3f, 1f)) * 0.6f; // the whip
                    if (t > 0.3f) // tiny crowd "oooh": detuned voices swelling and fading
                    {
                        float ct = (t - 0.3f) / 0.7f;
                        float env = Mathf.Sin(Mathf.PI * ct) * 0.22f;
                        d[i] += (Mathf.Sin(2f * Mathf.PI * 220f * i / Rate)
                                 + Mathf.Sin(2f * Mathf.PI * 277f * i / Rate)
                                 + Mathf.Sin(2f * Mathf.PI * 330f * i / Rate)) * env / 3f;
                    }
                }
                return Bake("nearmiss", d);
            }

            public static AudioClip Chime()
            {
                int note = (int)(Rate * 0.11f);
                var d = new float[note * 2];
                float[] fs = { 1318f, 1760f }; // bright two-note — Signal Cyan in sound
                for (int k = 0; k < 2; k++)
                    for (int i = 0; i < note; i++)
                        d[k * note + i] = Mathf.Sin(2f * Mathf.PI * fs[k] * i / Rate)
                                          * Mathf.Exp(-i / (Rate * 0.05f)) * 0.45f;
                return Bake("chime", d);
            }

            public static AudioClip Fanfare()
            {
                float[] fs = { 523f, 659f, 784f, 1047f }; // C-E-G-C burst
                int note = (int)(Rate * 0.14f);
                var d = new float[note * 4 + Rate / 3];
                for (int k = 0; k < 4; k++)
                    for (int i = 0; i < note * 2 && k * note + i < d.Length; i++)
                    {
                        float env = Mathf.Exp(-i / (Rate * (k == 3 ? 0.25f : 0.07f)));
                        d[k * note + i] += (Mathf.Sin(2f * Mathf.PI * fs[k] * i / Rate)
                                            + 0.5f * Mathf.Sin(2f * Mathf.PI * fs[k] * 2f * i / Rate)) * env * 0.4f;
                    }
                return Bake("fanfare", d);
            }
        }
    }
}
