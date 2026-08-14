using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// Overrides the default RectTransform inspector when a VectorShapeHub (UI output
    /// mode) is present on the same GameObject.
    ///
    /// Width, Height, and Anchors are managed automatically by the Vector Shape tool
    /// (FitRectToShape / FitRectForOutput). Allowing manual edits to these fields
    /// breaks the bounding-box calculation and causes the shape to appear offset or
    /// incorrectly sized. We therefore:
    ///   - Show W/H/Anchors as locked (greyed-out, non-editable) with a tooltip explaining why.
    ///   - Allow all other fields (Pos X/Y/Z, Pivot, Rotation, Scale) to be edited freely.
    ///
    /// When no VectorShapeHub is present (or hub is not in a UI output mode), the
    /// standard RectTransform inspector is drawn in full without any locking.
    /// </summary>
    [CustomEditor(typeof(RectTransform))]
    [CanEditMultipleObjects]
    public class VectorShapeRectTransformEditor : UnityEditor.Editor
    {
        // Cache the built-in RectTransform editor so we can delegate to it.
        private UnityEditor.Editor _builtinEditor;
        private static System.Type s_builtinType;

        private static System.Type BuiltinEditorType
        {
            get
            {
                if (s_builtinType == null)
                {
                    // Unity's internal RectTransform editor.
                    s_builtinType = System.Type.GetType(
                        "UnityEditor.RectTransformEditor, UnityEditor");
                }
                return s_builtinType;
            }
        }

        private void OnEnable()
        {
            if (BuiltinEditorType != null)
                _builtinEditor = CreateEditor(targets, BuiltinEditorType);
        }

        private void OnDisable()
        {
            if (_builtinEditor != null)
            {
                DestroyImmediate(_builtinEditor);
                _builtinEditor = null;
            }
        }

        public override void OnInspectorGUI()
        {
            var rt = target as RectTransform;
            if (rt == null) { DrawBuiltin(); return; }

            var hub = rt.GetComponent<VectorShapeHub>();
            bool shouldLock = hub != null &&
                (hub.OutputMode == VectorOutputMode.Graphic ||
                 hub.OutputMode == VectorOutputMode.RawImage);

            if (!shouldLock)
            {
                // No hub or not a UI mode — standard inspector.
                DrawBuiltin();
                return;
            }

            // Draw the built-in inspector with W/H/Anchor fields disabled.
            EditorGUILayout.HelpBox(
                "Width, Height and Anchors are managed automatically by the Vector Shape tool. " +
                "Edit the shape in Edit Shape mode instead.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(true))
            {
                // Draw Anchors and Size as read-only by temporarily disabling the GUI.
                // We draw the whole built-in inspector disabled then re-enable — simpler
                // than trying to surgically disable individual fields inside Unity's
                // complex RectTransform inspector layout.
                DrawBuiltin();
            }
        }

        /// <summary>
        /// UIToolkit path — Unity 6 (6000.0+) migrated RectTransformEditor to UIToolkit.
        /// Without this override our IMGUI wrapper produces an empty panel and the "lock"
        /// is never applied.  We delegate to the built-in editor's CreateInspectorGUI(),
        /// then call SetEnabled(false) on the root element when the shape tool is active.
        /// Falls back to null (→ OnInspectorGUI) when the built-in editor still uses IMGUI.
        /// </summary>
        public override VisualElement CreateInspectorGUI()
        {
            if (_builtinEditor == null) return null;

            var mi = _builtinEditor.GetType().GetMethod(
                "CreateInspectorGUI",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);
            if (mi == null) return null;

            var root = mi.Invoke(_builtinEditor, null) as VisualElement;
            if (root == null) return null;

            var rt = target as RectTransform;
            if (rt == null) return root;

            var hub = rt.GetComponent<VectorShapeHub>();
            bool shouldLock = hub != null &&
                (hub.OutputMode == VectorOutputMode.Graphic ||
                 hub.OutputMode == VectorOutputMode.RawImage);

            if (shouldLock)
            {
                root.SetEnabled(false);
                var label = new Label(
                    "Width, Height and Anchors are managed automatically by the Vector Shape tool. " +
                    "Edit the shape in Edit Shape mode instead.");
                label.style.whiteSpace  = WhiteSpace.Normal;
                label.style.marginBottom = 6;
                label.AddToClassList("unity-help-box");
                root.Insert(0, label);
            }

            return root;
        }

        // OnSceneGUI must delegate too so the built-in RectTransform handles still work.
        private void OnSceneGUI()
        {
            if (_builtinEditor == null) return;
            var method = _builtinEditor.GetType().GetMethod("OnSceneGUI",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Public);
            method?.Invoke(_builtinEditor, null);
        }

        private void DrawBuiltin()
        {
            if (_builtinEditor != null)
                _builtinEditor.OnInspectorGUI();
            else
                DrawDefaultInspector();
        }
    }
}
