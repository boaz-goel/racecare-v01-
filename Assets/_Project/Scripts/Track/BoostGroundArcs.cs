using System.Collections.Generic;
using Dudy.VectorTool;
using UnityEngine;

namespace RacingProject.Track
{
    /// <summary>
    /// Electric arcs earthing from the car to the road while the turbo is lit.
    ///
    /// Boaz, 2026-08-11: "the electricity on the car during turbo is cute but very
    /// primitive. The electrical jumps all happen at the same moment between all the bolts,
    /// so it feels synthetic, and they all look the same. Try to make a real, believable
    /// electrical network."
    ///
    /// He named the two faults exactly, and they were both mine:
    ///
    ///   ONE CLOCK. Every arc re-jagged on the same 14 Hz timer, so all four changed shape
    ///   on the same frame. Simultaneity is the giveaway — nothing in nature strobes in
    ///   unison, and the eye reads a shared beat as animation rather than as electricity.
    ///
    ///   ONE SHAPE. Every arc used the same step count, the same jitter, the same width and
    ///   the same brightness, so four bolts read as one bolt drawn four times.
    ///
    /// What real arcs do, and what this now does:
    ///
    ///   RESTRIKE. An arc is not a continuous thing that wiggles. It lives for a few tens
    ///   of milliseconds, dies, and a new one strikes somewhere near — the flicker is a
    ///   SEQUENCE of short-lived arcs. So each arc here has its own lifetime and its own
    ///   dark gap, and picks a new attachment point when it restrikes.
    ///
    ///   CHARACTER. Each arc keeps a persistent width, brightness and colour temperature,
    ///   so the set reads as several conductors of different strength rather than clones.
    ///
    ///   BRANCHES. Real discharge forks. A spur that leaves the main path and returns is
    ///   enough to read as a branch at this size, and costs nothing but two points.
    ///
    /// COST: changing a VectorShape's points rebuilds its mesh, the expensive path in that
    /// package. Independent clocks actually make this CHEAPER than the old shared one —
    /// rebuilds are spread across frames instead of landing four-at-once on the same frame,
    /// and an arc in its dark gap rebuilds nothing at all.
    /// </summary>
    public sealed class BoostGroundArcs : MonoBehaviour
    {
        /// <summary>
        /// OFF, 2026-08-13. Boaz: "the electricity effect on the road can be cancelled."
        ///
        /// Kept rather than deleted, and the distinction matters. The restrike behaviour
        /// here — independent clocks, dark gaps, per-arc character — was the fix for a real
        /// complaint ("all the bolts jump at the same moment, it feels synthetic") and it
        /// worked. What did not work was the IDEA: arcs earthing from the car competed with
        /// the turbo impact frame for the same instant and the same colour, and two effects
        /// fighting over one moment read as noise rather than as either of them.
        ///
        /// So the code stays, switched off, with its reasoning intact. Deleting it would
        /// throw away a solved problem; leaving it running would keep the mess.
        /// </summary>
        [Tooltip("Master switch. Off since 2026-08-13 — the turbo impact frame owns this moment.")]
        public bool effectEnabled = false;

        [Tooltip("How many arcs can be alive at once.")] public int arcCount = 5;
        [Tooltip("Metres the arc wanders sideways between car and road.")]
        public float jitter = 0.32f;
        [Tooltip("Core colour. Individual arcs vary around this.")]
        public Color arcColour = new Color(0.42f, 0.86f, 1f);

        /// <summary>Everything that makes one arc itself and not its neighbour.</summary>
        private sealed class Arc
        {
            public VectorShapeLine Line;
            public VectorShape Shape;
            public float NextEvent;     // when this arc next strikes or dies
            public bool Lit;
            public float Bright;        // this arc's own strength, not the group's
            public float Width;
            public float Side;          // which side of the car it earths from
        }

        private Vehicle.VehicleController _vc;
        private readonly List<Arc> _arcs = new();
        private const string ArcPrefix = "BoostArc_";

        private void OnEnable()
        {
            _vc = GetComponentInParent<Vehicle.VehicleController>();
            BuildArcs();
        }

