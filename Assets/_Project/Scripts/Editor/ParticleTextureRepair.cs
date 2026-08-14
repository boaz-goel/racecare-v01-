using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Gives a sprite to every saved particle material that has none.
    ///
    /// The runtime squares are fixed in WheelDustVFX and SpeedParticles, but the same fault
    /// exists in materials saved as ASSETS — the ExhaustSmoke and ExhaustBoost systems baked
    /// into the car prefab, which therefore ship the bug on all thirteen cars and cannot be
    /// fixed by changing a script. A particle quad with a null mainTexture renders solid,
    /// so those puff as squares the moment their emission rate rises above zero.
    ///
    /// It only ever fills a NULL texture. A material someone deliberately textured is left
    /// exactly as it is — this repairs an omission, it does not impose a look.
    /// </summary>
    public static class ParticleTextureRepair
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/97c · Repair untextured particle materials", priority = 506)]
        public static void Run()
        {
            var soft = Resources.Load<Texture2D>("FX/smoke_04")
                    ?? Resources.Load<Texture2D>("FX/light_02")
                    ?? Resources.Load<Texture2D>("FX/circle_05");
            if (soft == null) { Debug.LogError("[PFXFIX] No FX sprite found in any Resources/FX."); return; }

            int fixedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                // Never touch purchased packages: their materials are their authors' work,
                // and a "repair" there would be an unlogged modification to a licensed asset.
                if (!path.StartsWith("Assets/_Project/") && !path.StartsWith("Assets/Resources/")) continue;

                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null) continue;
                if (!m.shader.name.Contains("Particle")) continue;
                if (!m.HasProperty("_BaseMap") && !m.HasProperty("_MainTex")) continue;
                if (m.mainTexture != null) continue;

                m.mainTexture = soft;
                EditorUtility.SetDirty(m);
                fixedCount++;
                Debug.Log($"[PFXFIX] textured '{m.name}' at {path}");
            }

            if (fixedCount == 0) { Debug.Log("[PFXFIX] No untextured particle materials found."); return; }
            AssetDatabase.SaveAssets();
            Debug.Log($"[PFXFIX] Repaired {fixedCount} material(s).");
        }
    }
}
