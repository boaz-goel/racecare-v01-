using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Energetic chiptune menu loop, fully synthesized (no audio files):
    /// 4-on-the-floor kick, offbeat hats, driving square-wave bass arpeggio at 128 BPM.
    /// Deliberately "cheap" 8-bit flavor — punchy, loopable, tiny.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MenuMusicSynth : MonoBehaviour
    {
        private const float Bpm = 128f;
        private const float Gain = 0.21f; // punchy menu energy

        // Am – F – C – G loop, arpeggiated in 16ths (root, 5th, octave, 5th).
        private static readonly float[] Roots = { 110.00f, 87.31f, 130.81f, 98.00f };

        private float _sr = 48000f;
        private double _t;
        private System.Random _rng = new System.Random(7);
        private float _hatNoise;

        private const float MenuVolume = 0.5f;
        private static AudioSource _menuTrack;

        /// <summary>True while the menu bed is still audible — the race music waits for it.</summary>
        public static bool Playing => _menuTrack != null && _menuTrack.isPlaying;

        /// <summary>
        /// Hand the mix over to the race. Called by RaceCountdownHud the moment the
        /// countdown actually starts ticking (not on scene load — the player can sit on
        /// the track-preview card for a while, and the menu bed should keep running).
        /// Fades rather than cuts so the handover is a crossfade, never a hole.
        /// </summary>
        public static void StopForRace(float fade = 1.2f)
        {
            if (_menuTrack == null) return;
            var go = _menuTrack.gameObject;
            // Rename while it fades: Ensure() looks the object up by name, and a player who
            // quits the race inside the fade window would otherwise find this dying object
            // and skip creating fresh menu music — silent menu, no way back.
            go.name = "MenuMusicTrack_Fading";
            if (go.GetComponent<MusicFadeOut>() == null)
                go.AddComponent<MusicFadeOut>().Begin(_menuTrack, fade);
            _menuTrack = null;
        }

        public static void Ensure()
        {
            if (Object.FindAnyObjectByType<MenuMusicSynth>() != null) return;
            if (GameObject.Find("MenuMusicTrack") != null) return;

            // NEW (2026-08-03): prefer the real techno menu track over the 8-bit synth.
            // The synth was a "deliberately cheap chiptune" placeholder; music_menu is the
            // approved sound. Falls back to the synth only if the file is missing.
            var clip = Resources.Load<AudioClip>("Audio/Music/music_menu");
            if (clip != null)
            {
                // SURVIVES THE SCENE CHANGE (Boaz 2026-08-05): the music must run unbroken
                // from launch, through the menus, and into the race scene — it is handed
                // over to the race track only when the countdown starts (StopForRace, called
                // by RaceCountdownHud). Previously this object died on the scene load, which
                // left a silent hole between the menu and the green light.
                var trackGo = new GameObject("MenuMusicTrack");
                Object.DontDestroyOnLoad(trackGo);
                var src = trackGo.AddComponent<AudioSource>();
                src.clip = clip; src.loop = true; src.volume = MenuVolume;
                src.spatialBlend = 0f;
                src.priority = 0;          // music must never be voice-stolen on mobile
                src.Play();
                _menuTrack = src;
                return;
            }

            var go = new GameObject("MenuMusic");
            go.AddComponent<AudioSource>();
            go.AddComponent<MenuMusicSynth>();
        }

        private void Awake()
        {
            _sr = AudioSettings.outputSampleRate;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / _sr;
            double beatLen = 60.0 / Bpm;
            for (int i = 0; i < data.Length; i += channels)
            {
                _t += dt;
                double bar = _t / (beatLen * 4.0);
                int chord = (int)(bar % Roots.Length);
                double beatPos = (_t / beatLen) % 1.0;
                double sixteenthPos = (_t / (beatLen * 0.25)) % 1.0;
                int sixteenth = (int)((_t / (beatLen * 0.25)) % 4.0);

                float s = 0f;

                // KICK on every beat: fast-decaying pitched sine
                float kt = (float)(beatPos * beatLen);
                s += Mathf.Exp(-kt * 30f) * Mathf.Sin(2f * Mathf.PI * (95f - kt * 320f) * kt) * 1.1f;

                // HAT on the offbeat: filtered noise tick
                float ht = (float)(((beatPos + 0.5) % 1.0) * beatLen);
                if (ht < 0.05f)
                {
                    _hatNoise = (float)(_rng.NextDouble() * 2 - 1);
                    s += _hatNoise * Mathf.Exp(-ht * 90f) * 0.35f;
                }

                // BASS ARP: square wave stepping root/5th/octave/5th in 16ths
                float mult = sixteenth switch { 0 => 1f, 1 => 1.5f, 2 => 2f, _ => 1.5f };
                float freq = Roots[chord] * mult;
                float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * (float)_t));
                float env = Mathf.Exp(-(float)sixteenthPos * 5f);
                s += sq * env * 0.30f;

                float v = s * Gain;
                for (int c = 0; c < channels; c++)
                    data[i + c] += v;
            }
        }
    }

    /// <summary>Fades an AudioSource out and destroys its object. Unscaled time, so it
    /// still works while the game is paused or in slow-mo.</summary>
    public class MusicFadeOut : MonoBehaviour
    {
        private AudioSource _src;
        private float _from, _dur, _t;

        public void Begin(AudioSource src, float seconds)
        {
            _src = src; _from = src != null ? src.volume : 0f; _dur = Mathf.Max(0.01f, seconds);
        }

        private void Update()
        {
            if (_src == null) { Destroy(gameObject); return; }
            _t += Time.unscaledDeltaTime;
            _src.volume = Mathf.Lerp(_from, 0f, _t / _dur);
            if (_t >= _dur) { _src.Stop(); Destroy(gameObject); }
        }
    }
}
