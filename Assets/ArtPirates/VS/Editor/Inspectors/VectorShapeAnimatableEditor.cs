using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    [CustomEditor(typeof(VectorShapeAnimatable))]
    public class VectorShapeAnimatableEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var animatable = (VectorShapeAnimatable)target;

            DrawDefaultInspector();

            VectorShape shape = GetSiblingShape(animatable);
            int shapePointCount = shape != null ? shape.PointCount : 0;
            int animPointCount = animatable.PointCount;

            EditorGUILayout.Space();

            if (shape == null)
            {
                EditorGUILayout.HelpBox(
                    "No VectorShapeBase or VectorShapeGraphic component found on this GameObject, " +
                    "or no VectorShape asset is assigned.",
                    MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Shape Points", shapePointCount.ToString());
            EditorGUILayout.LabelField("Animated Points", animPointCount.ToString());

            if (animPointCount > 0 && animPointCount != shapePointCount)
            {
                EditorGUILayout.HelpBox(
                    $"Point count mismatch: animated array has {animPointCount} points, " +
                    $"but the VectorShape has {shapePointCount}. Re-initialize to sync.",
                    MessageType.Warning);
            }

            EditorGUILayout.Space();

            if (GUILayout.Button("Initialize from Shape", GUILayout.Height(28)))
            {
                Undo.RecordObject(animatable, "Initialize from Shape");
                animatable.InitializeFromShape();
                EditorUtility.SetDirty(animatable);
            }

            if (GUILayout.Button("Apply to Shape", GUILayout.Height(28)))
            {
                if (shape != null)
                    Undo.RecordObject(shape, "Apply Animated Points");
                animatable.ApplyToShape();
                if (shape != null)
                    EditorUtility.SetDirty(shape);

                var shapeBase = animatable.GetComponent<VectorShapeBase>();
                if (shapeBase != null)
                {
                    shapeBase.Rebuild();
                    SceneView.RepaintAll();
                }

                var graphic = animatable.GetComponent<VectorShapeGraphic>();
                if (graphic != null)
                {
                    graphic.SetVerticesDirty();
                    SceneView.RepaintAll();
                }
            }
        }

        private static VectorShape GetSiblingShape(VectorShapeAnimatable animatable)
        {
            var shapeBase = animatable.GetComponent<VectorShapeBase>();
            if (shapeBase != null) return shapeBase.Shape;

            var graphic = animatable.GetComponent<VectorShapeGraphic>();
            if (graphic != null) return graphic.Shape;

            return null;
        }
    }
}
