using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    public enum EncouragementKind
    {
        Section,
        Energy,
        Praise
    }

    /// <summary>
    /// Short on-screen encouragement for skill sections and Energy moments (IMGUI — zero setup).
    /// </summary>
    public class DriveEncouragementHud : MonoBehaviour
    {
        private static DriveEncouragementHud _instance;

        [SerializeField] private VehicleController _vehicle;
        [SerializeField] private float _displaySeconds = 3.2f;

        private string _message = "";
        private EncouragementKind _kind = EncouragementKind.Section;
        private float _hideAt;
        private GUIStyle _bannerStyle;
        private GUIStyle _subStyle;

        public static void Notify(string message, EncouragementKind kind = EncouragementKind.Section)
        {
            if (_instance == null) return;
            _instance.Show(message, kind);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (_vehicle == null)
                _vehicle = FindAnyObjectByType<VehicleController>();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private float _nextPraiseCheck;

        private void Update()
        {
            if (_vehicle == null) return;
            if (Time.time < _nextPraiseCheck) return;
            _nextPraiseCheck = Time.time + 3f;

            if (_vehicle.CurrentSpeed > 28f && _vehicle.SlipAmount < 0.35f && !_vehicle.IsDrifting
                && Time.time > _hideAt)
            {
                Show("Clean line — that's flow", EncouragementKind.Praise);
            }
        }

        private void Show(string message, EncouragementKind kind)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            _message = message;
            _kind = kind;
            _hideAt = Time.time + _displaySeconds;
        }

        private void OnGUI()
        {
            if (Time.time > _hideAt || string.IsNullOrEmpty(_message)) return;

            float alpha = Mathf.Clamp01((_hideAt - Time.time) / 0.8f);
            // APEX: Energy = Electric Violet (interactive/focus), Praise = Redline
            // Lime (positive/success), default = Xenon White.
            Color fg = _kind switch
            {
                EncouragementKind.Energy => new Color(0.541f, 0.361f, 1f, alpha),
                EncouragementKind.Praise => new Color(0.776f, 1f, 0.239f, alpha),
                _ => new Color(0.961f, 0.941f, 1f, alpha)
            };

            _bannerStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _subStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };

            _bannerStyle.normal.textColor = fg;
            _subStyle.normal.textColor = new Color(1f, 1f, 1f, alpha * 0.75f);

            float w = 520f;
            float h = 72f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.78f, w, h);
            GUI.Box(rect, GUIContent.none, GUI.skin.box);
            GUI.Label(new Rect(rect.x, rect.y + 10f, rect.width, 32f), _message, _bannerStyle);

            if (_kind == EncouragementKind.Energy && _vehicle != null && _vehicle.Energy != null)
            {
                GUI.Label(new Rect(rect.x, rect.y + 42f, rect.width, 22f),
                    $"Energy {Mathf.RoundToInt(_vehicle.Energy.Energy01 * 100f)}%", _subStyle);
            }
        }
    }
}
