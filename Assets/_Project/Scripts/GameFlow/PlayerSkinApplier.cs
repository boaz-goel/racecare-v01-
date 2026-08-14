using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// Applies the garage-selected Kenney car AT RUNTIME — player and bots alike.
    /// This retires the menu-19/20 editor dance: pick in the garage, press RACE, done.
    ///
    /// QUAD-BIKE STANCE (Boaz): wheels pushed clearly OUTSIDE the body, wide track,
    /// stretched wheelbase — the exaggerated arcade look.
    /// </summary>
    public class PlayerSkinApplier : MonoBehaviour
    {
        private const float Scale = 1.8f;
        // body reduced another 10% (Boaz, Build 010: "smaller car by 10%") — wheels
        // intentionally NOT tied to this, so they read even bigger on the small body
        private const float BodyScale = Scale * 0.85f * 0.9f * 0.9f; // 1.239

        // Wheel layout — FROZEN absolute values (independent of body scale so body
        // resizes never move or shrink the wheels): F1 open-wheel stance.
        private const float OffsetX = 1.15f;
        private const float OffsetZ = 1.01f;
        // BIGGER WHEELS (Boaz, phone test): physics radius and visual scale move
        // TOGETHER so the tire always kisses the road exactly (0.30 mesh × 1.73 ≈ 0.52).
        private const float Radius = 0.52f;
        // 1.733 is EXACT tread-to-road contact (physics radius 0.52 / mesh R 0.30).
        // 2.0 buried the tread 8cm into the road — wheels jittered and looked
        // unattached. "Big" now comes from a FATTER tire in the mesh, not scale.
        private const float WheelVisualScale = 1.733f;

        // THE WHOLE FLEET for bots — every kenney vehicle we ship, maximum variety.
        private static readonly string[] BotPool =
        {
            "taxi", "police", "suv", "sedan", "delivery", "hatchback-sports", "van",
            "truck", "ambulance", "sedan-sports", "race", "race-future", "firetruck",
            "garbage-truck", "tractor", "future-truck"
        };

        private void Start()
        {
            // player drives the garage pick; every bot gets its OWN vehicle from the
            // full pool (no color tinting — the kenney originals are already colorful,
            // and tinting washed the whole grid into the same mud).
            string id = CarCatalog.Selected.Id;
            if (name.StartsWith("Bot_"))
            {
                int hash = Mathf.Abs(name.GetHashCode());
                id = BotPool[hash % BotPool.Length];
            }
            var prefab = Resources.Load<GameObject>("Cars/" + id);
            if (prefab == null) { Destroy(this); return; }

            // body + wheel meshes from the SAME car prefab (one import pipeline, no
            // separate wheel file to fail silently)
            Mesh bodyMesh = null;
            Material bodyMat = null;
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.gameObject.name.ToLowerInvariant();
                if (n.Contains("wheel")) continue; // wheels are procedural now
                if (bodyMesh == null || n == "body") bodyMesh = mf.sharedMesh;
            }
            Material[] bodyMatsAll = null;
            foreach (var mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.sharedMaterial != null) { bodyMat = mr.sharedMaterial; bodyMatsAll = mr.sharedMaterials; break; }
            if (bodyMesh == null) { Destroy(this); return; }

            bodyMat = GetGlossy(bodyMat);

            var body = transform.Find("Body");
            if (body == null) { Destroy(this); return; }

            var filter = body.GetComponent<MeshFilter>();
            var renderer = body.GetComponent<MeshRenderer>();
            if (filter == null || renderer == null) { Destroy(this); return; }
            filter.sharedMesh = bodyMesh;
            body.localScale = new Vector3(BodyScale * 1.15f, BodyScale, BodyScale);

            const float BumperHeight = 0.02f;

            bool isPlayer = !name.StartsWith("Bot_");
            bool usedLivery = false;
            if (isPlayer)
            {
                // Load the AnimatedSkin livery selected in garage (defaults to HexgridViolet).
                // Materials live in Resources/Skins/ so they survive the APK build.
                string liveryKey = PlayerPrefs.GetString("ActiveLivery", "Skin_HexgridViolet");
                var livery = Resources.Load<Material>("Skins/" + liveryKey);
                if (livery != null)
                {
                    renderer.sharedMaterials = new[] { livery };
                    usedLivery = true;
                    Debug.Log($"[SKIN] {name} livery => {liveryKey}");
                }
                else
                {
                    var whiteMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                        { color = new Color(0.95f, 0.95f, 0.94f) };
                    whiteMat.SetFloat("_Smoothness", 0.88f);
                    whiteMat.SetFloat("_Metallic", 0.08f);

                    var windowMat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                        { color = new Color(0.04f, 0.04f, 0.06f) };
                    windowMat.SetFloat("_Smoothness", 0.95f);
                    windowMat.SetFloat("_Metallic", 0.3f);

                    if (bodyMatsAll != null && bodyMatsAll.Length > 1)
                    {
                        var arr = new Material[bodyMatsAll.Length];
                        for (int mi = 0; mi < arr.Length; mi++)
                        {
                            var orig = bodyMatsAll[mi];
                            if (orig != null && orig.name.Contains("Glow"))
                            {
                                var glow = new Material(orig);
                                glow.EnableKeyword("_EMISSION");
                                glow.SetColor("_EmissionColor", glow.color * 3.2f);
                                arr[mi] = glow;
                            }
                            else
                                arr[mi] = whiteMat;
                        }
                        renderer.sharedMaterials = arr;
                    }
                    else
                        renderer.sharedMaterials = new[] { whiteMat };
                }
            }
            else if (bodyMatsAll != null && bodyMatsAll.Length > 1)
            {
                var arr = new Material[bodyMatsAll.Length];
                for (int mi = 0; mi < arr.Length; mi++)
                {
                    arr[mi] = bodyMatsAll[mi];
                    if (arr[mi] != null && arr[mi].name.Contains("Glow"))
                    {
                        var glow = new Material(arr[mi]);
                        glow.EnableKeyword("_EMISSION");
                        glow.SetColor("_EmissionColor", glow.color * 3.2f);
                        arr[mi] = glow;
                    }
                }
                renderer.sharedMaterials = arr;
            }
            else
                renderer.sharedMaterials = new[] { bodyMat };

            // outline hull + corner flag + head follow the new body
            var outline = body.Find("ToonOutline");
            if (outline != null)
            {
                var omf = outline.GetComponent<MeshFilter>();
                if (omf != null) omf.sharedMesh = bodyMesh;
            }
            var flag = body.Find("CornerFlag");
            if (flag != null)
            {
                flag.localPosition = new Vector3(bodyMesh.bounds.min.x * 0.85f,
                    bodyMesh.bounds.max.y * 0.9f, bodyMesh.bounds.min.z * 0.85f);
                flag.localScale = Vector3.one / BodyScale;
            }
            var head = body.Find("RoofHead");
            if (head != null)
            {
                head.localPosition = new Vector3(0f, bodyMesh.bounds.max.y + 0.10f, 0.02f);
                head.localScale = Vector3.one * (0.58f / BodyScale);
            }

            // PROCEDURAL WHEEL, always: after 12 rounds of kenney-mesh axis unknowns,
            // the wheel is now built in code — axle on Y by construction, symmetric,
            // rubber tire + gold hub. If even THIS looks wrong, the bug is in the
            // pose-sync code, not in any mesh — a decisive experiment either way.
            Mesh wheelMesh = GetProceduralWheel();
            WheelDebug = $"{id} | wheel:procedural";

            Debug.Log($"[SKIN] {name} => {id}: body='{bodyMesh.name}' wheel=procedural " +
                      $"mat='{(bodyMat != null ? bodyMat.name : "NONE")}'");

            float visualScale = WheelVisualScale;
            var visualsRoot = transform.Find("WheelVisuals");
            if (visualsRoot != null && wheelMesh != null)
            {
                foreach (Transform w in visualsRoot)
                {
                    // stale black ToonOutline hulls (the original saga bug) stay dead
                    var oldHull = w.Find("ToonOutline");
                    if (oldHull != null) Destroy(oldHull.gameObject);

                    var mf = w.GetComponent<MeshFilter>();
                    if (mf != null) mf.sharedMesh = wheelMesh;
                    var mr = w.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sharedMaterials = GetWheelMaterials();
                }
            }

            // meshOffset is cached in VehicleSuspensionVisual.Awake() (before this
            // Start() runs), so it reflects the OLD scene mesh. Refresh it now that
            // the correct procedural mesh is assigned — otherwise wheels render at
            // the wrong axle angle every session.
            var susVisual2 = GetComponent<RacingProject.Vehicle.VehicleSuspensionVisual>();
            if (susVisual2 != null) susVisual2.RefreshWheelMeshOffsets();

            // QUAD STANCE through the one true channel.
            // §4+§10 BUG FIX (phone test: "car won't hold the ground"): this applier
            // hardcoded radius 0.52 while the suspension stayed tuned for the 0.42
            // baseline. Radius and suspension must ALWAYS move together — match the
            // suspension to whatever radius we set, via the variants table.
            var vc = GetComponent<VehicleController>();
            if (vc != null)
            {
                // PER-MODEL WHEELBASE (the van/truck fix, done in the ONE owner):
                // long bodies need their wheels further out than the frozen coupe
                // stance. Measure this prefab's real wheel sockets; keep the tuned
                // radius/suspension pair untouched (tread-contact + variants table).
                float offX = OffsetX, offZ = OffsetZ;
                float sumX = 0f, sumZ = 0f;
                int found = 0;
                foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.ToLowerInvariant().Contains("wheel")) continue;
                    sumX += Mathf.Abs(t.localPosition.x);
                    sumZ += Mathf.Abs(t.localPosition.z);
                    found++;
                }
                if (found >= 4 && sumZ > 0.01f)
                {
                    // scale the FROZEN stance by this model's wheelbase vs the coupe's
                    // (0.66), so short cars keep the tuned look and long ones stretch
                    float k = Mathf.Clamp((sumZ / found) / 0.66f, 0.8f, 1.8f);
                    offZ = OffsetZ * k;
                    if (sumX > 0.01f)
                        offX = OffsetX * Mathf.Clamp((sumX / found) / 0.30f, 0.85f, 1.35f);
                }
                RacingProject.Vehicle.WheelSizeVariants.ApplySuspensionForRadius(vc, Radius);
                vc.ConfigureWheelLayout(offX, offZ, Radius, visualScale);
                // WheelSizeVariants may have already snapped the car to ground for a
                // DIFFERENT radius (e.g. Huge ×2 r=0.84). After changing to our radius
                // the car sits too high — snap again so wheels actually touch the road.
                vc.SnapToGround();
                // Now that radius+suspension are set, GroundedOriginHeightAboveContact is
                // correct. Place the body so its lowest mesh point = BumperHeight above road.
                float rootAboveRoad = vc.GroundedOriginHeightAboveContact;
                body.localPosition = new Vector3(
                    body.localPosition.x,
                    BumperHeight - rootAboveRoad - bodyMesh.bounds.min.y * BodyScale,
                    body.localPosition.z);
                var susVisual = GetComponent<RacingProject.Vehicle.VehicleSuspensionVisual>();
                if (susVisual != null) susVisual.RecacheBodyBase();
                Debug.Log($"[SKIN] {name} body pivot fix: bounds.min.y={bodyMesh.bounds.min.y:F3} " +
                          $"=> localY={body.localPosition.y:F3} rootAboveRoad={rootAboveRoad:F3} (bumper={BumperHeight}m above road)");
                Debug.Log($"[SKIN] {name} wheel layout: x±{offX:F2} z±{offZ:F2} r{Radius:F2} ({(found >= 4 ? "measured" : "frozen")})");
            }

            // THE PLAYER POPS (Boaz: the car gets swallowed by busy scenery): the
            // player's body gets its own brightened emissive material, plus a soft
            // gold glow ring on the ground under the car — readable in any world.
            // Skip the emission lift when an AnimatedSkin livery is applied — it
            // already has animated emission and overwriting slot 0 would kill it.
            if (!name.StartsWith("Bot_"))
            {
                var pr = body.GetComponent<MeshRenderer>();
                if (!usedLivery && pr != null && pr.sharedMaterial != null)
                {
                    var lift = new Material(pr.sharedMaterial);
                    lift.EnableKeyword("_EMISSION");
                    lift.SetColor("_EmissionColor", new Color(0.16f, 0.14f, 0.10f));
                    pr.sharedMaterial = lift;
                }
                // GlowRing REMOVED (Boaz: "remove yellow circle around the car") —
                // also destroy any ring saved into the scene by older builds.
                var oldRing = transform.Find("GlowRing");
                if (oldRing != null) Destroy(oldRing.gameObject);

                // COILOVER STRUTS, self-installed ("missing suspensions" bug): the
                // component only ever lived on one hand-built scene car, so every
                // scene rebuild deleted it. Installing it here — the runtime path
                // that always runs on the player — makes it rebuild-proof; it loads
                // its own meshes/materials (see SuspensionStrutsVisual.EnsureAssets).
                if (GetComponent<RacingProject.Vehicle.SuspensionStrutsVisual>() == null)
                    gameObject.AddComponent<RacingProject.Vehicle.SuspensionStrutsVisual>();

                // TOY LANGUAGE (player only): turbo energy glow ring + emissive pulse
                if (GetComponent<RacingProject.Vehicle.TurboGlowFx>() == null)
                    gameObject.AddComponent<RacingProject.Vehicle.TurboGlowFx>();
            }

            // TOY LANGUAGE (every car, bots too): elastic squash&stretch body +
            // the cute white puffs rolling between the wheels and the road.
            // Cosmetic-only components — physics untouched (locked rule).
            if (GetComponent<RacingProject.Vehicle.ElasticBodyFx>() == null)
                gameObject.AddComponent<RacingProject.Vehicle.ElasticBodyFx>();
            if (GetComponent<RacingProject.Vehicle.WheelPuffLoop>() == null)
                gameObject.AddComponent<RacingProject.Vehicle.WheelPuffLoop>();

            // the race SFX family (drift/boost/crash/near-miss/checkpoint/finish) —
            // player only: these read as HUD-level sounds, a full grid would be noise
            if (name == "PlayerCar" && GetComponent<RaceSfxController>() == null)
                gameObject.AddComponent<RaceSfxController>();
        }

        private static Texture2D _glowTex;

        /// <summary>Soft hollow ring sprite for the player's ground glow.</summary>
        private static Texture2D GetGlowTex()
        {
            if (_glowTex != null) return _glowTex;
            const int S = 128;
            _glowTex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                float band = Mathf.Clamp01(1f - Mathf.Abs(d - 0.75f) * 5f);
                px[y * S + x] = new Color(1f, 1f, 1f, band * 0.9f);
            }
            _glowTex.SetPixels32(px);
            _glowTex.Apply();
            return _glowTex;
        }

        /// <summary>On-screen truth for the dashboard: what loaded, which orientation.</summary>
        public static string WheelDebug = "";

        private static Mesh _procWheel;
        private static Material[] _wheelMats;

        /// <summary>PRO RACING WHEEL materials (Boaz 2026-07-24: "gold rim with text,
        /// professional look"). Tire stays deep BLACK (black-wheels rule) but now carries
        /// a tread-groove texture; the hub is a metallic GOLD racing rim with dark twin
        /// spokes; the sidewall ring is black rubber with white RACEQUEST lettering.</summary>
        private static Material[] GetWheelMaterials()
        {
            // MAGENTA WHEELS, 2026-08-11.
            //
            // The cache is STATIC and holds runtime-created Materials. Leaving Play mode
            // destroys those Materials, but with Reload Domain off the static field
            // survives — so the next run finds a non-null array of DEAD materials, hands
            // them to the wheels, and Unity draws its magenta error shader. That is also
            // why it came and went: it only bites on the second and later runs.
            //
            // Unity's overloaded == reports a destroyed object as null, so checking the
            // CONTENTS rather than the array reference is the whole fix.
            if (_wheelMats != null && _wheelMats.Length == 3 &&
                _wheelMats[0] != null && _wheelMats[1] != null && _wheelMats[2] != null)
                return _wheelMats;
            _wheelMats = null;

            // Belt and braces on the shader too. URP/Lit is in Always Included Shaders, so
            // Find should never miss — but `new Material(null)` is the same magenta, and a
            // silent null that paints the player's own car pink deserves a message.
            var lit = Shader.Find("Universal Render Pipeline/Lit")
                   ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                   ?? Shader.Find("Standard")
                   ?? Shader.Find("Sprites/Default");
            if (lit == null)
            {
                Debug.LogError("[SKIN] No usable shader found for the wheels — they will " +
                               "render magenta. Add URP/Lit to Project Settings > Graphics > " +
                               "Always Included Shaders.");
                return _wheelMats = new Material[0];
            }

            var rubber = new Material(lit) { color = new Color(0.08f, 0.08f, 0.09f) };
            rubber.mainTexture = WheelTextures.Tread();
            rubber.mainTextureScale = new Vector2(40f, 1f);
            rubber.SetFloat("_Smoothness", 0.35f);

            var hub = new Material(lit) { color = new Color(0.06f, 0.06f, 0.07f) };
            hub.mainTexture = WheelTextures.GoldRim();
            hub.SetFloat("_Smoothness", 0.75f);
            hub.SetFloat("_Metallic", 0.6f);

            var ring = new Material(lit) { color = new Color(0.05f, 0.05f, 0.06f) };
            ring.mainTexture = WheelTextures.SidewallText();
            ring.SetFloat("_Smoothness", 0.3f);

            _wheelMats = new[] { rubber, hub, ring };
            return _wheelMats;
        }

        /// <summary>The one true wheel: FAT rubber tire + gold hub discs + lettered
        /// sidewall rings, THREE submeshes, axle on local Y by construction.
        /// v2 (pro-wheel pass): 48 segments for a round silhouette, full UVs so the
        /// tread grooves, gold-rim spokes and sidewall text can be textured. Columns
        /// run 0..SEG inclusive (seam column duplicated) so polar UVs wrap cleanly.
        /// DIMENSIONS ARE FROZEN — R 0.30 × scale 1.733 = exact physics contact.</summary>
        private static Mesh GetProceduralWheel()
        {
            // Same static-cache-outlives-Play-mode trap as the wheel materials: a Mesh
            // built at runtime is destroyed on exit while the static field survives. A
            // dead mesh here means invisible wheels rather than magenta ones, but the
            // cause is identical, so the guard is too.
            if (_procWheel != null) return _procWheel;
            _procWheel = null;
            const int SEG = 48;
            // FULL DISH (Boaz: "wheels are still empty"): the hub disc now reaches
            // 0.265 of the 0.30 tire — the whole wheel face is a solid plate, only a
            // thin rubber ring shows around it. HW ≈ W keeps it flush with the tire.
            const float R = 0.30f, HUB = 0.265f, W = 0.28f, HW = 0.26f;
            const float RingIn = 0.225f, RingOut = 0.275f;             // lettered sidewall ring
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tire = new System.Collections.Generic.List<int>();
            var hub = new System.Collections.Generic.List<int>();
            var ring = new System.Collections.Generic.List<int>();

            for (int i = 0; i <= SEG; i++)
            {
                float u = (float)i / SEG;
                float a = 2f * Mathf.PI * i / SEG;
                float x = Mathf.Cos(a), z = Mathf.Sin(a);
                verts.Add(new Vector3(x * R, -W, z * R));       // 10i    tread -Y
                uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(x * R, W, z * R));        // 10i+1  tread +Y
                uvs.Add(new Vector2(u, 1f));
                verts.Add(new Vector3(x * HUB, -W, z * HUB));   // 10i+2  wall inner -Y
                uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(x * HUB, W, z * HUB));    // 10i+3  wall inner +Y
                uvs.Add(new Vector2(u, 0f));
                // hub rim ring: planar polar map — disc centre at uv (0.5, 0.5)
                verts.Add(new Vector3(x * HUB, -HW, z * HUB));  // 10i+4  hub rim -Y
                uvs.Add(new Vector2(0.5f + 0.5f * x, 0.5f + 0.5f * z));
                verts.Add(new Vector3(x * HUB, HW, z * HUB));   // 10i+5  hub rim +Y
                uvs.Add(new Vector2(0.5f - 0.5f * x, 0.5f + 0.5f * z)); // mirrored so the rim isn't
                float wy = W + 0.004f;                          // ring floats a hair off the wall
                verts.Add(new Vector3(x * RingIn, -wy, z * RingIn));   // 10i+6
                uvs.Add(new Vector2(1f - u, 0f)); // -Y face runs u backwards → text reads correctly
                verts.Add(new Vector3(x * RingOut, -wy, z * RingOut)); // 10i+7
                uvs.Add(new Vector2(1f - u, 1f));
                verts.Add(new Vector3(x * RingIn, wy, z * RingIn));    // 10i+8
                uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(x * RingOut, wy, z * RingOut));  // 10i+9
                uvs.Add(new Vector2(u, 1f));
            }
            int cL = verts.Count; verts.Add(new Vector3(0f, -HW, 0f)); uvs.Add(new Vector2(0.5f, 0.5f));
            int cR = verts.Count; verts.Add(new Vector3(0f, HW, 0f)); uvs.Add(new Vector2(0.5f, 0.5f));

            for (int i = 0; i < SEG; i++)
            {
                int a0 = i * 10, b0 = (i + 1) * 10;
                // tire: tread + both side walls
                tire.AddRange(new[] { a0, a0 + 1, b0 + 1, a0, b0 + 1, b0 });
                tire.AddRange(new[] { a0, b0, b0 + 2, a0, b0 + 2, a0 + 2 });
                tire.AddRange(new[] { a0 + 1, a0 + 3, b0 + 3, a0 + 1, b0 + 3, b0 + 1 });
                // gold hub discs — winding faces outward (away from wheel center)
                hub.AddRange(new[] { cL, a0 + 4, b0 + 4 });
                hub.AddRange(new[] { cR, b0 + 5, a0 + 5 });
                // lettered sidewall rings (annulus, both faces)
                ring.AddRange(new[] { a0 + 6, b0 + 6, b0 + 7, a0 + 6, b0 + 7, a0 + 7 });
                ring.AddRange(new[] { a0 + 8, a0 + 9, b0 + 9, a0 + 8, b0 + 9, b0 + 8 });
            }

            var m = new Mesh { name = "RqWheel" };
            m.subMeshCount = 3;
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tire, 0);
            m.SetTriangles(hub, 1);
            m.SetTriangles(ring, 2);
            m.RecalculateNormals();
            m.RecalculateBounds();
            _procWheel = m;
            return m;
        }

        private static Material _glossyShared;

        /// <summary>Glossy toy-plastic version of the kenney atlas material — the
        /// start-light-sphere sheen on every car. Built once, shared by everyone.</summary>
        private static Material GetGlossy(Material src)
        {
            if (_glossyShared != null) return _glossyShared;
            if (src == null) return null;
            var m = new Material(src);
            m.SetFloat("_Smoothness", 0.82f);   // the plastic shine
            m.SetFloat("_Metallic", 0.06f);     // faint highlight punch
            _glossyShared = m;
            return m;
        }

        // (kenney wheel-mesh handling fully removed — the procedural wheel above is
        // the single source of truth for wheel geometry)
    }
}
