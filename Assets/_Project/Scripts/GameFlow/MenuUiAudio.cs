using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>Procedural UI bleeps — no external audio files required for Phase A.</summary>
    public static class MenuUiAudio
    {
        private static AudioSource _source;
        private static AudioClip _click;
        private static AudioClip _confirm;
        private static AudioClip _open;

        public static void Ensure()
        {
            if (_source != null) return;
            var go = new GameObject("MenuUiAudio");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.35f;
            // REAL SAMPLES first (Kenney Interface Sounds, CC0, in Resources/Audio/UI);
            // synthesized tones remain the fallback so nothing ever goes silent.
            _click = Resources.Load<AudioClip>("Audio/UI/ui_click") ?? CreateTone(880f, 0.06f);
            _confirm = Resources.Load<AudioClip>("Audio/UI/ui_confirm") ?? CreateTone(660f, 0.12f, secondHarmonic: 0.35f);
            _open = Resources.Load<AudioClip>("Audio/UI/ui_select") ?? CreateTone(440f, 0.18f, secondHarmonic: 0.2f);
        }

        public static void PlayClick() => Play(_click);
        public static void PlayConfirm() => Play(_confirm);
        public static void PlayMenuOpen() => Play(_open);

        private static void Play(AudioClip clip)
        {
            // UI audio disabled
        }

        private static AudioClip CreateTone(float hz, float seconds, float secondHarmonic = 0f)
        {
            int rate = 44100;
            int samples = Mathf.Max(1, (int)(rate * seconds));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-5f * i / samples);
                float s = Mathf.Sin(2f * Mathf.PI * hz * t);
                if (secondHarmonic > 0f)
                    s += Mathf.Sin(2f * Mathf.PI * hz * 2f * t) * secondHarmonic;
                data[i] = s * env * 0.35f;
            }

            var clip = AudioClip.Create($"ui_{hz}", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
