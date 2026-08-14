using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Phase 0 difficulty presets built on the proven DrivingTestTrackBuilder oval. Rising difficulty
    /// tightens the track (narrower, shorter, sharper corners). Always falls back to known-good
    /// proportions and guarantees every car is stabilized before Play.
    /// </summary>
    public static class DifficultyTrackBuilder
    {
        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/30 · Build Track — Easy (25%)", priority = 145)]
        public static void BuildEasy() => GuardedBuild(0.25f);

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/31 · Build Track — Medium (50%)", priority = 146)]
        public static void BuildMedium() => GuardedBuild(0.50f);

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/32 · Build Track — Hard (80%)", priority = 147)]
        public static void BuildHard() => GuardedBuild(0.80f);

        private static void GuardedBuild(float difficulty)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TRACK] Exit Play Mode before building.");
                return;
            }

            if (!BuildWithDifficulty(difficulty))
                EditorUtility.DisplayDialog("Track build failed",
                    "Difficulty build (and fallback) failed. See Console for details.", "OK");
            else
                EditorSceneManager.SaveOpenScenes();
        }

        /// <summary>
        /// difficulty 0..1 → lerp halfWidth 135→105, halfLength 195→150, cornerRadius 58→34.
        /// Builds via DrivingTestTrackBuilder.BuildSilent, retrying with the proven fallback
        /// (95, 140, 42, 0) if the lerped layout fails its drivability check.
        /// </summary>
        public static bool BuildWithDifficulty(float difficulty)
        {
            difficulty = Mathf.Clamp01(difficulty);
            float halfWidth = Mathf.Lerp(135f, 105f, difficulty);
            float halfLength = Mathf.Lerp(195f, 150f, difficulty);
            float cornerRadius = Mathf.Lerp(58f, 34f, difficulty);

            bool ok = DrivingTestTrackBuilder.BuildSilent(halfWidth, halfLength, cornerRadius, 0f);
            if (!ok)
            {
                Debug.LogWarning("[TRACK] Lerped layout failed — retrying with proven fallback (95, 140, 42).");
                ok = DrivingTestTrackBuilder.BuildSilent(95f, 140f, 42f, 0f);
            }

            if (!ok)
            {
                Debug.LogError("[TRACK] Track build FAILED even with fallback proportions.");
                return false;
            }

            int cars = AttachStabilityGuarantee();
            Debug.Log($"[TRACK] PASS — difficulty {difficulty * 100f:F0}% " +
                      $"(halfWidth {halfWidth:F0}, halfLength {halfLength:F0}, cornerRadius {cornerRadius:F0}).");
            Debug.Log($"[TRACK] Stability guarantee on {cars} car(s).");
            return true;
        }

        /// <summary>Ensure every VehicleController in the scene carries a VehicleStabilityGuarantee.</summary>
        private static int AttachStabilityGuarantee()
        {
            var cars = Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None);
            foreach (var car in cars)
            {
                if (car.GetComponent<VehicleStabilityGuarantee>() == null)
                {
                    car.gameObject.AddComponent<VehicleStabilityGuarantee>();
                    EditorUtility.SetDirty(car.gameObject);
                }
            }
            return cars.Length;
        }
    }
}
