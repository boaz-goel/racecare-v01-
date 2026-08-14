using UnityEngine;
using UnityEngine.InputSystem;
using RacingProject.Vehicle;

namespace RacingProject.CameraRig
{
    /// <summary>Cycle 5 racing camera presets with V or number keys 1–5.</summary>
    [RequireComponent(typeof(ChaseCamera))]
    public class ChaseCameraCycler : MonoBehaviour
    {
        [SerializeField] private ChaseCamera _chase;
        [SerializeField] private SpeedMotionEffects _speedFx;
        [SerializeField] private int _startPresetIndex;

        private int _index;
        private float _hintUntil;
        private GUIStyle _hintStyle;

        public ChaseCameraPreset Current => ChaseCameraPresets.All[_index];

        private void Awake()
        {
            if (_chase == null) _chase = GetComponent<ChaseCamera>();
            if (_speedFx == null) _speedFx = GetComponent<SpeedMotionEffects>();
            _index = Mathf.Clamp(_startPresetIndex, 0, ChaseCameraPresets.All.Length - 1);
            ApplyPreset(_index, showHint: false);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.vKey.wasPressedThisFrame)
            {
                ApplyPreset((_index + 1) % ChaseCameraPresets.All.Length);
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame) ApplyPreset(0);
            else if (kb.digit2Key.wasPressedThisFrame) ApplyPreset(1);
            else if (kb.digit3Key.wasPressedThisFrame) ApplyPreset(2);
            else if (kb.digit4Key.wasPressedThisFrame) ApplyPreset(3);
            else if (kb.digit5Key.wasPressedThisFrame) ApplyPreset(4);
        }

        public void ApplyPreset(int index, bool showHint = true)
        {
            _index = Mathf.Clamp(index, 0, ChaseCameraPresets.All.Length - 1);
            var p = ChaseCameraPresets.All[_index];
            _chase.ApplyPreset(p);
            if (_speedFx != null) _speedFx.SetFovScale(p.FovScale);
            if (showHint) _hintUntil = Time.time + 2.8f;
        }

        private void OnGUI()
        {
            if (Time.time > _hintUntil) return;

            _hintStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _hintStyle.normal.textColor = new Color(1f, 0.95f, 0.55f, Mathf.Clamp01((_hintUntil - Time.time) / 0.6f));

            float w = 320f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height - 52f, w, 28f);
            GUI.Label(rect, $"CAM: {Current.DisplayName}   [V] cycle · [1-5]", _hintStyle);
        }
    }
}
