using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// Shared custom editor for all VectorShapeBase-derived components.
    /// Provides scene-view shape editing and inspector presets.
    /// </summary>
    [CustomEditor(typeof(VectorShapeBase), true)]
    [CanEditMultipleObjects]
    public class VectorShapeBaseEditor : UnityEditor.Editor
    {
        private static bool s_editMode;

        public override void OnInspectorGUI()
        {
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            bool defaultsChanged = EditorGUI.EndChangeCheck();

            var comp = (VectorShapeBase)target;

            EditorGUILayout.Space();

            Color prevBg = GUI.backgroundColor;
            if (s_editMode) GUI.backgroundColor = new Color(0.3f, 0.7f, 1f);

            if (GUILayout.Button(s_editMode ? "Stop Editing Shape" : "Edit Shape", GUILayout.Height(30)))
            {
                s_editMode = !s_editMode;
                if (!s_editMode)
                    VectorShapeEditorUtility.RestoreUnitySelectionOutline();
                UpdateSelectionWire(comp);
                SceneView.RepaintAll();
            }

            // Only meaningful while editing, and only worth surfacing there.
            if (s_editMode)
            {
                bool showBounds = VectorShapeEditorUtility.ShowBoundingBox;
                bool newShow = EditorGUILayout.ToggleLeft("Show Bounding Box (move / rotate / scale)", showBounds);
                if (newShow != showBounds)
                {
                    VectorShapeEditorUtility.ShowBoundingBox = newShow;
                    SceneView.RepaintAll();
                }
            }

            GUI.backgroundColor = prevBg;

            // While editing, keep the Scene-view gizmos on so the edit handles (which Unity hides with
            // the Gizmos toggle) stay visible and clickable.  Released when editing stops / on deselect.
            VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(s_editMode);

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
                        shape.SetPoints(ShapePresets.CreateRectangle());
                        AssetDatabase.CreateAsset(shape, path);

                        Undo.RecordObject(comp, "Assign Shape");
                        comp.Shape = shape;
                    }
                }
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                VectorShapeEditorUtility.DrawShapeInspectorGUI(comp.Shape);
                if (EditorGUI.EndChangeCheck())
                {
                    EditorUtility.SetDirty(comp.Shape);
                    DeferRebuild(comp);
                    SyncAnimatableFromShape(comp.gameObject);
                }

                EditorGUILayout.Space();
                Color resetBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                if (GUILayout.Button("Reset Shape & Transform"))
                {
                    ResetShapeAndTransform(comp);
                }
                GUI.backgroundColor = resetBg;
            }

            if (defaultsChanged)
                DeferRebuild(comp);
        }

        private void OnEnable()
        {
            UpdateSelectionWire((VectorShapeBase)target);
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            VectorShapeEditorUtility.RestoreUnitySelectionOutline();
            RestoreSelectionWire((VectorShapeBase)target);
            VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(false);   // stop forcing gizmos on deselect
        }

        private void OnUndoRedo()
        {
            var comp = target as VectorShapeBase;
            // Undo restores serialized fields directly, so the fill's cache key can look unchanged and leave
            // the mesh built from the pre-undo values (see InvalidateFillCache).
            if (comp is VectorShapeLine undoneLine) undoneLine.InvalidateFillCache();
            if (comp != null && comp.Shape != null)
            {
                comp.Shape.NotifyChanged();
                DeferRebuild(comp);
            }
        }

        private static void UpdateSelectionWire(VectorShapeBase comp)
        {
            if (comp == null) return;
            var renderer = comp.GetComponent<Renderer>();
            if (renderer == null) return;

            EditorUtility.SetSelectedRenderState(renderer,
                s_editMode
                    ? EditorSelectedRenderState.Hidden
                    : EditorSelectedRenderState.Highlight);
        }

        private static void RestoreSelectionWire(VectorShapeBase comp)
        {
            if (comp == null) return;
            var renderer = comp.GetComponent<Renderer>();
            if (renderer != null)
                EditorUtility.SetSelectedRenderState(renderer, EditorSelectedRenderState.Highlight);
        }

        private void OnSceneGUI()
        {
            if (!s_editMode) return;

            var comp = (VectorShapeBase)target;
            if (comp == null) return;

            SuppressSelectionWire(comp);

            if (comp.Shape == null) return;

            // Drape the edit handles + preview curve onto the conform surface when this Line conforms to
            // ground — otherwise the waypoint handles render at the FLAT authored height and float ABOVE the
            // rendered (draped) line.  Mirrors VectorShapeHubEditor; null (no-op) for a non-conforming line
            // or any non-Line shape.  Reset right after so other shapes/editors draw flat.
            var conformLine = comp as VectorShapeLine;
            // Handles project with the drape's own deterministic tiers (directional → radial) — no ghosting.
            VectorShapeEditorUtility.SurfaceProjector =
                (conformLine != null && conformLine.LineConform)
                    ? (w => conformLine.ConformAnchorForEditor(w))
                    : (System.Func<Vector3, Vector3>)null;
            // Tangent handles use the SAME wrap-aware projector as the anchor dot (radial for points placed
            // in 3D, directional for flat), so a tangent on a far-hemisphere point stays with its anchor
            // instead of snapping to the near side (directional-only TryConformPoint mislocated them).
            VectorShapeEditorUtility.TangentSurfaceProjector =
                (conformLine != null && conformLine.LineConform)
                    ? (w => conformLine.ConformAnchorForEditor(w))
                    : (System.Func<Vector3, Vector3>)null;
            // Point drags follow the cursor ON the model (camera-ray vs the conform surface) so a point
            // slides across the visible surface under the mouse — including across the middle — instead of
            // rocketing off in the flat shape plane at grazing camera angles.  Only the hit's X/Y is used
            // (PlanarAuthoring zeroes z); the drape supplies depth.  When the ray leaves the model the
            // drag holds at the edge (see the conformDrag guard in VectorShapeEditorUtility).
            VectorShapeEditorUtility.SurfaceDragRaycaster =
                (conformLine != null && conformLine.LineConform)
                    ? (r => conformLine.TryRaycastConformSurface(r, out Vector3 sh) ? sh : (Vector3?)null)
                    : (System.Func<Ray, Vector3?>)null;
            // Tangent handles live in the anchor's SURFACE frame while conforming to a 3D object (see the
            // matching block in VectorShapeHubEditor).
            VectorShapeEditorUtility.SurfaceTangentFrame =
                (conformLine != null && conformLine.LineConform &&
                 conformLine.ConformDirection == VectorShapeLine.ConformDir.ShapeForward)
                    ? conformLine.TryGetConformTangentFrame
                    : (VectorShapeEditorUtility.TangentFrameProvider)null;
            // Point added/removed: rebuild NOW so the per-anchor surface frames refresh in the
            // same frame — otherwise the editor falls back to the flat path for one frame, which
            // is the "ghost" seen right after adding a point.
            // Inserted anchors: the component splits the RUNTIME curve, supplying the anchor position AND
            // every affected handle, so the insert is an exact no-op on the rendered shape.
            VectorShapeEditorUtility.SurfaceInsertSplit =
                (conformLine != null && conformLine.LineConform &&
                 conformLine.ConformDirection == VectorShapeLine.ConformDir.ShapeForward)
                    ? conformLine.TryConformInsertSplit
                    : (VectorShapeEditorUtility.ConformInsertSplitProvider)null;
            VectorShapeEditorUtility.SurfaceInsertPosition =
                (conformLine != null && conformLine.LineConform &&
                 conformLine.ConformDirection == VectorShapeLine.ConformDir.ShapeForward)
                    ? conformLine.TryConformInsertPosition
                    : (VectorShapeEditorUtility.ConformInsertPositionProvider)null;
            VectorShapeEditorUtility.ShapeTopologyChanged =
                conformLine != null ? (System.Action)conformLine.Rebuild : null;
            // Ground conform stays planar (z=0); Conform-To-3D-Object keeps picked depth so points can wrap
            // past the shape-plane silhouette onto the far hemisphere (see VectorShapeHubEditor for detail).
            VectorShapeEditorUtility.PlanarAuthoring =
                conformLine != null && conformLine.LineConform &&
                conformLine.ConformDirection == VectorShapeLine.ConformDir.Ground;
            VectorShapeEditorUtility.PreviewCurveOverride =
                conformLine != null ? conformLine.RenderedPolylineLocal : null;

            // ContourHost is a STATIC set only by the hub editor and never cleared, so after selecting an
            // imported SVG layer it still points at that line here.  Harmless while it only drew extra
            // curves; not harmless now that the whole-shape move/rotate/scale gizmos WRITE through it —
            // a drag on this unrelated shape would translate that SVG's hole anchors.  Own the state:
            // this editor has no extras, so it declares that explicitly rather than inheriting a stale one.
            VectorShapeEditorUtility.ContourHost = null;
            VectorShapeEditorUtility.DrawShapeScene(comp.Shape, comp.transform);

            VectorShapeEditorUtility.SurfaceProjector = null;
            VectorShapeEditorUtility.TangentSurfaceProjector = null;
            VectorShapeEditorUtility.SurfaceTangentFrame = null;
            VectorShapeEditorUtility.ShapeTopologyChanged = null;
            VectorShapeEditorUtility.SurfaceInsertPosition = null;
            VectorShapeEditorUtility.SurfaceInsertSplit = null;
            VectorShapeEditorUtility.SurfaceDragRaycaster = null;
            VectorShapeEditorUtility.PlanarAuthoring = false;
            VectorShapeEditorUtility.PreviewCurveOverride = null;

            if (GUI.changed)
            {
                EditorUtility.SetDirty(comp.Shape);
                DeferRebuild(comp);
            }
        }

        private static void DeferRebuild(VectorShapeBase comp)
        {
            // Only a CONFORMING line is throttled — that is the expensive case (a raycast per sample).
            // Everything else keeps the original immediate path.
            bool throttle = comp is VectorShapeLine l && l.LineConform;
            VectorShapeEditorUtility.DeferRebuildThrottled(comp, throttle, () => comp.Rebuild());
        }

        private static void SuppressSelectionWire(Component comp)
        {
            foreach (var r in comp.GetComponentsInChildren<Renderer>())
                EditorUtility.SetSelectedRenderState(r, EditorSelectedRenderState.Hidden);
        }

        private void ResetShapeAndTransform(VectorShapeBase comp)
        {
            int undoGroup = Undo.GetCurrentGroup();
            Transform t = comp.transform;

            Undo.RecordObject(t, "Reset Shape & Transform");
            Undo.RecordObject(comp.Shape, "Reset Shape & Transform");

            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;

            comp.Shape.SetPoints(ShapePresets.CreateRectangle());

            VectorShapeEditorUtility.ClearSelection();
            SyncAnimatableFromShape(comp.gameObject);

            EditorUtility.SetDirty(comp.Shape);
            Undo.CollapseUndoOperations(undoGroup);
            DeferRebuild(comp);
        }

        private static void SyncAnimatableFromShape(GameObject go)
        {
            var animatable = go.GetComponent<VectorShapeAnimatable>();
            if (animatable == null) return;
            Undo.RecordObject(animatable, "Sync Animatable Points");
            animatable.SyncFromShape();
            EditorUtility.SetDirty(animatable);
        }
    }
}
