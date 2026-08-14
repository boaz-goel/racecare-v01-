// Auto-adds BACKEND_FIREBASE scripting define once Firebase assemblies are detected.
// Runs every time Unity recompiles — safe to leave in permanently.
using UnityEditor;
using UnityEditor.Build;

[InitializeOnLoad]
public static class FirebaseAutoSetup
{
    static FirebaseAutoSetup()
    {
        bool firebasePresent =
            System.Type.GetType("Firebase.FirebaseApp, Firebase.App") != null;

        if (!firebasePresent) return;

        foreach (var target in new[]
        {
            NamedBuildTarget.Android,
            NamedBuildTarget.Standalone,
            NamedBuildTarget.iOS
        })
        {
            var defines = PlayerSettings.GetScriptingDefineSymbols(target);
            if (!defines.Contains("BACKEND_FIREBASE"))
            {
                PlayerSettings.SetScriptingDefineSymbols(
                    target,
                    string.IsNullOrEmpty(defines)
                        ? "BACKEND_FIREBASE"
                        : defines + ";BACKEND_FIREBASE");
                UnityEngine.Debug.Log(
                    $"[FirebaseAutoSetup] BACKEND_FIREBASE added for {target.TargetName}");
            }
        }
    }
}
