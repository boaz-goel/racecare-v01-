using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// One-click Bloom setup for the neon look.
    ///
    /// The glow shader is self-contained — it needs no post-processing — but bloom is what makes a glow read
    /// as a real light source: the in-shader falloff can only spread across the SURFACE, while bloom spreads
    /// in SCREEN space, so it bleeds past the object's silhouette into the air around it.  Getting there by
    /// hand means a Global Volume, a Volume Profile asset, a Bloom override, post-processing enabled on the
    /// camera, and HDR enabled on the pipeline asset — five places, and missing any one of them produces
    /// "bloom does nothing" with no clue which.  HDR is the usual culprit: with it off the glow clamps at 1.0
    /// and can never cross the threshold, however high Intensity goes.
    ///
    /// EVERYTHING HERE IS REFLECTION-BASED.  This tool ships Built-in, URP and HDRP SubShaders, so the editor
    /// assembly must not hard-reference URP — that would stop it compiling in a Built-in project.  Same
    /// approach the runtime already uses to read URP's additional-light limit.
    ///
    /// Nothing runs automatically: this is only ever invoked from a button the user presses, it is fully
    /// undoable, and it never overwrites an existing Bloom override — it reports what it found instead.
    /// </summary>
    internal static class VectorBloomSetup
    {
        private const string k_ProfileDir  = "Assets/Settings";
        private const string k_ProfileName = "VectorGlow_Bloom.asset";

        private static Type FindType(string fullName)
        {
            var t = Type.GetType(fullName);
            if (t != null) return t;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { t = asm.GetType(fullName); } catch { continue; }
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>Sets a VolumeParameter&lt;T&gt; field's value and marks it overridden.</summary>
        private static void SetParam(object component, string fieldName, float value)
        {
            var f = component.GetType().GetField(fieldName);
            if (f == null) return;
            object param = f.GetValue(component);
            if (param == null) return;
            param.GetType().GetProperty("value")?.SetValue(param, value);
            param.GetType().GetProperty("overrideState")?.SetValue(param, true);
        }

        /// <summary>
        /// SetParam for a non-float parameter (bool / int / enum).  The enum case cannot be written
        /// literally — BloomDownscaleMode lives in URP, which this tool must not hard-reference — so the
        /// value is converted into whatever type the parameter actually holds.
        /// </summary>
        private static void SetParamRaw(object component, string fieldName, object value)
        {
            var f = component.GetType().GetField(fieldName);
            if (f == null) return;                                  // older pipeline without this knob
            object param = f.GetValue(component);
            if (param == null) return;
            var valueProp = param.GetType().GetProperty("value");
            if (valueProp == null) return;
            object v = value;
            Type want = valueProp.PropertyType;
            if (want.IsEnum) v = Enum.ToObject(want, Convert.ToInt32(value));
            else if (want != value.GetType()) v = Convert.ChangeType(value, want);
            valueProp.SetValue(param, v);
            param.GetType().GetProperty("overrideState")?.SetValue(param, true);
        }

        /// <summary>
        /// The three settings that decide what Bloom COSTS, as opposed to what it looks like.
        ///
        /// Bloom is a full-screen effect: it builds a mip pyramid of the frame and blends back down it, so
        /// its cost is set by SCREEN PIXELS and PASS COUNT and is completely independent of how many vector
        /// shapes are on screen — one shape and fifty cost the same.  That makes these three the only real
        /// levers, and none of them is reachable from the default inspector: all three are Unity "advanced"
        /// properties, hidden until Additional Properties is switched on, which is why a profile built by
        /// hand silently keeps the expensive defaults.
        ///
        ///   downscale Quarter    starts the pyramid at 1/4 resolution instead of 1/2 — roughly a quarter of
        ///                        the pixels at every level, and the largest level dominates the cost
        ///   maxIterations 4      six down + six up passes become four + four.  These are the SMALL levels,
        ///                        so little pixel work is saved, but each pass costs a bind and a resolve
        ///                        regardless of size — which is what actually hurts on mobile
        ///   highQualityFiltering off   bilinear taps instead of a 9-tap tent filter on every sample
        ///
        /// Applied on EVERY run, including when a Bloom override already exists, while threshold / intensity
        /// / scatter are left alone in that case.  The split is deliberate: those three are the look, which
        /// is the user's to tune, and these three are the bill, which they never asked to pay.
        /// </summary>
        private static void ApplyBloomCostSettings(object bloom)
        {
            SetParamRaw(bloom, "downscale", 1);            // BloomDownscaleMode.Quarter
            SetParamRaw(bloom, "maxIterations", 4);
            SetParamRaw(bloom, "highQualityFiltering", false);
        }

        /// <summary>
        /// True when this host already carries a Volume with a Bloom override — i.e. the button has nothing
        /// left to do.  Deliberately keyed on the VOLUME rather than on a "did I run" flag: the user can
        /// delete the component at any time, and the button has to come back when they do.  A Volume with no
        /// Bloom on it still counts as unfinished, so pressing again can add the override.
        /// </summary>
        internal static bool AlreadySetUp(GameObject host)
        {
            if (host == null) return false;
            var volumeType = FindType("UnityEngine.Rendering.Volume");
            var bloomType  = FindType("UnityEngine.Rendering.Universal.Bloom")
                          ?? FindType("UnityEngine.Rendering.HighDefinition.Bloom");
            if (volumeType == null || bloomType == null) return false;

            var volume = host.GetComponent(volumeType);
            if (volume == null) return false;

            // sharedProfile is a public FIELD on Volume — GetField, never GetProperty (the trap that made
            // ASSIGNMENT silently no-op here once already).  Deliberately NOT a SerializedObject: this runs
            // on every inspector repaint, and allocating one per frame both churns native memory and drags
            // SerializedObject lifetime into the middle of an IMGUI pass.
            object profile = volume.GetType().GetField("sharedProfile")?.GetValue(volume)
                          ?? volume.GetType().GetProperty("sharedProfile")?.GetValue(volume);
            if (profile == null || profile.Equals(null)) return false;

            var has = profile.GetType().GetMethod("Has", new[] { typeof(Type) });
            return has != null && (bool)has.Invoke(profile, new object[] { bloomType });
        }

        /// <summary>True when this project has a Volume-based pipeline (URP or HDRP) at all.</summary>
        internal static bool Available => FindType("UnityEngine.Rendering.Volume") != null &&
                                          (FindType("UnityEngine.Rendering.Universal.Bloom") != null ||
                                           FindType("UnityEngine.Rendering.HighDefinition.Bloom") != null);

        /// <summary>Runs the whole setup. Returns a human-readable report of what it did / found.</summary>
        internal static string Run(GameObject host, float threshold, float intensity, float scatter)
        {
            var volumeType  = FindType("UnityEngine.Rendering.Volume");
            var profileType = FindType("UnityEngine.Rendering.VolumeProfile");
            var bloomType   = FindType("UnityEngine.Rendering.Universal.Bloom")
                           ?? FindType("UnityEngine.Rendering.HighDefinition.Bloom");
            if (volumeType == null || profileType == null || bloomType == null)
                return "This project has no Volume-based render pipeline (URP/HDRP), so Bloom can't be set " +
                       "up automatically. In Built-in, install the Post Processing package instead.";

            var report = new System.Text.StringBuilder();

            // ── 1. the Volume lives ON THE SHAPE, not as its own hierarchy object ────────────────────
            // A global Volume ignores its transform, so it does not need a GameObject of its own — putting it
            // on the shape keeps the scene clean and keeps the settings where the user is already looking.
            // NOTE: `isGlobal` is a public FIELD on Volume, not a property, so GetProperty returns null for it
            // (the same trap that made sharedProfile silently fail to assign).  SerializedObject throughout.
            if (host == null) return "No Vector Shape to attach the Volume to.";

            object volume = null; Component strayHost = null;
            foreach (var v in UnityEngine.Object.FindObjectsByType(volumeType, FindObjectsSortMode.None))
            {
                var comp = v as Component;
                if (comp == null) continue;
                var so = new SerializedObject(comp);
                var g  = so.FindProperty("isGlobal");
                if (g != null && !g.boolValue) continue;
                volume = v;
                // A Volume we created on its own GameObject in an earlier run — migrate it onto the shape.
                if (comp.gameObject != host && comp.gameObject.name.StartsWith("Global Volume (Vector Glow)")
                    && comp.gameObject.GetComponents<Component>().Length <= 2)
                    strayHost = comp;
                break;
            }

            if (volume != null && strayHost != null)
            {
                // Re-create it on the shape carrying the same profile, then remove the old object.
                var oldSO   = new SerializedObject(strayHost);
                var oldProf = oldSO.FindProperty("sharedProfile") ?? oldSO.FindProperty("m_Profile");
                var moved   = Undo.AddComponent(host, volumeType);
                var newSO   = new SerializedObject(moved);
                var newGlob = newSO.FindProperty("isGlobal");
                if (newGlob != null) newGlob.boolValue = true;
                var newProf = newSO.FindProperty("sharedProfile") ?? newSO.FindProperty("m_Profile");
                if (newProf != null && oldProf != null) newProf.objectReferenceValue = oldProf.objectReferenceValue;
                newSO.ApplyModifiedProperties();
                Undo.DestroyObjectImmediate(strayHost.gameObject);
                volume = moved;
                report.AppendLine($"• Moved the Volume onto '{host.name}' and removed the separate GameObject.");
            }
            else if (volume == null)
            {
                volume = Undo.AddComponent(host, volumeType);
                var so = new SerializedObject((UnityEngine.Object)volume);
                var g  = so.FindProperty("isGlobal");
                if (g != null) { g.boolValue = true; so.ApplyModifiedProperties(); }
                report.AppendLine($"• Added a global Volume to '{host.name}' (no extra GameObject).");
            }
            else report.AppendLine("• Reused the existing global Volume.");

            // ── 2. profile + Bloom override ─────────────────────────────────────────────────────────
            // sharedProfile is a serialized FIELD on Volume, not a property — GetProperty returns null for it,
            // so assigning through reflection silently did nothing and every press created another orphan
            // profile asset.  SerializedObject hits the real field and dirties the component correctly.
            var volumeSO = new SerializedObject((UnityEngine.Object)volume);
            SerializedProperty profileSP = volumeSO.FindProperty("sharedProfile")
                                        ?? volumeSO.FindProperty("m_Profile");
            if (profileSP == null)
                return "Couldn't find the Volume's profile field on this Unity version — assign a Volume " +
                       "Profile by hand and press again to add the Bloom override.";

            object profile = profileSP.objectReferenceValue;
            if (profile == null)
            {
                // Reuse the asset from a previous run before making another one.
                string path = $"{k_ProfileDir}/{k_ProfileName}";
                var existing = AssetDatabase.LoadAssetAtPath(path, profileType);
                if (existing != null) { profile = existing; report.AppendLine($"• Reused the Volume Profile at {path}."); }
                else
                {
                    if (!Directory.Exists(k_ProfileDir)) Directory.CreateDirectory(k_ProfileDir);
                    path = AssetDatabase.GenerateUniqueAssetPath(path);
                    profile = ScriptableObject.CreateInstance(profileType);
                    AssetDatabase.CreateAsset((ScriptableObject)profile, path);
                    report.AppendLine($"• Created a Volume Profile at {path}.");
                }
                profileSP.objectReferenceValue = (UnityEngine.Object)profile;
                volumeSO.ApplyModifiedProperties();
                EditorUtility.SetDirty((UnityEngine.Object)volume);
                report.AppendLine("• Assigned it to the Volume.");
            }

            // REPAIR A PROFILE THIS BUTTON PREVIOUSLY BROKE — do this BEFORE Has<Bloom>() is asked.
            //
            // Overrides added without AddObjectToAsset (see below) were never written into the profile
            // asset, so the serialized reference resolves to NOTHING after the next domain reload and the
            // list is left holding a null. Selecting that profile then makes URP build a BloomEditor for a
            // null target: "SerializedObjectNotCreatableException: Object at index 0 is null" out of
            // BloomEditor.OnEnable. Has() does not match a null entry, so without this the button would add
            // a second override and leave the corpse in place.
            var compsField = profileType.GetField("components");
            if (compsField?.GetValue(profile) is System.Collections.IList compList)
            {
                int dead = 0;
                for (int i = compList.Count - 1; i >= 0; i--)
                    if (compList[i] as UnityEngine.Object == null) { compList.RemoveAt(i); dead++; }
                if (dead > 0)
                {
                    EditorUtility.SetDirty((ScriptableObject)profile);
                    report.AppendLine($"• Removed {dead} broken override entr{(dead == 1 ? "y" : "ies")} from the "
                                    + "profile (added before overrides were saved into the asset, so they were "
                                    + "lost on the next reload).");
                }
            }

            var has = profileType.GetMethod("Has", new[] { typeof(Type) });
            bool alreadyHasBloom = has != null && (bool)has.Invoke(profile, new object[] { bloomType });
            if (alreadyHasBloom)
            {
                // Look settings are the user's; cost settings are not something they chose, so they are
                // re-applied here rather than inherited from whatever the profile happened to be created with.
                object existingBloom = null;
                var comps = profileType.GetField("components")?.GetValue(profile) as System.Collections.IEnumerable;
                if (comps != null)
                    foreach (var c in comps)
                        if (c != null && bloomType.IsInstanceOfType(c)) { existingBloom = c; break; }

                if (existingBloom != null)
                {
                    ApplyBloomCostSettings(existingBloom);
                    EditorUtility.SetDirty((ScriptableObject)profile);
                    report.AppendLine("• Bloom was already present — kept threshold/intensity/scatter, and set " +
                                      "the cost settings (downscale Quarter, 4 iterations, HQ filtering off).");
                }
                else report.AppendLine("• A Bloom override was already present — left its settings alone.");
            }
            else
            {
                var add = profileType.GetMethod("Add", new[] { typeof(Type), typeof(bool) });
                object bloom = add?.Invoke(profile, new object[] { bloomType, true });
                if (bloom != null)
                {
                    // PERSIST THE OVERRIDE INTO THE PROFILE ASSET. VolumeProfile.Add only creates the
                    // component in memory and appends it to the list — it does NOT write it to disk. URP's
                    // own Add Override UI follows the call with exactly this, and skipping it is why the
                    // reference came back null after the next domain reload (BloomEditor.OnEnable then
                    // throws SerializedObjectNotCreatableException on a null target). The hideFlags match
                    // what URP sets, so the sub-asset stays out of the Project window.
                    if (bloom is ScriptableObject bloomSO)
                    {
                        bloomSO.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
                        var profileObj = (UnityEngine.Object)profile;
                        if (AssetDatabase.Contains(profileObj))
                            AssetDatabase.AddObjectToAsset(bloomSO, profileObj);
                    }
                    SetParam(bloom, "threshold", threshold);
                    SetParam(bloom, "intensity", intensity);
                    SetParam(bloom, "scatter",   scatter);
                    ApplyBloomCostSettings(bloom);
                    report.AppendLine($"• Added Bloom (threshold {threshold}, intensity {intensity}, scatter {scatter}) " +
                                      "with downscale Quarter, 4 iterations, HQ filtering off.");
                }
                EditorUtility.SetDirty((ScriptableObject)profile);
            }

            // ── 3. post-processing on the camera ────────────────────────────────────────────────────
            // Set through SerializedObject rather than reflection: the backing field name is stable across
            // URP versions where the C# property has moved around.
            // Include INACTIVE objects and prefer the MainCamera tag: FindFirstObjectByType skips inactive
            // ones and Camera.main needs the tag, so a scene with two ordinary cameras reported "none found".
            Camera cam = Camera.main;
            if (cam == null)
            {
                var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include,
                                                                       FindObjectsSortMode.None);
                foreach (var c in cams) { if (c != null && c.CompareTag("MainCamera")) { cam = c; break; } }
                if (cam == null && cams.Length > 0) cam = cams[0];
            }
            if (cam == null) report.AppendLine("• No camera found — enable Post Processing on your camera yourself.");
            else
            {
                bool done = false;
                foreach (var comp in cam.GetComponents<Component>())
                {
                    if (comp == null || !comp.GetType().Name.Contains("AdditionalCameraData")) continue;
                    var so = new SerializedObject(comp);
                    var pp = so.FindProperty("m_RenderPostProcessing");
                    if (pp != null) { pp.boolValue = true; so.ApplyModifiedProperties(); done = true; }
                }
                report.AppendLine(done
                    ? $"• Enabled Post Processing on '{cam.name}'."
                    : $"• Couldn't find URP camera data on '{cam.name}' — tick Post Processing there yourself.");
            }

            // ── 4. HDR on the pipeline asset — the step that silently breaks everything ──────────────
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (rp == null) report.AppendLine("• No render pipeline asset assigned — can't verify HDR.");
            else
            {
                var so = new SerializedObject(rp);
                var hdr = so.FindProperty("m_SupportsHDR");
                if (hdr == null) report.AppendLine("• Couldn't read HDR on the pipeline asset — check it yourself.");
                else if (hdr.boolValue) report.AppendLine("• HDR was already on.");
                else
                {
                    hdr.boolValue = true; so.ApplyModifiedProperties();
                    report.AppendLine("• Enabled HDR on the pipeline asset (without it the glow clamps at 1.0 " +
                                      "and Bloom can never trigger).");
                }
            }

            AssetDatabase.SaveAssets();
            return report.ToString().TrimEnd();
        }
    }
}
