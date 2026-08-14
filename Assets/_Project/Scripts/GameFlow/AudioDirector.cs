using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// The mix brain (2026-08-03). In a real racing-game audio engine (FMOD/Wwise) the
    /// layers talk to each other — when the nitro fires, the music and engine dip for a
    /// beat so the burst punches through; that "ducking" is most of what makes game audio
    /// feel like a system instead of a pile of sounds playing over each other.
    ///
    /// Unity has no built-in ducking, so this is it: a tiny static mixer that everything
    /// reads. SFX call Duck(...) on big moments; music/engine multiply their volume by the
    /// current duck level, which springs back to 1 over a short release.
    ///
    /// Deliberately static + allocation-free — read every frame by the engine and music.
    /// </summary>
    public static class AudioDirector
    {
        // 1 = full volume, &lt;1 = ducked. Music and engine multiply by these.
        private static float _musicDuck = 1f;
        private static float _engineDuck = 1f;

        private static float _musicTarget = 1f, _engineTarget = 1f;
        private static float _releaseAt;   // unscaled time when the duck starts springing back
        private static float _release = 0.4f;

        /// <summary>Player mute toggles from the pause menu. Persist across the session.</summary>
        public static bool MusicMuted { get; set; }
        public static bool SfxMuted { get; set; }

        /// <summary>Music bus level after ducking AND mute (0..1). RaceMusicSynth reads this.</summary>
        public static float MusicLevel => MusicMuted ? 0f : _musicDuck;
        /// <summary>Engine/SFX bus level after ducking AND mute (0..1). Engine + SFX read this.</summary>
        public static float EngineLevel => SfxMuted ? 0f : _engineDuck;

        /// <summary>
        /// Dip the mix for a moment. musicTo/engineTo are the floors it drops to
        /// (e.g. 0.35 = down to 35%); it holds for `hold` then releases over `release`.
        /// Call on nitro fire, hard crash, race start — the big beats.
        /// </summary>
        public static void Duck(float musicTo, float engineTo, float hold = 0.15f, float release = 0.5f)
        {
            _musicDuck = Mathf.Min(_musicDuck, musicTo);   // deepest duck wins if two overlap
            _engineDuck = Mathf.Min(_engineDuck, engineTo);
            _musicTarget = 1f; _engineTarget = 1f;
            _releaseAt = UnscaledNow() + hold;
            _release = Mathf.Max(0.05f, release);
        }

        /// <summary>Pumped once per frame by AudioDirectorTick (auto-spawned). Springs the
        /// duck back toward full after the hold expires.</summary>
        public static void Tick(float dtUnscaled)
        {
            if (UnscaledNow() < _releaseAt) return;
            float step = dtUnscaled / _release;
            _musicDuck  = Mathf.MoveTowards(_musicDuck,  _musicTarget, step);
            _engineDuck = Mathf.MoveTowards(_engineDuck, _engineTarget, step);
        }

        // Time.unscaledTime can't be read off the main thread, but Tick always runs on it.
        private static float _now;
        private static float UnscaledNow() => _now;
        public static void SetNow(float t) => _now = t;
    }

    /// <summary>Drives AudioDirector.Tick every frame. Auto-spawned, survives scenes.</summary>
    public class AudioDirectorTick : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("AudioDirectorTick");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioDirectorTick>();
        }

        private void Update()
        {
            AudioDirector.SetNow(Time.unscaledTime);
            AudioDirector.Tick(Time.unscaledDeltaTime);
        }
    }
}
