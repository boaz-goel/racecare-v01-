using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Prints, on the device, the handful of facts that decide whether a build is the build
    /// we think it is.
    ///
    /// This exists because of a morning spent guessing. Three requested changes — stronger
    /// shoulder pulses, electricity on the car, a higher top speed — all appeared to be
    /// missing from the same APK, and three different explanations were plausible:
    /// the code was not in the build, the shaders were stripped, or the difficulty had
    /// reset to a tier with a lower cap. Each round of guessing cost a fifteen-minute
    /// build, and none of it needed guessing: every one of those facts can be printed in
    /// one line at startup.
    ///
    /// So the next build answers the question itself. Anything that reads NULL or reads a
    /// number nobody asked for is the fault, and it costs a logcat rather than a rebuild.
    /// </summary>
    public static class BuildSelfCheck
    {
        /// <summary>
        /// AfterSceneLoad fires once, in Boot — before any race scene exists. The first
        /// version of this reported "edgePulses=0 boostArcs=0" and I nearly read that as
        /// the answer; it measured nothing at all, because the track had not loaded yet.
        /// An instrument that reports a confident zero from the wrong place is worse than
        /// no instrument. So it re-runs on every scene load as well.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            Report();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name.StartsWith("Race_")) Report();
            };
        }

        private static void Report()
        {
            // SHADERS. VectorShapeLine resolves these with Shader.Find at runtime, and a
            // shader no material asset references is not packed into a build — so on device
            // this returns null and every glow and dash vanishes while the editor looks
            // perfect. NULL here means the shoulder pulses and boost arcs cannot draw, no
            // matter how correct their code is.
            Debug.Log($"[SELFCHECK] shaders: VectorGlow={Has("Dudy/VectorGlow")} " +
                      $"VectorDash={Has("Dudy/VectorDash")} " +
                      $"GroundGlow={Has("Dudy/VectorGroundGlow")} " +
                      $"SpritesDefault={Has("Sprites/Default")}");

            // DIFFICULTY. The speed caps live on the tier, and a fresh install resets the
            // saved choice — so "the top speed did not change" can simply mean the game is
            // no longer on the tier that has the higher cap.
            // GameSession.Difficulty reads PlayerPrefs "rq_difficulty" and DEFAULTS TO
            // MEDIUM — 250/350, not the 300/400 Hard carries. A reinstall that clears app
            // data therefore silently moves the player off the tier they chose, which is a
            // complete and boring explanation for "the top speed did not change" that
            // involves no bug at all.
            var d = GameSession.Difficulty;
            var tier = DifficultyTuning.For(d);
            Debug.Log($"[SELFCHECK] difficulty={d} regular={tier.RegularKmh:F0}km/h " +
                      $"turbo={tier.TurboKmh:F0}km/h");

            // THE ELECTRIC COMPONENTS. Present-but-invisible and absent-entirely look
            // identical from the driver's seat and have completely different fixes.
            int pulses = Object.FindObjectsByType<Track.TrackEdgePulse>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            int arcs = Object.FindObjectsByType<Track.BoostGroundArcs>(
                FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
            Debug.Log($"[SELFCHECK] scene='{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}' " +
                      $"edgePulses={pulses} boostArcs={arcs}");

            // EVERY LINK IN THE CHAIN, per shoulder line. Three separate theories have now
            // died against evidence — the code was in the build, the shaders were already
            // force-included, the shape assets exist on disk — and each death cost a
            // fifteen-minute rebuild. A component can be present and still draw nothing
            // because it is disabled, because its Shape reference came back null, because
            // its renderer was left off, or because it never got a material. Those look
            // identical from the driver's seat and have four different fixes, so print all
            // four rather than pick one and rebuild.
            foreach (var line in Object.FindObjectsByType<Dudy.VectorTool.VectorShapeLine>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mr = line.GetComponent<MeshRenderer>();
                string shader = mr != null && mr.sharedMaterial != null && mr.sharedMaterial.shader != null
                    ? mr.sharedMaterial.shader.name : "NO MATERIAL";
                Debug.Log($"[SELFCHECK] line '{line.gameObject.name}' " +
                          $"active={line.gameObject.activeInHierarchy} enabled={line.enabled} " +
                          $"shape={(line.Shape == null ? ">>> NULL <<<" : line.Shape.name)} " +
                          $"glow={line.GlowIntensity:F2} renderer={(mr == null ? "NONE" : mr.enabled.ToString())} " +
                          $"shader={shader}");
            }
        }

        private static string Has(string shaderName) =>
            Shader.Find(shaderName) != null ? "ok" : ">>> NULL <<<";
    }
}
