using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using RacingProject.InputSystem;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Spawns the competitor grid: clones of the player car in four skill tiers —
    /// leaders push ~165 km/h with brave cornering, backmarkers cruise ~115 with early
    /// braking — so the pack naturally stretches out and there's always someone to fight.
    /// Re-run after every track rebuild (bots grid to the new start line).
    /// </summary>
    public static class BotGridBuilder
    {
        private const int BotCount = 12;

        private static readonly Color[] BodyColors =
        {
            new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.15f), new Color(0.25f, 0.7f, 0.35f),
            new Color(0.9f, 0.45f, 0.1f), new Color(0.55f, 0.3f, 0.75f), new Color(0.15f, 0.7f, 0.7f),
            new Color(0.92f, 0.92f, 0.94f), new Color(0.25f, 0.28f, 0.34f), new Color(0.85f, 0.3f, 0.55f),
            new Color(0.6f, 0.75f, 0.2f), new Color(0.5f, 0.55f, 0.95f), new Color(0.75f, 0.55f, 0.35f)
        };

        [MenuItem(RacingProjectMenuOrder.Root + "10 Tracks/34 · Spawn Bot Grid (12)", priority = 149)]
        public static void Spawn()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[BOTS] Exit Play Mode first.");
                return;
            }

            var player = GameObject.Find("PlayerCar");
            var path = Object.FindFirstObjectByType<TrackPathWaypoints>();
            if (player == null || path == null || path.Count < 8)
            {
                Debug.LogError("[BOTS] Need PlayerCar + a built track (run a track build first).");
                return;
            }

            var oldGrid = GameObject.Find("RaceGrid");
            if (oldGrid != null) Object.DestroyImmediate(oldGrid);
            var grid = new GameObject("RaceGrid");

            // GRID ORDER (the qualifying hook): slot 0 is the row right behind the player.
            // Today the order is simply bot index = skill tier (fastest first — a provisional
            // "qualifying result"). When real qualifying exists, sort bots by their fastest
            // lap and pass that order here; the player's own slot can join the same list.
            // PLAYER ON THE GRID (Boaz: "place our car with the bot location"): the
            // player takes POLE — slot 0 of the same staggered formation — instead of
            // sitting alone on the start line ahead of everyone.
            var slots = ComputeGridSlots(path, BotCount + 1);
            player.transform.SetPositionAndRotation(slots[0].Position, slots[0].Rotation);
            var playerReset = player.GetComponent<VehicleResetController>();
            if (playerReset != null)
            {
                // keep the grid slot at Play start — the road-spawn snap would pull
                // the player out of formation
                var pso = new SerializedObject(playerReset);
                pso.FindProperty("_autoPlaceAtStart").boolValue = false;
                pso.ApplyModifiedPropertiesWithoutUndo();
            }

            for (int i = 0; i < BotCount; i++)
            {
                var bot = Object.Instantiate(player);
                bot.name = $"Bot_{i}";
                bot.transform.SetParent(grid.transform, true);

                // Replace the human input with the spline follower.
                var human = bot.GetComponent<PlayerVehicleInput>();
                if (human != null) Object.DestroyImmediate(human);
                var audio = bot.GetComponent<RacingProject.GameFlow.EngineLoopAudio>();
                if (audio != null) Object.DestroyImmediate(audio);
                // TurboWhistleAudio STAYS on bots: it self-configures as a whisper-quiet
                // 3D voice for Bot_* names — rivals are audible only up close.
                var audioSrc = bot.GetComponent<AudioSource>();
                if (audioSrc != null) Object.DestroyImmediate(audioSrc);

                var driver = bot.AddComponent<SplineFollowBotDriver>();
                driver.SetPath(path);

                // Skill tiers: 0-2 leaders, 3-6 midfield, 7-9 chasers, 10-11 backmarkers.
                // Clear hierarchy: every bot has a DISTINCT ability — the fast ones genuinely win.
                float tier01 = i / (float)(BotCount - 1);

                // CATCH-UP HANDICAP (Boaz, 2026-07-29): "give the last car more chance,
                // keep the competition." This is a FIXED grid-slot handicap, baked in
                // here at build time — identical every race, never reactive to who's
                // actually winning mid-race — so it stays outside GAME_DESIGN.md's
                // "zero randomness in race outcomes / no rubber-banding" law (that bans
                // LIVE position-based rubber-banding, not a declared starting handicap,
                // same as a real motorsport Balance of Performance table). Scales
                // smoothly from 0 at the pole bot (i=0) to full at the last bot
                // (i=BotCount-1) — "equal, dynamic" across the whole grid, not just the
                // very back marker.
                float catchUp01 = tier01;
                const float CatchUpSpeedKmh = 15f;      // "add 15 kph to last car"
                const float CatchUpCornerCap = 0.90f;   // "the last can a longer turbo" proxy — sustains more corner speed
                const float CatchUpMessinessScale = 0.55f; // "give more control to the last car"

                var dso = new SerializedObject(driver);
                // COMPETITIVE field: leaders genuinely chase the player's 330 cap, and even
                // backmarkers keep race pace — nobody cruises.
                // PLAYER-PACE: leaders run at the player's ceiling — beat them with skill
                // through corners and crests, not straight-line advantage.
                float targetSpeedKmh = Mathf.Lerp(326f, 238f, tier01) + CatchUpSpeedKmh * catchUp01;
                float cornerSpeedScale = Mathf.Lerp(
                    Mathf.Lerp(0.87f, 0.68f, tier01), CatchUpCornerCap, catchUp01);
                float messiness = Mathf.Lerp(0.25f, 0.85f, tier01) *
                                   Mathf.Lerp(1f, CatchUpMessinessScale, catchUp01);

                dso.FindProperty("_targetSpeedKmh").floatValue = targetSpeedKmh;
                dso.FindProperty("_cornerSpeedScale").floatValue = cornerSpeedScale;
                dso.FindProperty("_lookaheadMeters").floatValue = Mathf.Lerp(36f, 26f, tier01);
                dso.FindProperty("_steerGain").floatValue = 1.45f; // hug the asphalt, no corner-cutting
                dso.FindProperty("_startDelaySeconds").floatValue = 0.1f + tier01 * 0.5f;
                dso.FindProperty("_speedJitter").floatValue = 0.02f;
                // Leaders are tidy, backmarkers are chaos — everyone is at least a little human.
                dso.FindProperty("_messiness").floatValue = messiness;
                // THE ACES: the top three run the PERFECT line — flat out, apex-hunting,
                // asphalt only, zero mistakes. Beat them or learn from them.
                dso.FindProperty("_perfectLine").boolValue = i < 3;
                if (i < 3)
                {
                    dso.FindProperty("_targetSpeedKmh").floatValue = 330f;
                    dso.FindProperty("_cornerSpeedScale").floatValue = 0.92f;
                    dso.FindProperty("_lookaheadMeters").floatValue = 42f;
                    dso.FindProperty("_startDelaySeconds").floatValue = 0.05f + i * 0.04f;
                }
                dso.ApplyModifiedPropertiesWithoutUndo();

                var vso = new SerializedObject(bot.GetComponent<VehicleController>());
                vso.FindProperty("_inputSource").objectReferenceValue = driver;
                vso.ApplyModifiedPropertiesWithoutUndo();

                // CRITICAL: without this, VehicleResetController.Start() teleports every bot
                // to the shared road spawn — the whole grid piles onto one point.
                var reset = bot.GetComponent<VehicleResetController>();
                if (reset != null)
                {
                    var rso = new SerializedObject(reset);
                    rso.FindProperty("_autoPlaceAtStart").boolValue = false;
                    rso.ApplyModifiedPropertiesWithoutUndo();
                }

                // Grid slot from the planner: guaranteed ON the asphalt, staggered
                // F1-style. Slot 0 is the player's — bots fill the rows behind.
                var slot = slots[i + 1];
                bot.transform.SetPositionAndRotation(slot.Position, slot.Rotation);

                // Livery: body color + matching helmet visor stays dark.
                var body = bot.transform.Find("Body");
                var renderer = body != null ? body.GetComponent<MeshRenderer>() : null;
                if (renderer != null && renderer.sharedMaterials.Length > 0)
                {
                    var mats = renderer.sharedMaterials;
                    var tinted = new Material(mats[0]) { color = BodyColors[i % BodyColors.Length] };
                    mats[0] = tinted;
                    renderer.sharedMaterials = mats;
                }
            }

            // Live ranking + HUD badge ride on the grid object.
            grid.AddComponent<RacePositionTracker>();
            grid.AddComponent<RacingProject.UI.RacePositionsHud>();

            EditorSceneManager.MarkSceneDirty(grid.scene);
            Debug.Log($"[BOTS] Grid ready — {BotCount} competitors in 4 skill tiers. Re-run after track rebuilds.");
        }

        private struct GridSlot
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        /// <summary>
        /// Walks REAL distance backward along the centerline from the start (index stepping
        /// drifts through corners and threw cars off the road): staggered two-wide rows,
        /// 7m apart, lateral ±3m — always well inside the 28m asphalt.
        /// </summary>
        private static GridSlot[] ComputeGridSlots(TrackPathWaypoints path, int count)
        {
            var slots = new GridSlot[count];
            int idx = 0;               // start line; we walk backward through the wrap
            float walked = 0f;
            float nextRowAt = 8f;      // first bot row starts 8m behind the player
            int slot = 0;

            for (int guard = 0; guard < path.Count * 2 && slot < count; guard++)
            {
                int prev = ((idx - 1) % path.Count + path.Count) % path.Count;
                walked += Vector3.Distance(path.GetCenter(idx), path.GetCenter(prev));
                idx = prev;

                if (walked < nextRowAt) continue;
                nextRowAt += 7f;

                Vector3 center = path.GetCenter(idx);
                Vector3 next = path.GetCenter((idx + 1) % path.Count);
                Vector3 tangent = (next - center).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tangent);
                var rot = Quaternion.LookRotation(tangent, Vector3.up);

                // Two cars per row, staggered like a real grid.
                for (int col = 0; col < 2 && slot < count; col++)
                {
                    float lateral = (col == 0 ? -3f : 3f);
                    slots[slot] = new GridSlot
                    {
                        Position = center + right * lateral + Vector3.up * 1.1f,
                        Rotation = rot
                    };
                    slot++;
                }
            }
            return slots;
        }
    }
}
