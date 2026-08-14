using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// TURBO ENERGY GLOW — the car's BODY radiates on an energy burst.
    ///
    /// THE GROUND RING IS GONE (Boaz, 2026-08-07: "remove the ring around the car").
    /// It was never really a boost effect: `intensity = Mathf.Max(0.3f, burst)` gave it a
    /// floor of 0.3 with NO boost at all, at 4.2 units across — so what shipped was a
    /// permanent lime disc parked under the car in every frame of every race. A boost cue
    /// that is always on is not a cue, it is decoration, and it sat on the one surface the
    /// player reads at speed.
    ///
    /// The body emissive stays, and it still breathes Plum Carbon -> Electric Violet with
    /// the burst (ART_DIRECTION §4 "Energy / boost-ready: #C6FF3D -> #8A5CFF"). That one
    /// keys off `burst` alone, so at rest it is genuinely off.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class TurboGlowFx : MonoBehaviour
    {
        private VehicleController _vc;
        private MeshRenderer _bodyRenderer;

        private void Start()
        {
            _vc = GetComponent<VehicleController>();
            var body = transform.Find("Body");
            if (body != null) _bodyRenderer = body.GetComponent<MeshRenderer>();

            // Clean up the ring on cars that still carry one from a previous session.
            var legacy = transform.Find("TurboGlowRing");
            if (legacy != null) Destroy(legacy.gameObject);
        }

        private void LateUpdate()
        {
            if (_vc == null) return;
            float burst = _vc.EnergyBurst01;

            // Body emissive: Magenta→Violet on boost, with intensity peak at burst start
            if (_bodyRenderer != null && _bodyRenderer.material.HasProperty("_EmissionColor"))
            {
                float boostPower = 1f + burst * 2.5f; // 1x at rest, up to 3.5x on full burst
                Color emissive = Color.Lerp(
                    new Color(0.078f, 0.063f, 0.122f), // Plum Carbon at rest
                    new Color(0.541f, 0.361f, 1f) * boostPower, // violet glow with intensity scaling
                    burst);
                _bodyRenderer.material.SetColor("_EmissionColor", emissive);
            }
        }
    }
}
