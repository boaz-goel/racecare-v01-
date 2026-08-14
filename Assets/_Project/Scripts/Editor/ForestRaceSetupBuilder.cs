using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.InputSystem;
using RacingProject.Track;
using RacingProject.UI;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>Chase-tag mode: runner bot flees, hunter pursues, minimap + soft vehicle contact.</summary>
    public static class ForestRaceSetupBuilder
    {
        private const string BotCarName = "BotCar";
        private const string HudName = "RaceTimerHud";
        private const string MinimapName = "ChaseMinimapHud";

        [MenuItem(RacingProjectMenuOrder.Root + "98 Legacy/12 · Setup Chase Tag Mode", priority = RacingProjectMenuOrder.LegacyRoot + 11)]
        public static void SetupFromMenu()
        {
            var track = GameObject.Find("Track_ForestSkill");
            if (track == null)
            {
                Debug.LogError("[CHASE] Track_ForestSkill not found — build the forest circuit first.");
                return;
            }

            var samples = ForestSkillCircuitBuilder.GetForestSamples();
            SetupChaseTagMode(track, samples);
            EditorSceneManager.MarkSceneDirty(track.scene);
            EditorSceneManager.SaveScene(track.scene);
            Debug.Log("[CHASE] Chase tag mode ready — bot flees ahead, minimap + tag meter active.");
        }

        // Legacy alias removed — use menu 12 · Setup Chase Tag Mode.

        public static void SetupBotOpponentAndRaceHud(GameObject trackRoot, SkillCircuitSpline.Sample[] samples) =>
            SetupChaseTagMode(trackRoot, samples);

        public static void SetupChaseTagMode(GameObject trackRoot, SkillCircuitSpline.Sample[] samples)
        {
            var path = trackRoot.GetComponent<TrackPathWaypoints>();
            if (path == null)
            {
                ForestSkillCircuitBuilder.BakePathWaypoints(trackRoot, samples);
                path = trackRoot.GetComponent<TrackPathWaypoints>();
            }

            BakeMinimap(trackRoot, path);

            ForestSkillCircuitBuilder.EnsureRoadMeshPhysics(trackRoot);

            var player = RealisticControlApplier.FindPlayerCar();
            if (player == null)
            {
                Debug.LogWarning("[CHASE] No PlayerCar — skipping chase setup.");
                return;
            }

            EnsureVehicleContact(player);
            PlacePlayerAtStart(player, samples);

            var bot = EnsureRunnerBot(player, path, samples);
            EnsureVehicleContact(bot);

            WireBotLapTracker(trackRoot, bot);
            EnsureRaceHud(player, bot);
            EnsureMinimapHud(player.transform, bot.transform, trackRoot);
            EnsurePhysicsBootstrap();
        }

        private static void BakeMinimap(GameObject trackRoot, TrackPathWaypoints path)
        {
            var mini = trackRoot.GetComponent<MinimapPathData>();
            if (mini == null) mini = trackRoot.AddComponent<MinimapPathData>();
            if (path != null) mini.BakeFromWaypoints(path);
            EditorUtility.SetDirty(mini);
        }

        private static void PlacePlayerAtStart(GameObject player, SkillCircuitSpline.Sample[] samples)
        {
            VehicleSpawnPlacement.PlaceOnSample(player, samples[0], lateralOffset: 0f,
                ForestSkillCircuitBuilder.SurfaceLiftMeters);
        }

        private static GameObject EnsureRunnerBot(GameObject player, TrackPathWaypoints path,
            SkillCircuitSpline.Sample[] samples)
        {
            var existing = GameObject.Find(BotCarName);
            if (existing != null) Object.DestroyImmediate(existing);

            var bot = Object.Instantiate(player);
            bot.name = BotCarName;

            Object.DestroyImmediate(bot.GetComponent<PlayerVehicleInput>());
            var oldDriver = bot.GetComponent<SplineFollowBotDriver>();
            if (oldDriver != null) Object.DestroyImmediate(oldDriver);

            var runner = bot.GetComponent<ChaseRunnerBotDriver>();
            if (runner == null) runner = bot.AddComponent<ChaseRunnerBotDriver>();

            var driverSo = new SerializedObject(runner);
            driverSo.FindProperty("_path").objectReferenceValue = path;
            driverSo.FindProperty("_hunter").objectReferenceValue = player.transform;
            driverSo.FindProperty("_lookaheadMeters").floatValue = 30f;
            driverSo.FindProperty("_baseSpeedKmh").floatValue = 122f;
            driverSo.FindProperty("_fleeSpeedKmh").floatValue = 152f;
            driverSo.FindProperty("_panicSpeedKmh").floatValue = 168f;
            driverSo.FindProperty("_evadeLateralMeters").floatValue = 0.9f;
            driverSo.FindProperty("_steerGain").floatValue = 1.28f;
            driverSo.FindProperty("_cornerSpeedScale").floatValue = 0.72f;
            driverSo.FindProperty("_startDelaySeconds").floatValue = 0.35f;
            driverSo.ApplyModifiedPropertiesWithoutUndo();
            runner.SetPath(path);
            runner.SetHunter(player.transform);

            var controller = bot.GetComponent<VehicleController>();
            if (controller != null)
            {
                var ctrlSo = new SerializedObject(controller);
                ctrlSo.FindProperty("_inputSource").objectReferenceValue = runner;
                ctrlSo.ApplyModifiedPropertiesWithoutUndo();
            }

            TintBotBody(bot, new Color(0.18f, 0.42f, 0.92f));

            var botSample = ForestSkillCircuitBuilder.GetSampleAtLapFraction(samples, 0.085f);
            VehicleSpawnPlacement.PlaceOnSample(bot, botSample, lateralOffset: 9f,
                ForestSkillCircuitBuilder.SurfaceLiftMeters);

            EditorUtility.SetDirty(bot);
            return bot;
        }

        private static void EnsureVehicleContact(GameObject car)
        {
            if (car.GetComponent<VehicleContactResolver>() == null)
                car.AddComponent<VehicleContactResolver>();
        }

        private static void EnsurePhysicsBootstrap()
        {
            var rm = GameObject.Find("RaceManager");
            if (rm == null) return;
            // Runtime type applies via RuntimeInitializeOnLoadMethod; this marks scene ready.
            EditorUtility.SetDirty(rm);
        }

        private static void TintBotBody(GameObject bot, Color color)
        {
            var body = bot.transform.Find("Body");
            if (body == null) return;
            var renderer = body.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            mat.SetFloat("_Smoothness", 0.35f);
            renderer.sharedMaterial = mat;
        }

        private static void EnsureRaceHud(GameObject player, GameObject bot)
        {
            var existing = GameObject.Find(HudName);
            if (existing != null) Object.DestroyImmediate(existing);

            var hudGo = new GameObject(HudName);
            var hud = hudGo.AddComponent<RaceTimerHud>();

            var rm = GameObject.Find("RaceManager");
            LapTracker playerLap = null;
            LapTracker botLap = null;
            if (rm != null)
            {
                var trackers = rm.GetComponents<LapTracker>();
                if (trackers.Length > 0) playerLap = trackers[0];
                if (trackers.Length > 1) botLap = trackers[1];
            }

            VehicleController playerCtrl = player != null ? player.GetComponent<VehicleController>() : null;
            VehicleController botCtrl = bot != null ? bot.GetComponent<VehicleController>() : null;

            var so = new SerializedObject(hud);
            so.FindProperty("_playerLap").objectReferenceValue = playerLap;
            so.FindProperty("_botLap").objectReferenceValue = botLap;
            so.FindProperty("_playerVehicle").objectReferenceValue = playerCtrl;
            so.FindProperty("_botVehicle").objectReferenceValue = botCtrl;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static void EnsureMinimapHud(Transform hunter, Transform runner, GameObject trackRoot)
        {
            var existing = GameObject.Find(MinimapName);
            if (existing != null) Object.DestroyImmediate(existing);

            var go = new GameObject(MinimapName);
            var hud = go.AddComponent<ChaseMinimapHud>();
            var mini = trackRoot.GetComponent<MinimapPathData>();
            var so = new SerializedObject(hud);
            so.FindProperty("_path").objectReferenceValue = mini;
            so.FindProperty("_hunter").objectReferenceValue = hunter;
            so.FindProperty("_runner").objectReferenceValue = runner;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static void WireBotLapTracker(GameObject trackRoot, GameObject bot)
        {
            var rm = GameObject.Find("RaceManager");
            if (rm == null) return;

            var botCollider = bot.GetComponent<BoxCollider>();
            if (botCollider == null) return;

            var trackers = rm.GetComponents<LapTracker>();
            LapTracker botTracker = trackers.Length > 1 ? trackers[1] : rm.AddComponent<LapTracker>();

            var gates = trackRoot.GetComponentsInChildren<Checkpoint>();
            System.Array.Sort(gates, (a, b) => a.Index.CompareTo(b.Index));

            var so = new SerializedObject(botTracker);
            so.FindProperty("_totalLaps").intValue = 999;
            so.FindProperty("_playerCollider").objectReferenceValue = botCollider;
            var arr = so.FindProperty("_checkpoints");
            arr.arraySize = gates.Length;
            for (int i = 0; i < gates.Length; i++)
                arr.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(botTracker);
        }
    }
}
