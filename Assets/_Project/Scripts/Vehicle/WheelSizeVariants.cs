using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// COSMETICS §10 — three PHYSICAL wheel-size variants (not a mesh swap):
    ///   1 · Baseline (r 0.42)   2 · Big +25% (r 0.52)   3 · Huge ×2 (r 0.84)
    /// Each variant re-derives ride height (radius feeds GroundedOriginHeightAboveContact),
    /// pushes the wheels OUTWARD so bigger tires clear the body (wheels fully outside),
    /// and re-tunes suspension travel/spring/damper so every size stays fair to test.
    /// Runtime API so the phone build can cycle variants from the pause/garage UI;
    /// editor menu items live in Editor/WheelVariantMenu.cs. Selection persists via
    /// PlayerPrefs "rq_wheel_variant" and is applied on scene load.
    /// </summary>
    public static class WheelSizeVariants
    {
        public struct Variant
        {
            public string Name;
            public float Radius, OffsetX, SuspensionDistance, Spring, Damper, WheelMass, VisualScale;
        }

        public static readonly Variant[] All =
        {
            // Baseline mirrors RealisticControlBaseline + §4 retune.
            new Variant { Name = "Baseline", Radius = 0.42f, OffsetX = 1.35f,
                SuspensionDistance = 0.44f, Spring = 33000f, Damper = 4400f, WheelMass = 20f, VisualScale = 1f },
            // Big: +25% radius — slightly taller ride, wheels nudged out, softer rate
            // (more sidewall/travel), a touch more unsprung mass. Bouncier over kerbs.
            new Variant { Name = "Big +25%", Radius = 0.52f, OffsetX = 1.48f,
                SuspensionDistance = 0.5f, Spring = 30000f, Damper = 4200f, WheelMass = 25f, VisualScale = 1f },
            // Huge ×2: monster-truck read. Wheels fully outside the 1.8 m body, long
            // travel, soft springs — jumps and landings become the show. Intentionally
            // affects bounce/secondary animation (the doc calls this important).
            new Variant { Name = "Huge ×2", Radius = 0.84f, OffsetX = 1.72f,
                SuspensionDistance = 0.62f, Spring = 26000f, Damper = 3900f, WheelMass = 32f, VisualScale = 1f },
        };

        public const string Pref = "rq_wheel_variant";

        public static int CurrentIndex => Mathf.Clamp(PlayerPrefs.GetInt(Pref, 0), 0, All.Length - 1);

        /// <summary>Apply a variant to a car at runtime (play mode / device).</summary>
        public static void Apply(VehicleController vc, int index)
        {
            if (vc == null) return;
            index = Mathf.Clamp(index, 0, All.Length - 1);
            var v = All[index];
            PlayerPrefs.SetInt(Pref, index);

            // ConfigureWheelLayout rebuilds colliders + visuals + struts in one call;
            // suspension values go through the same serialized fields the editor uses.
            SetPrivateField(vc, "_suspensionDistance", v.SuspensionDistance);
            SetPrivateField(vc, "_suspensionSpring", v.Spring);
            SetPrivateField(vc, "_suspensionDamper", v.Damper);
            SetPrivateField(vc, "_wheelMass", v.WheelMass);
            vc.ConfigureWheelLayout(v.OffsetX, GetPrivateField(vc, "_wheelOffsetZ", 1.6f), v.Radius, v.VisualScale);
            vc.SnapToGround(); // ride height changed — reseat cleanly instead of dropping
            Debug.Log($"[WHEELS] Variant applied: {v.Name} (r={v.Radius}, x=±{v.OffsetX})");
        }

        // BUG FIX (phone test 2026-07-09, "wheels didn't change"): AfterSceneLoad fires
        // once on the MENU scene — hook sceneLoaded so the saved variant applies in the
        // actual race scene too (same fix as HelicopterCinematicDirector).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            ApplySavedVariant();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s,
            UnityEngine.SceneManagement.LoadSceneMode m) => ApplySavedVariant();

        private static void ApplySavedVariant()
        {
            int idx = CurrentIndex;
            if (idx == 0) return; // baseline = whatever the scene shipped with
            var go = GameObject.Find("PlayerCar");
            var vc = go != null ? go.GetComponent<VehicleController>() : null;
            if (vc != null) Apply(vc, idx);
        }

        /// <summary>§4+§10 coupling guard: given a wheel radius, apply suspension values
        /// interpolated from the variants table so radius and suspension always move
        /// together (the 2026-07-09 "won't hold the ground" bug: radius changed alone).
        /// Does NOT touch offsets/visuals — callers keep their own stance.</summary>
        public static void ApplySuspensionForRadius(VehicleController vc, float radius)
        {
            if (vc == null) return;
            // find the two variants bracketing this radius and lerp between them
            Variant lo = All[0], hi = All[All.Length - 1];
            for (int i = 0; i < All.Length - 1; i++)
            {
                if (radius >= All[i].Radius && radius <= All[i + 1].Radius)
                {
                    lo = All[i]; hi = All[i + 1];
                    break;
                }
            }
            float t = Mathf.Approximately(hi.Radius, lo.Radius)
                ? 0f
                : Mathf.Clamp01((radius - lo.Radius) / (hi.Radius - lo.Radius));
            SetPrivateField(vc, "_suspensionDistance", Mathf.Lerp(lo.SuspensionDistance, hi.SuspensionDistance, t));
            SetPrivateField(vc, "_suspensionSpring", Mathf.Lerp(lo.Spring, hi.Spring, t));
            SetPrivateField(vc, "_suspensionDamper", Mathf.Lerp(lo.Damper, hi.Damper, t));
            SetPrivateField(vc, "_wheelMass", Mathf.Lerp(lo.WheelMass, hi.WheelMass, t));
        }

        private static void SetPrivateField(VehicleController vc, string name, float value) =>
            typeof(VehicleController)
                .GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(vc, value);

        private static float GetPrivateField(VehicleController vc, string name, float fallback)
        {
            var f = typeof(VehicleController).GetField(name,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            return f != null ? (float)f.GetValue(vc) : fallback;
        }
    }
}
