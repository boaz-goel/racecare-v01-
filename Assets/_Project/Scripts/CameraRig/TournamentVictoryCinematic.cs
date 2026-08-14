using UnityEngine;
using RacingProject.UI;

namespace RacingProject.CameraRig
{
    /// <summary>
    /// THE CROWNING — the Ignition Cup winning cutscene. A slow rising orbit around the
    /// champion's car under a fireworks sky, gold title card, then hands the camera back
    /// and calls the finish callback (the standings screen returns as the final table).
    /// Follows the HelicopterCinematicDirector ownership pattern: disable ChaseCamera,
    /// drive Camera.main directly, always restore — never leave the camera orphaned.
    /// Tap anywhere to skip (ART_DIRECTION: never hold the player hostage).
    /// </summary>
    public class TournamentVictoryCinematic : MonoBehaviour
    {
        public static bool Active { get; private set; }

        private const float Duration = 9f;
        private const float OrbitRadius = 9.5f;

        private Transform _star;          // the champion's car
        private string _championName;
        private System.Action _onDone;
        private Camera _cam;
        private ChaseCamera _chase;
        private float _clock;
        private float _nextFireworksAt;
        private float _preFov;
        private Vector3 _prePos;
        private Quaternion _preRot;
        private GUIStyle _titleStyle, _subStyle;

        /// <param name="titleLine">Overrides the cup wording. Boaz, 2026-08-12, wants this
        /// same beat after an ordinary race — "a transition after finishing, like the end of
        /// a tournament" — and a gold "IGNITION CUP CHAMPION" card after a single practice
        /// lap would be a lie the player can read instantly. Null keeps the cup text, so
        /// every existing tournament call site is untouched.</param>
        /// <param name="subLine">Second line, same reasoning.</param>
        public static void Play(string championName, System.Action onDone,
                                string titleLine = null, string subLine = null)
        {
            var go = new GameObject("TournamentVictoryCinematic");
            var c = go.AddComponent<TournamentVictoryCinematic>();
            c._championName = championName;
            c._onDone = onDone;
            c._titleLine = titleLine;
            c._subLine = subLine;
        }

        private string _titleLine, _subLine;

        private void Start()
        {
            _cam = Camera.main;
            _star = FindChampionCar();
            if (_cam == null || _star == null) { Finish(); return; }

            Active = true;
            _chase = _cam.GetComponent<ChaseCamera>();
            if (_chase != null) _chase.enabled = false;
            _preFov = _cam.fieldOfView;
            _prePos = _cam.transform.position;
            _preRot = _cam.transform.rotation;
            _cam.fieldOfView = 58f;
        }

        /// <summary>The champion's car by its RacerIdentity tag; falls back to the
        /// player car so the shot never aims at nothing.</summary>
        private Transform FindChampionCar()
        {
            foreach (var id in FindObjectsByType<Vehicle.RacerIdentity>(FindObjectsSortMode.None))
                if (id.DisplayName == _championName) return id.transform;
            var player = GameObject.Find("PlayerCar");
            return player != null ? player.transform : null;
        }

        private void LateUpdate()
        {
            if (!Active) return;
            _clock += Time.deltaTime;

            // Fireworks salvo over the star car, one burst per ~1.3s.
            if (Time.time >= _nextFireworksAt)
            {
                _nextFireworksAt = Time.time + 1.3f;
                Environment.FinishFireworks.Celebrate(
                    _star.position + Random.insideUnitSphere * 6f + Vector3.up * 4f);
            }

            // Rising orbit: start at bumper height, end on a heroic high angle.
            float t01 = Mathf.Clamp01(_clock / Duration);
            float angle = _clock * 0.55f;                       // slow lap around the car
            float height = Mathf.Lerp(1.6f, 6.5f, Mathf.SmoothStep(0f, 1f, t01));
            float radius = Mathf.Lerp(OrbitRadius, OrbitRadius * 1.35f, t01);
            Vector3 offset = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
            _cam.transform.position = _star.position + offset + Vector3.up * height;
            _cam.transform.rotation = Quaternion.LookRotation(
                (_star.position + Vector3.up * 1.2f - _cam.transform.position).normalized,
                Vector3.up);

            bool tapped = UnityEngine.InputSystem.Touchscreen.current != null &&
                          UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
            bool clicked = UnityEngine.InputSystem.Mouse.current != null &&
                           UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
            if (_clock >= Duration || tapped || clicked) Finish();
        }

        private void OnGUI()
        {
            if (!Active) return;
            float w = Screen.width, h = Screen.height;

            // Broadcast letterbox bars.
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h * 0.11f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, h * 0.89f, w, h * 0.11f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            _titleStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.07f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _subStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.028f),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };

            // Title card fades in over the first second.
            float a = Mathf.Clamp01(_clock / 1f);
            _titleStyle.normal.textColor = new Color(1f, 0.84f, 0f, a); // podium gold
            GUI.Label(new Rect(0f, h * 0.66f, w, h * 0.1f),
                _titleLine ?? $"{_championName} — IGNITION CUP CHAMPION", _titleStyle);
            GUI.color = new Color(1f, 1f, 1f, a * 0.85f);
            GUI.Label(new Rect(0f, h * 0.76f, w, h * 0.05f),
                _subLine ?? "Four tracks. One name on the cup.", _subStyle);
            GUI.color = Color.white;
        }

        private void Finish()
        {
            if (_cam != null)
            {
                _cam.fieldOfView = _preFov;
                _cam.transform.SetPositionAndRotation(_prePos, _preRot);
                if (_chase != null) _chase.enabled = true;
            }
            Active = false;
            _onDone?.Invoke();
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Active = false; // safety — never leave the camera orphaned
            if (_chase != null) _chase.enabled = true;
        }
    }
}
