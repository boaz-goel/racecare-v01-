using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Force-includes the Vector Shape Tool shaders in player builds, THROUGH THE EDITOR,
    /// not by editing ProjectSettings on disk.
    ///
    /// Why this file exists at all: VectorShapeLine resolves its shaders at runtime with
    /// Shader.Find("Dudy/VectorGlow" / "Dudy/VectorDash" / "Dudy/VectorGroundGlow"). A
    /// shader that no material asset references is not pulled into a build, so Shader.Find
    /// returns null on device and every glow and dash silently disappears — while the
    /// editor, where all shaders are always loaded, looks perfect. That is why a full day
    /// of shoulder-pulse and boost-arc work was complete and invisible on the phone.
    ///
    /// Why a menu item rather than the six lines of YAML: I added those GUIDs straight to
    /// ProjectSettings/GraphicsSettings.asset while the editor was running. The file on
    /// disk was correct and the build STILL shipped without them, because Unity holds
    /// project settings in memory and builds from that copy — an external edit to a
    /// ProjectSettings asset is invisible to the running editor and gets overwritten the
    /// next time it saves. Going through SerializedObject writes the copy that actually
    /// matters, which is the one the build reads.
    ///
    /// It is idempotent: shaders already in the list are left alone, so running it twice
    /// costs nothing and it can safely be run before every build.
    /// </summary>
    public static class VectorShaderInclude
    {
        private static readonly string[] Needed =
        {
            "Dudy/VectorGlow",
            "Dudy/VectorDash",
            "Dudy/VectorGroundGlow",
            "Dudy/VectorParticleGlow",
        };

        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/55 · Force-include vector shaders", priority = 508)]
        public static void Run()
        {
            var graphics = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphics == null || graphics.Length == 0)
            { Debug.LogError("[SHADER] Could not open GraphicsSettings."); return; }

            var so = new SerializedObject(graphics[0]);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) { Debug.LogError("[SHADER] m_AlwaysIncludedShaders not found."); return; }

            var already = new HashSet<Shader>();
            for (int i = 0; i < list.arraySize; i++)
            {
                var s = list.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s != null) already.Add(s);
            }

            int added = 0;
            foreach (var name in Needed)
            {
                var shader = Shader.Find(name);
                if (shader == null) { Debug.LogWarning($"[SHADER] '{name}' not in project — skipped."); continue; }
                if (already.Contains(shader)) { Debug.Log($"[SHADER] '{name}' already included."); continue; }

                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                added++;
                Debug.Log($"[SHADER] '{name}' ADDED to Always Included Shaders.");
            }

            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log($"[SHADER] Done — {added} added, list is now {list.arraySize} entries.");
        }
    }
}
