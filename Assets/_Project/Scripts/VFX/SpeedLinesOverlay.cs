using UnityEngine;
using RacingProject.CameraRig;
using RacingProject.Vehicle;

namespace RacingProject.VFX
{
    /// <summary>Screen-edge speed streaks when driving fast — cheap IMGUI overlay.</summary>
    public class SpeedLinesOverlay : MonoBehaviour
    {
        [SerializeField] private VehicleController _target;

        private void Awake()
        {
            if (_target == null)
            {
                var player = GameObject.Find("PlayerCar");
                if (player != null) _target = player.GetComponent<VehicleController>();
            }
        }

        private void OnGUI()
        {
            if (_target == null) return;

            float kmh = _target.CurrentSpeed * 3.6f;
            float alpha = SpeedFeel.SpeedLineAlphaFromKmh(kmh);
            if (alpha < 0.02f) return;

            int count = Mathf.RoundToInt(Mathf.Lerp(6f, 22f, alpha));
            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            float inner = Mathf.Lerp(0.32f, 0.22f, alpha) * Screen.width;
            float outer = Screen.width * 0.52f;

            // APEX (ART_DIRECTION §3.4.5): speed lines are the Magenta->Amber speed
            // burn at ~20% opacity now, not plain white.
            var burnA = new Color(1f, 0.122f, 0.42f);  // Ignition Magenta
            var burnB = new Color(1f, 0.541f, 0f);     // Afterburn Amber
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + Time.time * 2.5f;
                float ca = Mathf.Cos(angle);
                float sa = Mathf.Sin(angle);
                var a = new Vector2(cx + ca * inner, cy + sa * inner * 0.65f);
                var b = new Vector2(cx + ca * outer, cy + sa * outer * 0.65f);
                var tint = Color.Lerp(burnA, burnB, i / (float)Mathf.Max(1, count - 1));
                GUI.color = new Color(tint.r, tint.g, tint.b, alpha * 0.2f);
                DrawLine(a, b, Mathf.Lerp(1f, 2.5f, alpha));
            }

            GUI.color = Color.white;
        }

        private static void DrawLine(Vector2 a, Vector2 b, float thickness)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 1f) return;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            var rect = new Rect(a.x, a.y - thickness * 0.5f, len, thickness);
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUIUtility.RotateAroundPivot(-angle, a);
        }
    }
}
