using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Per-segment track feel: asphalt, runoff shoulder, or rumble strip.
    /// Vehicle reads this from WheelCollider ground hits — no sinking / mud triggers.
    /// COSMETICS §5 (material-based collider response): every surface also carries
    ///  · a PhysicsMaterial (friction/bounce for props, hazards, knocked objects)
    ///  · a SuspensionSoftness the car's suspension responds to — looser on runoff,
    ///    a buzzy edge on rumble strips, firm on asphalt. Subtle life from the ground.
    /// </summary>
    public class TrackSurfaceProfile : MonoBehaviour
    {
        public enum SurfaceKind { Asphalt, Runoff, Rumble, Barrier }

        [SerializeField] private SurfaceKind _kind = SurfaceKind.Asphalt;
        [SerializeField, Range(0.5f, 1f)] private float _speedMultiplier = 1f;
        [SerializeField, Range(0.5f, 1.2f)] private float _gripMultiplier = 1f;

        public SurfaceKind Kind => _kind;
        // Barrier/Runoff read the shared constants LIVE (below) rather than the
        // serialized field, so the reduced penalty applies to every already-baked
        // track scene immediately — no track rebuild required.
        public float SpeedMultiplier => _kind switch
        {
            SurfaceKind.Barrier => BarrierSpeedMultiplier,
            SurfaceKind.Runoff => RunoffSpeedMultiplier,
            _ => _speedMultiplier
        };
        public float GripMultiplier => _gripMultiplier;

        /// <summary>How much this surface softens the car's suspension [0 = firm asphalt,
        /// 1 = fully loose]. Runoff is soft ground; rumble adds a stiff-but-lively edge.</summary>
        public float SuspensionSoftness => _kind switch
        {
            SurfaceKind.Runoff => 0.55f,
            SurfaceKind.Rumble => 0.25f,
            _ => 0f
        };

        // One shared PhysicsMaterial per kind — created lazily at runtime, never saved
        // into assets (same lesson as SpeedMotionEffects' private volume).
        private static PhysicsMaterial[] _materials;

        private void Awake()
        {
            ApplyPhysicsMaterial();
        }

        private void ApplyPhysicsMaterial()
        {
            var mat = MaterialFor(_kind);
            foreach (var col in GetComponents<Collider>())
                if (!col.isTrigger) col.sharedMaterial = mat;
        }

        private static PhysicsMaterial MaterialFor(SurfaceKind kind)
        {
            _materials ??= new PhysicsMaterial[4];
            int i = (int)kind;
            if (_materials[i] == null)
            {
                var m = new PhysicsMaterial($"Surface_{kind}");
                switch (kind)
                {
                    case SurfaceKind.Asphalt: // firm and grippy
                        m.dynamicFriction = 0.85f; m.staticFriction = 0.9f; m.bounciness = 0f;
                        break;
                    case SurfaceKind.Runoff:  // loose ground — things slide and deaden
                        m.dynamicFriction = 0.45f; m.staticFriction = 0.5f; m.bounciness = 0.02f;
                        break;
                    case SurfaceKind.Rumble:  // stiff edge with a lively tick
                        m.dynamicFriction = 0.7f; m.staticFriction = 0.75f; m.bounciness = 0.12f;
                        break;
                    default:                  // Barrier — slick, slightly springy wall
                        m.dynamicFriction = 0.08f; m.staticFriction = 0.08f; m.bounciness = 0.22f;
                        m.frictionCombine = PhysicsMaterialCombine.Minimum;
                        break;
                }
                _materials[i] = m;
            }
            return _materials[i];
        }

        // PENALTY LAW (Boaz, 2026-07-29): "lower the punishment" — a wall touch costs
        // 10% speed, running off-road costs 5%. Enforced HERE, centrally, rather than
        // trusting every track builder's literal speedMul argument (they were scattered
        // 0.55 / 0.7-0.85 across a dozen files) — one source of truth, and any new track
        // builder gets the right values for free.
        public const float BarrierSpeedMultiplier = 0.90f;
        public const float RunoffSpeedMultiplier = 0.95f;

        public static TrackSurfaceProfile Configure(GameObject go, SurfaceKind kind, float speedMul, float gripMul)
        {
            var profile = go.GetComponent<TrackSurfaceProfile>();
            if (profile == null) profile = go.AddComponent<TrackSurfaceProfile>();
            profile._kind = kind;
            profile._speedMultiplier = kind switch
            {
                SurfaceKind.Barrier => BarrierSpeedMultiplier,
                SurfaceKind.Runoff => RunoffSpeedMultiplier,
                _ => speedMul
            };
            profile._gripMultiplier = gripMul;
            if (Application.isPlaying) profile.ApplyPhysicsMaterial();
            return profile;
        }
    }
}
