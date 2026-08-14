using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Cute-racer body kit v1, layered ON TOP of the existing body cube (which the suspension
    /// and driver-bobble visuals animate — we never replace it, only decorate it).
    /// All parts live under one "StyleKit" child, so re-running is idempotent.
    /// Positions are in body-cube space (unit cube −0.5..0.5); sizes are in world meters and
    /// compensated for the body's non-uniform scale (2 × 1 × 4).
    /// </summary>
    public static class CarBodyStylist
    {
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/13 · Restyle Player Car (Cute v1)", priority = 41)]
        public static void Restyle()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                Debug.LogError("[STYLE] No player car in scene.");
                return;
            }

            var visual = car.GetComponent<VehicleSuspensionVisual>();
            Transform body = null;
            if (visual != null)
            {
                var so = new SerializedObject(visual);
                body = so.FindProperty("_body")?.objectReferenceValue as Transform;
            }
            if (body == null)
            {
                Debug.LogError("[STYLE] Car body transform not found (VehicleSuspensionVisual._body).");
                return;
            }

            // Idempotent: clear previous kit.
            var old = body.Find("StyleKit");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // Base coat — vivid arcade red on the existing cube.
            var bodyRenderer = body.GetComponent<MeshRenderer>();
            if (bodyRenderer != null)
                bodyRenderer.sharedMaterial = Lit(new Color(0.88f, 0.16f, 0.14f), 0.55f);

            var kit = new GameObject("StyleKit").transform;
            kit.SetParent(body, false);
            Vector3 bodyScale = body.localScale; // (2, 1, 4) — divide world sizes by this

            var white = Lit(new Color(0.96f, 0.96f, 0.94f), 0.5f);
            var glass = Lit(new Color(0.14f, 0.2f, 0.28f), 0.85f);
            var dark = Lit(new Color(0.1f, 0.1f, 0.12f), 0.4f);

            // Racing stripe down the middle of the hood and roofline.
            Part(kit, bodyScale, "Stripe", PrimitiveType.Cube,
                new Vector3(0f, 0.52f, 0.05f), new Vector3(0.55f, 0.05f, 3.4f), white);

            // Tilted windshield ahead of the driver (open-cockpit cute-kart look).
            var shield = Part(kit, bodyScale, "Windshield", PrimitiveType.Cube,
                new Vector3(0f, 0.66f, 0.2f), new Vector3(1.35f, 0.5f, 0.07f), glass);
            shield.localRotation = Quaternion.Euler(-18f, 0f, 0f);

            // Rear wing on two posts.
            Part(kit, bodyScale, "WingPost_L", PrimitiveType.Cube,
                new Vector3(-0.3f, 0.62f, -0.45f), new Vector3(0.09f, 0.34f, 0.09f), dark);
            Part(kit, bodyScale, "WingPost_R", PrimitiveType.Cube,
                new Vector3(0.3f, 0.62f, -0.45f), new Vector3(0.09f, 0.34f, 0.09f), dark);
            var wing = Part(kit, bodyScale, "Wing", PrimitiveType.Cube,
                new Vector3(0f, 0.78f, -0.46f), new Vector3(1.9f, 0.08f, 0.45f), white);
            wing.localRotation = Quaternion.Euler(-8f, 0f, 0f);

            // Headlights — warm emissive spheres (bloom makes them glow).
            var headlight = Emissive(new Color(1f, 0.93f, 0.7f), 1.9f);
            Part(kit, bodyScale, "Headlight_L", PrimitiveType.Sphere,
                new Vector3(-0.3f, 0.18f, 0.5f), new Vector3(0.3f, 0.24f, 0.14f), headlight);
            Part(kit, bodyScale, "Headlight_R", PrimitiveType.Sphere,
                new Vector3(0.3f, 0.18f, 0.5f), new Vector3(0.3f, 0.24f, 0.14f), headlight);

            // Taillights — emissive red bars.
            var tail = Emissive(new Color(1f, 0.16f, 0.1f), 1.6f);
            Part(kit, bodyScale, "Taillight_L", PrimitiveType.Cube,
                new Vector3(-0.3f, 0.2f, -0.505f), new Vector3(0.28f, 0.12f, 0.06f), tail);
            Part(kit, bodyScale, "Taillight_R", PrimitiveType.Cube,
                new Vector3(0.3f, 0.2f, -0.505f), new Vector3(0.28f, 0.12f, 0.06f), tail);

            // Front bumper lip + side skirts.
            Part(kit, bodyScale, "BumperLip", PrimitiveType.Cube,
                new Vector3(0f, -0.28f, 0.51f), new Vector3(1.9f, 0.18f, 0.14f), dark);
            Part(kit, bodyScale, "Skirt_L", PrimitiveType.Cube,
                new Vector3(-0.505f, -0.22f, 0f), new Vector3(0.07f, 0.22f, 3f), dark);
            Part(kit, bodyScale, "Skirt_R", PrimitiveType.Cube,
                new Vector3(0.505f, -0.22f, 0f), new Vector3(0.07f, 0.22f, 3f), dark);

            EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log("[STYLE] Cute body kit v1 applied — stripe, windshield, wing, lights, skirts.");
        }

        private const string BlenderBodyPath = "Assets/_Project/Art/Models/RQ_CarBody.fbx";

        /// <summary>
        /// Swap the body cube for the Blender-sculpted neon racer. The mesh is real-size, so the
        /// body transform drops its (2,1,4) stretch; suspension/driver animation keep working
        /// because we only touch the mesh + materials, never the transform hierarchy.
        /// Submesh order matches the Blender material slots:
        /// 0 pink body, 1 glass, 2 white, 3 dark trim, 4 headlights, 5 taillights.
        /// </summary>
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/15 · Apply Blender Car Body (Neon)", priority = 43)]
        public static void ApplyBlenderBody()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                Debug.LogError("[STYLE] No player car in scene.");
                return;
            }

            var visual = car.GetComponent<VehicleSuspensionVisual>();
            Transform body = null;
            if (visual != null)
            {
                var so = new SerializedObject(visual);
                body = so.FindProperty("_body")?.objectReferenceValue as Transform;
            }
            if (body == null)
            {
                Debug.LogError("[STYLE] Car body transform not found.");
                return;
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BlenderBodyPath);
            if (mesh == null)
            {
                Debug.LogError($"[STYLE] {BlenderBodyPath} not imported yet — give Unity a moment and rerun.");
                return;
            }

            // The primitive StyleKit is superseded by the sculpted body.
            var kit = body.Find("StyleKit");
            if (kit != null) Object.DestroyImmediate(kit.gameObject);

            var filter = body.GetComponent<MeshFilter>();
            var renderer = body.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null)
            {
                Debug.LogError("[STYLE] Body has no MeshFilter/MeshRenderer.");
                return;
            }

            filter.sharedMesh = mesh;
            body.localScale = Vector3.one; // mesh is authored at world size

            // Box-toy slot order (from Blender): red box, window band, headlights, tail bar.
            var metalRed = Lit(new Color(0.82f, 0.1f, 0.08f), 0.55f);
            metalRed.SetFloat("_Metallic", 0.3f);
            renderer.sharedMaterials = new[]
            {
                metalRed,
                Lit(new Color(0.08f, 0.11f, 0.17f), 0.85f),
                Emissive(new Color(1f, 0.95f, 0.8f), 2.2f),
                Emissive(new Color(1f, 0.1f, 0.1f), 2f)
            };

            // Kart-era attachments don't fit the clean box.
            foreach (var n in new[] { "SteeringWheel", "Legs", "StyleKit" })
            {
                var t = body.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            // The star feature: four exposed coilovers with black springs that compress live.
            var struts = car.GetComponent<RacingProject.Vehicle.SuspensionStrutsVisual>();
            if (struts == null)
                struts = car.gameObject.AddComponent<RacingProject.Vehicle.SuspensionStrutsVisual>();
            var shaftMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/RQ_StrutShaft.fbx");
            var ringMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/RQ_SpringRing.fbx");
            var chromeStrut = Lit(new Color(0.85f, 0.87f, 0.9f), 0.85f);
            chromeStrut.SetFloat("_Metallic", 0.9f);
            struts.Configure(shaftMesh, ringMesh, chromeStrut, Lit(new Color(0.04f, 0.04f, 0.05f), 0.45f));

            // Monster stance: raise BOTH the physics wheel radius (ride height, real behavior)
            // and the visuals, then bouncy body animation for the flexible toy feel.
            var controller = car.GetComponent<RacingProject.Vehicle.VehicleController>();
            if (controller != null)
            {
                var cso = new SerializedObject(controller);
                cso.FindProperty("_wheelRadius").floatValue = 0.6f;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            // Exaggerated off-road suspension FEEL (visual): huge travel range, soft springs,
            // strong inertia/G response — the body leans, dives and floats over the wheels.
            var vso = new SerializedObject(visual);
            vso.FindProperty("_wheelRadius").floatValue = 0.6f;
            vso.FindProperty("_wheelWidth").floatValue = 0.72f; // wider stance
            vso.FindProperty("_rearWheelScale").floatValue = 1.3f; // RC-style oversized rears
            vso.FindProperty("_bodyBounce").floatValue = 0.9f;
            vso.FindProperty("_turnRollStrength").floatValue = 1.05f;
            vso.FindProperty("_accelPitchStrength").floatValue = 0.75f;
            vso.FindProperty("_movementFreedom").floatValue = 1f;
            vso.FindProperty("_secondaryAmplitude").floatValue = 0.65f;
            vso.FindProperty("_bodyPitchMax").floatValue = 28f;
            vso.FindProperty("_bodyRollMax").floatValue = 32f;
            vso.FindProperty("_centerSpring").floatValue = 4.5f;
            vso.FindProperty("_centerDamping").floatValue = 2.2f;
            vso.FindProperty("_pitchSpring").floatValue = 7.5f;
            vso.FindProperty("_pitchDamping").floatValue = 2.3f;
            vso.FindProperty("_rollSpring").floatValue = 7f;
            vso.FindProperty("_rollDamping").floatValue = 2.1f;
            vso.FindProperty("_insideWheelLiftStrength").floatValue = 0.6f;
            vso.ApplyModifiedPropertiesWithoutUndo();

            ApplyTreadedWheels(car);

            RestyleHelmet(car);

            // Weight-through-the-helmet: bigger throws, heavier tilt, laggier head.
            var bobble = car.GetComponent<DriverBobbleVisual>();
            if (bobble != null)
            {
                var bso = new SerializedObject(bobble);
                bso.FindProperty("_lateralThrowGain").floatValue = 0.2f;
                bso.FindProperty("_longitudinalThrowGain").floatValue = 0.18f;
                bso.FindProperty("_maxOffset").floatValue = 0.5f;
                bso.FindProperty("_tiltDegreesPerMeter").floatValue = 48f;
                bso.FindProperty("_headLag").floatValue = 0.7f;
                bso.ApplyModifiedPropertiesWithoutUndo();
            }

            // Exaggerated engine loop for atmosphere (procedural, no audio assets).
            RacingProject.GameFlow.EngineLoopAudio.Ensure(car.gameObject);

            EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log("[STYLE] Blender buggy applied — big wheels, bouncy body, helmet driver, engine audio.");
        }

        /// <summary>Visible steering wheel on the column, spinning with real steering input.</summary>
        private static void SpawnSteeringWheel(Transform body)
        {
            var old = body.Find("SteeringWheel");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/Models/RQ_SteeringWheel.fbx");
            if (prefab == null)
            {
                Debug.LogWarning("[STYLE] RQ_SteeringWheel.fbx not imported yet — rerun menu 15.");
                return;
            }
            var wheel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, body);
            wheel.name = "SteeringWheel";
            // Top of the kart's steering column. Blender -Y (nose) maps to Unity +Z here,
            // so the column (authored at Blender y=-0.72) sits at +Z in body space.
            wheel.transform.localPosition = new Vector3(0f, 0.3f, 0.8f);
            wheel.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            wheel.AddComponent<RacingProject.Vehicle.SteeringWheelSpinner>();

            // Little gloved hands GRIP the rim — children of the wheel, so they turn with it.
            var arms = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/RQ_Arms.fbx");
            if (arms != null)
            {
                var a = (GameObject)PrefabUtility.InstantiatePrefab(arms, wheel.transform);
                a.name = "Arms";
                a.transform.localPosition = Vector3.zero;
                a.transform.localRotation = Quaternion.identity;
            }

            // Short legs stretched forward beside the column.
            var oldLegs = body.Find("Legs");
            if (oldLegs != null) Object.DestroyImmediate(oldLegs.gameObject);
            var legs = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Models/RQ_Legs.fbx");
            if (legs != null)
            {
                var l = (GameObject)PrefabUtility.InstantiatePrefab(legs, body);
                l.name = "Legs";
                l.transform.localPosition = new Vector3(0f, -0.02f, -0.15f);
                l.transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Swap every wheel visual's cylinder for the Blender off-road tire (chunky tread lugs +
        /// white 5-spoke hub + red cap). Authored to the unit-cylinder convention, so the
        /// existing radius/width scaling in VehicleWheelColliderSetup keeps working — and the
        /// lugs/spokes make the spin clearly visible.
        /// </summary>
        private static void ApplyTreadedWheels(GameObject car)
        {
            var wheelMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/RQ_Wheel.fbx");
            if (wheelMesh == null)
            {
                Debug.LogWarning("[STYLE] RQ_Wheel.fbx not imported yet — rerun menu 15 after import.");
                return;
            }

            var visualsRoot = car.transform.Find("WheelVisuals");
            if (visualsRoot == null) return;

            // Karting slicks: glossy deep black rubber, chrome hub, dark lugs.
            var slick = Lit(new Color(0.05f, 0.05f, 0.055f), 0.72f);
            var hubChrome = Lit(new Color(0.85f, 0.87f, 0.9f), 0.85f);
            hubChrome.SetFloat("_Metallic", 0.9f);
            var mats = new[] { slick, hubChrome, Lit(new Color(0.06f, 0.06f, 0.08f), 0.4f) };

            int swapped = 0;
            foreach (Transform wheel in visualsRoot)
            {
                var mf = wheel.GetComponent<MeshFilter>();
                var mr = wheel.GetComponent<MeshRenderer>();
                if (mf == null || mr == null) continue;
                mf.sharedMesh = wheelMesh;
                mr.sharedMaterials = mats;
                swapped++;
            }
            Debug.Log($"[STYLE] Treaded off-road tires on {swapped} wheel visuals.");
        }

        /// <summary>Driver head → 2x racing helmet: white shell, black visor, body-color stripes.</summary>
        private static void RestyleHelmet(GameObject car)
        {
            var bobble = car.GetComponent<DriverBobbleVisual>();
            if (bobble == null) return;
            var so = new SerializedObject(bobble);
            var head = so.FindProperty("_driverHead")?.objectReferenceValue as Transform;
            if (head == null) return;

            // Minimal helmet: one SMOOTH white ball + a wide wraparound motorcycle visor.
            var tempSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var sphereMesh = tempSphere.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tempSphere);

            var headFilter = head.GetComponent<MeshFilter>();
            if (headFilter != null) headFilter.sharedMesh = sphereMesh;
            var headRenderer = head.GetComponent<MeshRenderer>();
            if (headRenderer != null)
                headRenderer.sharedMaterials = new[] { Lit(new Color(0.95f, 0.96f, 1f), 0.8f) };

            for (int i = head.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(head.GetChild(i).gameObject);

            head.localScale = new Vector3(1.9f, 1.8f, 1.8f); // even BIGGER smooth dome
            var visor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            visor.name = "MotoVisor";
            Object.DestroyImmediate(visor.GetComponent<Collider>());
            visor.transform.SetParent(head, false);
            visor.transform.localPosition = new Vector3(0f, 0.05f, 0.18f);
            visor.transform.localScale = new Vector3(0.98f, 0.42f, 0.72f); // wide moto wrap
            var visorMat = Lit(new Color(0.04f, 0.04f, 0.06f), 0.95f);
            visorMat.SetFloat("_Metallic", 0.3f);
            visor.GetComponent<MeshRenderer>().sharedMaterial = visorMat;

            // Racing suit: the torso goes red like the reference kid.
            var driverBody = so.FindProperty("_driverBody")?.objectReferenceValue as Transform;
            if (driverBody != null)
            {
                var suitRenderer = driverBody.GetComponent<MeshRenderer>();
                if (suitRenderer != null)
                    suitRenderer.sharedMaterial = Lit(new Color(0.8f, 0.12f, 0.1f), 0.45f);
                driverBody.localScale = new Vector3(0.5f, 0.55f, 0.42f); // beefier torso

                // Wave arm (hidden until a gesture raises it) + the gesture engine itself.
                var oldArm = driverBody.Find("WaveArm");
                if (oldArm != null) Object.DestroyImmediate(oldArm.gameObject);
                var armPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Art/Models/RQ_WaveArm.fbx");
                if (armPrefab != null)
                {
                    var arm = (GameObject)PrefabUtility.InstantiatePrefab(armPrefab, driverBody);
                    arm.name = "WaveArm";
                    // WAY out to the side and tilted outward — the wave reads from any camera.
                    arm.transform.localPosition = new Vector3(0.95f, 0.5f, 0.06f);
                    arm.transform.localRotation = Quaternion.Euler(0f, 0f, -34f);
                }
                if (car.GetComponent<RacingProject.Vehicle.DriverGestures>() == null)
                    car.AddComponent<RacingProject.Vehicle.DriverGestures>();
            }
        }

        private static Transform Part(Transform kit, Vector3 bodyScale, string name, PrimitiveType type,
            Vector3 posBodySpace, Vector3 worldSize, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(kit, false);
            go.transform.localPosition = posBodySpace;
            go.transform.localScale = new Vector3(
                worldSize.x / bodyScale.x, worldSize.y / bodyScale.y, worldSize.z / bodyScale.z);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>
        /// First alternate SKIN: the boxy hot-hatch "Turbo" — tall cabin, wide hips, twin side
        /// intakes, real TURBO lettering — with the driver on the RIGHT, leaning out the window,
        /// elbow on the door. The bobble physics keeps throwing his big head around in corners.
        /// </summary>
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/17 · Apply Turbo Body (Skin)", priority = 45)]
        public static void ApplyTurboBody()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null) { Debug.LogError("[STYLE] No player car in scene."); return; }
            var visual = car.GetComponent<VehicleSuspensionVisual>();
            if (visual == null) { Debug.LogError("[STYLE] No VehicleSuspensionVisual."); return; }
            var so = new SerializedObject(visual);
            var body = so.FindProperty("_body")?.objectReferenceValue as Transform;
            if (body == null) { Debug.LogError("[STYLE] Body transform not found."); return; }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/RQ_CarBody_Turbo.fbx");
            if (mesh == null) { Debug.LogError("[STYLE] RQ_CarBody_Turbo.fbx not imported yet."); return; }

            // Kart-only rig pieces don't belong on a closed car.
            foreach (var n in new[] { "StyleKit", "SteeringWheel", "Legs" })
            {
                var t = body.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }

            body.GetComponent<MeshFilter>().sharedMesh = mesh;
            body.localScale = Vector3.one;

            var metalRed = Lit(new Color(0.82f, 0.1f, 0.08f), 0.6f);
            metalRed.SetFloat("_Metallic", 0.4f);
            var chrome = Lit(new Color(0.85f, 0.87f, 0.9f), 0.85f);
            chrome.SetFloat("_Metallic", 0.9f);
            // Loft-shell v4 slot order: red, glass, dark, (empty join slot), head, fog, chrome, tail, white.
            var darkTrim = Lit(new Color(0.06f, 0.06f, 0.09f), 0.5f);
            body.GetComponent<MeshRenderer>().sharedMaterials = new[]
            {
                metalRed,
                Lit(new Color(0.08f, 0.11f, 0.17f), 0.85f),
                darkTrim,
                darkTrim, // empty slot left by the Blender join — harmless filler
                Emissive(new Color(1f, 0.95f, 0.8f), 2.2f),
                Emissive(new Color(1f, 0.85f, 0.2f), 1.4f),
                chrome,
                Emissive(new Color(1f, 0.1f, 0.1f), 2f),
                Lit(new Color(0.94f, 0.95f, 0.97f), 0.5f)
            };

            ApplyTreadedWheels(car);
            var controller = car.GetComponent<RacingProject.Vehicle.VehicleController>();
            if (controller != null)
            {
                var cso = new SerializedObject(controller);
                cso.FindProperty("_wheelRadius").floatValue = 0.5f;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }
            var vso = new SerializedObject(visual);
            vso.FindProperty("_wheelRadius").floatValue = 0.5f;
            vso.FindProperty("_wheelWidth").floatValue = 0.58f;
            vso.FindProperty("_rearWheelScale").floatValue = 1.1f;
            vso.ApplyModifiedPropertiesWithoutUndo();

            // Driver on the RIGHT, leaning out the window (the reference pose).
            var bobble = car.GetComponent<DriverBobbleVisual>();
            if (bobble != null)
            {
                var bso = new SerializedObject(bobble);
                bso.FindProperty("_seatLocalPosition").vector3Value = new Vector3(0.62f, 0.62f, 0.1f);
                var mount = bso.FindProperty("_driverMount")?.objectReferenceValue as Transform;
                var driverBody = bso.FindProperty("_driverBody")?.objectReferenceValue as Transform;
                bso.ApplyModifiedPropertiesWithoutUndo();
                if (mount != null)
                {
                    mount.localPosition = new Vector3(0.62f, 0.62f, 0.1f);
                    mount.localRotation = Quaternion.Euler(0f, 0f, -18f); // lean out over the sill
                }
                if (driverBody != null)
                {
                    var oldArm = driverBody.Find("LeanArm");
                    if (oldArm != null) Object.DestroyImmediate(oldArm.gameObject);
                    var armPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/_Project/Art/Models/RQ_LeanArm.fbx");
                    if (armPrefab != null)
                    {
                        var arm = (GameObject)PrefabUtility.InstantiatePrefab(armPrefab, driverBody);
                        arm.name = "LeanArm";
                        arm.transform.localPosition = new Vector3(0.5f, 0.28f, 0.05f);
                        arm.transform.localRotation = Quaternion.Euler(0f, 0f, -25f); // drape on the door
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log("[STYLE] TURBO skin applied — right-seat driver leaning out the window.");
        }

        /// <summary>
        /// FORGE SKIN: the parametric slammed JDM coupe (RQ_CarBody_Silvia) with deep-dish
        /// wheels + white sidewall rings and bold toon outlines — the Garage Oshi look.
        /// Forge slot order — body: 0 paint, 1 EMPTY (join filler), 2 glass band, 3 dark trim,
        /// 4 headlights, 5 taillights. Wheel: 0 tire, 1 stripe, 2 chrome, 3 dark dish.
        /// </summary>
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/18 · Apply Silvia Forge Body (Toon)", priority = 46)]
        public static void ApplySilviaForgeBody()
        {
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null)
            {
                Debug.LogError("[STYLE] No player car in scene.");
                return;
            }

            var visual = car.GetComponent<VehicleSuspensionVisual>();
            Transform body = null;
            if (visual != null)
            {
                var so = new SerializedObject(visual);
                body = so.FindProperty("_body")?.objectReferenceValue as Transform;
            }
            if (body == null)
            {
                Debug.LogError("[STYLE] Car body transform not found.");
                return;
            }

            // Current pick: the Kenney-base coupe. (Miata chibi stays on disk as
            // RQ_CarBody_Miata.fbx — future skin, one path-swap away.)
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/RQ_CarBody_Silvia.fbx");
            if (mesh == null)
            {
                Debug.LogError("[STYLE] RQ_CarBody_Silvia.fbx not imported yet — give Unity a moment and rerun.");
                return;
            }

            var kit = body.Find("StyleKit");
            if (kit != null) Object.DestroyImmediate(kit.gameObject);

            var filter = body.GetComponent<MeshFilter>();
            var renderer = body.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null)
            {
                Debug.LogError("[STYLE] Body has no MeshFilter/MeshRenderer.");
                return;
            }

            filter.sharedMesh = mesh;
            body.localScale = Vector3.one; // authored at world size

            var paint = Lit(new Color(0.80f, 0.07f, 0.05f), 0.35f); // PLAIN RED, black accents
            paint.SetFloat("_Metallic", 0.05f);
            var darkTrim = Lit(new Color(0.05f, 0.05f, 0.06f), 0.5f);
            // Kenney-coupe slot order: paint / (join filler) / glass / dark trim /
            // headlights / taillights.
            renderer.sharedMaterials = new[]
            {
                paint,                                        // 0 body paint (bots tint this)
                darkTrim,                                     // 1 EMPTY join slot — filler
                Lit(new Color(0.05f, 0.06f, 0.08f), 0.9f),    // 2 glass band
                darkTrim,                                     // 3 bumpers / skirts
                Emissive(new Color(1f, 0.95f, 0.8f), 2.2f),   // 4 headlights
                Emissive(new Color(1f, 0.08f, 0.06f), 2f)     // 5 tail bar
            };

            ApplyDeepDishWheels(car);

            // Kenney-coupe geometry: r 0.48 donut wheels, wide JDM stance — physics +
            // visuals through the REAL channel (RebuildWheels from _wheelOffsetX/Z).
            var controller = car.GetComponent<RacingProject.Vehicle.VehicleController>();
            if (controller != null)
            {
                var cso = new SerializedObject(controller);
                cso.FindProperty("_wheelRadius").floatValue = 0.48f;
                cso.FindProperty("_wheelOffsetX").floatValue = 1.06f;  // poke past the fenders
                cso.FindProperty("_wheelOffsetZ").floatValue = 1.35f;
                cso.ApplyModifiedPropertiesWithoutUndo();
                controller.RebuildWheels();
            }
            var svso = new SerializedObject(visual);
            svso.FindProperty("_wheelRadius").floatValue = 0.48f;
            svso.FindProperty("_wheelWidth").floatValue = 0.62f; // fat donut/F1 rubber
            svso.FindProperty("_rearWheelScale").floatValue = 1f;
            svso.ApplyModifiedPropertiesWithoutUndo();

            ReplaceDriverHead(car, body);

            // 2D comic language layer: drift splash bursts + drama-zone speed stars
            if (car.GetComponent<RacingProject.Vehicle.Comic2DFx>() == null)
                car.AddComponent<RacingProject.Vehicle.Comic2DFx>();

            // synth turbo audio RETIRED — the original EngineLoopAudio is the engine.
            var oldTurbo = car.GetComponent<RacingProject.GameFlow.TurboWhistleAudio>();
            if (oldTurbo != null) Object.DestroyImmediate(oldTurbo);

            AddOutlineShell(body, mesh, 0.018f);

            EnsureShadersAlwaysIncluded(); // white-squares-in-APK guard
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log("[STYLE] Silvia Forge body applied — toon outline on. Re-run 34 so bots get it too.");
        }

        /// <summary>
        /// Kill the old floating "egg" driver and mount a big white HEAD ball on the
        /// roof with real secondary motion (RoofHeadBobble): it lags acceleration,
        /// tips into corners, and plays back on stop-motion steps.
        /// </summary>
        private static void ReplaceDriverHead(GameObject car, Transform body)
        {
            // the old bobble system + any legacy head/helmet objects go away
            var oldBobble = car.GetComponent<DriverBobbleVisual>();
            if (oldBobble != null) oldBobble.enabled = false;
            foreach (var token in new[] { "Helmet", "Head", "Driver", "Visor" })
            {
                for (Transform t = body.Find(token); t != null; t = body.Find(token))
                    Object.DestroyImmediate(t.gameObject);
                var deep = body.GetComponentsInChildren<Transform>(true);
                foreach (var d in deep)
                    if (d != null && d != body && d.name.Contains(token) && !d.name.Contains("ToonOutline"))
                    { Object.DestroyImmediate(d.gameObject); break; }
            }

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "RoofHead";
            Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(body, false);
            head.transform.localPosition = new Vector3(0f, 1.72f, 0.12f); // on the roof
            head.transform.localScale = Vector3.one * 0.58f;              // BIG cartoon head
            var white = Lit(new Color(0.96f, 0.96f, 0.97f), 0.35f);
            head.GetComponent<MeshRenderer>().sharedMaterial = white;
            head.AddComponent<RacingProject.Vehicle.RoofHeadBobble>();

            var headMesh = head.GetComponent<MeshFilter>().sharedMesh;
            AddOutlineShell(head.transform, headMesh, 0.012f);

            BuildCornerFlag(body);
        }

        /// <summary>
        /// Small flag on the rear corner — the LAZIEST link in the follow-through chain:
        /// car moves → body leans → head trails → the flag whips last of all, with the
        /// biggest overshoot. Pure secondary animation, zero physics cost.
        /// </summary>
        private static void BuildCornerFlag(Transform body)
        {
            var old = body.Find("CornerFlag");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var holder = new GameObject("CornerFlag");
            holder.transform.SetParent(body, false);
            holder.transform.localPosition = new Vector3(-0.92f, 1.02f, -1.82f); // rear-left corner

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "FlagPole";
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(holder.transform, false);
            pole.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            pole.transform.localScale = new Vector3(0.035f, 0.28f, 0.035f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.1f, 0.1f, 0.12f), 0.5f);

            // little triangular pennant, double-sided
            var flagMesh = new Mesh { name = "CornerPennant" };
            flagMesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.44f, -0.07f, 0f), new Vector3(0f, -0.24f, 0f)
            };
            flagMesh.triangles = new[] { 0, 1, 2, 2, 1, 0 };
            flagMesh.RecalculateNormals();
            flagMesh.RecalculateBounds();

            var pennant = new GameObject("Pennant");
            pennant.transform.SetParent(holder.transform, false);
            pennant.transform.localPosition = new Vector3(0f, 0.56f, 0f);
            pennant.AddComponent<MeshFilter>().sharedMesh = flagMesh;
            pennant.AddComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.9f, 0.12f, 0.1f), 0.3f);

            // the whip: same spring-lag as the head, tuned MUCH lazier
            var whip = holder.AddComponent<RacingProject.Vehicle.RoofHeadBobble>();
            whip.Configure(spring: 13f, damping: 3f, accelToOffset: 0.034f,
                maxOffset: 0.42f, tiltDegreesPerMeter: 540f);
        }

        private static void ApplyDeepDishWheels(GameObject car)
        {
            var wheelMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Art/Models/RQ_Wheel_Deep.fbx");
            if (wheelMesh == null)
            {
                Debug.LogWarning("[STYLE] RQ_Wheel_Deep.fbx not imported yet — rerun menu 18 after import.");
                return;
            }
            var visualsRoot = car.transform.Find("WheelVisuals");
            if (visualsRoot == null) return;

            var tire = Lit(new Color(0.04f, 0.04f, 0.045f), 0.55f);
            var stripe = Lit(new Color(0.95f, 0.95f, 0.97f), 0.3f); // sidewall ring
            var chrome = Lit(new Color(0.88f, 0.9f, 0.94f), 0.9f);
            chrome.SetFloat("_Metallic", 1f);
            var mats = new[] { tire, stripe, chrome, Lit(new Color(0.05f, 0.05f, 0.06f), 0.4f) };

            int swapped = 0;
            foreach (Transform wheel in visualsRoot)
            {
                var mf = wheel.GetComponent<MeshFilter>();
                var mr = wheel.GetComponent<MeshRenderer>();
                if (mf == null || mr == null) continue;
                mf.sharedMesh = wheelMesh;
                mr.sharedMaterials = mats;
                AddOutlineShell(wheel, wheelMesh, 0.012f);
                swapped++;
            }
            Debug.Log($"[STYLE] Deep-dish wheels with sidewall stripes on {swapped} visuals.");
        }

        /// <summary>Inverted-hull toon outline: child shell rendering back faces pushed along normals.</summary>
        private static void AddOutlineShell(Transform target, Mesh mesh, float width)
        {
            var old = target.Find("ToonOutline");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var shader = Shader.Find("RQ/Outline");
            if (shader == null)
            {
                Debug.LogWarning("[STYLE] RQ/Outline shader missing — outline skipped.");
                return;
            }

            var shell = new GameObject("ToonOutline");
            shell.transform.SetParent(target, false);
            var mf = shell.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = shell.AddComponent<MeshRenderer>();
            var m = new Material(shader);
            m.SetFloat("_OutlineWidth", width);
            m.SetColor("_OutlineColor", Color.black);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ KENNEY SKINS
        private static readonly string[] KenneySkins =
        {
            "taxi", "police", "suv", "sedan", "delivery", "hatchback-sports", "van", "truck", "ambulance"
        };
        private const float KenneyScale = 1.8f; // "a bit bigger" per Boaz
        private const string SkinPrefKey = "rq_kenney_skin";

        /// <summary>
        /// DRIVE THE PARKING-LOT CARS: cycles the player body through the Kenney fleet
        /// (taxi, police, SUV…), each with its own look. Wheels use Kenney's own wheel
        /// mesh at the FBX's true wheel positions (x ±0.30, z ±0.66, r 0.30 — × scale),
        /// so they sit exactly where they belong. Run 34 after to dress the bots too.
        /// </summary>
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/19 · Next Kenney Car Skin", priority = 47)]
        public static void NextKenneySkin()
        {
            int next = (EditorPrefs.GetInt(SkinPrefKey, -1) + 1) % KenneySkins.Length;
            EditorPrefs.SetInt(SkinPrefKey, next);
            ApplyKenneySkin(next);
            SyncGarageSelection(KenneySkins[next]);
        }

        /// <summary>Re-applies the CURRENT skin (fixes/refresh) without advancing the cycle.</summary>
        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/20 · Reapply Current Kenney Skin", priority = 48)]
        public static void ReapplyKenneySkin()
        {
            int idx = Mathf.Max(0, EditorPrefs.GetInt(SkinPrefKey, 0));
            ApplyKenneySkin(idx);
            SyncGarageSelection(KenneySkins[idx]);
        }

        /// <summary>Menus 19/20 change the SCENE, but on Play the runtime skin pipeline
        /// loads the GARAGE pick and overrides them (why Boaz's menu choice "didn't
        /// stick"). Writing the matching catalog index makes both agree.</summary>
        private static void SyncGarageSelection(string skinId)
        {
            for (int i = 0; i < RacingProject.GameFlow.CarCatalog.Cars.Length; i++)
            {
                if (RacingProject.GameFlow.CarCatalog.Cars[i].Id != skinId) continue;
                RacingProject.GameFlow.GameSession.SelectedCarIndex = i;
                Debug.Log($"[SKIN] garage selection synced → '{skinId}' will survive Play.");
                return;
            }
            Debug.LogWarning($"[SKIN] '{skinId}' is not one of the 9 catalog cars — on Play, " +
                             "the runtime pipeline will load the garage pick instead. " +
                             "Cycle (19) to a catalog car, or pick in the in-game garage.");
        }

        private static void ApplyKenneySkin(int idx)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[SKIN] Exit Play Mode first — skins are applied in Edit mode.");
                return;
            }
            var car = RealisticControlApplier.FindPlayerCar();
            if (car == null) { Debug.LogError("[SKIN] No player car in scene."); return; }
            var visual = car.GetComponent<VehicleSuspensionVisual>();
            Transform body = null;
            if (visual != null)
            {
                var so = new SerializedObject(visual);
                body = so.FindProperty("_body")?.objectReferenceValue as Transform;
            }
            if (body == null) { Debug.LogError("[SKIN] Body transform not found."); return; }

            string skin = KenneySkins[idx];

            string path = $"Assets/_Project/Art/Models/Kenney/{skin}.fbx";
            Mesh bodyMesh = null;
            Material fbxMat = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (a is Mesh mm && (bodyMesh == null || mm.name == "body")) bodyMesh = mm;
                if (a is Material m2 && fbxMat == null) fbxMat = m2;
            }
            if (bodyMesh == null) { Debug.LogError($"[SKIN] {path} not imported yet — rerun."); return; }

            var kit = body.Find("StyleKit");
            if (kit != null) Object.DestroyImmediate(kit.gameObject);
            var filter = body.GetComponent<MeshFilter>();
            var renderer = body.GetComponent<MeshRenderer>();
            filter.sharedMesh = bodyMesh;
            body.localScale = Vector3.one * KenneyScale;
            renderer.sharedMaterials = new[] { fbxMat != null ? fbxMat
                : Lit(new Color(0.8f, 0.5f, 0.1f), 0.4f) };

            // Kenney wheel mesh on the visuals, true FBX wheel geometry on the physics
            Mesh wheelMesh = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(
                "Assets/_Project/Art/Models/Kenney/wheel-racing.fbx"))
                if (a is Mesh wm) { wheelMesh = wm; break; }

            // ONE OWNER RULE (the fix for "solved wheel bugs keep returning"): wheel
            // physics — radius, offsets, visual scale, suspension — is owned EXCLUSIVELY
            // by the runtime PlayerSkinApplier (frozen, suspension-matched values plus
            // per-model wheelbase measurement). This editor menu only previews the body
            // and syncs the garage pick; every physics value it used to write here was
            // overwritten at Play anyway, and the two owners fighting is what kept
            // resurrecting old bugs. NEVER write wheel physics from editor menus again.

            var visualsRoot = car.transform.Find("WheelVisuals");
            if (visualsRoot != null && wheelMesh != null)
                foreach (Transform w in visualsRoot)
                {
                    var mf = w.GetComponent<MeshFilter>();
                    if (mf != null) mf.sharedMesh = wheelMesh;
                    var mr = w.GetComponent<MeshRenderer>();
                    if (mr != null && fbxMat != null) mr.sharedMaterials = new[] { fbxMat };
                }

            // THE BLACK DISTORTION FIX: the ToonOutline child kept the OLD body mesh —
            // an inverted black hull of the previous car wrapped around the new one.
            // The hull must always mirror the current skin's mesh.
            var outline = body.Find("ToonOutline");
            if (outline != null)
            {
                var omf = outline.GetComponent<MeshFilter>();
                if (omf != null) omf.sharedMesh = bodyMesh;
            }

            // corner flag snaps to THIS body's rear corner (was floating at the old one)
            var cflag = body.Find("CornerFlag");
            if (cflag != null)
                cflag.localPosition = new Vector3(bodyMesh.bounds.min.x * 0.85f,
                    bodyMesh.bounds.max.y * 0.9f, bodyMesh.bounds.min.z * 0.85f);

            // head rides on whatever roof this skin has (body scale affects children,
            // so compensate the head/flag sizes back to sane world size)
            var head = body.Find("RoofHead");
            if (head != null)
            {
                head.localPosition = new Vector3(0f, bodyMesh.bounds.max.y + 0.10f, 0.02f);
                head.localScale = Vector3.one * (0.58f / KenneyScale);
            }
            if (cflag != null) cflag.localScale = Vector3.one / KenneyScale;

            EnsureShadersAlwaysIncluded();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(car.scene);
            Debug.Log($"[SKIN] Player is now the {skin.ToUpper()} ({idx + 1}/{KenneySkins.Length}) — run 34 to refresh bots.");
        }

        /// <summary>
        /// WHITE-SQUARES-IN-BUILD fix: runtime code creates materials with Shader.Find,
        /// but unreferenced shaders get STRIPPED from APKs — smoke/FX rendered as opaque
        /// squares on the phone. Force-include them in Graphics Settings.
        /// </summary>
        private static void EnsureShadersAlwaysIncluded()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;
            foreach (var name in new[]
                { "Universal Render Pipeline/Unlit", "Sprites/Default", "Universal Render Pipeline/Lit" })
            {
                var sh = Shader.Find(name);
                if (sh == null) continue;
                bool found = false;
                for (int i = 0; i < arr.arraySize; i++)
                    if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { found = true; break; }
                if (!found)
                {
                    int i = arr.arraySize;
                    arr.InsertArrayElementAtIndex(i);
                    arr.GetArrayElementAtIndex(i).objectReferenceValue = sh;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        [MenuItem(RacingProjectMenuOrder.Root + "40 Style/16 · Wire Loading Splash Image", priority = 44)]
        public static void WireLoadingSplash()
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/LoadingSplash.png");
            var settings = AssetDatabase.LoadAssetAtPath<RacingProject.GameFlow.GameFlowSettings>(
                "Assets/_Project/Resources/GameFlowSettings.asset");
            if (tex == null || settings == null)
            {
                Debug.LogError("[STYLE] LoadingSplash.png or GameFlowSettings.asset not found/imported yet.");
                return;
            }
            settings.loadingSplash = tex;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("[STYLE] Loading splash wired into GameFlowSettings.");
        }

        private static Material Lit(Color c, float smooth)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            mat.SetFloat("_Smoothness", smooth);
            return mat;
        }

        private static Material Emissive(Color c, float strength)
        {
            var mat = Lit(c, 0.7f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", c * strength);
            return mat;
        }
    }
}
