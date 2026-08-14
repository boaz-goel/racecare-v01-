using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using RacingProject.Track;

/// <summary>
/// Track v2 Setup - Comprehensive track building and configuration
///
/// FEATURES:
/// - Imports Track_v2_Professional.fbx from Assets/_Project/Models/Tracks/
/// - 6 sections with distinct elevation profiles (0-50m vertical)
/// - Banking curves (10-22 degrees) for skill-based racing
/// - 5 color-coded asphalt sections (Cyan, Gold, Purple, Deep Blue, Neon Green)
/// - Automatic MeshCollider setup (non-convex for track surface accuracy)
/// - Material assignment to track sections
/// - 5 checkpoints for lap validation with Checkpoint component
/// - Bot AI path configuration (14 waypoints)
/// - TrackPathWaypoints for bot navigation
///
/// USAGE:
/// Tools → Racing Project → Track v2 Setup (Professional Edition)
/// </summary>
public class TrackV2Setup : EditorWindow
{
    private const string FBX_PATH = "Assets/_Project/Models/Tracks/Track_v2_Professional.fbx";
    private const string MATERIALS_PATH = "Assets/_Project/Materials/Tracks/";

    [MenuItem("Tools/Racing Project/Track v2 Setup (Professional Edition)")]
    public static void SetupTrackV2()
    {
        Debug.Log("[TRACK v2] Starting professional track setup...");

        if (EditorApplication.isPlaying)
        {
            Debug.LogError("[TRACK v2] Exit Play Mode first.");
            return;
        }

        // Step 1: Import FBX
        Debug.Log("[TRACK v2] Step 1: Importing Track_v2_Professional.fbx...");
        GameObject trackMeshPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FBX_PATH);
        if (trackMeshPrefab == null)
        {
            Debug.LogError($"[TRACK v2] FAIL - Cannot find FBX at {FBX_PATH}");
            return;
        }

        GameObject trackMesh = PrefabUtility.InstantiatePrefab(trackMeshPrefab) as GameObject;
        if (trackMesh == null)
        {
            Debug.LogError("[TRACK v2] FAIL - Could not instantiate FBX");
            return;
        }

        trackMesh.name = "Track_v2_Professional";
        trackMesh.transform.position = Vector3.zero;
        trackMesh.transform.rotation = Quaternion.identity;
        trackMesh.transform.localScale = Vector3.one;
        trackMesh.tag = "Track";

        Debug.Log("[TRACK v2] ✓ FBX imported and positioned at origin");

        // Step 2: Setup MeshCollider
        Debug.Log("[TRACK v2] Step 2: Setting up MeshCollider...");
        MeshCollider meshCollider = trackMesh.GetComponent<MeshCollider>();
        if (meshCollider == null)
        {
            meshCollider = trackMesh.AddComponent<MeshCollider>();
        }
        meshCollider.convex = false; // Non-convex for accurate track surface collision
        // `cookForFasterSimulation` was removed from Unity years ago; cooking hints now live
        // in the cookingOptions flag set. This line never surfaced as an error because the
        // script's .meta carried a hand-typed, non-hex GUID, so Unity discarded the whole
        // file on every import (2026-08-05).
        meshCollider.cookingOptions |= MeshColliderCookingOptions.CookForFasterSimulation;
        EditorUtility.SetDirty(meshCollider);
        Debug.Log("[TRACK v2] ✓ MeshCollider configured (Convex: OFF, Cook for Faster Simulation: ON)");

        // Step 3: Apply Materials to track sections
        Debug.Log("[TRACK v2] Step 3: Applying materials to track sections...");
        ApplyTrackMaterials(trackMesh);
        Debug.Log("[TRACK v2] ✓ Materials applied to sections");

        // Step 4: Create checkpoints (empty GameObject root)
        GameObject checkpointsGO = new GameObject("Checkpoints");
        checkpointsGO.transform.SetParent(trackMesh.transform);

        Vector3[] checkpointPositions = new Vector3[]
        {
            new Vector3(350, 300, 0),      // Start
            new Vector3(550, 380, 50),    // Peak
            new Vector3(650, 370, 50),    // Loop
            new Vector3(800, 400, 25),    // Technical
            new Vector3(1250, 200, 5)     // Finish
        };

        string[] checkpointNames = new string[] { "Start", "Peak", "Loop", "Technical", "Finish" };

