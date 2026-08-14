using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// Custom editor for VectorShapeGraphic (UI Canvas component).
    /// Separate from VectorShapeBaseEditor because VectorShapeGraphic
    /// extends MaskableGraphic instead of VectorShapeBase.
    /// </summary>
    [CustomEditor(typeof(VectorShapeGraphic))]
    [CanEditMultipleObjects]
    public class VectorShapeGraphicEditor : UnityEditor.Editor
    {
        private static bool s_editMode;
        private static Vector2 s_prevBoundsCenter;

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            VectorShapeEditorUtility.RestoreUnitySelectionOutline();
            VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(false);
        }

        private void OnUndoRedo()
        {
            var comp = target as VectorShapeGraphic;
            if (comp != null && comp.Shape != null)
            {
                comp.Shape.NotifyChanged();
                comp.SetVerticesDirty();
                if (AnimationMode.InAnimationMode())
                    FitRectSizeOnly(comp);
                else
                {
                    if (comp.BoundsOffset.sqrMagnitude > 0.0001f)
                        ResetBoundsOffset(comp);
                    FitRectToShape(comp);
                }
            }
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var comp = (VectorShapeGraphic)target;

            EditorGUILayout.Space();

            Color prevBg = GUI.backgroundColor;
            if (s_editMode) GUI.backgroundColor = new Color(0.3f, 0.7f, 1f);

            if (GUILayout.Button(s_editMode ? "Stop Editing Shape" : "Edit Shape", GUILayout.Height(30)))
            {
                s_editMode = !s_editMode;
                if (!s_editMode)
                    VectorShapeEditorUtility.RestoreUnitySelectionOutline();
                SceneView.RepaintAll();
            }

            GUI.backgroundColor = prevBg;
            VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(s_editMode);   // keep gizmos on while editing

            if (comp.Shape == null)
            {
                EditorGUILayout.Space();
                if (GUILayout.Button("Create New Shape Asset"))
                {
                    string path = EditorUtility.SaveFilePanelInProject(
                        "Create Vector Shape", "NewVectorShape", "asset", "Choose location");

                    if (!string.IsNullOrEmpty(path))
                    {
                        var shape = ScriptableObject.CreateInstance<VectorShape>();
                        Rect rect = comp.rectTransform.rect;
                        var pts = ShapePresets.CreateRectangle();
                        VectorShapeEditorUtility.ScalePointsToRect(pts, rect);
                        shape.SetPoints(pts);
                        AssetDatabase.CreateAsset(shape, path);
                        AssetDatabase.SaveAssets();

                        Undo.RecordObject(comp, "Assign Shape");
                        comp.Shape = shape;
                    }
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                VectorShapeEditorUtility.DrawShapeInspectorGUI(comp.Shape, comp.rectTransform.rect, showZ: false);
                if (EditorGUI.EndChangeCheck())
                {
                    EditorUtility.SetDirty(comp.Shape);
                    comp.SetVerticesDirty();
                    SceneView.RepaintAll();
                    SyncAnimatableFromShape(comp.gameObject);
                }
                // Fit once per frame (Layout pass) instead of on every repaint — the Fit is idempotent, so the
                // Repaint pass reuses the same fitted rect. Avoids re-generating the polyline on every GUI event.
                if (Event.current.type == EventType.Layout)
                {
                    if (AnimationMode.InAnimationMode() && !VectorShapeEditorUtility.IsDragging)
                        FitRectSizeOnly(comp);
                    else if (!AnimationMode.InAnimationMode())
                    {
                        if (comp.BoundsOffset.sqrMagnitude > 0.0001f)
                            ResetBoundsOffset(comp);
                        FitRectToShape(comp);
                    }
                }

                EditorGUILayout.Space();
                GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                if (GUILayout.Button("Reset Shape & Transform"))
                {
                    ResetShapeAndTransform(comp);
                }
                GUI.backgroundColor = prevBg;
            }
        }

        private void OnSceneGUI()
        {
            var comp = target as VectorShapeGraphic;
            if (comp == null || comp.Shape == null) return;

            if (AnimationMode.InAnimationMode() && GUIUtility.hotControl == 0)
                FitRectSizeOnly(comp);
            else if (!AnimationMode.InAnimationMode() && comp.BoundsOffset.sqrMagnitude > 0.0001f)
                ResetBoundsOffset(comp);

            if (!s_editMode) return;

            foreach (var r in comp.GetComponentsInChildren<Renderer>())
                EditorUtility.SetSelectedRenderState(r, EditorSelectedRenderState.Hidden);

            // ContourHost is a STATIC set only by the hub editor and never cleared, so after selecting an
            // imported SVG layer it still points at that line here.  Harmless while it only drew extra
            // curves; not harmless now that the whole-shape move/rotate/scale gizmos WRITE through it —
            // a drag on this unrelated shape would translate that SVG's hole anchors.  Own the state:
            // this editor has no extras, so it declares that explicitly rather than inheriting a stale one.
            VectorShapeEditorUtility.ContourHost = null;
            VectorShapeEditorUtility.DrawShapeScene(comp.Shape, comp.transform, comp.BoundsOffset);

            if (comp == null) return;

            if (GUI.changed)
            {
                EditorUtility.SetDirty(comp.Shape);
                comp.SetVerticesDirty();
            }

            if (GUIUtility.hotControl == 0 && !AnimationMode.InAnimationMode())
                FitRectToShape(comp);
        }

        private static void SyncAnimatableFromShape(GameObject go)
        {
            var animatable = go.GetComponent<VectorShapeAnimatable>();
            if (animatable == null) return;
            Undo.RecordObject(animatable, "Sync Animatable Points");
            animatable.SyncFromShape();
            EditorUtility.SetDirty(animatable);
        }

        private static void FitRectSizeOnly(VectorShapeGraphic comp)
        {
            if (comp == null) return;
            var shape = comp.Shape;
            if (shape == null || shape.PointCount < 2) return;

            var polyline = PolylineGenerator.Generate(shape);
            if (polyline.Count < 2) return;

            Vector2 min = polyline[0], max = polyline[0];
            for (int i = 1; i < polyline.Count; i++)
            {
                min = Vector2.Min(min, polyline[i]);
                max = Vector2.Max(max, polyline[i]);
            }

            Vector2 shapeCenter = (min + max) * 0.5f;
            Vector2 shapeSize = max - min;
            float needW = Mathf.Max(shapeSize.x, 1f);
            float needH = Mathf.Max(shapeSize.y, 1f);

            RectTransform rt = comp.rectTransform;

            Vector2 delta = shapeCenter - s_prevBoundsCenter;
            if (delta.sqrMagnitude > 0.0001f)
            {
                rt.anchoredPosition += delta;
                s_prevBoundsCenter = shapeCenter;
            }

            comp.BoundsOffset = -shapeCenter;

            Rect current = rt.rect;
            float thresh = 0.5f;
            if (Mathf.Abs(current.width - needW) < thresh &&
                Mathf.Abs(current.height - needH) < thresh)
                return;

            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, needW);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, needH);
        }

        private void ResetShapeAndTransform(VectorShapeGraphic comp)
        {
            int undoGroup = Undo.GetCurrentGroup();
            RectTransform rt = comp.rectTransform;

            Undo.RecordObject(rt, "Reset Shape & Transform");
            Undo.RecordObject(comp.Shape, "Reset Shape & Transform");

            rt.anchoredPosition = Vector2.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 100f);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 100f);

            Rect rect = rt.rect;
            var pts = ShapePresets.CreateRectangle();
            VectorShapeEditorUtility.ScalePointsToRect(pts, rect);
            comp.Shape.SetPoints(pts);

            s_prevBoundsCenter = Vector2.zero;
            comp.BoundsOffset = Vector2.zero;

            VectorShapeEditorUtility.ClearSelection();
            SyncAnimatableFromShape(comp.gameObject);

            comp.SetVerticesDirty();
            EditorUtility.SetDirty(comp.Shape);
            Undo.CollapseUndoOperations(undoGroup);
            SceneView.RepaintAll();
        }

        private static void ResetBoundsOffset(VectorShapeGraphic comp)
        {
            if (s_prevBoundsCenter.sqrMagnitude > 0.0001f)
            {
                comp.rectTransform.anchoredPosition -= s_prevBoundsCenter;
                s_prevBoundsCenter = Vector2.zero;
            }
            comp.BoundsOffset = Vector2.zero;
        }

        private static void FitRectToShape(VectorShapeGraphic comp)
        {
            if (comp == null) return;
            var shape = comp.Shape;
            if (shape == null || shape.PointCount < 2) return;

            var polyline = PolylineGenerator.Generate(shape);
            if (polyline.Count < 2) return;

            Vector2 min = polyline[0], max = polyline[0];
            for (int i = 1; i < polyline.Count; i++)
            {
                min = Vector2.Min(min, polyline[i]);
                max = Vector2.Max(max, polyline[i]);
            }

            Vector2 shapeSize = max - min;
            if (shapeSize.x < 0.01f || shapeSize.y < 0.01f) return;

            RectTransform rt = comp.rectTransform;
            Rect currentRect = rt.rect;

            Vector2 shapeCenter = (min + max) * 0.5f;

            float thresh = Mathf.Min(shapeSize.x, shapeSize.y) * 0.005f;
            bool sizeChanged = Mathf.Abs(shapeSize.x - currentRect.width) > thresh ||
                               Mathf.Abs(shapeSize.y - currentRect.height) > thresh;
            bool centerChanged = Mathf.Abs(shapeCenter.x) > thresh ||
                                 Mathf.Abs(shapeCenter.y) > thresh;

            if (!sizeChanged && !centerChanged) return;

            int undoGroup = Undo.GetCurrentGroup();
            Undo.RecordObject(rt, "Fit Rect to Shape");

            if (centerChanged)
            {
                Undo.RecordObject(shape, "Fit Rect to Shape");
                rt.anchoredPosition += shapeCenter;

                var pts = shape.Points;
                for (int i = 0; i < pts.Count; i++)
                {
                    var p = pts[i];
                    p.position -= (Vector3)shapeCenter;
                    pts[i] = p;
                }
                shape.NotifyChanged();
            }

            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, shapeSize.x);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, shapeSize.y);

            Undo.CollapseUndoOperations(undoGroup);
        }
    }
}
