using UnityEditor;
using UnityEngine;
using RacingProject.Track;
using RacingProject.Environment;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// ===== TRACK DRESSING RULES — every track build MUST apply all of these =====
    /// 1. Checkered START/FINISH strip painted across the road at the start line.
    /// 2. Start gantry above the line: pillars OUTSIDE the fence, beam clear above the cars,
    ///    and the big 3-lamp start light rig facing the grid (synced to the countdown HUD).
    /// 3. Marshal (judging) post at EVERY intermediate checkpoint fraction (25/50/75%),
    ///    placed beyond the fence line on the right of the travel direction.
    /// 4. One broadcast helicopter orbiting the circuit — scenery only, it NEVER takes
    ///    over the camera (player view stays uninterrupted for the whole race).
    /// Deviating from these rules requires updating this file — builders never improvise.
    /// </summary>
    public static class TrackDressingKit
    {
        public const float GantryBeamHeight = 7f;      // clear above any car/camera
        public const float GantryPillarMargin = 1.4f;  // beyond the fence offset
        public const float MarshalPostOffset = 6f;     // beyond the fence offset
        public const float HeliHeight = 38f;
        public const float HeliRadiusPadding = 55f;
        public const float HeliOrbitDegPerSec = 7f;
        public const float HeliScale = 1.75f; // Boaz: "hover above and be big at the frame"

        public static void BuildAll(Transform trackRoot, SkillCircuitSpline.Sample[] samples)
        {
            if (trackRoot == null || samples == null || samples.Length < 8) return;
            BuildStartFinishLine(trackRoot, samples[0]);
            BuildStartGantry(trackRoot, samples[0]);
            BuildGiantStartFlags(trackRoot, samples[0]);
            BuildMarshalPosts(trackRoot, samples);
            BuildBroadcastHeli(trackRoot, samples);
        }

        /// <summary>Two MONUMENTAL cloth flags flanking the start line — visible from anywhere.</summary>
        private static void BuildGiantStartFlags(Transform parent, SkillCircuitSpline.Sample s)
        {
            // Baked cloth frames (same set the fence flags use).
            var assets = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Models/RQ_FlagFrames.fbx");
            var frames = new System.Collections.Generic.List<Mesh>();
            foreach (var a in assets)
                if (a is Mesh m) frames.Add(m);
            if (frames.Count == 0) return;
            frames.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var poleMat = Lit(new Color(0.8f, 0.82f, 0.86f), 0.5f);
            var redMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { color = new Color(0.85f, 0.1f, 0.09f) };
            var whiteMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { color = new Color(0.92f, 0.92f, 0.9f) };

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 basePos = s.Center + s.Right * (side * (CleanStadiumTrackKit.FenceOffset + 4f));

                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = side < 0 ? "StartFlagPole_L" : "StartFlagPole_R";
                Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.transform.SetParent(parent, false);
                pole.transform.localPosition = basePos + Vector3.up * 8f;
                pole.transform.localScale = new Vector3(0.45f, 8f, 0.45f); // 16m mast
                pole.GetComponent<MeshRenderer>().sharedMaterial = poleMat;

                var flag = new GameObject(side < 0 ? "StartFlag_L" : "StartFlag_R");
                flag.transform.SetParent(parent, false);
                flag.transform.localPosition = basePos + Vector3.up * 14.6f;
                // Face along the track so the cloth billows down the main straight.
                flag.transform.localRotation = Quaternion.LookRotation(
                    side < 0 ? s.Right : -s.Right, Vector3.up);
                flag.transform.localScale = Vector3.one * 6.5f; // MONUMENTAL
                var waving = flag.AddComponent<RacingProject.Environment.WavingFlag>();
                waving.Configure(frames.ToArray(), side * 2.1f);
                flag.GetComponent<MeshRenderer>().sharedMaterial = side < 0 ? redMat : whiteMat;
            }
        }

        // ---------- Rule 1: checkered start/finish strip ----------

        private static void BuildStartFinishLine(Transform parent, SkillCircuitSpline.Sample s)
        {
            var root = new GameObject("StartFinishLine");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = s.Center + Vector3.up * (CleanStadiumTrackKit.RoadLift + 0.015f);
            root.transform.localRotation = Quaternion.LookRotation(s.Tangent, Vector3.up);

            var black = Lit(new Color(0.06f, 0.06f, 0.07f), 0.4f);
            var white = Lit(new Color(0.95f, 0.95f, 0.95f), 0.4f);

            const int cols = 10;
            const int rows = 2;
            const float rowLen = 1.1f;
            float cell = CleanStadiumTrackKit.RoadWidth / cols;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    quad.name = $"Check_{r}_{c}";
                    quad.transform.SetParent(root.transform, false);
                    quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    quad.transform.localPosition = new Vector3(
                        -CleanStadiumTrackKit.RoadHalf + cell * (c + 0.5f),
                        0f,
                        (r - (rows - 1) * 0.5f) * rowLen);
                    quad.transform.localScale = new Vector3(cell, rowLen, 1f);
                    quad.GetComponent<MeshRenderer>().sharedMaterial = (r + c) % 2 == 0 ? black : white;
                    Object.DestroyImmediate(quad.GetComponent<Collider>());
                }
            }
        }

        // ---------- Rule 2: start gantry + big light rig ----------

        private static void BuildStartGantry(Transform parent, SkillCircuitSpline.Sample s)
        {
            var root = new GameObject("StartGantry");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = s.Center;
            root.transform.localRotation = Quaternion.LookRotation(s.Tangent, Vector3.up);

            float pillarX = CleanStadiumTrackKit.FenceOffset + GantryPillarMargin;
            var pillarMat = Lit(new Color(0.85f, 0.87f, 0.9f), 0.5f);
            var beamMat = Lit(new Color(0.15f, 0.17f, 0.2f), 0.5f);
            var boardMat = Lit(new Color(0.92f, 0.2f, 0.18f), 0.3f);

            for (int side = -1; side <= 1; side += 2)
            {
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = side < 0 ? "Pillar_L" : "Pillar_R";
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.localPosition = new Vector3(side * pillarX, GantryBeamHeight * 0.5f, 0f);
                pillar.transform.localScale = new Vector3(0.7f, GantryBeamHeight, 0.7f);
                pillar.GetComponent<MeshRenderer>().sharedMaterial = pillarMat;
                Object.DestroyImmediate(pillar.GetComponent<Collider>());
            }

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "Beam";
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, GantryBeamHeight + 0.35f, 0f);
            beam.transform.localScale = new Vector3(pillarX * 2f + 0.7f, 0.7f, 0.9f);
            beam.GetComponent<MeshRenderer>().sharedMaterial = beamMat;
            Object.DestroyImmediate(beam.GetComponent<Collider>());

            // Red identity board over the road (the "START / FINISH" banner body).
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board";
            board.transform.SetParent(root.transform, false);
            board.transform.localPosition = new Vector3(0f, GantryBeamHeight - 0.75f, 0f);
            board.transform.localScale = new Vector3(10f, 0.8f, 0.25f);
            board.GetComponent<MeshRenderer>().sharedMaterial = boardMat;
            Object.DestroyImmediate(board.GetComponent<Collider>());

            // The big light housing — faces the grid (cars approach from -Z of the gantry).
            var housing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            housing.name = "StartLights";
            housing.transform.SetParent(root.transform, false);
            housing.transform.localPosition = new Vector3(0f, GantryBeamHeight - 1.9f, 0f);
            housing.transform.localScale = new Vector3(3.4f, 1.3f, 0.5f);
            housing.GetComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.05f, 0.05f, 0.06f), 0.6f);
            Object.DestroyImmediate(housing.GetComponent<Collider>());

            var lampMat = Lit(new Color(0.09f, 0.06f, 0.06f), 0.7f);
            for (int i = 0; i < 3; i++)
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lamp.name = $"Lamp_{i}";
                lamp.transform.SetParent(housing.transform, false);
                // Local space of the scaled housing: spread on X, poke out toward the grid (-Z).
                lamp.transform.localPosition = new Vector3(-0.28f + i * 0.28f, 0f, -0.55f);
                lamp.transform.localScale = new Vector3(0.22f, 0.6f, 1f);
                lamp.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
            }

            housing.AddComponent<StartLightRig>();
        }

        // ---------- Rule 3: marshal posts at every intermediate checkpoint ----------

        private static void BuildMarshalPosts(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            float lap = samples[samples.Length - 1].Distance;
            int[] fracs = { 25, 50, 75 }; // matches the intermediate checkpoints

            for (int k = 0; k < fracs.Length; k++)
            {
                float target = lap * (fracs[k] / 100f);
                var s = samples[0];
                for (int j = 0; j < samples.Length; j++)
                {
                    if (samples[j].Distance >= target) { s = samples[j]; break; }
                }

                var root = new GameObject($"MarshalPost_{fracs[k]}");
                root.transform.SetParent(parent, false);
                float lateral = CleanStadiumTrackKit.FenceOffset + MarshalPostOffset;
                root.transform.localPosition = s.Center + s.Right * lateral;
                root.transform.localRotation = Quaternion.LookRotation(-s.Right, Vector3.up); // faces the track

                var baseMat = Lit(new Color(0.9f, 0.9f, 0.92f), 0.3f);
                var cabinMat = Lit(new Color(1f, 0.55f, 0.15f), 0.3f);

                var legs = GameObject.CreatePrimitive(PrimitiveType.Cube);
                legs.name = "Tower";
                legs.transform.SetParent(root.transform, false);
                legs.transform.localPosition = new Vector3(0f, 2f, 0f);
                legs.transform.localScale = new Vector3(1.5f, 4f, 1.5f);
                legs.GetComponent<MeshRenderer>().sharedMaterial = baseMat;
                Object.DestroyImmediate(legs.GetComponent<Collider>());

                var cabin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cabin.name = "Cabin";
                cabin.transform.SetParent(root.transform, false);
                cabin.transform.localPosition = new Vector3(0f, 4.7f, 0f);
                cabin.transform.localScale = new Vector3(2.3f, 1.5f, 2.3f);
                cabin.GetComponent<MeshRenderer>().sharedMaterial = cabinMat;
                Object.DestroyImmediate(cabin.GetComponent<Collider>());

                var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.name = "Roof";
                roof.transform.SetParent(root.transform, false);
                roof.transform.localPosition = new Vector3(0f, 5.55f, 0f);
                roof.transform.localScale = new Vector3(2.7f, 0.18f, 2.7f);
                roof.GetComponent<MeshRenderer>().sharedMaterial = baseMat;
                Object.DestroyImmediate(roof.GetComponent<Collider>());
            }
        }

        // ---------- Rule 4: broadcast helicopter with POV cuts ----------

        private static void BuildBroadcastHeli(Transform parent, SkillCircuitSpline.Sample[] samples)
        {
            float halfX = 0f, halfZ = 0f;
            foreach (var s in samples)
            {
                halfX = Mathf.Max(halfX, Mathf.Abs(s.Center.x));
                halfZ = Mathf.Max(halfZ, Mathf.Abs(s.Center.z));
            }
            float orbitRadius = Mathf.Max(halfX, halfZ) + HeliRadiusPadding;

            var heli = new GameObject("BroadcastHeli");
            heli.transform.SetParent(parent, false);
            heli.transform.localPosition = new Vector3(orbitRadius, HeliHeight, 0f);
            // BIGGER, MORE IMPOSING (Boaz: "hover above and be big at the frame"): scaling
            // the parent scales body/tail/rotor/skids/searchlight/beacon proportionally —
            // one number instead of re-tuning every part.
            heli.transform.localScale = Vector3.one * HeliScale;

            var bodyMat = Lit(new Color(0.95f, 0.95f, 0.97f), 0.6f);
            var accentMat = Lit(new Color(0.92f, 0.2f, 0.18f), 0.5f);
            var darkMat = Lit(new Color(0.12f, 0.13f, 0.15f), 0.5f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(heli.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(1.4f, 1.6f, 1.3f);
            body.GetComponent<MeshRenderer>().sharedMaterial = bodyMat;
            Object.DestroyImmediate(body.GetComponent<Collider>());

            var tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tail.name = "Tail";
            tail.transform.SetParent(heli.transform, false);
            tail.transform.localPosition = new Vector3(0f, 0.25f, -3.1f);
            tail.transform.localScale = new Vector3(0.28f, 0.28f, 3.4f);
            tail.GetComponent<MeshRenderer>().sharedMaterial = accentMat;
            Object.DestroyImmediate(tail.GetComponent<Collider>());

            var rotor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rotor.name = "Rotor";
            rotor.transform.SetParent(heli.transform, false);
            rotor.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            rotor.transform.localScale = new Vector3(5.2f, 0.04f, 0.5f);
            rotor.GetComponent<MeshRenderer>().sharedMaterial = darkMat;
            Object.DestroyImmediate(rotor.GetComponent<Collider>());

            for (int side = -1; side <= 1; side += 2)
            {
                var skid = GameObject.CreatePrimitive(PrimitiveType.Cube);
                skid.name = side < 0 ? "Skid_L" : "Skid_R";
                skid.transform.SetParent(heli.transform, false);
                skid.transform.localPosition = new Vector3(side * 0.75f, -1.05f, 0.2f);
                skid.transform.localScale = new Vector3(0.12f, 0.12f, 2.6f);
                skid.GetComponent<MeshRenderer>().sharedMaterial = darkMat;
                Object.DestroyImmediate(skid.GetComponent<Collider>());
            }

            // POLICE-CHASE SEARCHLIGHT (Boaz: "make it look like a police chase to enlarge
            // the wow effect") — a real spotlight aimed straight down plus a visible glowing
            // beam mesh (there's no volumetric fog set up, so the light alone wouldn't show
            // a visible cone). No shadows: this is one background light on mobile, not worth
            // the shadow-map cost.
            var searchlight = new GameObject("Searchlight");
            searchlight.transform.SetParent(heli.transform, false);
            searchlight.transform.localPosition = new Vector3(0f, -1.1f, 0.6f);
            searchlight.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // aim straight down
            var spot = searchlight.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 32f;
            spot.range = 65f;
            spot.intensity = 7f;
            spot.color = new Color(1f, 0.96f, 0.85f);
            spot.shadows = LightShadows.None;

            const float beamLen = 34f, beamRadius = 3.2f;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "SearchBeam";
            beam.transform.SetParent(heli.transform, false);
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            // cylinder's natural long axis is local Y — hangs straight down from the belly
            // with no rotation needed, half its length below the searchlight anchor.
            beam.transform.localPosition = new Vector3(0f, -1.1f - beamLen * 0.5f, 0.6f);
            beam.transform.localScale = new Vector3(beamRadius, beamLen * 0.5f, beamRadius);
            var beamMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { color = new Color(1f, 0.95f, 0.8f, 0.16f) };
            beamMat.SetFloat("_Surface", 1f); // transparent
            beamMat.SetFloat("_Blend", 2f);   // additive — glows instead of darkening
            beamMat.renderQueue = 3000;
            beam.GetComponent<MeshRenderer>().sharedMaterial = beamMat;

            // PULSING BEACON — small red strobe on top of the fuselage, the classic
            // "police chase" tell. Pulsed per-frame in BroadcastHelicopter.Update().
            var beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            beacon.name = "Beacon";
            beacon.transform.SetParent(heli.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 1.0f, 0.15f);
            beacon.transform.localScale = Vector3.one * 0.22f;
            Object.DestroyImmediate(beacon.GetComponent<Collider>());
            var beaconMat = Lit(new Color(0.9f, 0.08f, 0.08f), 0.4f);
            beaconMat.EnableKeyword("_EMISSION");
            beaconMat.SetColor("_EmissionColor", new Color(0.9f, 0.08f, 0.08f) * 2f);
            beacon.GetComponent<MeshRenderer>().sharedMaterial = beaconMat;

            var flyer = heli.AddComponent<BroadcastHelicopter>();
            flyer.Configure(orbitRadius, HeliHeight, HeliOrbitDegPerSec);
        }

        private static Material Lit(Color c, float smooth = 0.35f)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            mat.SetFloat("_Smoothness", smooth);
            return mat;
        }
    }
}
