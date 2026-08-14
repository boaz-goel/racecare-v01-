using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// Custom inspector for VectorShape ScriptableObject assets.
    /// Shows presets and point list.
    /// </summary>
    [CustomEditor(typeof(VectorShape))]
    public class VectorShapeInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var shape = (VectorShape)target;

            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck())
            {
                shape.NotifyChanged();
                SceneView.RepaintAll();
            }

            EditorGUI.BeginChangeCheck();
            VectorShapeEditorUtility.DrawShapeInspectorGUI(shape);
            if (EditorGUI.EndChangeCheck())
            {
                EditorUtility.SetDirty(shape);
                SceneView.RepaintAll();
            }
        }
    }
}
