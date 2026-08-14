using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Faint jungle atmosphere: a quiet ambience loop plus a distant monkey screech
    /// at random long intervals. Plays ONLY real audio files dropped into
    ///   Resources/Audio/Ambience/jungle_loop   (background loop)
    ///   Resources/Audio/Ambience/monkey_call   (occasional one-shot)
    /// No synthesis fallback on purpose — synthesized nature sounds failed the ear
    /// test before; silence beats bad audio. If the clips are missing this logs once
    /// and goes dormant.
    /// </summary>
    public class JungleAmbience : MonoBehaviour
    {
        private const float LoopVolume = 0.14f;
        private const float MonkeyVolume = 0.12f;

        private AudioSource _oneShot;
        private AudioClip _monkey;
        private float _next;

        private void Start()
        {
            // Ambience disabled
            enabled = false;
            return;
            var loopClip = Resources.Load<AudioClip>("Audio/Ambience/jungle_loop");
            _monkey = Resources.Load<AudioClip>("Audio/Ambience/monkey_call");

            if (loopClip == null && _monkey == null)
            {
                Debug.Log("[JUNGLE] no ambience clips found — drop jungle_loop / " +
                          "monkey_call into Assets/_Project/Resources/Audio/Ambience/");
                enabled = false;
                return;
            }

            if (loopClip != null)
            {
                var loop = gameObject.AddComponent<AudioSource>();
                loop.clip = loopClip;
                loop.loop = true;
                loop.volume = LoopVolume;
                loop.spatialBlend = 0f;
                loop.Play();
            }

            if (_monkey != null)
            {
                _oneShot = gameObject.AddComponent<AudioSource>();
                _oneShot.spatialBlend = 0f;
                _next = Time.time + Random.Range(12f, 30f);
            }
            else enabled = false;
        }

        private void Update()
        {
            if (Time.time < _next) return;
            _oneShot.pitch = Random.Range(0.92f, 1.08f);
            _oneShot.PlayOneShot(_monkey, MonkeyVolume);
            _next = Time.time + Random.Range(25f, 60f);
        }
    }
}
