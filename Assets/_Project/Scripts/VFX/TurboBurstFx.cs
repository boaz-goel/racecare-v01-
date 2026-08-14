using System.Collections.Generic;
using Dudy.VectorTool;
using UnityEngine;

namespace RacingProject.VFX
{
    /// <summary>
    /// THE TURBO IMPACT FRAME — a manga strike, drawn as a perspective grid that detonates
    /// out of the car three times in quick succession.
    ///
    /// Boaz, 2026-08-13: "instead of a ring, put that circle inside a PERSPECTIVE GRID, so
    /// the single vanishing point is the centre of the car and it expands outward, scaled up
    /// 130%. Three fast pulses, each one a different structure of electric rays imitating a
    /// lightning strike. The electricity on the road can be cancelled."
    ///
    /// WHY THIS READS AND THE PREVIOUS TWO DID NOT:
    ///
    ///   · The first version billboarded a ring behind the engine. A card that always faces
    ///     you has no place in the world, so the eye files it as UI.
    ///   · The second laid it flat on the tarmac. That fixed the grounding but broke the
    ///     read: from a 30-degree chase camera a ring on the road is seen almost edge-on, so
    ///     an "explosion" collapses into a moving line.
    ///   · This one is screen-facing ON PURPOSE, and that is not a step backwards, because
    ///     it is no longer pretending to be an object in the scene. A manga impact frame is
    ///     openly graphic: radial lines converging on the subject, drawn ON the image. The
    ///     honest version of that is a screen-space grid, and the vanishing point is the car
    ///     precisely so the geometry says "this came from HERE".
    ///
    /// THREE PULSES, THREE STRUCTURES. A single flash is an event you might miss; three in
    /// 0.4 s is a STRIKE — it is how lightning actually behaves (a leader, then return
    /// strokes) and how anime draws it. Each pulse rebuilds the ray geometry with a
    /// different spoke count, jaggedness and angle, so the second and third read as further
    /// discharges rather than as the first one blinking.
    ///
    /// COST: rebuilding a VectorShape's points is the expensive path in this package, so it
    /// happens exactly THREE TIMES per boost — never per frame. Everything between pulses is
    /// a transform scale and a shader uniform, and idle is one compare.
    /// </summary>
    public sealed class TurboBurstFx : MonoBehaviour
    {
        // ── The three strokes ───────────────────────────────────────────────────
        private static readonly float[] PulseAt   = { 0f, 0.13f, 0.28f };
        private const float PulseLife   = 0.30f;   // each stroke's own life
        private const float GridExpand  = 1.30f;   // "scale up 130%"
        private const float GridStart   = 0.30f;   // starts small, at the car

        private const int Spokes     = 18;   // radial rays of the perspective grid
        private const int GridRings   = 4;   // concentric rings that give it depth
        private const int Seg         = 40;

        private static readonly Color Hot  = new Color(0.62f, 0.92f, 1f);
        private static readonly Color Core = Color.white;

        private Vehicle.VehicleController _vc;
        private Transform _rig;

        private readonly List<VectorShapeLine> _rays  = new();
        private readonly List<VectorShapeLine> _rings = new();
        private readonly List<VectorShape> _rayShapes = new();

        private float _clock = -1f;
        private int _pulsesFired;
        private bool _wasBoosting;

        private void Awake()
        {
            _vc = GetComponentInParent<Vehicle.VehicleController>();

            var rigGo = new GameObject("TurboImpactRig") { hideFlags = HideFlags.DontSave };
            rigGo.transform.SetParent(transform, false);
            _rig = rigGo.transform;

            for (int i = 0; i < Spokes; i++) _rays.Add(MakeRay(i));
            for (int i = 0; i < GridRings; i++) _rings.Add(MakeRing(i));

            SetAllDark();
        }

        // ── construction ────────────────────────────────────────────────────────

        private VectorShapeLine MakeLine(string name, List<ShapePoint> pts, bool closed,
                                         float width, Color colour, out VectorShape shape)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_rig, false);

            shape = ScriptableObject.CreateInstance<VectorShape>();
            shape.name = "VS_" + name;
            shape.hideFlags = HideFlags.DontSave;
            shape.SetPoints(pts);
            shape.SetClosed(closed);
            shape.SetResolution(2);

