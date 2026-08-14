using UnityEditor;
using UnityEngine;
using Dudy.VectorTool.Timeline;

namespace Dudy.VectorTool.Timeline.Editor
{
    [CustomEditor(typeof(VectorShapeClip))]
    public class VectorShapeClipEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var clip = (VectorShapeClip)target;

            DrawDefaultInspector();

            EditorGUILayout.Space();

            if (clip.TemplateShape != null)
            {
                EditorGUILayout.LabelField("Point Count", clip.TemplateShape.PointCount.ToString());
                EditorGUILayout.LabelField("Closed", clip.TemplateShape.IsClosed.ToString());
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Assign a VectorShape asset to define the target shape state for this clip.",
                    MessageType.Info);
            }
        }
    }
}
