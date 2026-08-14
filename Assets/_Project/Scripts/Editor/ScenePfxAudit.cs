using System.Text;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Every particle system in the SCENE, with the texture and shader it actually got.
    ///
    /// The square puffs have now been "finally diagnosed" three times — URP/Unlit ignoring
    /// vertex colour, Sprites/Default stripping on device, a missing FX sprite — and they
    /// are still there. Every one of those was a plausible story told about code rather
    /// than a reading taken from the running game, and the last one was simply wrong:
    /// boost_violet.png exists, in Assets/Resources/FX rather than Assets/_Project/
    /// Resources/FX, and I had listed only the second folder.
    ///
    /// A square puff means one of exactly two things, and they are trivially separable if
    /// you look at the right two fields:
    ///   * mainTexture is NULL or a generated fallback → no sprite, so the quad shows raw.
    ///   * the shader does not read vertex colour → the sprite is there but never faded.
    /// So this prints both, per system, for the whole scene rather than just the car —
    /// the puffs in the last screenshot were scattered across the sky, which is not where
    /// anything parented to the car would be.
    ///
    /// Run it DURING PLAY: WheelSmokeVfx builds its systems in Awake, so in edit mode the
    /// only ones that exist are the two baked into the car prefab, which emit nothing.
    /// That is why the earlier audit found two systems and the screenshot showed puffs.
    /// </summary>
    public static class ScenePfxAudit
    {
        [MenuItem("Tools/Racing Project/70 Diagnostics/97b · Scene Particles — texture + shader")]
        public static void Run()
        {
            var all = Object.FindObjectsByType<ParticleSystem>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            var sb = new StringBuilder($"\n[PFX2] {all.Length} particle system(s) in scene " +
                                       $"(playing={Application.isPlaying})\n");
            if (!Application.isPlaying)
                sb.AppendLine("  WARNING: not in Play — runtime-built systems are absent.\n");

            foreach (var ps in all)
            {
                var em = ps.emission;
                var r  = ps.GetComponent<ParticleSystemRenderer>();
                var m  = r != null ? r.sharedMaterial : null;

                string shader = m == null ? "NO MATERIAL"
                              : m.shader == null ? "NULL SHADER" : m.shader.name;

                string tex = "n/a";
                if (m != null)
                {
                    var t = m.mainTexture;
                    tex = t == null ? ">>> NULL TEXTURE <<<" : t.name;
                    // A generated fallback has no asset path; a real sprite does. This is
                    // what distinguishes "loaded the PNG" from "quietly made a square".
                    if (t != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(t)))
                        tex += "  (GENERATED, not an asset)";
                }

                sb.AppendLine($"  {ps.name,-16} emit={(em.enabled ? "ON " : "off")} " +
                              $"rate={em.rateOverTime.constant,6:F1} alive={ps.particleCount,4}  " +
                              $"tex={tex,-34} shader={shader}");
            }
            Debug.Log(sb.ToString());
        }
    }
}