        for (int i = 0; i < checkpointPositions.Length; i++)
        {
            GameObject checkpoint = new GameObject($"Checkpoint_{i}_{checkpointNames[i]}");
            checkpoint.transform.SetParent(checkpointsGO.transform);
            checkpoint.transform.position = checkpointPositions[i];

            // Add trigger collider
            SphereCollider collider = checkpoint.AddComponent<SphereCollider>();
            collider.radius = 30f;
            collider.isTrigger = true;

            // Add Checkpoint component
            Checkpoint checkpointComponent = checkpoint.AddComponent<Checkpoint>();
            // Use reflection to set the private _index field
            var indexField = typeof(Checkpoint).GetField("_index",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (indexField != null)
                indexField.SetValue(checkpointComponent, i);

            // Set start as finish line
            if (i == 0)
            {
                var isFinishField = typeof(Checkpoint).GetField("_isFinishLine",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (isFinishField != null)
                    isFinishField.SetValue(checkpointComponent, true);
            }

            EditorUtility.SetDirty(checkpoint);
            checkpoint.tag = "TrackCheckpoint";
        }

        Debug.Log("[TRACK v2] ✓ Checkpoints created and configured: " + checkpointPositions.Length);

        // Step 5: Create bot path waypoints and TrackPathWaypoints component
        GameObject botPathGO = new GameObject("BotPath");
        botPathGO.transform.SetParent(trackMesh.transform);

        Vector3[] botPathPoints = new Vector3[]
        {
            new Vector3(350, 300, 0),
            new Vector3(450, 300, 15),
            new Vector3(550, 380, 50),
            new Vector3(600, 400, 55),
            new Vector3(550, 370, 50),
            new Vector3(650, 370, 50),
            new Vector3(750, 400, 35),
            new Vector3(800, 400, 25),
            new Vector3(900, 400, 20),
            new Vector3(1000, 300, 15),
            new Vector3(1100, 250, 10),
            new Vector3(1250, 200, 5),
            new Vector3(1350, 180, 2),
            new Vector3(1450, 160, 0)
        };

        List<Transform> waypointTransforms = new List<Transform>();
        for (int i = 0; i < botPathPoints.Length; i++)
        {
            GameObject waypoint = new GameObject($"BotWaypoint_{i}");
            waypoint.transform.SetParent(botPathGO.transform);
            waypoint.transform.position = botPathPoints[i];
            waypointTransforms.Add(waypoint.transform);
        }

        // Add TrackPathWaypoints component to botPathGO for AI navigation
        TrackPathWaypoints trackPathWaypoints = botPathGO.AddComponent<TrackPathWaypoints>();

        // Convert waypoints to spline samples for TrackPathWaypoints
        SkillCircuitSpline.Sample[] samples = CreateSamplesFromWaypoints(botPathPoints, waypointTransforms);
        trackPathWaypoints.SetFromSamples(samples, stride: 1);

        EditorUtility.SetDirty(trackPathWaypoints);

        Debug.Log("[TRACK v2] ✓ Bot path waypoints created: " + botPathPoints.Length);
        Debug.Log("[TRACK v2] ✓ TrackPathWaypoints component added");

        // Step 6: Mark track mesh as dirty and save
        EditorUtility.SetDirty(trackMesh);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

        Debug.Log("[TRACK v2] ========================================");
        Debug.Log("[TRACK v2] PASS - Professional track v2 successfully integrated!");
        Debug.Log("[TRACK v2] ========================================");
        Debug.Log("[TRACK v2] ✓ Track mesh imported and positioned at origin");
        Debug.Log("[TRACK v2] ✓ MeshCollider configured (non-convex)");
        Debug.Log("[TRACK v2] ✓ Materials applied to 5 sections");
        Debug.Log("[TRACK v2] ✓ 5 checkpoints created with Checkpoint component");
        Debug.Log("[TRACK v2] ✓ 14 bot waypoints created with TrackPathWaypoints");
        Debug.Log("[TRACK v2] ✓ Scene saved");
        Debug.Log("[TRACK v2] ========================================");
    }

    private static void ApplyTrackMaterials(GameObject trackMesh)
    {
        // Material names as they exist in the project
        string[] materialNames = new string[]
        {
            "Track_v2_Section_1_Cyan",
            "Track_v2_Section_2_Gold",
            "Track_v2_Section_3_Purple",
            "Track_v2_Section_4_DeepBlue",
            "Track_v2_Section_5_NeonGreen"
        };

        MeshRenderer meshRenderer = trackMesh.GetComponent<MeshRenderer>();
        if (meshRenderer == null)
        {
            Debug.LogWarning("[TRACK v2] No MeshRenderer found on track mesh. Materials not applied.");
            return;
        }

        Material[] materials = new Material[materialNames.Length];
        for (int i = 0; i < materialNames.Length; i++)
        {
            string matPath = MATERIALS_PATH + materialNames[i] + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                materials[i] = mat;
                Debug.Log($"[TRACK v2] ✓ Loaded material: {materialNames[i]}");
            }
            else
            {
                Debug.LogWarning($"[TRACK v2] Material not found: {matPath}");
            }
        }

        meshRenderer.materials = materials;
        EditorUtility.SetDirty(meshRenderer);
    }

    private static SkillCircuitSpline.Sample[] CreateSamplesFromWaypoints(Vector3[] positions, List<Transform> transforms)
    {
        if (positions == null || positions.Length == 0)
            return System.Array.Empty<SkillCircuitSpline.Sample>();

        var samples = new SkillCircuitSpline.Sample[positions.Length];
        float distanceAccum = 0f;

        for (int i = 0; i < positions.Length; i++)
        {
            Vector3 tangent = Vector3.forward;
            if (positions.Length > 1)
            {
                int nextIdx = (i + 1) % positions.Length;
                tangent = (positions[nextIdx] - positions[i]).normalized;
                if (tangent.sqrMagnitude < 0.01f)
                    tangent = Vector3.forward;
            }

            // Calculate distance along the path
            if (i > 0)
                distanceAccum += Vector3.Distance(positions[i - 1], positions[i]);

            samples[i] = new SkillCircuitSpline.Sample
            {
                Center = positions[i],
                Tangent = tangent,
                Right = Vector3.Cross(Vector3.up, tangent).normalized,
                Up = Vector3.up,
                Distance = distanceAccum,
                Curvature = 0f,
                Radius = float.PositiveInfinity,
                CeilSpeed = 30f, // m/s default speed hint
                BankDegrees = 0f
            };
        }

        return samples;
    }
    
    [System.Serializable]
    private struct TrackSection
    {
        public string name;
        public string colorName;
        public int distStart;
        public int distEnd;
        public int elevStart;
        public int elevEnd;
        public int banking;
        public int width;
    }
}
