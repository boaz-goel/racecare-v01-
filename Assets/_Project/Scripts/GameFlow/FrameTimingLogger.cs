using UnityEngine;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// TEST_LAB §6: Logs [PERF] fps/GC data every 5s so driver.ps1 telemetry can
    /// verify the 60fps sustained budget on device. Self-spawns on game start.
    /// </summary>
    public class FrameTimingLogger : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Spawn()
    {
        var go = new GameObject("FrameTimingLogger");
        DontDestroyOnLoad(go);
        go.AddComponent<FrameTimingLogger>();
    }

    private const float LogInterval = 5f;
        private const int TargetFps = 60;

        private float _timer;
        private int _frameCount;
        private float _worstDt;
        private long _gcBefore;

        private void Start()
        {
            _gcBefore = System.GC.GetTotalMemory(false);
            Application.targetFrameRate = TargetFps;
        }

        private void Update()
        {
            _frameCount++;
            if (Time.unscaledDeltaTime > _worstDt)
                _worstDt = Time.unscaledDeltaTime;

            _timer += Time.unscaledDeltaTime;
            if (_timer < LogInterval) return;

            float avgFps = _frameCount / _timer;
            float worstMs = _worstDt * 1000f;
            long gcNow = System.GC.GetTotalMemory(false);
            long gcDelta = gcNow - _gcBefore;

            string verdict = avgFps >= TargetFps - 2f ? "OK" : "WARN";
            Debug.Log($"[PERF] avgFPS={avgFps:F1} worstFrame={worstMs:F1}ms gcAlloc={gcDelta / 1024}KB verdict={verdict}");

            _timer = 0f;
            _frameCount = 0;
            _worstDt = 0f;
            _gcBefore = gcNow;
        }
    }
}
