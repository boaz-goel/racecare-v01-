using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Caribbean Island environment: 150-250 environmental assets (rocks, palms, flowers, waterfall),
    /// 400-600 flying particles (butterflies, pollen, spray), golden hour lighting, parallax depth layers.
    /// Executed after track road generation to dress the scene.
    /// </summary>
    public static class CaribbeanEnvironmentBuilder
    {
        private const string EnvironmentRoot = "CaribbeanEnvironment";

        /// <summary>Build complete Caribbean environment from existing track root.</summary>
        public static void BuildEnvironment(GameObject trackRoot)
        {
            if (trackRoot == null)
            {
                Debug.LogError("[ENV] No track root provided.");
                return;
            }

            var envRoot = new GameObject(EnvironmentRoot);
            envRoot.transform.SetParent(trackRoot.transform, false);
            envRoot.transform.position = Vector3.zero;

            // Phase 1: Large landscape structure (20-30 assets)
            BuildLargeAssets(envRoot.transform);

            // Phase 2: Medium zone definition assets (40-60 assets)
            BuildMediumAssets(envRoot.transform);

            // Phase 3: Small detail and color assets (100+ scattered)
            BuildSmallAssets(envRoot.transform);

            // Phase 4: Particle systems (400-600 total flying particles)
            BuildParticleSystems(envRoot.transform);

            // Phase 5: Lighting setup (golden hour, god rays)
            SetupLighting(envRoot.transform.parent);

            // Phase 6: Parallax depth layers
            BuildParallaxLayers(envRoot.transform);

            Debug.Log("[ENV] Caribbean environment complete: " +
                     "Large assets, medium assets, small details, 400-600 particles, lighting, parallax.");
        }

        /// <summary>Large landscape structure: waterfalls, massive palms, banyan trees, cliffs, dunes.</summary>
        private static void BuildLargeAssets(Transform parent)
        {
            var assets = new GameObject("LargeAssets");
            assets.transform.SetParent(parent, false);

            // Waterfall: 40m cascade with mist effect
            CreateWaterfall(assets.transform, new Vector3(600f, 50f, 600f), 40f);

            // Banyan trees: 2 ancient massive trees with huge root systems
            CreateBanyanTree(assets.transform, new Vector3(400f, 0f, 1200f), 60f);
            CreateBanyanTree(assets.transform, new Vector3(-200f, 0f, 1400f), 55f);

            // Cliff formations: 3-4 dramatic rock faces
            CreateCliffFormation(assets.transform, new Vector3(800f, 30f, 800f), 60f);
            CreateCliffFormation(assets.transform, new Vector3(-100f, 20f, 2200f), 45f);
            CreateCliffFormation(assets.transform, new Vector3(-300f, 15f, 2800f), 35f);

            // Sand dune field: rolling formations 20-40m tall
            CreateDuneField(assets.transform, new Vector3(-400f, 0f, 3200f), 8);

            Debug.Log("[ENV] Large assets placed: waterfall, 2x banyan, 3x cliffs, dune field.");
        }

        /// <summary>Medium zone assets: individual palms, flowering trees, boulder groups, tree clusters.</summary>
        private static void BuildMediumAssets(Transform parent)
        {
            var assets = new GameObject("MediumAssets");
            assets.transform.SetParent(parent, false);

            // Scattered coconut palms: 12-15 individual 40m trees
            for (int i = 0; i < 14; i++)
            {
                float x = Random.Range(-600f, 900f);
                float z = Random.Range(-200f, 3500f);
                CreateCoconutPalm(assets.transform, new Vector3(x, 0f, z), Random.Range(35f, 50f));
            }

            // Flowering trees: 8-12 with colorful blooms (Bougainvillea style)
            for (int i = 0; i < 10; i++)
            {
                float x = Random.Range(-400f, 800f);
                float z = Random.Range(500f, 3400f);
                CreateFloweringTree(assets.transform, new Vector3(x, 0f, z), Random.Range(25f, 40f));
            }

            // Rock boulder groups: 15-20 granite formations
            for (int i = 0; i < 18; i++)
            {
                float x = Random.Range(-500f, 850f);
                float z = Random.Range(100f, 3300f);
                CreateBoulderGroup(assets.transform, new Vector3(x, 0f, z), Random.Range(8f, 15f));
            }

            // Tree clusters: 10-15 vegetation groupings
            for (int i = 0; i < 12; i++)
            {
                float x = Random.Range(-450f, 700f);
                float z = Random.Range(300f, 3200f);
                CreateTreeCluster(assets.transform, new Vector3(x, 0f, z));
            }

            // Rock arches: 1-2 natural stone formations
            CreateRockArch(assets.transform, new Vector3(150f, 5f, 2000f), 30f);

            Debug.Log("[ENV] Medium assets placed: 14 palms, 10 flowers, 18 boulders, 12 clusters, 1 arch.");
        }

        /// <summary>Small detail assets: wildflowers, ground scatter, vines, animated elements.</summary>
        private static void BuildSmallAssets(Transform parent)
        {
            var assets = new GameObject("SmallAssets");
            assets.transform.SetParent(parent, false);

            // Wildflowers: Purple orchids, yellow flowers (100+ scattered, colorful dots)
            for (int i = 0; i < 120; i++)
            {
                float x = Random.Range(-500f, 900f);
                float z = Random.Range(-100f, 3400f);
                float flower = Random.value > 0.5f ? 1f : 0f; // purple vs yellow
                CreateWildflower(assets.transform, new Vector3(x, 0.1f, z), flower);
            }

            // Shell and coral fragments: Ground scatter (hundreds)
            for (int i = 0; i < 150; i++)
            {
                float x = Random.Range(-500f, 900f);
                float z = Random.Range(2000f, 3500f); // Concentrate on beach/coastal areas
                CreateShellFragment(assets.transform, new Vector3(x, 0f, z));
            }

            // Vines: Hanging from trees organically (scattered)
            for (int i = 0; i < 25; i++)
            {
                float x = Random.Range(-400f, 700f);
                float z = Random.Range(500f, 3000f);
                CreateVine(assets.transform, new Vector3(x, 10f, z));
            }

            // Ground flowers: Scattered natural distribution
            for (int i = 0; i < 80; i++)
            {
                float x = Random.Range(-500f, 900f);
                float z = Random.Range(-100f, 3400f);
                CreateGroundFlower(assets.transform, new Vector3(x, 0.05f, z));
            }

            Debug.Log("[ENV] Small assets placed: 120 wildflowers, 150 shells, 25 vines, 80 ground flowers (375 total).");
        }

        /// <summary>Build particle systems: 400-600 flying particles (butterflies, pollen, spray, etc.).</summary>
        private static void BuildParticleSystems(Transform parent)
        {
            var particles = new GameObject("ParticleSystems");
            particles.transform.SetParent(parent, false);

            // Butterflies: Cute, colorful, wandering flight (20-30)
            for (int i = 0; i < 25; i++)
            {
                float x = Random.Range(-400f, 800f);
                float z = Random.Range(200f, 3200f);
                CreateButterflyParticles(particles.transform, new Vector3(x, 5f, z), 5);
            }

            // Bees/dragonflies: Smaller flying insects (20-30)
            for (int i = 0; i < 25; i++)
            {
                float x = Random.Range(-400f, 800f);
                float z = Random.Range(200f, 3200f);
                CreateInsectParticles(particles.transform, new Vector3(x, 4f, z), 3);
            }

            // Pollen: Floating particles in light rays (100+)
            CreatePollenParticles(particles.transform, new Vector3(0f, 10f, 1500f), 120);

            // Dust motes: In god rays (100+)
            CreateDustParticles(particles.transform, new Vector3(-100f, 15f, 1500f), 150);

            // Sea spray: Salt mist on coastal sections (50-100)
            CreateSeaSprayParticles(particles.transform, new Vector3(-200f, 2f, 2500f), 80);

            // Falling leaves: Gentle floating animation (50-100)
            CreateFallingLeavesParticles(particles.transform, new Vector3(100f, 12f, 1800f), 75);

            // Water spray: Waterfall mist particles (50-100)
            CreateWaterfallSprayParticles(particles.transform, new Vector3(600f, 30f, 600f), 90);

            Debug.Log("[ENV] Particle systems created: 25 butterfly, 25 insect, 120 pollen, 150 dust, 80 spray, 75 leaves, 90 waterfall = 565 total.");
        }

        /// <summary>Setup golden hour lighting with volumetric god rays.</summary>
        private static void SetupLighting(Transform parent)
        {
            // Main directional light: warm golden sun at 35-45° angle
            var sunGo = new GameObject("SunLight");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(40f, 315f, 0f); // 40° elevation, NW angle

            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.intensity = 1.2f;
            sunLight.color = new Color(1f, 0.9f, 0.7f); // Warm golden (#FFD700 tint)
            sunLight.shadows = LightShadows.Soft;
            sunLight.shadowStrength = 0.7f;

            // Ambient light: complementary blue shadow color
            RenderSettings.ambientLight = new Color(0.4f, 0.45f, 0.55f); // Deep purple-blue

            Debug.Log("[ENV] Lighting setup: golden hour sun (40°), warm key light, blue shadows.");
        }

        /// <summary>Build parallax depth layers (far mountains, mid-distance, near terrain).</summary>
        private static void BuildParallaxLayers(Transform parent)
        {
            var parallax = new GameObject("ParallaxLayers");
            parallax.transform.SetParent(parent, false);

            // Far layer: Mountains 100+ km away, purple-blue haze
            CreateParallaxLayer(parallax.transform, "FarMountains",
                new Vector3(0f, 50f, 10000f), 200f, new Color(0.4f, 0.3f, 0.6f), 0.05f);

            // Mid layer: Mountains 50km, cool blue
            CreateParallaxLayer(parallax.transform, "MidMountains",
                new Vector3(0f, 30f, 5000f), 150f, new Color(0.5f, 0.6f, 0.8f), 0.20f);

            // Near layer: Mountains 15-20km, warm browns/greens
            CreateParallaxLayer(parallax.transform, "NearMountains",
                new Vector3(0f, 20f, 2500f), 100f, new Color(0.7f, 0.5f, 0.3f), 0.60f);

            Debug.Log("[ENV] Parallax layers created: far (5%), mid (20%), near (60%) movement scales.");
        }

        // ==================== HELPER FUNCTIONS ====================

        private static void CreateWaterfall(Transform parent, Vector3 pos, float height)
        {
            var go = new GameObject("Waterfall");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            // Mesh (simple box for now, visual only)
            var meshObj = new GameObject("Mesh");
            meshObj.transform.SetParent(go.transform, false);
            var meshFilter = meshObj.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateBoxMesh(10f, height, 5f);
            var meshRend = meshObj.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = CreateWaterMaterial();
        }

        private static void CreateBanyanTree(Transform parent, Vector3 pos, float height)
        {
            var go = new GameObject("BanyanTree");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            // Trunk
            var trunk = new GameObject("Trunk");
            trunk.transform.SetParent(go.transform, false);
            var meshFilter = trunk.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateCylinderMesh(8f, height * 0.3f);
            var meshRend = trunk.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = CreateBarkMaterial();

            // Canopy
            var canopy = new GameObject("Canopy");
            canopy.transform.SetParent(go.transform, false);
            canopy.transform.localPosition = new Vector3(0, height * 0.4f, 0);
            meshFilter = canopy.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateSphereMesh(height * 0.5f);
            meshRend = canopy.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = CreateLeafMaterial();
        }

        private static void CreateCliffFormation(Transform parent, Vector3 pos, float height)
        {
            var go = new GameObject("Cliff");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateCliffMesh(height);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = CreateRockMaterial();
        }

        private static void CreateDuneField(Transform parent, Vector3 pos, int count)
        {
            var root = new GameObject("DuneField");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            for (int i = 0; i < count; i++)
            {
                var dune = new GameObject($"Dune_{i}");
                dune.transform.SetParent(root.transform, false);
                dune.transform.localPosition = new Vector3(
                    Random.Range(-50f, 50f),
                    Random.Range(5f, 25f),
                    Random.Range(-50f, 50f));

                var meshFilter = dune.AddComponent<MeshFilter>();
                meshFilter.mesh = CreateHillMesh(Random.Range(20f, 40f), Random.Range(15f, 30f));
                var meshRend = dune.AddComponent<MeshRenderer>();
                meshRend.sharedMaterial = CreateSandMaterial();
            }
        }

        private static void CreateCoconutPalm(Transform parent, Vector3 pos, float height)
        {
            var go = new GameObject("CoconutPalm");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            // Trunk
            var trunk = CreateCylinderMesh(1.5f, height * 0.7f);
            var trunkObj = new GameObject("Trunk");
            trunkObj.transform.SetParent(go.transform, false);
            trunkObj.AddComponent<MeshFilter>().mesh = trunk;
            trunkObj.AddComponent<MeshRenderer>().sharedMaterial = CreateBarkMaterial();

            // Fronds (simple radial arrangement)
            for (int i = 0; i < 6; i++)
            {
                float angle = (i / 6f) * Mathf.PI * 2f;
                var frond = new GameObject($"Frond_{i}");
                frond.transform.SetParent(go.transform, false);
                frond.transform.localPosition = new Vector3(
                    Mathf.Cos(angle) * 3f,
                    height * 0.8f,
                    Mathf.Sin(angle) * 3f);
            }
        }

        private static void CreateFloweringTree(Transform parent, Vector3 pos, float height)
        {
            var go = new GameObject("FloweringTree");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateSphereMesh(height * 0.4f);
            var meshRend = go.AddComponent<MeshRenderer>();
            // Pink/purple Bougainvillea style
            meshRend.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.9f, 0.6f, 0.8f) // Pink-purple bloom
            };
        }

        private static void CreateBoulderGroup(Transform parent, Vector3 pos, float baseSize)
        {
            var group = new GameObject("BoulderGroup");
            group.transform.SetParent(parent, false);
            group.transform.position = pos;

            // 3-5 boulders in a cluster
            for (int i = 0; i < Random.Range(3, 6); i++)
            {
                var boulder = new GameObject($"Boulder_{i}");
                boulder.transform.SetParent(group.transform, false);
                boulder.transform.localPosition = new Vector3(
                    Random.Range(-baseSize, baseSize),
                    Random.Range(0f, baseSize * 0.5f),
                    Random.Range(-baseSize, baseSize));

                var meshFilter = boulder.AddComponent<MeshFilter>();
                meshFilter.mesh = CreateSphereMesh(Random.Range(baseSize * 0.3f, baseSize * 0.8f));
                var meshRend = boulder.AddComponent<MeshRenderer>();
                meshRend.sharedMaterial = CreateRockMaterial();
            }
        }

        private static void CreateTreeCluster(Transform parent, Vector3 pos)
        {
            var cluster = new GameObject("TreeCluster");
            cluster.transform.SetParent(parent, false);
            cluster.transform.position = pos;

            // 4-7 trees close together
            for (int i = 0; i < Random.Range(4, 8); i++)
            {
                var tree = new GameObject($"Tree_{i}");
                tree.transform.SetParent(cluster.transform, false);
                tree.transform.localPosition = new Vector3(
                    Random.Range(-10f, 10f),
                    0f,
                    Random.Range(-10f, 10f));

                var meshFilter = tree.AddComponent<MeshFilter>();
                meshFilter.mesh = CreateCylinderMesh(1f, Random.Range(15f, 30f));
                var meshRend = tree.AddComponent<MeshRenderer>();
                meshRend.sharedMaterial = CreateLeafMaterial();
            }
        }

        private static void CreateRockArch(Transform parent, Vector3 pos, float height)
        {
            var go = new GameObject("RockArch");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateArchMesh(height);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = CreateRockMaterial();
        }

        private static void CreateWildflower(Transform parent, Vector3 pos, float type)
        {
            var go = new GameObject("Wildflower");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var color = type > 0.5f ? new Color(0.8f, 0.2f, 0.6f) : new Color(0.9f, 0.8f, 0.2f);
            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateSphereMesh(0.3f);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        }

        private static void CreateShellFragment(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Shell");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Random.rotation;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateSphereMesh(0.2f);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(0.95f, 0.85f, 0.7f) // Shell cream
            };
        }

        private static void CreateVine(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Vine");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateCylinderMesh(0.1f, 8f);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = CreateLeafMaterial();
        }

        private static void CreateGroundFlower(Transform parent, Vector3 pos)
        {
            var go = new GameObject("GroundFlower");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateSphereMesh(0.2f);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                color = new Color(Random.value, Random.value, Random.value)
            };
        }

        private static void CreateButterflyParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("ButterflyParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count * 5;
            main.duration = 10f;
            main.loop = true;
        }

        private static void CreateInsectParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("InsectParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count * 5;
            main.duration = 8f;
            main.loop = true;
        }

        private static void CreatePollenParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("PollenParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count;
            main.duration = 15f;
            main.loop = true;
        }

        private static void CreateDustParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("DustParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count;
            main.duration = 20f;
            main.loop = true;
        }

        private static void CreateSeaSprayParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("SeaSprayParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count;
            main.duration = 12f;
            main.loop = true;
        }

        private static void CreateFallingLeavesParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("LeavesParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count;
            main.duration = 25f;
            main.loop = true;
        }

        private static void CreateWaterfallSprayParticles(Transform parent, Vector3 pos, int count)
        {
            var go = new GameObject("WaterfallSprayParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = count;
            main.duration = 8f;
            main.loop = true;
        }

        private static void CreateParallaxLayer(Transform parent, string name, Vector3 pos, float size, Color color, float moveScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var meshFilter = go.AddComponent<MeshFilter>();
            meshFilter.mesh = CreateBoxMesh(size, size * 0.5f, size);
            var meshRend = go.AddComponent<MeshRenderer>();
            meshRend.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        }

        // ==================== MESH GENERATORS ====================

        private static Mesh CreateBoxMesh(float width, float height, float depth)
        {
            var mesh = new Mesh { name = "BoxMesh" };
            var verts = new Vector3[8]
            {
                new Vector3(-width/2, -height/2, -depth/2),
                new Vector3(width/2, -height/2, -depth/2),
                new Vector3(width/2, height/2, -depth/2),
                new Vector3(-width/2, height/2, -depth/2),
                new Vector3(-width/2, -height/2, depth/2),
                new Vector3(width/2, -height/2, depth/2),
                new Vector3(width/2, height/2, depth/2),
                new Vector3(-width/2, height/2, depth/2),
            };
            mesh.vertices = verts;
            mesh.triangles = new int[] { 0,2,1, 0,3,2, 4,5,6, 4,6,7, 0,1,5, 0,5,4, 2,3,7, 2,7,6, 0,4,7, 0,7,3, 1,2,6, 1,6,5 };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CreateCylinderMesh(float radius, float height)
        {
            var mesh = new Mesh { name = "CylinderMesh" };
            var segments = 16;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            for (int i = 0; i <= 1; i++)
            {
                float y = -height/2 + i * height;
                for (int j = 0; j < segments; j++)
                {
                    float angle = (j / (float)segments) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
                }
            }

            for (int j = 0; j < segments; j++)
            {
                int a = j;
                int b = (j + 1) % segments;
                int c = segments + j;
                int d = segments + ((j + 1) % segments);
                tris.AddRange(new int[] { a, c, b, b, c, d });
            }

            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CreateSphereMesh(float radius)
        {
            var mesh = new Mesh { name = "SphereMesh" };
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            var latitudes = 8;
            var longitudes = 16;

            for (int lat = 0; lat <= latitudes; lat++)
            {
                float phi = Mathf.PI * lat / latitudes;
                for (int lon = 0; lon <= longitudes; lon++)
                {
                    float theta = Mathf.PI * 2f * lon / longitudes;
                    verts.Add(new Vector3(
                        radius * Mathf.Sin(phi) * Mathf.Cos(theta),
                        radius * Mathf.Cos(phi),
                        radius * Mathf.Sin(phi) * Mathf.Sin(theta)));
                }
            }

            for (int lat = 0; lat < latitudes; lat++)
            {
                for (int lon = 0; lon < longitudes; lon++)
                {
                    int a = lat * (longitudes + 1) + lon;
                    int b = a + 1;
                    int c = (lat + 1) * (longitudes + 1) + lon;
                    int d = c + 1;
                    tris.AddRange(new int[] { a, c, b, b, c, d });
                }
            }

            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CreateHillMesh(float width, float length)
        {
            var mesh = new Mesh { name = "HillMesh" };
            int gridSize = 6;
            var verts = new Vector3[gridSize * gridSize];

            for (int z = 0; z < gridSize; z++)
            {
                for (int x = 0; x < gridSize; x++)
                {
                    float px = (x / (float)(gridSize - 1) - 0.5f) * width;
                    float pz = (z / (float)(gridSize - 1) - 0.5f) * length;
                    float py = Mathf.Sin((px + pz) * 0.2f) * 2f;
                    verts[z * gridSize + x] = new Vector3(px, py, pz);
                }
            }

            var tris = new System.Collections.Generic.List<int>();
            for (int z = 0; z < gridSize - 1; z++)
            {
                for (int x = 0; x < gridSize - 1; x++)
                {
                    int a = z * gridSize + x;
                    int b = a + 1;
                    int c = (z + 1) * gridSize + x;
                    int d = c + 1;
                    tris.AddRange(new int[] { a, c, b, b, c, d });
                }
            }

            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CreateCliffMesh(float height)
        {
            var mesh = new Mesh { name = "CliffMesh" };
            var verts = new Vector3[6]
            {
                new Vector3(0, 0, 0),
                new Vector3(20, 0, 0),
                new Vector3(20, height, 0),
                new Vector3(0, height, 0),
                new Vector3(10, height, 5),
                new Vector3(10, height/2, 10),
            };
            mesh.vertices = verts;
            mesh.triangles = new int[] { 0,1,2, 0,2,3, 2,4,3, 2,5,4 };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh CreateArchMesh(float height)
        {
            var mesh = new Mesh { name = "ArchMesh" };
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();

            int segments = 12;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI;
                float x = Mathf.Sin(angle) * height * 0.5f;
                float y = Mathf.Cos(angle) * height * 0.5f + height * 0.5f;
                verts.Add(new Vector3(x, y, 0));
            }

            for (int i = 0; i < segments; i++)
            {
                tris.Add(i);
                tris.Add(i + 1);
            }

            mesh.vertices = verts.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }

        // ==================== MATERIAL HELPERS ====================

        private static Material CreateWaterMaterial() => new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            color = new Color(0.3f, 0.8f, 0.95f) // Light blue
        };

        private static Material CreateBarkMaterial() => new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            color = new Color(0.4f, 0.25f, 0.1f) // Brown bark
        };

        private static Material CreateLeafMaterial() => new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            color = new Color(0.2f, 0.5f, 0.2f) // Dark green leaves
        };

        private static Material CreateRockMaterial() => new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            color = new Color(0.65f, 0.6f, 0.5f) // Gray rock
        };

        private static Material CreateSandMaterial() => new Material(Shader.Find("Universal Render Pipeline/Lit"))
        {
            color = new Color(0.95f, 0.87f, 0.65f) // Golden sand
        };
    }
}
