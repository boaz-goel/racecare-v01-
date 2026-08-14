using UnityEngine;

namespace RacingProject.VFX
{
    /// <summary>
    /// The one place a particle material gets built. There used to be four.
    ///
    /// The square puffs took days and four wrong diagnoses, and the reason is visible in
    /// this file's existence: every VFX script assembled its own material by hand, each
    /// getting a different subset of the setup right. A fix applied to one never reached
    /// the others, so the squares always "came back".
    ///
    /// Two mistakes were being repeated:
    ///
    ///   1. NO TEXTURE. A particle quad with a null mainTexture has nothing to fade its
    ///      corners with, so it draws the whole quad. That is the square.
    ///   2. OPAQUE SURFACE. Giving it a texture then revealed the other half — the sprite
    ///      appeared inside a solid black box, because URP/Particles/Unlit defaults to
    ///      opaque and setting _Surface alone does not change that. URP needs the blend
    ///      modes, ZWrite, keyword and render queue all moved together, and a material
    ///      that gets some of that is not partly transparent, it is fully opaque.
    ///
    /// So this uses Sprites/Default, which is what the systems that NEVER squared —
    /// DriftSmoke, SpeedMotes, LaunchDust — were already using. It is alpha-blended with no
    /// setup to forget, it reads particle vertex colour, and it is force-included in
    /// Graphics Settings so it survives the Android build rather than stripping on device.
    /// Choosing the configuration already proven in this scene beats re-deriving URP's.
    /// </summary>
    public static class ParticleMaterialFactory
    {
        /// <param name="spriteName">Resources path under FX, e.g. "smoke_04".</param>
        /// <param name="tint">Multiplied over the sprite; alpha included.</param>
        public static Material Make(string spriteName, Color tint)
        {
            var tex = Resources.Load<Texture2D>("FX/" + spriteName)
                   ?? Resources.Load<Texture2D>("FX/smoke_04")
                   ?? Resources.Load<Texture2D>("FX/light_02")
                   ?? Resources.Load<Texture2D>("FX/circle_05");

            // Loud, not silent. A quiet fallback to a generated square is exactly how this
            // bug hid for days: the game kept running and simply looked wrong.
            if (tex == null)
                Debug.LogError($"[VFX] No sprite for '{spriteName}' and no fallback in any " +
                               "Resources/FX. Particles will render as SOLID SQUARES.");

            var shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogError("[VFX] Sprites/Default missing — add it to Always Included Shaders.");
                shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            }

            return new Material(shader) { mainTexture = tex, color = tint };
        }
    }
}
