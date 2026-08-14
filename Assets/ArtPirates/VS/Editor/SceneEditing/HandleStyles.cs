using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    public static class HandleStyles
    {
        private const string k_PrefKey = "DudyVectorTool_ShapeColor";
        private static readonly Color k_DefaultShapeColor = new Color(0.16f, 0.50f, 0.92f, 1f);

        private static Color s_shapeColor;
        private static bool s_colorLoaded;

        public static Color ShapeColor
        {
            get
            {
                if (!s_colorLoaded) LoadColor();
                return s_shapeColor;
            }
            set
            {
                s_shapeColor = value;
                EditorPrefs.SetString(k_PrefKey, ColorUtility.ToHtmlStringRGBA(value));
            }
        }

        private static void LoadColor()
        {
            s_colorLoaded = true;
            string hex = EditorPrefs.GetString(k_PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out Color c))
                s_shapeColor = c;
            else
                s_shapeColor = k_DefaultShapeColor;
        }

        public static Color CurveColor => ShapeColor;
        public static Color PointColor => ShapeColor;
        public static Color SelectedPointColor => ShapeColor;
        public static Color TangentColor => ShapeColor;
        public static Color TangentLineColor => ShapeColor;
        public static Color HoverSegmentColor => new Color(
            Mathf.Min(ShapeColor.r + 0.29f, 1f),
            Mathf.Min(ShapeColor.g + 0.28f, 1f),
            Mathf.Min(ShapeColor.b + 0.08f, 1f), 1f);
        public static Color AddPointColor => ShapeColor;
        public static Color RemovePointColor => ShapeColor;
        public static Color SelectionRectColor => new Color(ShapeColor.r, ShapeColor.g, ShapeColor.b, 0.15f);
        public static Color SelectionRectBorderColor => new Color(ShapeColor.r, ShapeColor.g, ShapeColor.b, 0.6f);
        public static readonly Color SnapGridColor = new Color(1f, 1f, 1f, 0.08f);

        public const float PointHandleSize = 0.06f;
        public const float TangentHandleSize = 0.075f;  // bumped — easier to see & aim at
        public const float AddPointHandleSize = 0.05f;
        public const float PickDistance = 18f;           // point grab radius (px); a touch forgiving
        public const float TangentPickDistance = 22f;    // forgiving SCREEN-space grab radius for tangents
        public const float HandleGuardDistance = 30f;    // "click is meant for the shape" zone — blocks
                                                         // deselect / object-switch near any handle
        public const float CurveWidth = 4f;
        public const float TangentLineWidth = 4f;
        public const float MinTangentScreenDistance = 40f;
        // …and an upper bound. A zero-tangent corner shows a FALLBACK handle so it can be grabbed at all;
        // without a ceiling that handle could be drawn hundreds of pixels away on a long segment, which is
        // what made an imported logo's handles look wild. 40..90 px keeps them always grabbable and always
        // near the point they belong to, at any zoom.
        public const float MaxTangentScreenDistance = 90f;

        private static GUIStyle s_labelStyle;
        public static GUIStyle OverlayLabelStyle
        {
            get
            {
                if (s_labelStyle == null)
                {
                    s_labelStyle = new GUIStyle(EditorStyles.boldLabel);
                    s_labelStyle.fontSize = 16;
                    s_labelStyle.alignment = TextAnchor.MiddleCenter;
                    s_labelStyle.normal.textColor = Color.white;
                }
                return s_labelStyle;
            }
        }
    }
}