            var line = go.AddComponent<VectorShapeLine>();
            line.Shape = shape;
            line.Tube3D = false;
            // Screen-facing, deliberately: this is a drawn impact frame, not an object.
            line.FaceCamera = true;
            line.FillEnabled = false;
            line.DashEnabled = false;
            line.NoiseEnabled = false;
            line.LineWidth = width;
            line.Color = colour;
            line.GlowEnabled = true;
            line.GlowIntensity = 0f;
            line.GlowFalloff = 3.0f;
            line.GlowCoreBoost = 0.9f;
            return line;
        }

        private VectorShapeLine MakeRay(int i)
        {
            var line = MakeLine($"ImpactRay_{i}", RayPoints(i, 0), false,
                                Random.Range(0.22f, 0.55f),
                                Color.Lerp(Hot, Core, Random.value * 0.6f), out var shape);
            _rayShapes.Add(shape);
            return line;
        }

        /// <summary>
        /// One ray of the grid: a jagged run from the vanishing point outward. `variant`
        /// changes the whole character of the discharge, which is what makes the three
        /// pulses read as three separate strikes.
        /// </summary>
        private List<ShapePoint> RayPoints(int i, int variant)
        {
            // Each variant uses a different spoke spacing and jitter, so the second stroke
            // does not land on the first one's lines.
            float spread = variant switch { 0 => 1f, 1 => 0.78f, _ => 1.22f };
            float jitter = variant switch { 0 => 0.06f, 1 => 0.13f, _ => 0.09f };
            int steps    = variant switch { 0 => 4, 1 => 6, _ => 3 };

            float ang = (i / (float)Spokes) * Mathf.PI * 2f * spread
                      + variant * 0.35f + Random.Range(-0.05f, 0.05f);
            Vector3 dir  = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);

            var pts = new List<ShapePoint>();
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float w = (s == 0 || s == steps) ? 0f : Random.Range(-jitter, jitter);
                // Rays start away from the exact centre so the vanishing point stays a point
                // rather than becoming a bright blob where eighteen lines meet.
                pts.Add(new ShapePoint(dir * Mathf.Lerp(0.16f, 1f, t) + perp * w));
            }
            return pts;
        }

        /// <summary>A ring of the grid. Nested rings at different radii are what turn a
        /// starburst into a PERSPECTIVE grid — they read as depth markers receding toward
        /// the vanishing point.</summary>
        private VectorShapeLine MakeRing(int i)
        {
            float r = Mathf.Lerp(0.34f, 1f, i / (float)(GridRings - 1));
            var pts = new List<ShapePoint>(Seg);
            for (int s = 0; s < Seg; s++)
            {
                float a = s / (float)Seg * Mathf.PI * 2f;
                pts.Add(new ShapePoint(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f)));
            }
            // Outer rings thinner: perspective means further away means finer.
            float w = Mathf.Lerp(0.42f, 0.16f, i / (float)(GridRings - 1));
            return MakeLine($"ImpactRing_{i}", pts, true, w,
                            Color.Lerp(Hot, Core, 0.3f), out _);
        }

        // ── the strike ──────────────────────────────────────────────────────────

        private void Update()
        {
            if (_vc == null) { _vc = GetComponentInParent<Vehicle.VehicleController>(); return; }

            float burst = _vc.EnergyBurst01;
            bool boosting = burst > 0.01f;

            if (boosting && !_wasBoosting) { _clock = 0f; _pulsesFired = 0; }
            _wasBoosting = boosting;

            if (_clock < 0f) return;                    // idle costs one compare
            _clock += Time.deltaTime;

            // The vanishing point IS the car, and the grid sits at its centre.
            var cam = Camera.main;
            _rig.position = transform.position + Vector3.up * 0.6f;
            if (cam != null)
                _rig.rotation = Quaternion.LookRotation(_rig.position - cam.transform.position, Vector3.up);

            // Fire each stroke once, re-jagging every ray into a new structure.
            if (_pulsesFired < PulseAt.Length && _clock >= PulseAt[_pulsesFired])
            {
                for (int i = 0; i < _rayShapes.Count; i++)
                    if (_rayShapes[i] != null) _rayShapes[i].SetPoints(RayPoints(i, _pulsesFired));
                _pulsesFired++;
            }

            // Brightness is the envelope of whichever stroke is currently alive; scale is
            // one continuous expansion across all three, so the grid GROWS through the
            // strike instead of restarting with each flash.
            float bright = 0f;
            for (int p = 0; p < _pulsesFired; p++)
            {
                float t = _clock - PulseAt[p];
                if (t < 0f || t > PulseLife) continue;
                float k = t / PulseLife;
                bright = Mathf.Max(bright, (1f - k) * (1f - k));
            }

            float span = PulseAt[PulseAt.Length - 1] + PulseLife;
            float grow = Mathf.Clamp01(_clock / span);
            float scale = Mathf.Lerp(GridStart, GridStart * GridExpand * 8f,
                                     1f - Mathf.Pow(1f - grow, 3f));
            _rig.localScale = new Vector3(scale, scale, 1f);

            foreach (var r in _rays)  if (r != null) r.GlowIntensity = bright * 22f;
            foreach (var r in _rings) if (r != null) r.GlowIntensity = bright * 14f;

            if (_clock > span + 0.15f) { _clock = -1f; SetAllDark(); }
        }

        private void SetAllDark()
        {
            foreach (var r in _rays)  if (r != null) r.GlowIntensity = 0f;
            foreach (var r in _rings) if (r != null) r.GlowIntensity = 0f;
        }

        // ── installation ────────────────────────────────────────────────────────

        /// <summary>
        /// Attaches itself to the player's car on every race scene load. Deliberately not a
        /// scene edit: half of this week went to effects that were correct in code and
        /// missing or mis-wired in a scene saved before they existed, each costing a build
        /// to discover.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            Attach();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) =>
            {
                if (scene.name.StartsWith("Race_")) Attach();
            };
        }

        private static void Attach()
        {
            var player = GameObject.Find("PlayerCar");
            if (player == null) return;
            if (player.GetComponentInChildren<TurboBurstFx>() != null) return;
            player.AddComponent<TurboBurstFx>();
            Debug.Log("[TURBO] TurboBurstFx (impact grid) attached to PlayerCar.");
        }
    }
}
