using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RacingProject.GameFlow
{
    /// <summary>Persistent async scene loader (created in Boot scene).</summary>
    public class SceneFlowDriver : MonoBehaviour
    {
        public static SceneFlowDriver Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void LoadSceneAsync(string sceneName, float minSeconds, Action<float> onProgress, Action onComplete)
        {
            StopAllCoroutines();
            StartCoroutine(LoadRoutine(sceneName, minSeconds, onProgress, onComplete));
        }

        private static IEnumerator LoadRoutine(string sceneName, float minSeconds, Action<float> onProgress,
            Action onComplete)
        {
            float start = Time.unscaledTime;
            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError($"[FLOW] Scene '{sceneName}' missing from Build Settings.");
                yield break;
            }

            op.allowSceneActivation = false;

            while (op.progress < 0.9f || Time.unscaledTime - start < minSeconds)
            {
                float timeFrac = Mathf.Clamp01((Time.unscaledTime - start) / Mathf.Max(0.01f, minSeconds));
                float loadFrac = Mathf.Clamp01(op.progress / 0.9f);
                onProgress?.Invoke(Mathf.Max(timeFrac, loadFrac) * 0.95f);
                yield return null;
            }

            onProgress?.Invoke(1f);
            op.allowSceneActivation = true;

            while (!op.isDone)
                yield return null;

            onComplete?.Invoke();
        }

        public static void EnsureExists()
        {
            if (Instance != null) return;
            var go = new GameObject("SceneFlowDriver");
            go.AddComponent<SceneFlowDriver>();
        }
    }
}
