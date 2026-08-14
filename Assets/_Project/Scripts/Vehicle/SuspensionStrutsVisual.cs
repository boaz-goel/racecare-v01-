using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// Four exaggerated exposed coilovers: a chrome shaft from each body corner down to its
    /// wheel hub, wrapped in a BLACK coil spring (stacked rings). Everything is re-posed every
    /// frame from the REAL wheel positions, so the springs visibly stretch and compress with
    /// the suspension — the star feature of the box-toy look.
    /// </summary>
    [DefaultExecutionOrder(360)] // after wheel visuals are synced
    public class SuspensionStrutsVisual : MonoBehaviour
    {
        private const int RingsPerStrut = 6;

        [SerializeField] private Mesh _shaftMesh;
        [SerializeField] private Mesh _ringMesh;
        [SerializeField] private Material _shaftMat;
        [SerializeField] private Material _ringMat;

        private Transform _body;
        private Transform _visualsRoot;
        private Transform[] _wheels;
        private Transform[] _shafts;
        private Transform[][] _rings;

        public void Configure(Mesh shaftMesh, Mesh ringMesh, Material shaftMat, Material ringMat)
        {
            _shaftMesh = shaftMesh;
            _ringMesh = ringMesh;
            _shaftMat = shaftMat;
            _ringMat = ringMat;
        }

        // HIDDEN (Boaz, Build 011): "hide suspension from all cars, keep the physics".
        // Purely cosmetic component — disabling it cannot affect driving. Flip back
        // to false to bring the coilovers back.
        private const bool HideStruts = true;

        private void Start()
        {
            if (HideStruts) return; // no struts built — nothing to render
            _body = transform.Find("Body");
            var visualsRoot = transform.Find("WheelVisuals");
            _visualsRoot = visualsRoot;
            if (_body == null || visualsRoot == null) return;

            // SELF-CONTAINED ASSETS (the "missing suspensions" bug): this component used
            // to be installed by a one-shot editor menu with scene-only materials — every
            // scene rebuild deleted it, and even surviving copies lost their materials
            // (serialized as {fileID: 0}). Now it loads its own meshes from Resources and
            // builds its own materials, so it works wherever it lands, including the APK.
            EnsureAssets();
            if (_shaftMesh == null) return;

            int n = visualsRoot.childCount;
            _wheels = new Transform[n];
            _shafts = new Transform[n];
            _rings = new Transform[n][];
            for (int i = 0; i < n; i++)
            {
                _wheels[i] = visualsRoot.GetChild(i);
                var strut = new GameObject($"Strut_{i}").transform;
                strut.SetParent(transform, false);

                var shaft = MakePiece($"Shaft_{i}", _shaftMesh, _shaftMat, strut);
                _shafts[i] = shaft;

                _rings[i] = new Transform[RingsPerStrut];
                for (int r = 0; r < RingsPerStrut; r++)
                    _rings[i][r] = MakePiece($"Ring_{i}_{r}", _ringMesh, _ringMat, strut);
            }
        }

        private void EnsureAssets()
        {
            if (_shaftMesh == null) _shaftMesh = LoadMeshFromResources("Models/RQ_StrutShaft");
            if (_ringMesh == null) _ringMesh = LoadMeshFromResources("Models/RQ_SpringRing");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (_shaftMat == null && lit != null)
            {
                _shaftMat = new Material(lit) { color = new Color(0.82f, 0.84f, 0.88f) }; // chrome
                _shaftMat.SetFloat("_Metallic", 0.8f);
                _shaftMat.SetFloat("_Smoothness", 0.7f);
            }
            if (_ringMat == null && lit != null)
                _ringMat = new Material(lit) { color = new Color(0.06f, 0.06f, 0.07f) }; // black spring
        }

        private static Mesh LoadMeshFromResources(string path)
        {
            var go = Resources.Load<GameObject>(path);
            if (go == null) return null;
            var mf = go.GetComponentInChildren<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        private static Transform MakePiece(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (_wheels == null || _body == null) return;
            for (int i = 0; i < _wheels.Length; i++)
            {
                // SELF-REPAIR (the black-flaps bug): runtime rebuilds (PlayerSkinApplier /
                // RebuildWheels) destroy the cached wheel visuals. A dead wheel used to be
                // skipped forever — the strut FROZE at its last pose, leaving stacks of
                // black spring rings hovering around the wheels. Re-resolve like
                // VehicleSuspensionVisual does; hide the strut while unresolved.
                if (_wheels[i] == null && _visualsRoot != null && i < _visualsRoot.childCount)
                    _wheels[i] = _visualsRoot.GetChild(i);
                if (_wheels[i] == null)
                {
                    if (_shafts[i] != null && _shafts[i].parent != null &&
                        _shafts[i].parent.gameObject.activeSelf)
                        _shafts[i].parent.gameObject.SetActive(false); // no orphaned rings
                    continue;
                }
                if (_shafts[i] != null && _shafts[i].parent != null &&
                    !_shafts[i].parent.gameObject.activeSelf)
                    _shafts[i].parent.gameObject.SetActive(true);

                if (_shafts[i] == null) continue;

                // Anchor at the body corner above this wheel; foot at the wheel hub.
                Vector3 hub = _wheels[i].position;
                Vector3 local = _body.InverseTransformPoint(hub);
                Vector3 anchor = _body.TransformPoint(new Vector3(
                    Mathf.Sign(local.x) * 0.62f, 0.55f, Mathf.Clamp(local.z, -1.45f, 1.45f)));

                Vector3 dir = anchor - hub;
                float len = dir.magnitude;
                if (len < 0.05f) continue;
                Vector3 mid = (anchor + hub) * 0.5f;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir / len);

                _shafts[i].SetPositionAndRotation(mid, rot);
                _shafts[i].localScale = new Vector3(1f, len, 1f); // unit shaft stretches

                // Rings spread evenly — spacing breathes with the real suspension travel.
                // Ring transforms can be destroyed by runtime rebuilds (skin applier /
                // wheel regeneration) — a dead ring is skipped, never dereferenced.
                if (_rings[i] == null) continue;
                for (int r = 0; r < RingsPerStrut; r++)
                {
                    float t = (r + 0.5f) / RingsPerStrut;
                    var ring = _rings[i][r];
                    if (ring == null) continue;
                    ring.SetPositionAndRotation(hub + dir * t, rot);
                }
            }
        }
    }
}
