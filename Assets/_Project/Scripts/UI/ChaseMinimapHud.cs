using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    /// <summary>Top-of-screen minimap (50-75% band) — track outline, hunter, runner.</summary>
    public class ChaseMinimapHud : MonoBehaviour
    {
        [SerializeField] private MinimapPathData _path;
        [SerializeField] private Transform _hunter;
        [SerializeField] private Transform _runner;

        private const float MapSize = 190f;
        private const float Margin = 16f;

        private void Awake()
        {
            if (_hunter == null)
            {
                var player = GameObject.Find("PlayerCar");
                if (player != null) _hunter = player.transform;
            }

            if (_runner == null)
            {
                var bot = GameObject.Find("BotCar");
                if (bot != null) _runner = bot.transform;
            }

            if (_path == null)
            {
                var track = GameObject.Find("Track_ForestSkill");
                if (track != null) _path = track.GetComponent<MinimapPathData>();
            }
        }

        private void OnGUI()
        {
            if (_path == null || _path.PointCount < 2) return;

            // TOP of the screen, centered in the third horizontal quarter (50-75% band).
            // The old bottom-left spot collided with the steer/drift touch zone (Boaz,
            // 2026-07-09). Neighbors at the top: race timer + speed badge end ≈60% of
            // width, the AUTO/CAM/STEER stack starts ≈82% — centering on 70% keeps the
            // map inside the band with clear air on both sides on phone aspect ratios.
            float x = Screen.width * 0.70f - MapSize * 0.5f;
            float y = 14f;
            var rect = new Rect(x, y, MapSize, MapSize);

            // NEVER `GUI.Box` HERE (Boaz 2026-08-07: "the minimap is unusable — white square,
            // white track, white cars"). GUI.Box paints Unity's DEFAULT SKIN texture, which
            // is a pale rounded panel; `GUI.color` only tints it, so the map came out light
            // no matter what the APEX theme said. Everything below draws `whiteTexture`
            // explicitly, which takes the tint exactly and is therefore predictable.
            //
            // Contrast is the whole job. Three legibility rules, from ART_DIRECTION §1.2:
            //   · the panel is the DARKEST thing on screen, so anything on it reads
            //   · the PLAYER is Ignition Magenta — the hue that already means "you"
            //   · rivals are Slate Haze, deliberately quiet: they are context, not targets
            GUI.color = new Color(0.055f, 0.043f, 0.078f, 0.88f);     // #0E0B14 — near-black
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = RacingHudTheme.AccentCyan;                     // Electric Violet frame
            DrawFrame(rect, 2f);

            DrawTrack(rect);
            if (_runner != null)
                DrawDot(rect, _path.WorldToNormalized(_runner.position), RacingHudTheme.TextMuted, 4f);
            if (_hunter != null)
                DrawHunterArrow(rect, _path.WorldToNormalized(_hunter.position), _hunter.eulerAngles.y);

            GUI.color = Color.white;
        }

        /// <summary>Four thin bars — a frame that cannot depend on any GUI skin.</summary>
        private static void DrawFrame(Rect r, float t)
        {
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), Texture2D.whiteTexture);
        }

        private void DrawTrack(Rect rect)
        {
            // Drawn twice: a wide dark casing, then the bright ribbon on top. The casing is
            // what stops the line dissolving wherever a marker crosses it — the same reason
            // road markings get a dark border in real signage.
            for (int pass = 0; pass < 2; pass++)
            {
                GUI.color = pass == 0
                    ? new Color(0f, 0f, 0f, 0.55f)
                    : new Color(0.961f, 0.941f, 1f, 0.95f);           // Xenon White #F5F0FF
                float w = pass == 0 ? 5.5f : 3.0f;
                for (int i = 0; i < _path.PointCount - 1; i++)
                {
                    Vector2 a = MapPoint(rect, _path.GetNormalizedPoint(i));
                    Vector2 b = MapPoint(rect, _path.GetNormalizedPoint(i + 1));
                    DrawLine(a, b, w);
                }
            }

            Vector2 start = MapPoint(rect, _path.GetNormalizedPoint(0));
            GUI.color = RacingHudTheme.AccentLime;                     // Redline Lime = finish
            GUI.DrawTexture(new Rect(start.x - 3.5f, start.y - 3.5f, 7f, 7f), Texture2D.whiteTexture);
        }

        private static Vector2 MapPoint(Rect rect, Vector2 normalized)
        {
            const float pad = 14f;
            float w = rect.width - pad * 2f;
            float h = rect.height - pad * 2f;
            return new Vector2(rect.x + pad + normalized.x * w, rect.y + pad + (1f - normalized.y) * h);
        }

        private static void DrawDot(Rect rect, Vector2 normalized, Color color, float radius)
        {
            Vector2 p = MapPoint(rect, normalized);
            GUI.color = color;
            GUI.DrawTexture(new Rect(p.x - radius, p.y - radius, radius * 2f, radius * 2f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void DrawHunterArrow(Rect rect, Vector2 normalized, float yawDeg)
        {
            Vector2 p = MapPoint(rect, normalized);
            GUI.color = new Color(1f, 0.32f, 0.28f, 0.95f);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(-yawDeg + 180f, p);
            GUI.DrawTexture(new Rect(p.x - 5f, p.y - 9f, 10f, 14f), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = Color.white;
        }

        private static void DrawLine(Vector2 a, Vector2 b, float thickness)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.01f) return;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            GUIUtility.RotateAroundPivot(angle, a);
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness), Texture2D.whiteTexture);
            GUIUtility.RotateAroundPivot(-angle, a);
        }
    }
}