        private void BuildArcs()
        {
            // Sweep the ACTUAL CHILDREN, not an in-memory list.
            //
            // This is the bug that put 96 arcs on the car and read, from the driver's seat,
            // as a 100-metre white column instead of a vehicle. The list below is a plain
            // private field, so Unity does not serialise it: every domain reload handed this
            // component a fresh EMPTY list while the objects it made last time were still
            // sitting right there as children. The old cleanup iterated that empty list,
            // deleted nothing, and cheerfully added more.
            var stale = new List<GameObject>();
            for (int c = 0; c < transform.childCount; c++)
            {
                var ch = transform.GetChild(c);
                if (ch.name.StartsWith(ArcPrefix)) stale.Add(ch.gameObject);
            }
            foreach (var go in stale) DestroyImmediate(go);
            foreach (var a in _arcs) if (a.Shape != null) DestroyImmediate(a.Shape);
            _arcs.Clear();

            for (int i = 0; i < arcCount; i++)
            {
                var go = new GameObject($"{ArcPrefix}{i}");
                go.transform.SetParent(transform, false);
                // Never let a runtime-built arc be written into the scene file.
                go.hideFlags = HideFlags.DontSave;

                var shape = ScriptableObject.CreateInstance<VectorShape>();
                shape.name = $"VS_BoostArc_{i}";
                shape.hideFlags = HideFlags.DontSave;
                shape.SetClosed(false);
                shape.SetResolution(2);

                var line = go.AddComponent<VectorShapeLine>();
                line.Shape = shape;
                line.Tube3D = false;
                line.FaceCamera = true;     // an arc has no correct viewing angle
                line.FillEnabled = false;
                line.GlowEnabled = true;
                line.GlowIntensity = 0f;    // dark until it strikes
                line.GlowFalloff = 3.4f;
                line.GlowCoreBoost = 0.7f;
                line.DashEnabled = false;
                line.NoiseEnabled = false;

                var arc = new Arc
                {
                    Line = line,
                    Shape = shape,
                    // Character, fixed for the life of this arc so the set reads as several
                    // different conductors rather than one bolt drawn five times.
                    Bright = Random.Range(0.55f, 1f),
                    Width  = Random.Range(0.05f, 0.13f),
                    Side   = (i % 2 == 0) ? -1f : 1f,
                    NextEvent = 0f,
                    Lit = false
                };
                line.LineWidth = arc.Width;
                // Hotter arcs run whiter, cooler ones keep the violet. A single flat colour
                // is part of what made them read as one object.
                line.Color = Color.Lerp(arcColour, Color.white, arc.Bright * 0.55f);

                _arcs.Add(arc);
            }
        }

        /// <summary>
        /// A jagged run from wheel height down to the road. Lightning is a random walk with
        /// a fixed start and end; the only elaboration worth its cost at this size is a
        /// FORK, because branching is the thing that reads as electrical rather than as a
        /// wobbly line.
        /// </summary>
        private List<ShapePoint> NewPath(Arc arc)
        {
            var pts = new List<ShapePoint>();
            int steps = Random.Range(4, 8);                 // not every bolt has the same detail
            float x0 = arc.Side * Random.Range(0.35f, 1.15f);   // a new attachment each strike
            float x1 = x0 + Random.Range(-0.25f, 0.25f);        // and it does not land straight down
            int forkAt = Random.value < 0.45f ? Random.Range(1, steps - 1) : -1;

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float y = Mathf.Lerp(0.55f, -0.05f, t);          // wheel hub down to tarmac
                float x = Mathf.Lerp(x0, x1, t) +
                          (i == 0 || i == steps ? 0f : Random.Range(-jitter, jitter));
                pts.Add(new ShapePoint(new Vector3(x, y, 0f)));

                // The spur: out to the side and straight back. Two points, and at this
                // scale the eye completes it as a branch.
                if (i == forkAt)
                {
                    float sp = Random.Range(0.18f, 0.42f) * (Random.value < 0.5f ? -1f : 1f);
                    pts.Add(new ShapePoint(new Vector3(x + sp, y - 0.10f, 0f)));
                    pts.Add(new ShapePoint(new Vector3(x, y, 0f)));
                }
            }
            return pts;
        }

        private void Update()
        {
            if (_vc == null) _vc = GetComponentInParent<Vehicle.VehicleController>();
            ElectricBus.Tick(_vc);   // still ticked: the shoulders and the camera punch read it

            if (!effectEnabled)
            {
                foreach (var a in _arcs)
                    if (a.Lit) { a.Lit = false; a.Line.GlowIntensity = 0f; }
                return;
            }

            float burst = ElectricBus.Burst;

            // Off costs nothing: no rebuild, no glow, no work beyond one compare.
            if (burst <= 0.01f)
            {
                foreach (var a in _arcs)
                    if (a.Lit) { a.Lit = false; a.Line.GlowIntensity = 0f; }
                return;
            }

            float now = Time.time;
            foreach (var a in _arcs)
            {
                if (now < a.NextEvent)
                {
                    // Alive: decay slightly over its short life, so a bolt fades as it dies
                    // instead of vanishing on a frame boundary.
                    if (a.Lit) a.Line.GlowIntensity = Mathf.Max(0f, a.Line.GlowIntensity - Time.deltaTime * 6f);
                    continue;
                }

                if (a.Lit)
                {
                    // Die, and stay dark for a moment. The GAP is what makes a sequence of
                    // strikes read as electricity rather than as a shape that wiggles.
                    a.Lit = false;
                    a.Line.GlowIntensity = 0f;
                    a.NextEvent = now + Random.Range(0.02f, 0.11f) * (1.6f - burst);
                }
                else
                {
                    // Strike: new path, new brightness, its own lifetime. Every number here
                    // is rolled per arc, which is the whole point — no two arcs change on
                    // the same frame unless chance puts them there.
                    a.Lit = true;
                    a.Shape.SetPoints(NewPath(a));
                    a.Line.GlowIntensity = (2.2f + burst * 9f) * a.Bright;
                    a.NextEvent = now + Random.Range(0.03f, 0.13f);
                }
            }
        }
    }
}
