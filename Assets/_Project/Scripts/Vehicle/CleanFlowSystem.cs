using UnityEngine;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// FLOW — the clean-driving chase (Boaz): as long as you touch NOTHING, your
    /// speed ceiling slowly rises — up to +20% for a near-perfect lap (~95s of clean,
    /// fast, on-asphalt driving). One hit on a wall, obstacle, or car resets it to
    /// zero; running off-road bleeds it. The bonus feeds VehicleController's
    /// EffectiveMaxSpeed, so every limiter honors it. Skill IS the speed.
    /// Player-only by design: bots keep their fixed tiers so the ladder stays fair.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class CleanFlowSystem : MonoBehaviour
    {
        public static CleanFlowSystem Player { get; private set; }

        public float Flow01 { get; private set; }

        private const float BuildSeconds = 95f; // ≈ one clean lap from 0 to full
        // Speed bonus HALVED (Boaz: the car "gets lost" as flow ramps — +20% top
        // speed overwhelmed the twisty corners). And flow now also buys GRIP, so the
        // extra speed stays PLANTED — "fast and controllable", the original ask.
        private const float MaxSpeedBonus = 0.10f;
        private const float MaxGripBonus = 0.28f;   // extra downforce/grip at full flow

        private VehicleController _vc;
        private int _milestone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = GameObject.Find("PlayerCar");
            if (go != null && go.GetComponent<CleanFlowSystem>() == null &&
                go.GetComponent<VehicleController>() != null)
                go.AddComponent<CleanFlowSystem>();
        }

        private void Awake()
        {
            _vc = GetComponent<VehicleController>();
            if (name == "PlayerCar") Player = this;
        }

        // FLOW is OFF by default (Boaz: the car "loses grip" as flow ramps — it speeds
        // you up the longer you drive clean, which destabilizes the twisty corners).
        // Disabled until the BASE car feel is locked in the editor; then FLOW returns
        // grippy + gentle. Flip via PlayerPrefs "rq_flow_enabled" = 1 to A/B test.
        private static bool Enabled => PlayerPrefs.GetInt("rq_flow_enabled", 0) == 1;

        private void FixedUpdate()
        {
            if (_vc == null || _vc.Data == null) return;
            if (!Enabled)
            {
                if (Flow01 != 0f) { Flow01 = 0f; _vc.SetFlowSpeedBonus01(0f); _vc.SetFlowGripBonus01(0f); }
                return; // no speed/grip bonus — pure base tuning, stable
            }

            float max = Mathf.Max(1f, _vc.Data.maxSpeed);
            bool onTrack = _vc.SurfaceSpeedMultiplier >= 0.92f; // asphalt / kerb only
            bool committed = _vc.CurrentSpeed > max * 0.35f;    // cruising doesn't count

            if (onTrack && committed && _vc.GroundedWheelCount >= 3)
                Flow01 = Mathf.Min(1f, Flow01 + Time.fixedDeltaTime / BuildSeconds);
            else if (!onTrack)
                Flow01 = Mathf.Max(0f, Flow01 - Time.fixedDeltaTime / 5f); // grass bleeds it

            _vc.SetFlowSpeedBonus01(Flow01 * MaxSpeedBonus);
            _vc.SetFlowGripBonus01(Flow01 * MaxGripBonus); // grip rises WITH speed → planted

            // celebrate every quarter step so the chase is FELT
            int ms = Mathf.FloorToInt(Flow01 * 4f);
            if (ms > _milestone && Flow01 > 0.05f)
            {
                _milestone = ms;
                RacingProject.UI.DriveEncouragementHud.Notify(
                    $"FLOW +{Mathf.RoundToInt(Flow01 * MaxSpeedBonus * 100f)}% GRIP+SPEED");
            }
        }

        private void OnCollisionEnter(Collision col)
        {
            if (col.relativeVelocity.magnitude < 2.5f) return; // resting contact, not a hit

            // the ROAD is not "something": landing off a crest or kissing a kerb with
            // the chassis keeps flow. Walls and obstacles break it.
            if (col.collider != null &&
                col.collider.TryGetComponent(out RacingProject.Track.TrackSurfaceProfile p) &&
                p.Kind != RacingProject.Track.TrackSurfaceProfile.SurfaceKind.Barrier)
                return;

            // ANOTHER CAR IS NOT A MISTAKE (Boaz's ruling, 2026-08-07: car contact is
            // NEUTRAL — not rewarded, not punished, just physics).
            //
            // This was a live fairness bug, not a tuning choice. OnCollisionEnter fires on
            // BOTH bodies, so when somebody rammed you from behind, YOU lost your Flow
            // bonus — grip and speed, gone, for something you did not do. GAME_DESIGN §1
            // forbids exactly that: outcomes must follow from the player's own skill.
            //
            // Because contact is neutral there is no fault to compute and nothing to
            // punish on either side. The rammer keeps their Flow too — the physics push
            // is the whole consequence, and that is the decision.
            if (col.collider != null &&
                col.collider.GetComponentInParent<VehicleController>() != null)
                return;

            if (Flow01 > 0.1f)
                RacingProject.UI.DriveEncouragementHud.Notify("FLOW LOST");
            Flow01 = 0f;
            _milestone = 0;
            _vc.SetFlowSpeedBonus01(0f);
        }
    }
}
