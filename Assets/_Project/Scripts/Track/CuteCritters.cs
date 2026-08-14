using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// CUTE CRITTER LIFE (cosmetic only — no colliders, zero effect on driving):
    /// procedural meadow life for the "cute fun race" feel, AmbientWildlife's
    /// little siblings, everything built from primitives at Start:
    ///  • SHEEP flocks grazing beside the road — head-bob nibbling, occasional
    ///    tiny waddle-hop to a new patch
    ///  • BUTTERFLIES fluttering low wandering loops, wings flapping, in palette
    ///    peach/teal/off-white
    ///  • DUCKS paddling small circles on any lake, tail-wiggle and bob
    /// Sound of nature (procedural, quiet): distant birdsong chirps + the
    /// occasional comedy "baa" from whichever sheep feels like it.
    /// Everything moves forever — the animation rule: nothing is ever static.
    /// </summary>
    public class CuteCritters : MonoBehaviour
    {
        [SerializeField] private int _sheepFlocks = 4;
        [SerializeField] private int _butterflies = 12;
        [SerializeField] private int _ducks = 6;
        [SerializeField] private int _seed = 11;


        private Transform[] _sheep;
        private Vector3[] _sheepHome;
        private float[] _sheepPhase;
        private Transform[] _flies;
        private Vector3[] _flyAnchor;
        private float[] _flyPhase;
        private Transform[] _duckList;
        private Vector3[] _duckAnchor;
        private float[] _duckPhase;

        // Sound removed (Boaz 2026-07-24: "remove all bird voices")
        private System.Random _rng;

        private static float Rand(System.Random r, float a, float b) =>
            (float)(a + r.NextDouble() * (b - a));

        private void Start()
        {
            _rng = new System.Random(_seed);
            int mask = 1 << gameObject.layer; // track surface layer (terrain + road)
            var path = GetComponent<TrackPathWaypoints>();

            float waterY = float.NegativeInfinity;
            Renderer waterR = null;
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.name == "Water") { waterR = r; waterY = r.bounds.max.y; break; }

            var wool = Mat(new Color(0.97f, 0.94f, 0.88f), 0.1f);
            var face = Mat(new Color(0.16f, 0.15f, 0.19f), 0.2f);
            var duckBody = Mat(new Color(0.9f, 0.83f, 0.55f), 0.3f);
            Material[] wingMats =
            {
                Mat(new Color(1f, 0.72f, 0.42f), 0.3f),   // peach
                Mat(new Color(0.28f, 0.72f, 0.66f), 0.3f), // teal
                Mat(new Color(0.98f, 0.95f, 0.9f), 0.3f),  // off-white
            };

            // ---- sheep flocks in the meadow band beside the road ----
            var sheepList = new System.Collections.Generic.List<Transform>();
            var homeList = new System.Collections.Generic.List<Vector3>();
            if (path != null && path.Count > 4)
            {
                for (int f = 0; f < _sheepFlocks; f++)
                {
                    int wi = _rng.Next(path.Count);
                    Vector3 c = path.GetCenter(wi);
                    Vector3 t = path.GetTangent(wi);
                    Vector3 side = Vector3.Cross(Vector3.up, t).normalized *
                                   (_rng.Next(2) == 0 ? 1f : -1f);
                    Vector3 spot = c + side * Rand(_rng, 26f, 55f);
                    int count = _rng.Next(3, 7);
                    for (int s = 0; s < count; s++)
                    {
                        Vector3 p = spot + new Vector3(Rand(_rng, -7f, 7f), 0f, Rand(_rng, -7f, 7f));
                        if (!Physics.Raycast(p + Vector3.up * 40f, Vector3.down,
                                out RaycastHit hit, 120f, mask, QueryTriggerInteraction.Ignore))
                            continue;
                        if (hit.normal.y < 0.75f || hit.point.y < waterY + 0.3f) continue;
                        sheepList.Add(BuildSheep(hit.point, wool, face));
                        homeList.Add(hit.point);
                    }
                }
            }
            _sheep = sheepList.ToArray();
            _sheepHome = homeList.ToArray();
            _sheepPhase = new float[_sheep.Length];
            for (int i = 0; i < _sheep.Length; i++) _sheepPhase[i] = Rand(_rng, 0f, 20f);

            // ---- butterflies near the road ----
            _flies = new Transform[_butterflies];
            _flyAnchor = new Vector3[_butterflies];
            _flyPhase = new float[_butterflies];
            for (int i = 0; i < _butterflies && path != null && path.Count > 4; i++)
            {
                int wi = _rng.Next(path.Count);
                Vector3 c = path.GetCenter(wi);
                Vector3 t = path.GetTangent(wi);
                Vector3 side = Vector3.Cross(Vector3.up, t).normalized *
                               (_rng.Next(2) == 0 ? 1f : -1f);
                _flyAnchor[i] = c + side * Rand(_rng, 12f, 35f) + Vector3.up * Rand(_rng, 1.2f, 3f);
                _flies[i] = BuildButterfly(wingMats[_rng.Next(wingMats.Length)]);
                _flyPhase[i] = Rand(_rng, 0f, 20f);
            }

            // ---- ducks on the lakes ----
            var duckL = new System.Collections.Generic.List<Transform>();
            var duckA = new System.Collections.Generic.List<Vector3>();
            if (waterR != null)
            {
                var b = waterR.bounds;
                for (int tries = 0; tries < _ducks * 20 && duckL.Count < _ducks; tries++)
                {
                    Vector3 p = new Vector3(Rand(_rng, b.min.x, b.max.x), 0f,
                                            Rand(_rng, b.min.z, b.max.z));
                    if ((p - transform.position).sqrMagnitude > 400f * 400f) continue;
                    // it's a lake where the ground sits below the water plane
                    if (!Physics.Raycast(new Vector3(p.x, waterY + 30f, p.z), Vector3.down,
                            out RaycastHit hit, 120f, mask, QueryTriggerInteraction.Ignore))
                        continue;
                    if (hit.point.y > waterY - 0.6f) continue;
                    duckL.Add(BuildDuck(new Vector3(p.x, waterY + 0.12f, p.z), duckBody, face));
                    duckA.Add(new Vector3(p.x, waterY + 0.12f, p.z));
                }
            }
            _duckList = duckL.ToArray();
            _duckAnchor = duckA.ToArray();
            _duckPhase = new float[_duckList.Length];
            for (int i = 0; i < _duckList.Length; i++) _duckPhase[i] = Rand(_rng, 0f, 20f);

            // (nature sounds removed)
        }

        private static Material Mat(Color c, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos,
            Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        private Transform BuildSheep(Vector3 at, Material wool, Material face)
        {
            var root = new GameObject("Sheep").transform;
            root.SetParent(transform, true);
            root.position = at;
            root.rotation = Quaternion.Euler(0f, Rand(_rng, 0f, 360f), 0f);
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 0.55f, 0f),
                new Vector3(0.9f, 0.7f, 1.2f), wool);
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 0.72f, 0.62f),
                new Vector3(0.34f, 0.32f, 0.4f), face).name = "Head";
            for (int lx = -1; lx <= 1; lx += 2)
                for (int lz = -1; lz <= 1; lz += 2)
                    Prim(PrimitiveType.Cube, root, new Vector3(lx * 0.26f, 0.16f, lz * 0.38f),
                        new Vector3(0.12f, 0.32f, 0.12f), face);
            return root;
        }

        private Transform BuildButterfly(Material wing)
        {
            var root = new GameObject("Butterfly").transform;
            root.SetParent(transform, true);
            for (int w = -1; w <= 1; w += 2)
            {
                var wingGo = Prim(PrimitiveType.Quad, root, Vector3.zero,
                    new Vector3(0.32f, 0.24f, 1f), wing);
                wingGo.name = w < 0 ? "WingL" : "WingR";
                wingGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wingGo.transform.localPosition = new Vector3(w * 0.16f, 0f, 0f);
            }
            return root;
        }

        private Transform BuildDuck(Vector3 at, Material body, Material face)
        {
            var root = new GameObject("Duck").transform;
            root.SetParent(transform, true);
            root.position = at;
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 0.1f, 0f),
                new Vector3(0.5f, 0.36f, 0.66f), body);
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 0.36f, 0.28f),
                new Vector3(0.22f, 0.22f, 0.24f), body);
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.34f, 0.42f),
                new Vector3(0.1f, 0.05f, 0.14f), face); // beak
            return root;
        }

        private void Update()
        {
            float t = Time.time;

            for (int i = 0; i < _sheep.Length; i++)
            {
                var s = _sheep[i];
                if (s == null) continue;
                float p = t + _sheepPhase[i];
                // grazing head-bob + a slow waddle drift around home, tiny hop
                var head = s.Find("Head");
                if (head != null)
                    head.localPosition = new Vector3(0f, 0.72f - Mathf.Max(0f, Mathf.Sin(p * 1.3f)) * 0.22f, 0.62f);
                float wander = Mathf.PerlinNoise(p * 0.05f, i * 3.7f) * 2f - 1f;
                s.position = _sheepHome[i] + s.forward * wander * 1.2f
                             + Vector3.up * Mathf.Abs(Mathf.Sin(p * 5f)) * (Mathf.PerlinNoise(p * 0.4f, i) > 0.75f ? 0.08f : 0f);
                s.rotation = Quaternion.Euler(0f, s.rotation.eulerAngles.y + Mathf.Sin(p * 0.23f) * 0.15f, 0f);
            }

            for (int i = 0; i < _flies.Length; i++)
            {
                var f = _flies[i];
                if (f == null) continue;
                float p = t * 0.9f + _flyPhase[i];
                Vector3 pos = _flyAnchor[i] + new Vector3(
                    Mathf.Sin(p * 0.7f) * 3.5f + Mathf.Sin(p * 2.3f) * 0.7f,
                    Mathf.Sin(p * 1.9f) * 0.8f,
                    Mathf.Cos(p * 0.55f) * 3.5f);
                f.position = pos;
                f.rotation = Quaternion.Euler(0f, p * 40f % 360f, 0f);
                float flap = Mathf.Sin(t * 22f + _flyPhase[i]) * 55f;
                var l = f.Find("WingL"); var r = f.Find("WingR");
                if (l != null) l.localRotation = Quaternion.Euler(90f, 0f, flap);
                if (r != null) r.localRotation = Quaternion.Euler(90f, 0f, -flap);
            }

            for (int i = 0; i < _duckList.Length; i++)
            {
                var d = _duckList[i];
                if (d == null) continue;
                float p = t * 0.35f + _duckPhase[i];
                Vector3 pos = _duckAnchor[i] + new Vector3(Mathf.Cos(p) * 2.2f,
                    Mathf.Sin(t * 2.1f + _duckPhase[i]) * 0.05f, Mathf.Sin(p) * 2.2f);
                d.SetPositionAndRotation(pos,
                    Quaternion.LookRotation(new Vector3(-Mathf.Sin(p), 0f, Mathf.Cos(p)))
                    * Quaternion.Euler(0f, Mathf.Sin(t * 3f + i) * 6f, 0f)); // tail wiggle
            }

            // (nature sounds removed)
        }

    }
}
