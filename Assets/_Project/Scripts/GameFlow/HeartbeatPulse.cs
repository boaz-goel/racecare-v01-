using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// The EXCITEMENT heartbeat: a synthesized lub-dub that fades in past ~55% of max
    /// speed and accelerates from a calm 70 BPM to a pounding 150 BPM inside the
    /// 300-330 km/h drama band. Pure DSP (OnAudioFilterRead) — no audio clips needed.
    /// Attached automatically by SpeedMotionEffects; SetExcitement drives it per frame.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class HeartbeatPulse : MonoBehaviour
    {
        private const float MinBpm = 70f;
        private const float MaxBpm = 150f;
        private const float MasterGain = 0f; // audio disabled

        // Written on the main thread, read on the audio thread — floats are atomic.
        private volatile float _targetBpm = MinBpm;
        private volatile float _targetGain;

        private float _bpm = MinBpm;
        private float _gain;
        private double _beatClock;
        private float _sampleRate = 48000f;

        /// <summary>0 = calm/silent, 1 = full pounding drama.</summary>
        public void SetExcitement(float excite01)
        {
            excite01 = Mathf.Clamp01(excite01);
            _targetBpm = Mathf.Lerp(MinBpm, MaxBpm, excite01);
            _targetGain = Mathf.Pow(excite01, 1.4f) * MasterGain;
        }

        private void Awake()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            // Silent looping clip keeps the source "playing" so the DSP filter runs.
            var silence = AudioClip.Create("HeartbeatCarrier", 1024, 1, 44100, false);
            src.clip = silence;
            src.loop = true;
            src.volume = 1f;
            src.spatialBlend = 0f; // 2D — it's the player's own pulse
            src.playOnAwake = false;
            src.Play();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / _sampleRate;
            for (int i = 0; i < data.Length; i += channels)
            {
                // Smooth toward targets to avoid zipper clicks.
                _bpm += (_targetBpm - _bpm) * 0.00002f;
                _gain += (_targetGain - _gain) * 0.00004f;

                double period = 60.0 / _bpm;
                _beatClock += dt;
                if (_beatClock >= period) _beatClock -= period;

                float t = (float)_beatClock;
                // Lub (strong, low) then dub (softer, slightly higher) 140ms later.
                float s = Thump(t, 52f) + Thump(t - 0.14f, 44f) * 0.7f;
                float v = s * _gain;

                for (int c = 0; c < channels; c++)
                    data[i + c] += v;
            }
        }

        /// <summary>Single decaying-sine chest thump starting at local time 0.</summary>
        private static float Thump(float t, float freq)
        {
            if (t < 0f || t > 0.30f) return 0f;
            return Mathf.Exp(-t * 22f) * Mathf.Sin(2f * Mathf.PI * freq * t);
        }
    }
}
