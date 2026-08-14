using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.VFX
{
    /// <summary>
    /// COSMETICS §9 (dynamic wear): heavy drifts leave dark tire marks on the road.
    /// One TrailRenderer hovers at each REAR wheel contact point and emits only while
    /// the tire is actually shearing (drift or high slip on asphalt). Marks live for
    /// the CURRENT race only — RaceStartGate lock (next race / restart) wipes them.
    /// TrailRenderer + vertex-color material = zero texture memory, mobile-safe.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class TireMarkVfx : MonoBehaviour
    {
        private const float MarkLifetime = 240f;   // effectively "the race" — wiped on restart anyway
        private const float MarkWidth = 0.30f;
        private const float GroundOffset = 0.03f;  // hover above the road, under the wheel

        private VehicleController _vc;
        private readonly TrailRenderer[] _trails = new TrailRenderer[2]; // rear wheels: 2, 3
        private bool _lockedLastFrame;

        // sceneLoaded hook: AfterSceneLoad alone fires on the MENU scene only (the
        // 2026-07-09 phone-test bootstrap bug class) — marks must attach in the race scene.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            AttachToAllCars();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s,
            UnityEngine.SceneManagement.LoadSceneMode m) => AttachToAllCars();

        private static void AttachToAllCars()
        {
            foreach (var vc in FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
                if (vc.GetComponent<TireMarkVfx>() == null)
                    vc.gameObject.AddComponent<TireMarkVfx>();
        }

        private void Awake()
        {
            _vc = GetComponent<VehicleController>();
            for (int i = 0; i < 2; i++)
                _trails[i] = CreateTrail(i);
        }

        private TrailRenderer CreateTrail(int i)
        {
            var go = new GameObject($"TireMark_R{i}");
            go.transform.SetParent(null); // world-space: marks must stay ON THE ROAD
            // THE TRAIL MUST LIE FLAT, AND TransformZ ALONE DOES NOT DO THAT (2026-08-09).
            // LineAlignment.TransformZ builds the ribbon in the plane facing the transform's
            // FORWARD axis. With an identity rotation that is world +Z, so the ribbon came out
            // VERTICAL: a stair-stepped grey wall standing along the racing line, which is the
            // "pixelated grey blob on the road" Boaz photographed. Pointing the transform's Z
            // straight up is what actually puts the rubber on the tarmac.
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = MarkLifetime;
            tr.startWidth = MarkWidth;
            tr.endWidth = MarkWidth * 0.92f;
            tr.minVertexDistance = 0.35f;
            tr.alignment = LineAlignment.TransformZ;
            tr.textureMode = LineTextureMode.Stretch;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.emitting = false;

            // URP TRANSPARENCY IS NOT ONE FLOAT. `_Surface = 1` is only the inspector's label
            // for the mode; the shader still renders opaque unless the blend state, ZWrite and
            // the _SURFACE_TYPE_TRANSPARENT keyword are all set to match. Without them this
            // material ignored its 0.55 alpha entirely -- which is the other half of why the
            // artefact read as a solid light-grey sheet instead of as faint rubber.
            var col = new Color(0.05f, 0.045f, 0.05f, 0.55f);   // rubber
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetFloat("_Surface", 1f);                        // 1 = Transparent
            mat.SetFloat("_Blend", 0f);                          // 0 = Alpha blend
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            // set the actual property, not Material.color: URP/Unlit exposes _BaseColor, and
            // relying on the main-colour alias is how a black material stays white.
            mat.SetColor("_BaseColor", col);
            mat.color = col;
            tr.material = mat;
            return tr;
        }

        private void LateUpdate()
        {
            if (_vc == null) return;

            // Next race / restart: the start lock coming ON wipes last race's rubber.
            bool locked = RacingProject.Track.RaceStartGate.IsLocked;
            if (locked && !_lockedLastFrame)
                foreach (var t in _trails) if (t != null) t.Clear();
            _lockedLastFrame = locked;

            // shear = committed drift or genuinely slipping tires, on tarmac, planted
            bool shearing = !locked && _vc.GroundedWheelCount >= 3 &&
                            _vc.SurfaceSpeedMultiplier >= 0.92f &&
                            (_vc.DriftAmount > 0.25f || _vc.SlipAmount > 0.45f) &&
                            _vc.CurrentSpeed > 6f;

            for (int i = 0; i < 2; i++)
            {
                var tr = _trails[i];
                if (tr == null) continue;
                int wheel = 2 + i; // rear wheels
                bool grounded = _vc.IsWheelGrounded(wheel);
                Vector3 contact = _vc.GetWheelContactPoint(wheel);
                Vector3 normal = _vc.GetWheelContactNormal(wheel);
                tr.transform.SetPositionAndRotation(
                    contact + normal * GroundOffset,
                    Quaternion.LookRotation(normal)); // TransformZ alignment → lies flat
                tr.emitting = shearing && grounded;
                // stronger drift = darker rubber
                float a = Mathf.Lerp(0.35f, 0.7f, Mathf.Max(_vc.DriftAmount, _vc.SlipAmount));
                var c = tr.material.color; c.a = a; tr.material.color = c;
            }
        }

        private void OnDestroy()
        {
            foreach (var t in _trails)
                if (t != null) Destroy(t.gameObject);
        }
    }
}
