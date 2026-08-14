using UnityEngine;
using UnityEngine.SceneManagement;

namespace RacingProject.GameFlow
{
    /// <summary>First scene — spins up flow driver and jumps to loading.</summary>
    public class BootLoader : MonoBehaviour
    {
        [SerializeField] private float _delaySeconds = 0.35f;

        private void Awake()
        {
            SceneFlowDriver.EnsureExists();
            Application.targetFrameRate = 60;

            // With Editor Settings → Enter Play Mode Options → Reload Domain
            // disabled, C# statics survive Stop/Play — LoadingScreenController's
            // NextScene keeps whatever GoTo() last set it to (a race track, a cup
            // round...). Boot only ever runs at a true cold start, so a fresh boot
            // must always land back on the main menu, not replay the last session's
            // destination. This was the "race still starts on the old track instead
            // of the menu" bug.
            LoadingScreenController.NextScene = null;

            // ONE-TIME track override (Boaz 2026-08-04). The phone had "rq_track" saved from
            // a previous session, so Start Race kept loading the city no matter what shipped
            // in the build. Uninstalling would clear it but would also wipe rating, cup
            // progress and garage state, so instead this fires exactly once per stamp key and
            // then never again — the player's own choices are respected from then on.
            //
            // Bump the key to point a future build at a different track. Delete the block
            // once the garage's track picker is reachable on device.
            // Bumped from _volcano_v1: the stamp is per-target, so a new key is what makes the
            // override fire once more on a phone that already consumed the previous one.
            const string OverrideStamp = "rq_forced_track_pirate_v1";
            if (PlayerPrefs.GetInt(OverrideStamp, 0) == 0)
            {
                GameSession.SelectedTrack = "Race_PirateIsland";
                PlayerPrefs.SetInt(OverrideStamp, 1);
                PlayerPrefs.Save();
                Debug.Log("[BOOT] one-time override: selected track -> Race_PirateIsland");
            }
        }

        private void Start()
        {
            Invoke(nameof(GoLoading), _delaySeconds);
        }

        private void GoLoading()
        {
            var settings = GameFlowSettings.Instance;
            string target = settings != null ? settings.loadingScene : "Loading";
            SceneManager.LoadScene(target);
        }
    }
}
