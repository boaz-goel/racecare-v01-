using System.Collections.Generic;
using RacingProject.Track;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Dresses the desert from the purchased mesa pack — placed by READING THE TRACK.
    ///
    /// Boaz, 2026-08-11: "regenerate the rocks, this time take the SHAPE OF THE TRACK into
    /// account before you place them. Don't make the rubble, it doesn't serve. Find a way
    /// to soften the ground, and put trees in proper clusters that serve the frame
    /// visually instead of just being dumped. I need a track people will bet money on."
    ///
    /// Every earlier pass scattered from random waypoints, which is why it read as
    /// wallpaper: nothing was anywhere for a reason. TERRAIN §3.4 already said what to do
    /// and I had not done it —
    ///
    ///   "On a straight the view barely changes. New content is revealed at exactly two
    ///    kinds of moment: the EXIT OF A CORNER and the CREST OF A CLIMB. Therefore
    ///    landmarks are not placed by distance from the road — they are placed in the VIEW
    ///    CONE of a reveal point."
    ///
    /// So the track is measured first. Curvature per sample gives corners; corners give
    /// exits; exits give view cones. Then:
    ///
    ///   MASSIF  outside of a corner   the wall you turn against, and the thing that is
    ///                                 actually in frame for the whole turn
    ///   REVEAL  in the exit view cone the payoff — what the corner opens onto
    ///   DUNE    everywhere, very flat softens the ground plane (see below)
    ///   TREES   in the lee of a massif where anything would actually grow, and where it
    ///                                 reads as scale against something large
    ///
    /// Straights are deliberately left EMPTY. A reveal only lands if there was nothing
    /// before it.
    ///
    /// SOFTENING THE GROUND, which he asked for and which has no obvious answer: the
    /// terrain is one flat plane, and the hard line where a rock meets it is what makes
    /// the desert read as a floor with props on it. The fix here is the same asset at a
    /// different job — mesas squashed to 3-9% height become wide, low dunes that overlap
    /// the ground and each other, so the horizon line breaks up and rock bases sit in
    /// swells rather than on a table. No new mesh, no terrain edit.
    ///
    /// Rubble is GONE, per instruction, and it also bought back the budget for all of this.
    /// </summary>
    public static class MesaScatter
    {
        // CLEARANCE, widened 2026-08-11 from roadHalf 15 + 10 m to 18 + 14.
        //
        // Two reasons, both measured. The road's real half-width is 14 m plus a 3.2 m kerb,
        // so passing 15 understated it and quietly spent 2 m of the margin before anything
        // else. And the test compares a rock's centre against WAYPOINT CENTRES, which are
        // discrete samples: through a corner the tarmac bulges outside the straight line
        // between two samples, so a rock can clear every sample and still overhang the road
        // between them. That is what a triangle-level audit found — 15 triangles of massif,
        // 3 of reveal, 138 of dune. Skirts, not boulders, which is exactly the signature of
        // a near-miss rather than a badly placed rock.
        //
        // The margin is the fix. Cutting the offending triangles out was tried first and
        // was a mistake: see the deleted menu 53c. Removing triangles from a merged mesh
        // leaves ragged holes and orphaned shards hanging in mid-air, which Boaz saw
        // immediately. A rock is a solid; the unit of "move it" is the whole rock.
        private const string RootName = "Rocks_MesaScatter";
        private const string PackDir = "Assets/Cactus on Fire/Lowpoly Environment Pack/Prefabs";

        [MenuItem("Tools/Racing Project/10 Tracks/A2 · Scatter Mesas (track-aware)")]
        public static void Build()
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);

            var wp = Object.FindAnyObjectByType<TrackPathWaypoints>();
            if (wp == null || wp.Count < 60)
            {
                Debug.LogError("[MESA] No waypoints — install the lap first.");
                return;
            }

            var mesas = Load("Mesa_0", 5);
            if (mesas.Count == 0)
            {
                Debug.LogError($"[MESA] No mesa prefabs under {PackDir}.");
                return;
            }

            var W = RacingPalette.WadiRumSunrise;
            var root = new GameObject(RootName);
            var rnd = new System.Random(20260811);

            // ── 1. READ THE TRACK ──────────────────────────────────────────────────
            var corners = FindCorners(wp);

            var massif = new List<CombineInstance>();
            var reveal = new List<CombineInstance>();
            var dune = new List<CombineInstance>();
            var treeSpots = new List<(Vector3 pos, float size)>();
            // Where sand should pile against a rock. Filled by Add(); see BuildAprons().
            var aprons = new List<(Vector3 at, float radius, float groundY)>();
            int skipped = 0;

            // ── 2. MASSIFS on the OUTSIDE of each corner ───────────────────────────
            // The outside of a turn is the only scenery a driver looks at for more than a
            // glance, because the car is pointed at it for the whole corner.
            foreach (var cn in corners)
            {
                Frame(wp, cn.mid, out Vector3 c, out Vector3 fwd, out Vector3 right);
                int outward = -cn.turnSign;      // turning left => outside is on the right

                int chunks = 3 + rnd.Next(3);
                float baseDist = 120f + (float)rnd.NextDouble() * 90f;
                for (int k = 0; k < chunks; k++)
                {
                    float along = (k - chunks * 0.5f) * (55f + (float)rnd.NextDouble() * 40f);
                    float outD = baseDist + (float)rnd.NextDouble() * 130f;
                    float s = 45f + (float)rnd.NextDouble() * 70f;

                    Vector3 at = c + right * (outward * outD) + fwd * along;
                    // pressed into each other on purpose — overlap is what turns five
                    // models into one continuous wall of rock
                    var mm = mesas[rnd.Next(mesas.Count)];
                    at = ClearOfRoad(at, c, right, mm, Vector3.one * s, 18f);
                    if (!ClearOfWholeLap(wp, at, mm, Vector3.one * s, 18f)) { skipped++; continue; }
                    Add(massif, mm, at, c.y, s, Vector3.one * s, rnd, 0.10f, aprons);

                    if (k == chunks / 2) treeSpots.Add((at, s));
                }
            }

            // ── 3. REVEALS in the exit view cone ───────────────────────────────────
            // §3.4: place inside a forward cone from the corner exit, 150-600 m out. This
            // is the thing that arrives as the car straightens up.
            foreach (var cn in corners)
            {
                Frame(wp, cn.exit, out Vector3 c, out Vector3 fwd, out Vector3 right);
                int n = 1 + rnd.Next(2);
                for (int k = 0; k < n; k++)
                {
                    float ahead = 220f + (float)rnd.NextDouble() * 380f;

                    // THIS PUT ROCKS ON THE ROAD. The lateral offset was a symmetric
                    // random about zero, so any reveal that rolled a small value landed
                    // dead ahead ON the racing line 220 m in front of the car. A view cone
                    // needs a HOLE in the middle: pick a side, then offset from a floor.
                    int lside = rnd.Next(2) == 0 ? -1 : 1;
                    float lateral = lside * (110f + (float)rnd.NextDouble() * ahead * 0.55f);
                    Vector3 at = c + fwd * ahead + right * lateral;

                    // tall, because a reveal has to clear whatever is between you and it
                    float s = 70f + (float)rnd.NextDouble() * 60f;
                    bool spire = rnd.Next(2) == 0;
                    Vector3 scl = spire
                        ? new Vector3(s * 0.4f, s * (2.6f + (float)rnd.NextDouble() * 2.2f), s * 0.4f)
                        : Vector3.one * s * 1.4f;
                    var rm = mesas[rnd.Next(mesas.Count)];
                    at = ClearOfRoad(at, c, right, rm, scl, 18f);
                    if (!ClearOfWholeLap(wp, at, rm, scl, 18f)) { skipped++; continue; }
                    Add(reveal, rm, at, c.y, s, scl, rnd, 0.08f, aprons);
                }
            }

            // ── 4. DUNES — the ground softener ─────────────────────────────────────
            // Flattened to 3-9% height and scattered wide. They read as swells rather than
            // as rocks, they overlap the ground plane and each other, and they are what
            // stops every rock base from being a hard line on a table.
            for (int i = 0; i < 70; i++)
            {
                int idx = rnd.Next(wp.Count);
                Frame(wp, idx, out Vector3 c, out Vector3 fwd, out Vector3 right);
                int side = rnd.Next(2) == 0 ? -1 : 1;
                float d = 70f + (float)rnd.NextDouble() * 620f;
                Vector3 at = c + right * (side * d) + fwd * (((float)rnd.NextDouble() - 0.5f) * 300f);

                // Scale is a MULTIPLIER of the mesh, not a width. 60-160 x 1.5 made dunes
                // over a kilometre across, which is what buried the road.
                float s = 12f + (float)rnd.NextDouble() * 26f;
                var scl = new Vector3(s * 1.6f, s * (0.05f + (float)rnd.NextDouble() * 0.09f), s * 1.6f);
                var dm = mesas[rnd.Next(mesas.Count)];
                at = ClearOfRoad(at, c, right, dm, scl, 18f);
                if (!ClearOfWholeLap(wp, at, dm, scl, 18f)) { skipped++; continue; }
                Add(dune, dm, at, c.y, s, scl, rnd, 0.55f);
            }

            // ── 3b. ARCHES — drive UNDER the rock instead of around it ─────────────
            // Boaz's idea, 2026-08-11: "maybe it's nicer to thread through and make a
            // TUNNEL where there's a big mass like that — it could be a fun effect."
            //
            // Better than my plan, which was to move any rock that got in the way. An arch
            // is the one piece of scenery a driver passes THROUGH, and passing through is
            // worth more than passing by.
            //
            // And it needs no mesh surgery: two flanking masses plus a wide flattened one
            // spanning above them reads as a natural arch. Three placements, no booleans,
            // no carving. Cosmetic like everything else here, so the span can never trap
            // anyone even if a car gets airborne under it.
            int arches = 0;
            foreach (var cn in corners)
            {
                // on the STRAIGHT after a corner exit, where the road is predictable and
                // an arch arrives head-on rather than sideways through a turn
                if (rnd.Next(100) >= 80) continue;    // most eligible corners get one
                int at = (cn.exit + 26) % wp.Count;
                if (Mathf.Abs(SignedTurn(wp, at, 6)) > 1.2f) continue;   // must be straight

                Frame(wp, at, out Vector3 c, out Vector3 fwd, out Vector3 right);
                float legS = 40f + (float)rnd.NextDouble() * 26f;
                var legScl = new Vector3(legS * 0.8f, legS * 1.5f, legS * 0.8f);

                var m1 = mesas[rnd.Next(mesas.Count)];
                var m2 = mesas[rnd.Next(mesas.Count)];

                // THE LEGS WERE STANDING ON THE ROAD. A fixed 46 m looked generous, but a
                // leg's real half-width here is 22-37 m, so its inner face reached the
                // tarmac and the "arch" was just two rocks in the way. Derive the spacing
                // from the leg's measured radius instead of guessing a number.
                // Road half (17.2) + the leg's own radius + 24 m of air.
                //
                // The 24 is doing real work, not padding. The whole-lap test is waived for
                // the arch's own stretch — it has to be, since you drive BETWEEN the legs —
                // and that waiver is blind to the road CURVING toward a leg inside the
                // waived window. Twenty-one triangles of leg sat on the tarmac at exactly
                // such a bend. Since nothing checks that window, the spacing itself has to
                // survive it, so it is sized for a curving road rather than a straight one.
                float legDist = 17.2f + Mathf.Max(WorldRadius(m1, legScl), WorldRadius(m2, legScl)) + 24f;
                float clear = 34f;        // headroom under the span

                // The legs still have to clear the REST of the lap — an arch beside one
                // straight can easily stand on another. Only the SPAN is allowed over the
                // road, because driving under it is the entire point.
                Vector3 legA = c + right * legDist, legB = c - right * legDist;
                // The legs keep their exemption at their OWN stretch, and that is correct:
                // you drive BETWEEN them, so of course they stand near the road there. They
                // still face the strict test against the rest of the lap, because an arch
                // beside one straight can easily stand on another.
                //
                // I removed this exemption for one run, reasoning that legs on the tarmac
                // meant the exemption was hiding a fault. It cost all four arches — the one
                // thing in this scene Boaz said was working — and the audit still showed
                // massif on the road, so the exemption was never the cause. The cause was
                // WorldRadius under-measuring: legDist is derived FROM it, so the legs were
                // placed too close and then excused for it. With the radius honest, the
                // spacing is honest and the exemption is safe.
                if (!ClearOfWholeLapExcept(wp, legA, m1, legScl, 18f, c, fwd) ||
                    !ClearOfWholeLapExcept(wp, legB, m2, legScl, 18f, c, fwd)) { skipped++; continue; }
                Add(massif, m1, legA, c.y, legS, legScl, rnd, 0.10f, aprons);
                Add(massif, m2, legB, c.y, legS, legScl, rnd, 0.10f, aprons);

                // the span: wide, flat, and sat ON TOP of the legs rather than sunk
                var span = mesas[rnd.Next(mesas.Count)];
                float spanS = legDist * 3.0f;
                var spanScl = new Vector3(spanS, spanS * 0.16f, legS * 1.5f);
                var rot = Quaternion.Euler(0f, Vector3.SignedAngle(Vector3.forward, fwd, Vector3.up), 0f);
                Vector3 spanPos = c + Vector3.up * (clear + span.bounds.size.y * spanScl.y * 0.5f);

                // THE SPAN WAS NEVER CHECKED AGAINST ANYTHING, and it is the last thing on
                // the road. Twenty triangles of massif survived a corrected radius, a wider
                // leg spacing and a rewritten leg exemption, reporting at the same position
                // to the metre each time — a fault indifferent to three changes in the rule
                // was never governed by that rule.
                //
                // "34 m of headroom" is measured from THIS CORNER's height, and this lap
                // climbs from y=40 to y=100. A span hung 34 m above a low corner can pass
                // two metres over a higher stretch of the same road a couple of hundred
                // metres away. It is a beam ~270 m long, so it reaches easily.
                //
                // Clearance is therefore vertical OR lateral, checked against every part of
                // the lap except this arch's own gate.
                float spanR = WorldRadius(span, spanScl);
                float spanBottom = spanPos.y - span.bounds.size.y * spanScl.y * 0.5f;
                bool spanOk = true;
                for (int i = 0; i < wp.Count && spanOk; i++)
                {
                    Vector3 p = wp.GetCenter(i);
                    Vector3 g = p - c; g.y = 0f;
                    if (Mathf.Abs(Vector3.Dot(g, fwd)) < 45f && g.magnitude < 90f) continue; // the gate
                    Vector3 d = p - spanPos; d.y = 0f;
                    if (d.magnitude > spanR + 18f) continue;      // nowhere near it
                    if (spanBottom - p.y < 25f) spanOk = false;    // too low over that stretch
                }
                if (!spanOk) { skipped++; continue; }

                // Same pivot cancellation as Add(): without it the beam hangs to one side of
                // the gate it is supposed to cross, which is both wrong and, at this size,
                // hundreds of metres wrong.
                Vector3 spanOff = rot * Vector3.Scale(span.bounds.center, spanScl);
                Vector3 spanFinal = new Vector3(spanPos.x - spanOff.x, spanPos.y, spanPos.z - spanOff.z);
                massif.Add(new CombineInstance
                { mesh = span, transform = Matrix4x4.TRS(spanFinal, rot, spanScl) });
                arches++;
            }

            Emit(root, "Mesas_Massif", massif, RacingPalette.AtDistance(W.Structure, W.Fog, 0.22f), false);
            Emit(root, "Mesas_Reveal", reveal, RacingPalette.AtDistance(W.Structure, W.Fog, 0.55f), true);
            Emit(root, "Ground_Dunes", dune, RacingPalette.AtDistance(W.Ground, W.Fog, 0.18f), true);
            BuildAprons(root, wp, aprons, W, rnd);

            // ── 5. TREES, clustered where something would actually grow ────────────
            int trees = ClusterTrees(root.transform, wp, treeSpots, W, rnd);

            if (!Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                    UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());

            int tris = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
                tris += mf.sharedMesh.triangles.Length / 3;
            // Print the pack's true size once, because "scale 160" meaning nothing until
            // you know the mesh width is what buried the road in the first place.
            Debug.Log($"[MESA] mesh half-width {mesas[0].bounds.extents.x:F1} m at scale 1 -> " +
                      $"a dune at scale 38x1.6 is {WorldRadius(mesas[0], Vector3.one * 38f * 1.6f) * 2f:F0} m across.");
            Debug.Log($"[MESA] PASS — read {corners.Count} corners from the lap. " +
                      $"{massif.Count} massif chunks (incl. {arches} arches to drive under) on corner " +
                      $"OUTSIDES, {reveal.Count} in exit view " +
                      $"cones, {dune.Count} dunes softening the ground, {trees} trees in " +
                      $"{treeSpots.Count} clusters. {tris:N0} tris ({100f * tris / 300000f:F0}% of budget), " +
                      $"4 draw calls. No rubble.");
        }

        // ── track reading ─────────────────────────────────────────────────────────
        private struct Corner { public int entry, mid, exit; public int turnSign; }

        /// <summary>Corners are runs where the heading keeps changing the same way. The
        /// EXIT is where it stops changing — which is the reveal point.</summary>
        private static List<Corner> FindCorners(TrackPathWaypoints wp)
        {
            var found = new List<Corner>();
            const int look = 6;
            const float cornerDeg = 2.2f;    // per sample: enough to be a turn, not noise

            int i = 0;
            while (i < wp.Count - look * 2)
            {
                float turn = SignedTurn(wp, i, look);
                if (Mathf.Abs(turn) < cornerDeg) { i++; continue; }

                int sign = turn > 0 ? 1 : -1;
                int start = i;
                while (i < wp.Count - look * 2 &&
                       Mathf.Sign(SignedTurn(wp, i, look)) == sign &&
                       Mathf.Abs(SignedTurn(wp, i, look)) >= cornerDeg * 0.55f) i++;

                if (i - start >= 3)
                    found.Add(new Corner
                    {
                        entry = start,
                        mid = (start + i) / 2,
                        exit = Mathf.Min(wp.Count - 1, i + look),
                        turnSign = sign
                    });
                i += look;
            }
            return found;
        }

        private static float SignedTurn(TrackPathWaypoints wp, int i, int look)
        {
            Vector3 a = wp.GetTangent(i); a.y = 0f;
            Vector3 b = wp.GetTangent(Mathf.Min(wp.Count - 1, i + look)); b.y = 0f;
            if (a.sqrMagnitude < 1e-4f || b.sqrMagnitude < 1e-4f) return 0f;
            return Vector3.SignedAngle(a.normalized, b.normalized, Vector3.up);
        }

        private static void Frame(TrackPathWaypoints wp, int idx,
                                  out Vector3 c, out Vector3 fwd, out Vector3 right)
        {
            idx = Mathf.Clamp(idx, 0, wp.Count - 1);
            c = wp.GetCenter(idx);
            fwd = wp.GetTangent(idx); fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            right = Vector3.Cross(Vector3.up, fwd).normalized;
        }

        // ── placement ─────────────────────────────────────────────────────────────
        /// <summary>Half-width of this mesh once scaled, in METRES. Everything that has
        /// gone wrong with placement today came from confusing the scale NUMBER with a
        /// size: a dune at "scale 160" is 160 times the mesh's own width, which for this
        /// pack is well over a kilometre.</summary>
        /// THE CORNER, not the edge. Every clearance test in this file compares a distance
        /// against this number, and it used to return max(halfX, halfZ) — the longest SIDE
        /// of the footprint box. But Add() spins each rock randomly about Y, and a rotated
        /// box does not present its side to the road, it presents its CORNER, which is up
        /// to sqrt(2) further out.
        ///
        /// That is why widening the margin from 10 m to 14 m changed nothing and the audit
        /// reported the identical 15 triangles in the identical place: the shortfall is not
        /// a few metres of verge, it scales with the rock. A 120 m dune was under-measured
        /// by about 25 m, so no plausible margin would ever have covered it.
        ///
        /// The circumscribed radius is rotation-proof by construction: no rotation about Y
        /// can put any part of the footprint outside it.
        private static float WorldRadius(Mesh mesh, Vector3 scl)
        {
            float ex = mesh.bounds.extents.x * Mathf.Abs(scl.x);
            float ez = mesh.bounds.extents.z * Mathf.Abs(scl.z);

            // THE PIVOT IS NOT THE CENTRE. This is the fault that survived four separate
            // fixes and reported at the same coordinate every time, which is exactly what a
            // wrong CONSTANT looks like as opposed to a wrong rule.
            //
            // Every mesh in this pack has its body offset from its pivot — measured at these
            // scales: 25, 35, 37, 45, 73 metres, all in Z. So `at` is not where the rock is.
            // Add() then spins it randomly about Y, which swings that offset in any
            // direction, including straight at the road. A rock placed 147 m out with a
            // 77 m radius and a 73 m offset reaches 150 m: onto the tarmac, while every
            // clearance test in this file cheerfully computed 77 and passed it.
            //
            // No margin could ever have covered this — the shortfall is the size of the
            // rock, not the size of the verge — which is why widening from 10 m to 14 m,
            // then 24 m, moved nothing.
            //
            // It is CANCELLED at placement rather than added here. Adding it worked — every
            // rock left the road — but it also inflated every distance by up to 70 m, which
            // pushed the arch legs so far apart that no arch could be built at all, and the
            // arch is the one thing in this scene Boaz has said works. Compensating the
            // offset in Add() instead means `at` is where the rock's BODY lands, so this
            // radius is honest AND every distance in the file means what it says.
            return Mathf.Sqrt(ex * ex + ez * ez);
        }

        private static void Add(List<CombineInstance> into, Mesh mesh, Vector3 at, float groundY,
                                float s, Vector3 scl, System.Random rnd, float sinkFrac,
                                List<(Vector3 at, float radius, float groundY)> aprons = null)
        {
            float h = mesh.bounds.size.y * scl.y;
            at.y = groundY - h * sinkFrac;

            var rot = Quaternion.Euler(((float)rnd.NextDouble() - 0.5f) * 3f,
                                       (float)rnd.NextDouble() * 360f,
                                       ((float)rnd.NextDouble() - 0.5f) * 3f);

            // CANCEL THE PIVOT OFFSET. Every mesh in this pack has its body well to one side
            // of its pivot — 25 to 73 metres at the scales used here, all in Z — so a rock
            // placed at `at` is not AT `at`. The random spin above then swings that offset
            // in any direction, road included. That is what kept rock on the tarmac through
            // four failed fixes, each of which adjusted a RULE when the problem was that the
            // POSITION was a lie.
            //
            // Shifting the placement back by the rotated offset makes `at` mean what this
            // whole file already assumes it means: where the rock actually is. Horizontal
            // only — Y comes from the ground above, and moving it would lift or bury rocks.
            Vector3 off = rot * Vector3.Scale(mesh.bounds.center, scl);
            at.x -= off.x; at.z -= off.z;

            // The apron belongs at the BODY, which is now exactly `at`.
            aprons?.Add((new Vector3(at.x, groundY, at.z), WorldRadius(mesh, scl), groundY));
            into.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(at, rot, scl) });
        }

        /// <summary>
        /// Push a placement outward until its actual EDGE clears the road.
        ///
        /// This is the fix for "the whole track is full of objects and sand, it can't be
        /// driven". Every previous clearance rule compared the road to the rock's CENTRE
        /// and to its scale factor, so a huge flat dune nominally 70 m away still had its
        /// rim hundreds of metres over the tarmac. Measure the real half-width and move
        /// the centre out by that much.
        /// </summary>
        private static Vector3 ClearOfRoad(Vector3 at, Vector3 roadPoint, Vector3 right,
                                           Mesh mesh, Vector3 scl, float roadHalf)
        {
            Vector3 offset = at - roadPoint; offset.y = 0f;
            float lateral = Vector3.Dot(offset, right);
            int side = lateral >= 0f ? 1 : -1;
            float need = roadHalf + WorldRadius(mesh, scl) + 16f;   // verge
            if (Mathf.Abs(lateral) >= need) return at;
            return at + right * (side * (need - Mathf.Abs(lateral)));
        }

        /// <summary>
        /// Does this placement clear the ENTIRE lap?
        ///
        /// THIS is why rocks kept appearing on the road after every clearance fix. The old
        /// check measured distance from the ONE waypoint a rock was placed relative to —
        /// but the track is a closed loop that folds back on itself, so a rock pushed 300 m
        /// off the outside of corner 5 lands squarely on the straight of corner 12, and the
        /// check that placed it never looks there.
        ///
        /// Rejecting rather than nudging is deliberate: nudging away from one part of the
        /// track can only move a rock toward another. A failed placement is simply skipped,
        /// which costs a rock and guarantees a clear road.
        /// </summary>
        /// <summary>As ClearOfWholeLap, but tolerant near ONE waypoint — the arch's own
        /// crossing point, where a leg is meant to stand close on purpose.</summary>
        private static bool ClearOfWholeLapExcept(TrackPathWaypoints wp, Vector3 at,
                                                  Mesh mesh, Vector3 scl, float roadHalf,
                                                  Vector3 gateCentre, Vector3 gateFwd)
        {
            // THE EXEMPTION IS GEOMETRIC, NOT BY INDEX.
            //
            // It used to skip the ~14 waypoint samples either side of the arch, and that is
            // the wrong shape of hole. Sample count is not distance: through a tight bend
            // fourteen samples cover a lot of curve, and the road can swing back toward a
            // leg while still inside the waived window. Twenty triangles of leg sat on the
            // tarmac at exactly such a bend, and pushing the legs 10 m further apart simply
            // moved the intrusion 10 m — which is the signature of a blind spot rather than
            // a distance that is merely too small.
            //
            // What an arch actually needs excused is its own GATE: the short stretch of road
            // running between the legs. So exempt by position along the arch's axis. Road
            // that has curved away and come back is outside that band and gets checked, as
            // it should be.
            const float GateHalfLength = 45f;
            float need = roadHalf + WorldRadius(mesh, scl) + 14f;
            float need2 = need * need;
            for (int i = 0; i < wp.Count; i++)
            {
                Vector3 p = wp.GetCenter(i);
                Vector3 g = p - gateCentre; g.y = 0f;
                if (Mathf.Abs(Vector3.Dot(g, gateFwd)) < GateHalfLength &&
                    g.magnitude < GateHalfLength * 2f) continue;    // this is the gate itself
                Vector3 d = p - at; d.y = 0f;
                if (d.sqrMagnitude < need2) return false;
            }
            return true;
        }

        private static bool ClearOfWholeLap(TrackPathWaypoints wp, Vector3 at,
                                            Mesh mesh, Vector3 scl, float roadHalf)
        {
            float need = roadHalf + WorldRadius(mesh, scl) + 14f;
            float need2 = need * need;
            for (int i = 0; i < wp.Count; i++)
            {
                Vector3 d = wp.GetCenter(i) - at; d.y = 0f;
                if (d.sqrMagnitude < need2) return false;
            }
            return true;
        }

        /// <summary>
        /// A sand fan at the foot of every rock. Boaz: "we have to make a more natural
        /// connection between the ground and the rocks."
        ///
        /// The rocks read as pasted on because a hard straight line is where they meet a
        /// flat plane, and nothing in nature meets the ground like that. In Wadi Rum the
        /// junction is never visible at all: wind piles sand against the windward foot and
        /// scree collects on the lee, so the rock appears to RISE OUT of the ground rather
        /// than stand on it. That is the effect, and it is also literally the geology.
        ///
        /// So each rock gets a low collar: highest where it touches the stone, falling to
        /// nothing a rock-radius out. The outer edge is deliberately irregular — a perfect
        /// circle would read as a manufactured pad and be worse than the hard line it
        /// replaces. It is not rubble; Boaz ruled rubble out and was right, because loose
        /// debris adds clutter at the exact scale the eye is trying to read speed at. This
        /// adds no silhouette at all, only a soft base.
        ///
        /// One merged mesh, so the whole set costs a single draw call.
        /// </summary>
        /// <summary>How far along <paramref name="dir"/> the apron may reach before it
        /// touches tarmac. Returns <paramref name="want"/> when the road is nowhere near,
        /// which is the overwhelming majority of vertices.</summary>
        private static float PullBackToClearRoad(Vector3[] lap, Vector3 at, Vector3 dir, float want)
        {
            const float Reach = 17.2f + 3f;     // road half + kerb + a little air
            float allowed = want;
            for (int i = 0; i < lap.Length; i++)
            {
                Vector3 d = lap[i] - at; d.y = 0f;
                float along = Vector3.Dot(d, dir);
                if (along <= 0f || along > want + Reach) continue;   // behind us, or too far
                float perp = (d - dir * along).magnitude;
                if (perp >= Reach) continue;                          // this dir misses the road
                // The road is ahead along this spoke: stop short of it.
                allowed = Mathf.Min(allowed, along - Mathf.Sqrt(Reach * Reach - perp * perp));
            }
            return Mathf.Max(0f, allowed);
        }

        private static void BuildAprons(GameObject root, TrackPathWaypoints wp,
                                        List<(Vector3 at, float radius, float groundY)> spots,
                                        RacingPalette.World W, System.Random rnd)
        {
            if (spots.Count == 0) return;
            const int Seg = 14;                 // enough to read as round, cheap enough to ignore

            var lap = new Vector3[wp.Count];
            for (int i = 0; i < lap.Length; i++) lap[i] = wp.GetCenter(i);

            var verts = new List<Vector3>();
            var tris = new List<int>();

            foreach (var (at, radius, groundY) in spots)
            {
                // Sand climbs a fraction of the rock, capped so a huge massif does not get
                // a hill: this is a collar, not a foothill.
                float pile = Mathf.Min(radius * 0.13f, 7f);
                float outer = radius * 1.75f;
                int baseIdx = verts.Count;

                verts.Add(new Vector3(at.x, groundY + pile * 0.55f, at.z));   // centre cap
                for (int i = 0; i < Seg; i++)
                {
                    float a = i / (float)Seg * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    // inner ring, banked up against the stone — clamped for the road as well
                    // as the outer ring, because seven triangles of apron were still
                    // reaching the tarmac when only the outer ring was checked.
                    verts.Add(at + dir * PullBackToClearRoad(lap, at, dir, radius * 0.92f)
                              + Vector3.up * pile);
                    // outer ring, irregular so the fan never reads as a disc
                    float wobble = 0.62f + (float)rnd.NextDouble() * 0.76f;
                    // ...but never onto the road. The clearance test upstream guarantees the
                    // ROCK is clear; the apron then flares 1.75x further out, so a rock that
                    // legitimately cleared could still throw sand across the tarmac — which
                    // is exactly what the audit caught, 19 triangles, the moment aprons
                    // existed. Shortening this one radius is the whole fix: it costs a
                    // slightly narrower fan on the road side, where nobody can see it,
                    // rather than a rock moved out of a composition that works.
                    verts.Add(at + dir * PullBackToClearRoad(lap, at, dir, outer * wobble));
                }

                for (int i = 0; i < Seg; i++)
                {
                    int i0 = baseIdx + 1 + i * 2, o0 = i0 + 1;
                    int next = (i + 1) % Seg;
                    int i1 = baseIdx + 1 + next * 2, o1 = i1 + 1;

                    tris.Add(baseIdx); tris.Add(i1); tris.Add(i0);      // cap
                    tris.Add(i0); tris.Add(i1); tris.Add(o1);           // skirt
                    tris.Add(i0); tris.Add(o1); tris.Add(o0);
                }
            }

            var mesh = new Mesh { name = "Rock_Aprons",
                                  indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            var go = new GameObject("Rock_Aprons");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // Between ground and rock, nearer the ground: the apron IS ground, just piled.
            // Reading as a third colour would draw a ring round every rock and defeat it.
            mr.sharedMaterial = Rock("MAT_Rock_Aprons",
                Color.Lerp(RacingPalette.AtDistance(W.Ground, W.Fog, 0.18f),
                           RacingPalette.AtDistance(W.Structure, W.Fog, 0.22f), 0.26f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Debug.Log($"[MESA] {spots.Count} sand apron(s), {tris.Count / 3} tris, 1 draw call.");
        }

        private static void Emit(GameObject root, string name, List<CombineInstance> parts,
                                 Color col, bool noShadow)
        {
            if (parts.Count == 0) return;
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Rock("MAT_" + name, col);
            if (noShadow) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// Trees in the LEE of a massif, not sprinkled. Desert vegetation grows where
        /// something shelters it and water collects, so a clump at the foot of a rock is
        /// both true and useful: it gives the rock a scale reference, and a small dark
        /// shape against a large pale one is a composition rather than clutter.
        /// </summary>
        private static int ClusterTrees(Transform root, TrackPathWaypoints wp,
                                        List<(Vector3 pos, float size)> spots,
                                        RacingPalette.World W, System.Random rnd)
        {
            var src = GameObject.Find("Track_DriftTest");
            Mesh treeMesh = null;
            if (src != null)
                foreach (var mf in src.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.name.StartsWith("Scenery_Tree")) { treeMesh = mf.sharedMesh; break; }
            if (treeMesh == null) return 0;

            var parts = new List<CombineInstance>();
            foreach (var (pos, size) in spots)
            {
                int n = 4 + rnd.Next(5);
                float ang0 = (float)rnd.NextDouble() * Mathf.PI * 2f;
                for (int k = 0; k < n; k++)
                {
                    // a tight arc hugging one flank, never a ring around the base
                    float a = ang0 + ((float)rnd.NextDouble() - 0.5f) * 1.1f;
                    float r = size * (0.55f + (float)rnd.NextDouble() * 0.5f);
                    var p = pos + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    float ts = 6f + (float)rnd.NextDouble() * 9f;
                    // trees had NO road check at all — they inherited a massif's position
                    // and then wandered up to 1.05x its radius, which is easily onto tarmac
                    if (!ClearOfWholeLap(wp, p, treeMesh, Vector3.one * ts, 18f)) continue;
                    parts.Add(new CombineInstance
                    {
                        mesh = treeMesh,
                        transform = Matrix4x4.TRS(p,
                            Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f),
                            new Vector3(ts, ts * (0.9f + (float)rnd.NextDouble() * 0.5f), ts))
                    });
                }
            }
            if (parts.Count == 0) return 0;

            var mesh = new Mesh { name = "Trees_Clustered", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            var go = new GameObject("Trees_Clustered");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            // dark and desaturated: a green tree would be the loudest thing in a dusty
            // rose frame, and these are meant to read as silhouette, not as foliage
            go.AddComponent<MeshRenderer>().sharedMaterial =
                Rock("MAT_TreesClustered", Color.Lerp(W.Structure, RacingPalette.PlumCarbon, 0.45f));
            return parts.Count;
        }

        private static List<Mesh> Load(string prefix, int count)
        {
            var list = new List<Mesh>();
            for (int i = 1; i <= count; i++)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{PackDir}/{prefix}{i}.prefab");
                var mf = go != null ? go.GetComponentInChildren<MeshFilter>() : null;
                if (mf != null && mf.sharedMesh != null) list.Add(mf.sharedMesh);
            }
            return list;
        }

        private static Material Rock(string name, Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", 0.03f);
            m.SetFloat("_Metallic", 0f);
            return m;
        }
    }
}
