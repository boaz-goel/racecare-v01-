using System.Collections.Generic;
using System.IO;
using UnityEngine;
using RacingProject.Track;

namespace RacingProject.Vehicle
{
    /// <summary>
    /// GHOST REPLAY — "Chase Your Coach" (COSMETICS §8): every lap is recorded
    /// (position + heading @ 10 Hz); your BEST lap on this track is saved to disk and
    /// replayed on the next runs as a semi-transparent ghost car. Pure playback, no
    /// physics on the ghost — race yourself and see exactly where each section leaks
    /// time. Toggle via PlayerPrefs "rq_ghost_enabled" (default ON). Player-only.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class GhostLapSystem : MonoBehaviour
    {
        private const float SampleInterval = 0.1f;

        private struct Sample
        {
            public Vector3 Pos;
            public float YawDeg;
        }

        private VehicleController _vc;
        private LapTracker _lap;
        private readonly List<Sample> _recording = new();
        private float _recordClock;

        private Sample[] _ghostLap;      // best saved lap for this track
        private float _ghostTotalTime;
        private Transform _ghostVisual;
        private float _playClock;
        private int _lastSeenLapCount;
        private float _lastSeenBest = float.PositiveInfinity;
        private bool _wasLocked = true;

        private static bool Enabled => PlayerPrefs.GetInt("rq_ghost_enabled", 1) == 1;

        private static string SavePath =>
            Path.Combine(Application.persistentDataPath,
                $"ghost_{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}.bytes");

        // sceneLoaded hook: AfterSceneLoad alone fires on the MENU scene only (the
        // 2026-07-09 phone-test bootstrap bug class) — the coach must load in the race.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            AttachToPlayer();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s,
            UnityEngine.SceneManagement.LoadSceneMode m) => AttachToPlayer();

        private static void AttachToPlayer()
        {
            var go = GameObject.Find("PlayerCar");
            if (go != null && go.GetComponent<GhostLapSystem>() == null &&
                go.GetComponent<VehicleController>() != null)
                go.AddComponent<GhostLapSystem>();
        }

        private void Awake()
        {
            _vc = GetComponent<VehicleController>();
            _lap = FindFirstObjectByType<LapTracker>();
            LoadGhost();
        }

        private void FixedUpdate()
        {
            if (!Enabled || _vc == null || _lap == null) return;

            bool locked = RaceStartGate.IsLocked;
            if (_wasLocked && !locked)
            {
                // lights just went green — lap 1 begins for both recorder and ghost
                RestartLapCapture();
                _playClock = 0f;
            }
            _wasLocked = locked;
            if (locked || _lap.RaceFinished) return;

            // Lap rollover? LapTracker.CurrentLap increments on each completed lap.
            if (_lap.CurrentLap != _lastSeenLapCount)
            {
                _lastSeenLapCount = _lap.CurrentLap;
                OnLapCompleted();
                RestartLapCapture();
                _playClock = 0f;
            }

            RecordStep();
            PlayGhostStep();
        }

        private void RestartLapCapture()
        {
            _recording.Clear();
            _recordClock = 0f;
            _lastSeenLapCount = _lap.CurrentLap;
        }

        private void RecordStep()
        {
            _recordClock += Time.fixedDeltaTime;
            if (_recording.Count == 0 || _recordClock >= _recording.Count * SampleInterval)
            {
                _recording.Add(new Sample
                {
                    Pos = transform.position,
                    YawDeg = transform.eulerAngles.y
                });
            }
        }

        private void OnLapCompleted()
        {
            // A new best lap? Persist THIS recording as the coach.
            if (_lap.BestLapTime < _lastSeenBest && _recording.Count > 8)
            {
                _lastSeenBest = _lap.BestLapTime;
                _ghostLap = _recording.ToArray();
                _ghostTotalTime = _lap.LastLapTime;
                SaveGhost();
                UploadGhostToCloud();
                RacingProject.UI.DriveEncouragementHud.Notify(
                    "NEW BEST — ghost updated", RacingProject.UI.EncouragementKind.Praise);
            }
        }

        private void UploadGhostToCloud()
        {
            try
            {
                if (!System.IO.File.Exists(SavePath)) return;
                byte[] bytes = System.IO.File.ReadAllBytes(SavePath);
                string track = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                _ = RacingProject.Backend.BackendService.UploadGhostAsync(
                        track, _ghostTotalTime, bytes);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GHOST] Cloud upload error: {e.Message}");
            }
        }

        private void PlayGhostStep()
        {
            if (_ghostLap == null || _ghostLap.Length < 2) return;
            if (_ghostVisual == null) _ghostVisual = BuildGhostVisual();
            if (_ghostVisual == null) return;

            _playClock += Time.fixedDeltaTime;
            float t = _playClock / SampleInterval;
            int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, _ghostLap.Length - 2);
            float frac = Mathf.Clamp01(t - i);
            Vector3 pos = Vector3.Lerp(_ghostLap[i].Pos, _ghostLap[i + 1].Pos, frac);
            float yaw = Mathf.LerpAngle(_ghostLap[i].YawDeg, _ghostLap[i + 1].YawDeg, frac);
            _ghostVisual.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            // ghost finished its lap before you: hold at the line, translucent reminder
            _ghostVisual.gameObject.SetActive(_playClock <= _ghostTotalTime + 1f);
        }

        /// <summary>Clone the player's Body meshes only — no colliders, no scripts,
        /// no physics. Everything re-materialed to a translucent hologram cyan.</summary>
        private Transform BuildGhostVisual()
        {
            var body = transform.Find("Body");
            if (body == null) return null;

            var root = new GameObject("GhostCoach").transform;
            var clone = Instantiate(body.gameObject, root);
            clone.transform.localPosition = body.localPosition;
            clone.transform.localRotation = body.localRotation;
            clone.transform.localScale = body.localScale;

            foreach (var c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);

            var ghostMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ghostMat.color = new Color(0.4f, 0.9f, 1f, 0.32f);
            ghostMat.SetFloat("_Surface", 1f); // transparent
            ghostMat.renderQueue = 3050;
            foreach (var mr in clone.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = new Material[mr.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        // --- persistence: tiny binary format (version, lapTime, count, pos+yaw) ---

        private void SaveGhost()
        {
            try
            {
                using var w = new BinaryWriter(File.Open(SavePath, FileMode.Create));
                w.Write(1);
                w.Write(_ghostTotalTime);
                w.Write(_ghostLap.Length);
                foreach (var s in _ghostLap)
                {
                    w.Write(s.Pos.x); w.Write(s.Pos.y); w.Write(s.Pos.z);
                    w.Write(s.YawDeg);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GHOST] Save failed: {e.Message}");
            }
        }

        private void LoadGhost()
        {
            try
            {
                if (!File.Exists(SavePath)) return;
                using var r = new BinaryReader(File.OpenRead(SavePath));
                if (r.ReadInt32() != 1) return;
                _ghostTotalTime = r.ReadSingle();
                int n = r.ReadInt32();
                if (n < 2 || n > 200000) return;
                var lap = new Sample[n];
                for (int i = 0; i < n; i++)
                {
                    lap[i] = new Sample
                    {
                        Pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
                        YawDeg = r.ReadSingle()
                    };
                }
                _ghostLap = lap;
                Debug.Log($"[GHOST] Coach loaded — {_ghostTotalTime:F2}s lap, {n} samples.");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[GHOST] Load failed: {e.Message}");
            }
        }

        private void OnDestroy()
        {
            if (_ghostVisual != null) Destroy(_ghostVisual.gameObject);
        }
    }
}
