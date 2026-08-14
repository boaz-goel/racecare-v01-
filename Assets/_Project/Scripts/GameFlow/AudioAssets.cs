using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// One loader for every audio clip in the game, with ONE rule: a fallback is never
    /// silent about itself.
    ///
    /// WHY THIS EXISTS (2026-08-03 audit): the project shipped for months with a full
    /// recorded audio library — announcer VO, engine loops, tire screech, crash impacts —
    /// sitting in `Assets/Audio/`, a folder `Resources.Load` physically cannot see, under
    /// names the loaders never asked for. Every call site used the `??` operator to drop
    /// politely to a synthesized tone, so the game always made *a* sound and nobody ever
    /// learned the real ones were missing. The only trace was one `[SFX] using synthesized
    /// fallback` line in a log nobody read.
    ///
    /// The same failure had already happened twice elsewhere — the custom font and the
    /// entire AI-generated texture library. See docs/AUDIO_INVENTORY_2026-08-03.md §3.
    ///
    /// So: every miss is a WARNING naming the exact path that was expected. If the console
    /// is clean, the real assets are playing. If it is not, you know precisely what to add
    /// and where.
    /// </summary>
    public static class AudioAssets
    {
        /// <summary>Set false to silence the warnings (e.g. a deliberately synth-only build).</summary>
        public static bool WarnOnFallback = true;

        /// <summary>
        /// Load the first clip that resolves from <paramref name="candidates"/>.
        /// Returns null and warns if none do — the caller supplies its own fallback so
        /// the substitution stays visible at the call site rather than buried in here.
        /// </summary>
        public static AudioClip Load(string label, params string[] candidates)
        {
            foreach (string path in candidates)
            {
                if (string.IsNullOrEmpty(path)) continue;
                var clip = Resources.Load<AudioClip>(path);
                if (clip != null) return clip;
            }

            if (WarnOnFallback)
                Debug.LogWarning($"[AUDIO] '{label}' has no real clip — using synthesized " +
                                 $"fallback. Expected one of: {string.Join(" | ", candidates)}");
            return null;
        }

        /// <summary>Load with an explicit synthesized fallback, warning on substitution.</summary>
        public static AudioClip LoadOr(string label, AudioClip synthesized, params string[] candidates)
        {
            var clip = Load(label, candidates);
            return clip != null ? clip : synthesized;
        }

        /// <summary>
        /// Play a clip on a throwaway 2D source that outlives its caller.
        /// Needed for lines fired by objects that destroy themselves immediately after —
        /// the countdown HUD kills itself 1.1 s after GO, which would cut the VO short.
        /// </summary>
        public static void PlayDetached(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            var go = new GameObject("AudioOneShot_" + clip.name);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = 0f;
            src.playOnAwake = false;
            src.Play();
            Object.Destroy(go, clip.length + 0.1f);
        }
    }
}
