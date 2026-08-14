using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Dudy.VectorTool.Editor
{
    [CustomEditor(typeof(VectorShapeHub))]
    [CanEditMultipleObjects]
    public class VectorShapeHubEditor : UnityEditor.Editor
    {
        private static bool s_editMode;
        private static Vector2 s_prevBoundsCenter;

        // Tracks PSes we paused so we can restart them.
        private static readonly List<ParticleSystem> s_pausedParticleSystems = new List<ParticleSystem>();
        private static bool s_psArePaused;

        private SerializedProperty _shapeProp;
        private SerializedProperty _modeProp;
        private SerializedProperty _animatableProp;

        private SerializedObject _managedSO;
        private Component _cachedManagedComp;

        // SVG host mode: embedded inspector for the selected child layer + scene-GUI forward.
        private UnityEditor.Editor _embedded;
        private VectorShapeHub _embeddedFor;
        private System.Reflection.MethodInfo _embeddedSceneGUI;
        private static string s_svgLastDir = "";

        private void OnEnable()
        {
            _shapeProp = serializedObject.FindProperty("shape");
            _modeProp = serializedObject.FindProperty("outputMode");
            _animatableProp = serializedObject.FindProperty("animatable");
            Undo.undoRedoPerformed += OnUndoRedo;

            // Immediately fit the rect when the inspector first opens (e.g. after
            // first creation or mode switch). Without this, Graphic/RawImage start
            // at 1×1 (Unity's default for a newly-added UI component) until the
            // user triggers an inspector or scene-view repaint.
            EditorApplication.delayCall += InitialRectFit;
        }

        private void InitialRectFit()
        {
            if (this == null) return;   // editor may have been destroyed (e.g. an embedded child layer) before this delayCall fired
            var hub = target as VectorShapeHub;
            if (hub == null || hub.Shape == null) return;

            if (IsGraphicMode(hub))
            {
                var graphic = hub.ActiveOutput as VectorShapeGraphic;
                if (graphic != null && !AnimationMode.InAnimationMode())
                {
                    if (graphic.BoundsOffset.sqrMagnitude > 0.0001f)
                        ResetBoundsOffset(graphic);
                    FitRectToShape(graphic);
                }
            }
            else if (hub.OutputMode == VectorOutputMode.RawImage && !AnimationMode.InAnimationMode())
            {
                FitRectForOutput(hub);
            }
        }

        private void OnDisable()
        {
            DestroyEmbedded();
            Undo.undoRedoPerformed -= OnUndoRedo;
            VectorShapeEditorUtility.MoveTargetRectTransform = null;
            VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(false);
            if (s_editMode)
            {
                s_editMode = false;
                VectorShapeEditorUtility.RestoreUnitySelectionOutline();
                SceneView.RepaintAll();
            }
            if (_managedSO != null)
            {
                _managedSO.Dispose();
                _managedSO = null;
                _cachedManagedComp = null;
            }
        }

        private void OnUndoRedo()
        {
            var hub = target as VectorShapeHub;
            if (hub == null) return;

            hub.SyncComponents();

            // Undo writes the serialized fields directly, bypassing every setter — so the fill's cache key can
            // look unchanged and the rebuild below would keep geometry built from the pre-undo values.
            var undoneLine = hub.ActiveOutput as VectorShapeLine;
            if (undoneLine != null) undoneLine.InvalidateFillCache();

            if (hub.Shape != null)
            {
                hub.Shape.NotifyChanged();
                hub.RebuildActive();
                if (IsGraphicMode(hub))
                {
                    var graphic = hub.ActiveOutput as VectorShapeGraphic;
                    if (graphic != null)
                    {
                        if (AnimationMode.InAnimationMode())
                            FitRectSizeOnly(graphic);
                        else
                        {
                            if (graphic.BoundsOffset.sqrMagnitude > 0.0001f)
                                ResetBoundsOffset(graphic);
                            FitRectToShape(graphic);
                        }
                    }
                }
            }
        }

        public override void OnInspectorGUI()
        {
            // Flush suppressed warnings immediately on every inspector repaint.
            // This fires much more frequently than EditorApplication.update when
            // the user is actively moving the mouse — eliminating the 1-frame
            // window where warnings would otherwise be briefly visible.
            JobTempAllocFilter.FlushIfNeeded();

            serializedObject.Update();
            var hub = (VectorShapeHub)target;

            // Auto-create an embedded shape if missing (e.g. old scenes or after undo)
            if (hub.Shape == null)
            {
                var embedded = ScriptableObject.CreateInstance<VectorShape>();
                embedded.hideFlags = HideFlags.HideInHierarchy;
                embedded.name = hub.gameObject.name + "_Shape";
                bool isUI = hub.OutputMode == VectorOutputMode.Graphic || hub.OutputMode == VectorOutputMode.RawImage;
                float size = isUI ? 100f : 1f;
                embedded.SetPoints(ShapePresets.CreateRectangle(size, size));
                Undo.RegisterCreatedObjectUndo(embedded, "Create Embedded Shape");
                _shapeProp.objectReferenceValue = embedded;
                serializedObject.ApplyModifiedProperties();
                hub.SyncComponents();
                EditorUtility.SetDirty(embedded);
                EditorUtility.SetDirty(hub);
            }

            // SVG host mode: a multi-sub-path SVG was imported. This hub renders nothing itself —
            // show ONLY the import + per-layer UI (the normal single-shape inspector is bypassed).
            if (hub.IsSvgHost)
            {
                DrawSvgHostInspector(hub);
                return;
            }

            EditorGUILayout.Space(4);

            // --- Output mode dropdown ---
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_modeProp, new GUIContent("Output Type"));
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                hub.SyncComponents();
            }

            // --- UI mode without Canvas warning ---
            // Graphic / RawImage are UI components that REQUIRE a parent Canvas to render.
            // Without one, the shape is invisible regardless of size — surface this clearly
            // so the user knows it's a setup issue, not a bug in the tool.
            bool isUiMode = hub.OutputMode == VectorOutputMode.Graphic
                         || hub.OutputMode == VectorOutputMode.RawImage;
            if (isUiMode && hub.GetComponentInParent<Canvas>() == null)
            {
                EditorGUILayout.HelpBox(
                    "UI output modes (Graphic / RawImage) require a parent Canvas to render. " +
                    "This GameObject is not under a Canvas — the shape will not be visible. " +
                    "Move it under a Canvas, or click the button below to add one automatically.",
                    MessageType.Warning);

                if (GUILayout.Button("Wrap in a New Canvas"))
                {
                    WrapInNewCanvas(hub);
                    GUIUtility.ExitGUI();
                }
            }

            // --- Animatable toggle ---
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_animatableProp, new GUIContent("Animatable"));
            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                hub.SyncComponents();
            }

            EditorGUILayout.Space(6);

            // ── Edit Shape (collapsible) — placed FIRST so shape authoring sits at the top ──
            EditorGUILayout.Space(2);
            bool editShapeExpanded = SectionFoldout("editshape", "Edit Shape");
            Color prevBg = GUI.backgroundColor;

            if (editShapeExpanded)
            {
                // --- Edit Shape button ---
                if (s_editMode) GUI.backgroundColor = new Color(0.3f, 0.7f, 1f);
                if (GUILayout.Button(s_editMode ? "Stop Editing Shape" : "Edit Shape", GUILayout.Height(30)))
                {
                    s_editMode = !s_editMode;
                    if (!s_editMode)
                        VectorShapeEditorUtility.RestoreUnitySelectionOutline();
                    else
                        EnsureGizmosVisible();
                    // This inspector never called it, so anything it drives — including suppressing the
                    // Cast Light range gizmos that sit over the points — simply never happened here.
                    VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(s_editMode);
                    UpdateSelectionWire(hub);
                    SceneView.RepaintAll();
                }

                // Re-assert every pass: the statics behind this reset on a domain reload, so a single call at
                // toggle time would silently stop applying after any script recompile.
                VectorShapeEditorUtility.KeepGizmosVisibleWhileEditing(s_editMode);

                // CONTOUR PICKER — edit a hole on the SAME layer.
                //
                // A letter's counter is stored as an extra contour: rendered, used as a fill hole, but with
                // no handles, because `shape` holds exactly one contour. Nothing downstream cares WHICH one
                // that is — the fill classifies holes by containment parity, and the outline draws main and
                // extras identically — so stepping through them just swaps which contour has handles, and
                // every editing feature works on a hole unchanged.
                if (s_editMode && hub.ActiveOutput is VectorShapeLine ctLine && ctLine.SvgContourCount > 1)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.PrefixLabel(new GUIContent("Contour",
                            "This layer's contours (a letter and its counter, say). All of them are editable " +
                            "at once in the scene — click any edge or point. The fill treats the inner ones " +
                            "as holes."));
                        // The "Swap N in" buttons that used to sit here are GONE, and so is
                        // VectorShapeLine.SwapSvgContourToMain behind them.  They were the workaround from
                        // before composite indexing: `shape` holds one contour, so the only way to get handles
                        // onto a counter was to swap it into `shape` — which is why only one contour was
                        // editable at a time.  Selection, dragging, tangents, add/remove and the whole-shape
                        // gizmos all reach every contour directly now, so the button did nothing visible while
                        // permanently reordering serialised data.
                        //
                        // The point COUNTS stay: a closed contour needs 3 points, so a 3-point counter (an
                        // "A" triangle) silently refuses point removal — and silence is the worst feedback
                        // there is.  Naming the count makes the refusal self-explanatory.
                        var counts = new System.Text.StringBuilder();
                        for (int e = 0; e < ctLine.SvgContourCount; e++)
                        {
                            int pts = e == 0 ? (hub.Shape != null ? hub.Shape.PointCount : 0)
                                             : ctLine.GetSvgExtraLength(e - 1);
                            if (e > 0) counts.Append(" · ");
                            counts.Append(e == 0 ? "this" : $"#{e + 1}").Append(": ").Append(pts);
                            if (pts <= 3) counts.Append(" (min)");
                        }
                        GUILayout.Label(counts.ToString(), EditorStyles.miniLabel);
                    }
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

                // --- PS warning helper ---
                DrawParticleSystemPauseButton();

                // --- Overlay color picker ---
                EditorGUI.BeginChangeCheck();
                Color newOverlayColor = EditorGUILayout.ColorField(
                    new GUIContent("Outline Color", "Color of bezier handles and curve overlay in the Scene view"),
                    HandleStyles.ShapeColor);
                if (EditorGUI.EndChangeCheck())
                {
                    HandleStyles.ShapeColor = newOverlayColor;
                    SceneView.RepaintAll();
                }
            }

            // --- Shape editing ---
            {
                Rect? targetRect;
                if (IsGraphicMode(hub))
                {
                    var graphic = hub.ActiveOutput as VectorShapeGraphic;
                    targetRect = (graphic != null && graphic.rectTransform.rect.width > 2f)
                        ? graphic.rectTransform.rect
                        : new Rect(-50, -50, 100, 100);
                }
                else if (hub.OutputMode == VectorOutputMode.RawImage)
                {
                    // RawImage is a UI mode — scale to the RectTransform rect (typically Canvas-sized pixels).
                    var rt = hub.GetComponent<RectTransform>();
                    targetRect = (rt != null && rt.rect.width > 2f)
                        ? rt.rect
                        : new Rect(-50, -50, 100, 100);
                }
                else
                {
                    // World-space output modes (Line, Renderer, SpriteRenderer, Particle, Collider, etc.).
                    // Always use a 1×1 unit rect — even if the GameObject happens to have a
                    // RectTransform (e.g. parented under a Canvas).  Without this, presets would
                    // scale to the RectTransform's pixel dimensions (often 100×100 = 100-unit
                    // shape in world space, which is enormous).
                    targetRect = new Rect(-0.5f, -0.5f, 1f, 1f);
                }

                bool showZ = hub.OutputMode != VectorOutputMode.Graphic
                          && hub.OutputMode != VectorOutputMode.RawImage;

                if (editShapeExpanded)
                {
                    EditorGUI.BeginChangeCheck();
                    VectorShapeEditorUtility.DrawShapeInspectorGUI(hub.Shape, targetRect, showZ);
                    if (EditorGUI.EndChangeCheck())
                    {
                        EditorUtility.SetDirty(hub.Shape);
                        DeferRebuild(hub);
                        SyncAnimatableFromShape(hub.gameObject);
                    }
                }

                if (IsGraphicMode(hub))
                {
                    var graphic = hub.ActiveOutput as VectorShapeGraphic;
                    if (graphic != null)
                    {
                        if (AnimationMode.InAnimationMode() && !VectorShapeEditorUtility.IsDragging)
                            FitRectSizeOnly(graphic);
                        else if (!AnimationMode.InAnimationMode())
                        {
                            if (graphic.BoundsOffset.sqrMagnitude > 0.0001f)
                                ResetBoundsOffset(graphic);
                            FitRectToShape(graphic);
                        }
                    }
                }

                if (hub.OutputMode == VectorOutputMode.RawImage && !AnimationMode.InAnimationMode())
                {
                    if (VectorShapeEditorUtility.IsDragging)
                        FitRectGrowToWrapShape(hub);
                    else
                        FitRectForOutput(hub);
                }

                // --- Reset button ---
                if (editShapeExpanded)
                {
                    EditorGUILayout.Space();
                    GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);
                    if (GUILayout.Button("Reset Shape & Transform"))
                    {
                        ResetShapeAndTransform(hub);
                    }
                    GUI.backgroundColor = prevBg;
                }
            }

            // --- Load From File (SVG) ---
            EditorGUILayout.Space(6);
            DrawSvgImportButton(hub);

            // --- Component-specific settings (Line props + Dash / Conform / Path / Glow / etc.) — drawn AFTER Edit Shape ---
            EditorGUILayout.Space(6);
            DrawManagedComponentSettings(hub);

            serializedObject.ApplyModifiedProperties();
        }

        // ───────────────────────── SVG import / layered host UI ─────────────────────────

        // Shown in normal (single-shape) mode: the entry point for importing an SVG into this shape.
        /// <summary>
        /// Import / Reload row, shared by the single-shape and layered-host inspectors.
        ///
        /// "Reload" used to re-parse a cached copy of the SVG TEXT, so pressing it after editing the file in
        /// Illustrator changed nothing and read as a broken button. It now re-reads the FILE when the path is
        /// still valid, and says which file it will read. "Re-apply Options" is the old behaviour, named for
        /// what it actually is — re-import the same art with the current Options.
        /// </summary>
        private void DrawSvgSourceRow(VectorShapeHub hub, float h)
        {
            bool fromFile = hub.CanReloadSvgFromFile;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(hub.SvgImported ? "Re-Import SVG…" : "Import SVG…", GUILayout.Height(h)))
                    DoSvgImport(hub);

                using (new EditorGUI.DisabledScope(!fromFile))
                    if (GUILayout.Button(new GUIContent("Reload File",
                            fromFile ? "Re-read the file from disk, picking up any edits made since import."
                                     : "No source file on disk. Shapes imported from text, or whose file has moved, can only Re-apply Options."),
                            GUILayout.Height(h), GUILayout.Width(90)))
                        DoSvgReload(hub);

                using (new EditorGUI.DisabledScope(!hub.CanReloadSvg))
                    if (GUILayout.Button(new GUIContent("Re-apply Options",
                            "Re-import the same art with the current SVG Options. Does not re-read the file."),
                            GUILayout.Height(h), GUILayout.Width(120)))
                        DoSvgReload(hub);
            }

            string path = hub.SvgSourcePath;
            if (!string.IsNullOrEmpty(path))
                EditorGUILayout.LabelField(fromFile ? "Source: " + System.IO.Path.GetFileName(path)
                                                    : "Source missing: " + path,
                                           EditorStyles.miniLabel);
        }

        private void DrawSvgImportButton(VectorShapeHub hub)
        {
            if (hub.IsSvgLayerChild) return;   // hidden child layers don't offer their own import

            EditorGUILayout.Space(2);
            if (!SectionFoldout("svgimport", "Load From File (SVG)")) return;

            var optProp = serializedObject.FindProperty("svgOptions");
            if (optProp != null)
            {
                EditorGUILayout.PropertyField(optProp, new GUIContent("SVG Options"), true);
                serializedObject.ApplyModifiedProperties();
            }
            DrawSvgSourceRow(hub, 24f);
        }

        // Shown in host mode (multi-layer SVG): import/reload + the Layers list + the selected layer's
        // full inspector embedded inline.
        private void DrawSvgHostInspector(VectorShapeHub hub)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Layered Shape (from SVG)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                var optProp = serializedObject.FindProperty("svgOptions");
                if (optProp != null)
                {
                    EditorGUILayout.PropertyField(optProp, new GUIContent("SVG Options"), true);
                    serializedObject.ApplyModifiedProperties();
                }
                DrawSvgSourceRow(hub, 22f);
                EditorGUILayout.LabelField(
                    "Each sub-path is its own full-featured layer. Layer objects are hidden in the Hierarchy.",
                    EditorStyles.miniLabel);
            }

            // Host-level Particle System: emits from every layer that has Bake Mesh For Particles on.
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Particles", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (DrawProp(serializedObject, "svgParticleSystem", "Particle System"))
                {
                    serializedObject.ApplyModifiedProperties();
                    hub.RebuildSvgParticles();
                }
                EditorGUILayout.HelpBox(
                    "Drag your Particle System into the slot ABOVE. It auto-fills its Shape from every layer that " +
                    "has Bake Mesh For Particles checked (combined). Don't touch the Particle System's own " +
                    "Shape ▸ Mesh — it's set for you; the mesh is generated at runtime so it can't be dragged the " +
                    "other way. Then set the PS's Shape ▸ Type = Edge or Vertex.",
                    MessageType.Info);
            }

            EditorGUILayout.Space(4);
            DrawSvgLayersList(hub);
            EditorGUILayout.Space(8);
            DrawSvgSelectedLayer(hub);
        }

        private void DrawSvgLayersList(VectorShapeHub hub)
        {
            hub.RefreshSvgLayers();
            int count = hub.SvgLayerCount;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Layers ({count})", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(count == 0))
                    if (GUILayout.Button("Clear All", EditorStyles.miniButton, GUILayout.Width(70)))
                    {
                        if (EditorUtility.DisplayDialog("Clear Layered Shape",
                            "Remove all layers and return this component to a normal single shape?", "Clear", "Cancel"))
                        {
                            Undo.RegisterCompleteObjectUndo(hub, "Clear Layers");
                            hub.ClearSvgLayers();
                            DestroyEmbedded();
                            Repaint(); SceneView.RepaintAll();
                        }
                        GUIUtility.ExitGUI();   // modal dialog shown → abort the GUI pass (confirm OR cancel)
                    }
            }

            for (int i = 0; i < hub.SvgLayerCount; i++)
            {
                var child = hub.SvgLayers[i];
                if (child == null) continue;
                if (DrawSvgLayerRow(hub, i, child)) break;   // structural change → stop drawing rows this frame
            }
        }

        // Returns true when the layer collection changed structurally and the row loop must stop.
        private bool DrawSvgLayerRow(VectorShapeHub hub, int i, VectorShapeHub child)
        {
            bool isSelected = hub.SvgSelectedLayer == i;
            var prevBg = GUI.backgroundColor;
            if (isSelected) GUI.backgroundColor = new Color(0.5f, 0.7f, 1f, 1f);

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUI.backgroundColor = prevBg;

                bool vis = hub.IsSvgLayerVisible(i);
                bool nv = GUILayout.Toggle(vis, vis ? "◉" : "○", EditorStyles.miniButton, GUILayout.Width(24));
                if (nv != vis) { hub.SetSvgLayerVisible(i, nv); SceneView.RepaintAll(); }

                var line = child.ActiveOutput as VectorShapeLine;
                using (new EditorGUI.DisabledScope(line == null))
                {
                    Color col = line != null ? line.Color : Color.white;
                    Color nc = EditorGUILayout.ColorField(GUIContent.none, col, false, true, false, GUILayout.Width(40));
                    if (line != null && nc != col)
                    {
                        Undo.RecordObject(line, "Layer Colour");
                        line.Color = nc;
                        EditorUtility.SetDirty(line);
                        SceneView.RepaintAll();
                    }
                }

                // The SELECTED row shows an editable name field (rename); others show a label.
                if (isSelected)
                {
                    EditorGUI.BeginChangeCheck();
                    string newName = EditorGUILayout.DelayedTextField(child.gameObject.name, GUILayout.MinWidth(60));
                    if (EditorGUI.EndChangeCheck() && !string.IsNullOrWhiteSpace(newName) && newName.Trim() != child.gameObject.name)
                    {
                        Undo.RecordObject(child.gameObject, "Rename Layer");
                        child.gameObject.name = newName.Trim();
                        EditorUtility.SetDirty(child.gameObject);
                        Repaint();
                    }
                }
                else
                {
                    GUILayout.Label(child.gameObject.name, EditorStyles.label, GUILayout.MinWidth(60));
                }

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(22)))
                    { Undo.RegisterCompleteObjectUndo(hub, "Reorder Layer"); hub.MoveSvgLayer(i, i - 1); GUI.backgroundColor = prevBg; Repaint(); SceneView.RepaintAll(); GUIUtility.ExitGUI(); return true; }
                using (new EditorGUI.DisabledScope(i == hub.SvgLayerCount - 1))
                    if (GUILayout.Button("▼", EditorStyles.miniButtonRight, GUILayout.Width(22)))
                    { Undo.RegisterCompleteObjectUndo(hub, "Reorder Layer"); hub.MoveSvgLayer(i, i + 1); GUI.backgroundColor = prevBg; Repaint(); SceneView.RepaintAll(); GUIUtility.ExitGUI(); return true; }

                if (GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(22)))
                {
                    Undo.RegisterCompleteObjectUndo(hub, "Delete Layer");
                    hub.RemoveSvgLayer(i);
                    DestroyEmbedded();
                    GUI.backgroundColor = prevBg;
                    Repaint(); SceneView.RepaintAll(); GUIUtility.ExitGUI();
                    return true;
                }
            }
            Rect rowRect = GUILayoutUtility.GetLastRect();   // the whole row's rect
            GUI.backgroundColor = prevBg;

            // Click ANYWHERE on the row to select it — the toggle / colour swatch / reorder / delete
            // controls consume their own clicks first, so only clicks on the "empty" row reach here.
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && rowRect.Contains(e.mousePosition))
            {
                hub.SvgSelectedLayer = i;
                GUI.FocusControl(null);
                e.Use();
                Repaint(); SceneView.RepaintAll(); GUIUtility.ExitGUI();
            }
            return false;
        }

        private void DrawSvgSelectedLayer(VectorShapeHub hub)
        {
            int sel = hub.SvgSelectedLayer;
            if (sel < 0 || sel >= hub.SvgLayerCount) return;
            var child = hub.SvgLayers[sel];
            if (child == null) return;

            EditorGUILayout.LabelField($"Editing Layer: {child.gameObject.name}", EditorStyles.boldLabel);

            if (_embedded == null || _embeddedFor != child)
            {
                // The embedded editor's OnDisable resets the shared static s_editMode; snapshot it so
                // switching layers doesn't silently kick you out of Edit Shape.
                bool wasEditing = s_editMode;
                DestroyEmbedded();
                _embedded = CreateEditor(child);
                _embeddedFor = child;
                _embeddedSceneGUI = _embedded != null
                    ? _embedded.GetType().GetMethod("OnSceneGUI",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                    : null;
                s_editMode = wasEditing;
            }

            // Draw the layer's inspector FULL-WIDTH (no boxed background) so its category foldouts
            // align to the inspector edge exactly like a normal Vector Shape — the "Editing Layer"
            // header above is enough separation.
            EditorGUILayout.Space(2);
            if (_embedded != null) _embedded.OnInspectorGUI();
        }

        private void DoSvgImport(VectorShapeHub hub)
        {
            string path = EditorUtility.OpenFilePanel("Import SVG", s_svgLastDir, "svg");
            if (!string.IsNullOrEmpty(path))
            {
                s_svgLastDir = System.IO.Path.GetDirectoryName(path);
                serializedObject.ApplyModifiedProperties();   // commit any pending option edits
                Undo.SetCurrentGroupName("Import SVG");
                int group = Undo.GetCurrentGroup();
                Undo.RegisterCompleteObjectUndo(hub, "Import SVG");

                hub.LoadSvgFile(path);

                Undo.CollapseUndoOperations(group);
                DestroyEmbedded();
                EditorUtility.SetDirty(hub);
                Repaint(); SceneView.RepaintAll();
            }
            // A modal file dialog opened during IMGUI corrupts the layout-group stack — ALWAYS abort the
            // current GUI pass afterwards (whether the user picked a file OR cancelled), or the enclosing
            // using-scopes throw "EndLayoutGroup: BeginLayoutGroup must be called first" on dispose.
            GUIUtility.ExitGUI();
        }

        private void DoSvgReload(VectorShapeHub hub)
        {
            Undo.SetCurrentGroupName("Reload SVG");
            int group = Undo.GetCurrentGroup();
            Undo.RegisterCompleteObjectUndo(hub, "Reload SVG");
            hub.ReloadSvg();
            Undo.CollapseUndoOperations(group);
            DestroyEmbedded();
            EditorUtility.SetDirty(hub);
            Repaint(); SceneView.RepaintAll();
            GUIUtility.ExitGUI();
        }

        private void DestroyEmbedded()
        {
            if (_embedded != null) DestroyImmediate(_embedded);
            _embedded = null;
            _embeddedFor = null;
            _embeddedSceneGUI = null;
        }

        private void OnSceneGUI()
        {
            var hub = target as VectorShapeHub;
            if (hub == null) return;
            if (hub.IsSvgHost)
            {
                // Forward scene editing to the selected child layer's embedded editor.
                if (_embedded != null) _embeddedSceneGUI?.Invoke(_embedded, null);
                return;
            }
            if (hub.Shape == null) return;

            if (IsGraphicMode(hub))
            {
                var graphic = hub.ActiveOutput as VectorShapeGraphic;
                if (graphic != null)
                {
                    if (AnimationMode.InAnimationMode() && GUIUtility.hotControl == 0)
                        FitRectSizeOnly(graphic);
                    else if (!AnimationMode.InAnimationMode() && graphic.BoundsOffset.sqrMagnitude > 0.0001f)
                        ResetBoundsOffset(graphic);
                }
            }

            if (!s_editMode) return;

            // Prevent empty-space clicks from deselecting the object.
            if (Event.current.type == EventType.Layout)
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

            SuppressSelectionWire(hub);

            Vector2 boundsOffset = default;
            if (IsGraphicMode(hub))
            {
                var graphic = hub.ActiveOutput as VectorShapeGraphic;
                if (graphic != null) boundsOffset = graphic.BoundsOffset;
            }

            // The move-shape handle always operates on shape data — even in RawImage
            // mode, where TextureGenerator now rasterises within the RectTransform's
            // rect as a fixed viewport, so shape position visibly moves the image
            // inside the rect (without touching the GameObject's transform).
            VectorShapeEditorUtility.MoveTargetRectTransform = null;

            // Drape the edit handles + preview curve onto the surface when the active Line is
            // conforming to ground/terrain, so authoring waypoints rides the topology.  Reset
            // right after so other shapes/editors draw flat.
            var conformLine = hub.ActiveOutput as VectorShapeLine;
            // Handles project with the drape's own deterministic tiers (directional → radial), so each
            // handle lands on its own surface spot — no ghosting/jumping to a far line segment.
            System.Func<Vector3, Vector3> surfaceProjector =
                (conformLine != null && conformLine.LineConform)
                    ? (w => conformLine.ConformAnchorForEditor(w))
                    : (System.Func<Vector3, Vector3>)null;
            VectorShapeEditorUtility.SurfaceProjector = surfaceProjector;
            // Tangent handles use the DIRECTIONAL conform projection (not line-snapping) so they don't
            // jump when dragged (they're control points off the curve).
            // Tangent handles use the SAME wrap-aware projector as the anchor dot (radial for points placed
            // in 3D, directional for flat), so a tangent on a far-hemisphere point stays with its anchor
            // instead of snapping to the near side (directional-only TryConformPoint mislocated them).
            VectorShapeEditorUtility.TangentSurfaceProjector =
                (conformLine != null && conformLine.LineConform)
                    ? (w => conformLine.ConformAnchorForEditor(w))
                    : (System.Func<Vector3, Vector3>)null;
            // Point drags follow the cursor ON the model (camera-ray vs the conform surface), so a point
            // slides across the visible surface under the mouse — including across the middle — instead of
            // rocketing off in the flat shape plane at grazing camera angles.  Only the X/Y of the hit is
            // used (PlanarAuthoring zeroes z); the drape supplies depth, so this no longer fights the
            // projection the way absolute-depth picking did.
            VectorShapeEditorUtility.SurfaceDragRaycaster =
                (conformLine != null && conformLine.LineConform)
                    ? (r => conformLine.TryRaycastConformSurface(r, out Vector3 sh) ? sh : (Vector3?)null)
                    : (System.Func<Ray, Vector3?>)null;
            // Tangent handles live in the anchor's SURFACE frame while conforming to a 3D object, so a handle
            // bends the curve ALONG the surface (matches BuildConformSurfaceCurve) instead of the flat plane.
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
            // Keep GROUND-conforming shapes planar (z=0) so authored depth can't scatter the straight-down
            // drape.  For Conform-To-3D-Object (ShapeForward) do NOT flatten: the drag must keep the picked
            // depth so a point can live on the far hemisphere and cross the shape-plane silhouette (the drape
            // conforms those 3D points radially through their own position).
            VectorShapeEditorUtility.PlanarAuthoring =
                conformLine != null && conformLine.LineConform &&
                conformLine.ConformDirection == VectorShapeLine.ConformDir.Ground;

            // Bezier tangent handles always show (the Smooth-Curve path mode was removed).
            VectorShapeEditorUtility.SuppressTangentHandles = false;

            // Draw the preview curve from the line's ACTUAL rendered polyline so the green overlay
            // matches the smooth/draped line exactly (the raw bezier preview is a different, faceted
            // curve for a Catmull-Rom "Smooth Curve" path).
            VectorShapeEditorUtility.PreviewCurveOverride =
                conformLine != null ? conformLine.RenderedPolylineLocal : null;

            // Let bezier handles process events FIRST — if they consume the click (e.Use()),
            // EventType becomes Used and the selection-change check below won't fire.
            // STAGE 2 — extra contours join editing.
            //
            // Setting this makes the editor's composite index resolve contours 1..N to the line's extra
            // contours, so an SVG letter's counter gets real handles: select, drag, tangents, delete. Cleared
            // for anything that is not a line so the index space collapses back to a single contour.
            //
            // Segment-level features (add point on an edge, segment hover) stay on contour 0 by construction:
            // they are driven by shape.SegmentCount and the bezier APIs behind them read `shape` directly.
            // The bounding-box move/rotate/scale likewise transforms `shape` only.
            VectorShapeEditorUtility.ContourHost = hub.ActiveOutput as VectorShapeLine;
            VectorShapeEditorUtility.DrawShapeScene(hub.Shape, hub.transform, boundsOffset);
            VectorShapeEditorUtility.SurfaceProjector = null;
            VectorShapeEditorUtility.TangentSurfaceProjector = null;
            VectorShapeEditorUtility.SurfaceTangentFrame = null;
            VectorShapeEditorUtility.ShapeTopologyChanged = null;
            VectorShapeEditorUtility.SurfaceInsertPosition = null;
            VectorShapeEditorUtility.SurfaceInsertSplit = null;
            VectorShapeEditorUtility.SurfaceDragRaycaster = null;
            VectorShapeEditorUtility.PlanarAuthoring = false;
            VectorShapeEditorUtility.SuppressTangentHandles = false;
            VectorShapeEditorUtility.PreviewCurveOverride = null;

            if (hub == null) return;

            if (GUI.changed)
            {
                EditorUtility.SetDirty(hub.Shape);
                hub.RebuildActive();
            }

            // Only switch selection after handles have had a chance — and never because of Canvas GOs.
            // Skip entirely while a Scene-view NAVIGATION modifier is held: Alt+LeftDrag is orbit
            // (and Alt+Cmd pan), so without this guard a single orbit click would PickGameObject the
            // floor/character under the cursor, select it, and kick the user out of Edit Shape mode.
            // Navigation must never change selection or leave edit mode.
            // ALSO skip when the click is near any of THIS shape's edit handles — otherwise a
            // near-miss on a point/tangent falls through to PickGameObject, which on a conformed
            // path hits the TERRAIN filling the view, selects it, and drops out of edit mode (the
            // exact reason handles "couldn't be chosen" on terrain). Navigation + near-handle are
            // both excluded; a deliberate click on empty space / another object still switches.
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0
                && !Event.current.alt && !Event.current.command && !Event.current.control
                && !VectorShapeEditorUtility.IsClickNearEditingHandle(
                       hub.Shape, hub.transform, boundsOffset, Event.current.mousePosition, surfaceProjector))
            {
                var picked = HandleUtility.PickGameObject(Event.current.mousePosition, false);
                if (picked != null && picked != hub.gameObject && !IsCanvasChild(picked))
                {
                    s_editMode = false;
                    VectorShapeEditorUtility.RestoreUnitySelectionOutline();
                    Selection.activeGameObject = picked;
                    Event.current.Use();
                    SceneView.RepaintAll();
                }
            }

            // Use !IsDragging (not hotControl==0) so FitRectToShape fires on the very
            // repaint triggered by SceneView.RepaintAll() at drag-end — no extra click needed.
            if (IsGraphicMode(hub) && !VectorShapeEditorUtility.IsDragging && !AnimationMode.InAnimationMode())
            {
                var graphic = hub.ActiveOutput as VectorShapeGraphic;
                if (graphic != null) FitRectToShape(graphic);
            }

            if (hub.OutputMode == VectorOutputMode.RawImage && !AnimationMode.InAnimationMode())
            {
                if (VectorShapeEditorUtility.IsDragging)
                {
                    // During any active drag: grow-only so the rect never clips the shape.
                    // DO NOT call FitRectForOutput mid-drag — it recenters shape points,
                    // which conflicts with drag handlers that track original positions
                    // (rotation uses s_rotOrigPoints, scale uses s_scaleOrigPoints, etc.)
                    // and causes the shape to jump/move erratically.
                    // SceneView.RepaintAll() is fired on every drag-end (MouseUp) so
                    // FitRectForOutput runs on the very next frame for a tight settle.
                    FitRectGrowToWrapShape(hub);
                }
                else
                {
                    // After release: tight settle — anchor migrates, rect resizes, world
                    // position preserved.  Bounding box corresponds 1:1 with visible texture.
                    FitRectForOutput(hub);
                }
            }
        }

        private static bool IsCanvasChild(GameObject go)
        {
            if (go == null) return false;
            return go.GetComponentInParent<Canvas>() != null;
        }

        /// <summary>
        /// Creates a new Canvas (with EventSystem if missing) and reparents the hub's
        /// GameObject under it so UI output modes (Graphic / RawImage) render correctly.
        /// </summary>
        private static void WrapInNewCanvas(VectorShapeHub hub)
        {
            if (hub == null) return;

            // Create the canvas
            var canvasGO = new GameObject("Canvas",
                typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Undo.RegisterCreatedObjectUndo(canvasGO, "Wrap In New Canvas");

            // Ensure an EventSystem exists in the scene
#if UNITY_2022_2_OR_NEWER
            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
#else
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
#endif
            {
                var esGO = new GameObject("EventSystem",
                    typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.EventSystems.StandaloneInputModule));
                Undo.RegisterCreatedObjectUndo(esGO, "Wrap In New Canvas");
            }

            // Reparent the hub under the canvas
            Undo.SetTransformParent(hub.transform, canvasGO.transform, "Wrap In New Canvas");

            // Reset the RectTransform to a sensible default inside the canvas
            var rt = hub.GetComponent<RectTransform>();
            if (rt != null)
            {
                Undo.RecordObject(rt, "Wrap In New Canvas");
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                if (rt.rect.width < 2f || rt.rect.height < 2f)
                    rt.sizeDelta = new Vector2(100f, 100f);
            }

            Selection.activeGameObject = hub.gameObject;
            hub.SyncComponents();
            hub.RebuildActive();
        }

        #region Managed Component Settings

        private static bool HasManagedProperties(VectorOutputMode mode)
        {
            switch (mode)
            {
                case VectorOutputMode.Renderer:
                case VectorOutputMode.SpriteRenderer:
                case VectorOutputMode.Graphic:
                case VectorOutputMode.RawImage:
                case VectorOutputMode.Line:
                case VectorOutputMode.SpriteMask:
                case VectorOutputMode.Particle:
                    return true;
                default:
                    return false;
            }
        }

        private void DrawManagedComponentSettings(VectorShapeHub hub)
        {
            if (!HasManagedProperties(hub.OutputMode)) return;

            var managed = hub.ActiveOutput;
            if (managed == null) return;

            if (_cachedManagedComp != managed || _managedSO == null)
            {
                _managedSO = new SerializedObject(managed);
                _cachedManagedComp = managed;
            }

            _managedSO.Update();
            bool changed = false;

            switch (hub.OutputMode)
            {
                case VectorOutputMode.Renderer:
                    changed |= DrawProp(_managedSO, "color", "Color");
                    changed |= DrawProp(_managedSO, "strokeWidth", "Stroke Width");
                    break;

                case VectorOutputMode.SpriteRenderer:
                    changed |= DrawProp(_managedSO, "color", "Color");
                    break;

                case VectorOutputMode.Graphic:
                    changed |= DrawProp(_managedSO, "m_Color", "Color");
                    changed |= DrawProp(_managedSO, "m_RaycastTarget", "Raycast Target");
                    changed |= DrawProp(_managedSO, "m_Maskable", "Maskable");
                    break;

                case VectorOutputMode.RawImage:
                    changed |= DrawProp(_managedSO, "textureResolution", "Texture Resolution");
                    changed |= DrawProp(_managedSO, "shapeColor", "Shape Color");
                    break;

                case VectorOutputMode.Line:
                    // Color / Gradient toggle
                    changed |= DrawProp(_managedSO, "useGradient", "Use Gradient");
                    var useGradientProp = _managedSO.FindProperty("useGradient");
                    if (useGradientProp != null && useGradientProp.boolValue)
                    {
                        changed |= DrawProp(_managedSO, "gradientAnimatable", "Animatable (2-Color)");
                        var gAnimProp = _managedSO.FindProperty("gradientAnimatable");
                        if (gAnimProp != null && gAnimProp.boolValue)
                        {
                            // Gradient objects can't be keyframed in the Animation window — this mode drives
                            // the gradient from two plain (keyframeable) Colors instead.
                            EditorGUI.indentLevel++;
                            changed |= DrawProp(_managedSO, "gradientColorA", "Start Color");
                            changed |= DrawProp(_managedSO, "gradientColorB", "End Color");
                            EditorGUI.indentLevel--;
                        }
                        else
                        {
                            changed |= DrawProp(_managedSO, "colorGradient", "Gradient");
                        }
                        EditorGUI.indentLevel++;
                        changed |= DrawProp(_managedSO, "gradientLoop", "Loop Gradient");
                        EditorGUI.indentLevel--;
                    }
                    else
                    {
                        changed |= DrawProp(_managedSO, "color", "Color");
                    }

                    changed |= DrawProp(_managedSO, "lineWidth", "Line Width");

                    changed |= DrawProp(_managedSO, "tube3D", "3D Tube");
                    var tube3DProp = _managedSO.FindProperty("tube3D");
                    bool tubeOn = tube3DProp != null && tube3DProp.boolValue;
                    if (tubeOn)
                    {
                        EditorGUI.indentLevel++;
                        changed |= DrawProp(_managedSO, "tubeSides", "Sides");
                        EditorGUI.indentLevel--;
                    }
                    else
                    {
                        // Same treatment as Ground Glow and Wave: the setting has no valid OFF value while
                        // the shape is draped on a prop, so it is not offered there.
                        var fcLc = _managedSO.FindProperty("lineConform");
                        var fcTgt = _managedSO.FindProperty("lineConformTarget");
                        var fcDir = _managedSO.FindProperty("conformDirection");
                        bool drapingProp = fcLc != null && fcLc.boolValue
                                        && fcTgt != null && fcTgt.objectReferenceValue != null
                                        && fcDir != null && fcDir.enumValueIndex == 1;
                        if (drapingProp)
                            EditorGUILayout.HelpBox(
                                "Face Camera is forced on while Direction is Shape Forward — a flat ribbon " +
                                "cannot follow a curved surface.", MessageType.Info);
                        else
                            changed |= DrawProp(_managedSO, "faceCamera", "Face Camera");
                    }

                    // FILL APPEARS EXACTLY ONCE.  When the line is draped on a surface the whole group is
                    // drawn inside Conform To Surface, next to the settings that shape it; otherwise it is
                    // drawn here.  Same rows either way — DrawFillGroup is the single definition — so there
                    // is never a second copy to keep in sync or to wonder which one is live.
                    if (!FillBelongsUnderConform()) changed |= DrawFillGroup(false);
                    // Bake Mesh For Particles — works WITH 3D Tube too: the swept tube mesh is itself the
                    // emission source (the hub copies it for the Particle System), so no separate bake is needed.
                    changed |= DrawProp(_managedSO, "bakeMeshForParticles", "Bake Mesh For Particles");
                    {
                        var bakeProp = _managedSO.FindProperty("bakeMeshForParticles");
                        if (bakeProp != null && bakeProp.boolValue)
                        {
                            if (tubeOn)
                                EditorGUILayout.HelpBox(
                                    "3D Tube is on — the Particle System emits from the tube mesh directly.",
                                    MessageType.Info);
                            if (hub.IsSvgLayerChild)
                            {
                                EditorGUILayout.HelpBox(
                                    "Assign the Particle System on the Vector Shape (the layer host, above the layers). " +
                                    "It emits from EVERY layer that has Bake Mesh For Particles checked — all combined into " +
                                    "one. Set its Shape ▸ Type = Edge/Vertex.",
                                    MessageType.Info);
                            }
                            else
                            {
                                EditorGUI.indentLevel++;
                                if (DrawProp(serializedObject, "svgParticleSystem", "Particle System"))
                                {
                                    serializedObject.ApplyModifiedProperties();
                                    hub.RebuildSvgParticles();
                                }
                                EditorGUI.indentLevel--;
                                EditorGUILayout.HelpBox(
                                    "Drag your Particle System into the slot above (or put one on this GameObject). While " +
                                    "checked it auto-emits from this shape — leave the PS's own Shape ▸ Mesh empty. Set its " +
                                    "Shape ▸ Type = Edge/Vertex.\n\n" +
                                    "Assign the SAME Particle System to several different shapes and it emits from ALL of " +
                                    "them combined — each from its own world position.",
                                    MessageType.Info);
                            }
                        }
                    }

                    // ── Dash (collapsible) ──
                    EditorGUILayout.Space(2);
                    if (SectionFoldout("dash", "Dash"))
                    {
                        changed |= DrawProp(_managedSO, "dashEnabled", "Dashed Line");
                        var dashEnabledProp = _managedSO.FindProperty("dashEnabled");
                        if (dashEnabledProp != null && dashEnabledProp.boolValue)
                        {
                            EditorGUI.indentLevel++;
                            changed |= DrawProp(_managedSO, "dashLength",  "Dash Length");
                            changed |= DrawProp(_managedSO, "dashGap",     "Gap Length");
                            changed |= DrawProp(_managedSO, "dashDensity", "Density");

                            // TWO CONTROLS THAT ONLY WORK IN SOME MODES.  Both used to draw as normal fields
                            // and silently do nothing outside them — the same trap as "Round This Corner",
                            // where a live-looking control that is not wired to anything reads as a broken
                            // feature.  Greyed with the reason attached, rather than hidden, so it is clear
                            // the setting exists and what turns it on.
                            var dashLine = hub.ActiveOutput as VectorShapeLine;
                            bool dashTube = dashLine != null && dashLine.Tube3D;
                            bool dashGlow = dashLine != null && dashLine.GlowEnabled;

                            // Soft Caps lives in VectorGlow.shader only; VectorDash.shader has no
                            // _DashSoftCap, and on a tube the shader's dash clip (which contains the cap
                            // fade) is switched off because the capsules are real geometry.
                            using (new EditorGUI.DisabledScope(dashLine != null && (!dashGlow || dashTube)))
                                changed |= DrawProp(_managedSO, "dashSoftCap", "Soft Caps");

                            // Flow scrolls a shader uniform. A 3D tube's dashes are baked capsule geometry,
                            // so there is no uniform to scroll and they cannot march.
                            using (new EditorGUI.DisabledScope(dashTube))
                                changed |= DrawProp(_managedSO, "dashScrollSpeed", "Flow Speed");

                            if (dashTube)
                                EditorGUILayout.HelpBox(
                                    "With 3D Tube on, each dash is a real capped capsule rather than a "
                                    + "shader cut, so Flow and Soft Caps do not apply — the caps are already "
                                    + "round geometry. Turn 3D Tube off for a flowing dashed line.",
                                    MessageType.Info);
                            else if (!dashGlow && dashLine != null)
                                EditorGUILayout.HelpBox(
                                    "Soft Caps fades each dash's ends and is part of the glow shader — "
                                    + "turn Glow on to use it. Dashes stay square-ended without it.",
                                    MessageType.Info);
                            EditorGUI.indentLevel--;
                        }
                    }

                    // ── Conform To Surface (collapsible) ──
                    EditorGUILayout.Space(2);
                    if (SectionFoldout("conform", "Conform To Surface"))
                    {
                        changed |= DrawProp(_managedSO, "lineConform", "Conform To Surface");
                        var lcProp = _managedSO.FindProperty("lineConform");
                        if (lcProp != null && lcProp.boolValue)
                        {
                            EditorGUI.indentLevel++;
                            changed |= DrawProp(_managedSO, "lineConformTarget",  "Conform Target");
                            changed |= DrawProp(_managedSO, "conformDirection",   "Direction");

                            // The fill lives here while the shape is draped — see DrawFillGroup.
                            if (FillBelongsUnderConform()) changed |= DrawFillGroup(true);

                            changed |= DrawProp(_managedSO, "conformDetail",      "Detail");
                            changed |= DrawProp(_managedSO, "conformCornerRounding", "Corner Rounding");
                            // A slider that cannot move the geometry should say so rather than look broken.
                            if (hub.ActiveOutput is VectorShapeLine crLine &&
                                crLine._cornerSpanMax > crLine._cornerSpanMin &&
                                crLine._cornerSpanMax < crLine._cornerSpanMin * 1.5f)
                                EditorGUILayout.HelpBox(
                                    $"Little room here — the radius can only reach {crLine._cornerSpanMin:F3} to " +
                                    $"{crLine._cornerSpanMax:F3}. The minimum is set by Line Width (a thick ribbon " +
                                    "cannot turn tightly) and the maximum by the shortest segment. Thinner Line " +
                                    "Width or fewer/longer segments widen it.",
                                    MessageType.Info);
                            // "Debug Log" and "Log Conform Diagnostics" used to sit here.  They are developer
                            // instrumentation for the conform/fill work — [VSConform] dumps of triangle
                            // stretch, rim lookup misses and fillet radii — and mean nothing to someone using
                            // the tool, so they no longer take up space in a shipping inspector.
                            //
                            // The ~12 log sites they gate are KEPT, unlike the ribbon trace removed alongside
                            // them, and the difference is what each one costs when switched off: the ribbon
                            // trace measured every point on every rebuild before deciding not to print, while
                            // these sit behind `if (conformDebugLog)` and cost nothing.  Conform is the most
                            // intricate subsystem here; throwing away its instrumentation to save an `if`
                            // would be a bad trade.  Switch it on via the Inspector's Debug mode (the field is
                            // serialised) or `line.ConformDebugLog = true` from a script.
                            var tgtProp = _managedSO.FindProperty("lineConformTarget");
                            bool hasTarget = tgtProp != null && tgtProp.objectReferenceValue != null;
                            changed |= DrawProp(_managedSO, "lineConformLift",    "Surface Lift");
                            changed |= DrawProp(_managedSO, "lineConformRayUp",   "Ray Up");
                            changed |= DrawProp(_managedSO, "lineConformRayDown", "Ray Down");
                            EditorGUI.indentLevel--;
                            if (!hasTarget)
                                EditorGUILayout.HelpBox(
                                    "Assign a Conform Target (any mesh or terrain with a collider). Conform To Surface " +
                                    "drapes ONLY onto that Target — with no Target it does nothing.",
                                    MessageType.Info);
                        }
                    }

                    // ── Path (collapsible) — navigation/movement path line ──
                    // RULE: an imported SVG shape is static art, so Path + Wave are disabled for it.
                    bool svgImported = hub.SvgImported;
                    EditorGUILayout.Space(2);
                    if (SectionFoldout("path", "Path (navigation line)"))
                    {
                        if (svgImported)
                            EditorGUILayout.HelpBox("Path is disabled for an imported SVG shape (it's static art, not a navigation line).", MessageType.Info);
                        using (new EditorGUI.DisabledScope(svgImported))
                        {
                        if (GUILayout.Button("Configure As Path", GUILayout.Height(24)))
                        {
                            var lineComp = hub.ActiveOutput as VectorShapeLine;
                            if (lineComp != null)
                            {
                                Undo.RegisterFullObjectHierarchyUndo(lineComp.gameObject, "Configure As Path");
                                lineComp.ConfigureAsPath();
                                changed = true;
                            }
                        }

                        // Trajectory Arc + Show Markers are PATH controls — keep them DISABLED until the
                        // shape is actually configured as a path.  Read straight off the live component so
                        // pressing "Configure As Path" unlocks them the same frame, and the state is correct
                        // the moment the component initializes / a scene loads (the flag is serialized).
                        var pathLine = hub.ActiveOutput as VectorShapeLine;
                        bool isPath = pathLine != null && pathLine.PathConfigured;
                        using (new EditorGUI.DisabledScope(!isPath))
                        {
                        // ── Projectile Trajectory (throw / lob arc) ──
                        EditorGUILayout.Space(2);
                        changed |= DrawProp(_managedSO, "pathTrajectory", "Trajectory Arc");
                        var trajProp = _managedSO.FindProperty("pathTrajectory");
                        if (trajProp != null && trajProp.boolValue)
                        {
                            EditorGUI.indentLevel++;
                            changed |= DrawProp(_managedSO, "trajectoryTarget", "Target (Transform)");
                            var tgtT = _managedSO.FindProperty("trajectoryTarget");
                            if (tgtT != null && tgtT.objectReferenceValue == null)
                                changed |= DrawProp(_managedSO, "trajectoryTargetLocal", "Target Offset (local)");
                            changed |= DrawProp(_managedSO, "trajectoryArcHeight",  "Arc Height");
                            changed |= DrawProp(_managedSO, "trajectoryResolution", "Resolution");
                            changed |= DrawProp(_managedSO, "trajectoryGroundLand", "Land On Ground");
                            EditorGUI.indentLevel--;
                        }

                        changed |= DrawProp(_managedSO, "markersEnabled", "Show Markers");
                        var mkProp = _managedSO.FindProperty("markersEnabled");
                        if (mkProp != null && mkProp.boolValue)
                        {
                            EditorGUI.indentLevel++;
                            changed |= DrawProp(_managedSO, "markersInherit", "Inherit Color");
                            var mkInherit = _managedSO.FindProperty("markersInherit");
                            if (mkInherit != null && !mkInherit.boolValue)
                                changed |= DrawProp(_managedSO, "markersColor", "Marker Color");
                            changed |= DrawProp(_managedSO, "markersSize",         "Marker Size");
                            changed |= DrawProp(_managedSO, "markersLift",         "Marker Lift");
                            changed |= DrawProp(_managedSO, "markersEndpointDots", "Endpoint Dots");
                            EditorGUI.indentLevel--;
                        }
                        }   // end path-controls DisabledScope (Trajectory Arc + Show Markers)
                        }   // end Path DisabledScope
                    }

                    // ── Glow (collapsible) ──
                    var glowEnabledProp = _managedSO.FindProperty("glowEnabled");
                    EditorGUILayout.Space(2);
                    if (SectionFoldout("glow", "Glow"))
                    {
                        // 3D Tube always renders through the glow material, so glow is FORCED on for it.
                        // Show the toggle CHECKED + disabled in that case (the raw glowEnabled field can be
                        // off, which is why it looked unchecked-yet-glowing); the real field shows otherwise.
                        if (tubeOn)
                        {
                            using (new EditorGUI.DisabledScope(true))
                                EditorGUILayout.Toggle("Enable Glow (on for Tube)", true);
                        }
                        else
                        {
                            changed |= DrawProp(_managedSO, "glowEnabled", "Enable Glow");
                        }
                        if (tubeOn || (glowEnabledProp != null && glowEnabledProp.boolValue))
                        {
                            EditorGUI.indentLevel++;
                            changed |= DrawProp(_managedSO, "glowBlend",     "Blend Mode");
                            changed |= DrawProp(_managedSO, "glowIntensity", "Intensity");
                            changed |= DrawProp(_managedSO, "glowFalloff",   "Edge Softness");
                            changed |= DrawProp(_managedSO, "glowCoreBoost", "White-Hot Core");
                            changed |= DrawProp(_managedSO, "glowHalo", "Outer Halo");
                            var haloProp = _managedSO.FindProperty("glowHalo");
                            if (haloProp != null && haloProp.floatValue > 0f)
                                changed |= DrawProp(_managedSO, "glowHaloWidth", "Halo Spread");

                            // One-click Bloom.  The in-shader glow only spreads across the SURFACE; bloom spreads in SCREEN
                            // space, which is what puts light in the air around the silhouette.  Setting it up by hand touches
                            // five places and missing any one reads as "bloom does nothing" — HDR most of all.
                            if (VectorBloomSetup.Available)
                            {
                                // Once the Volume with its Bloom override is on this object the button has
                                // nothing left to do, so it greys out rather than staying live and reporting
                                // "reused what already exists" — a button that does nothing is worse than no
                                // button. Delete the Volume component and it comes straight back.
                                bool bloomDone = VectorBloomSetup.AlreadySetUp(hub != null ? hub.gameObject : null);
                                using (new EditorGUI.DisabledScope(bloomDone))
                                if (GUILayout.Button(new GUIContent("Set Up Bloom (Volume + HDR)",
                                        bloomDone
                                            ? "Already set up. Remove the Volume component from this object to run it again."
                                            : "Creates a Global Volume with a Bloom override, enables Post Processing on the camera and turns on HDR. Undoable.")))
                                {
                                    // DEFERRED, not run inline.  The setup ADDS a Volume component, and
                                    // changing the GameObject's component list mid-IMGUI makes Unity rebuild
                                    // the inspector — which disposes _managedSO while the rest of this pass is
                                    // still reading SerializedProperties from it ("SerializedObject of
                                    // SerializedProperty has been Disposed", thrown further down at the first
                                    // .boolValue after the button).  delayCall runs it once the pass is over.
                                    var bloomHost = hub != null ? hub.gameObject : null;
                                    EditorApplication.delayCall += () =>
                                    {
                                        if (bloomHost == null) return;
                                        string report = VectorBloomSetup.Run(bloomHost, 0.9f, 1.5f, 0.7f);
                                        Debug.Log("[Dudy Vector] Bloom setup:\n" + report);
                                        EditorUtility.DisplayDialog("Bloom Setup", report, "OK");
                                    };
                                }
                            }
                            EditorGUI.indentLevel--;
                        }
                    }

                    // Ground Glow + Cast Light follow the glow (greyed when glow is off).
                    bool glowActive = tubeOn || (glowEnabledProp != null && glowEnabledProp.boolValue);

                    // ── Ground Glow (collapsible) ──
                    EditorGUILayout.Space(2);
                    // RULE: Trajectory Arc flies through the air, so the floor spill is force-disabled while it's on.
                    bool ggTrajectoryOn = (_managedSO.FindProperty("pathTrajectory")?.boolValue) ?? false;
                    // Shape Forward conform = draped on a PROP, where a floor spill has nothing to sit on.
                    bool ggOnProp       = ((_managedSO.FindProperty("lineConform")?.boolValue) ?? false)
                                       && ((_managedSO.FindProperty("conformDirection")?.enumValueIndex) ?? 0) == 1;
                    // A WAVE and the band fight for the same axis — the wave displaces perpendicular to
                    // the path in XY, which is exactly where the band spreads its width. Asked from the
                    // component rather than rebuilt from serialized props: WaveActive() also accounts for
                    // the wave's OWN suppression rules (a conform target, a compound-SVG layer), and
                    // hand-copying that condition is what broke it in the first place.
                    var ggWaveLine      = hub.ActiveOutput as VectorShapeLine;
                    bool ggWaveOn       = ggWaveLine != null && ggWaveLine.WaveActive();
                    bool ggAvailable    = glowActive && !ggTrajectoryOn && !ggOnProp && !ggWaveOn;
                    // The outline crossing itself is the #1 cause of a bright streak in the fill. Say so HERE,
                    // where the user is looking, instead of only in a log they have (rightly) turned off.
                    {
                        var cuspLine = (target as Component) != null
                            ? (target as Component).GetComponentInChildren<VectorShapeLine>() : null;
                        if (cuspLine != null && cuspLine.OutlineCuspCount > 0)
                            EditorGUILayout.HelpBox(
                                "The outline doubles back on itself in " + cuspLine.OutlineCuspCount +
                                " place(s) (near point " + cuspLine.OutlineCuspWorstIndex + ").\n" +
                                "That is almost always a tangent handle longer than its segment. The fill follows the " +
                                "outline, so it will draw a bright crossing streak until that handle is shortened — " +
                                "the fill itself is not at fault.",
                                MessageType.Warning);
                    }

                    if (SectionFoldout("groundglow", "Ground Glow"))
                    {
                        if (!glowActive)
                            EditorGUILayout.HelpBox("Ground Glow follows the Glow — enable Glow (or 3D Tube) to use it.", MessageType.Info);
                        else if (ggTrajectoryOn)
                            EditorGUILayout.HelpBox("Off while Trajectory Arc is on — the arc flies through the air.", MessageType.Info);
                        else if (ggOnProp)
                            EditorGUILayout.HelpBox("Off while Direction is Shape Forward — the spill would land on the floor, not the prop.", MessageType.Info);
                        else if (ggWaveOn)
                            EditorGUILayout.HelpBox("Off while Wave is displacing the line — the wave pushes the "
                                + "path sideways in the same plane the band spreads, so the band gets squeezed to a "
                                + "sliver against its own turn radius. Turn Wave off to use the floor spill.", MessageType.Info);
                        using (new EditorGUI.DisabledScope(!ggAvailable))
                        {
                            changed |= DrawProp(_managedSO, "groundGlowEnabled", "Floor Light Spill");
                            var ggProp = _managedSO.FindProperty("groundGlowEnabled");
                            if (ggProp != null && ggProp.boolValue)
                            {
                                EditorGUI.indentLevel++;
                                changed |= DrawProp(_managedSO, "groundGlowInheritColor", "Inherit Color");
                                var ggInherit = _managedSO.FindProperty("groundGlowInheritColor");
                                if (ggInherit != null && !ggInherit.boolValue)
                                    changed |= DrawProp(_managedSO, "groundGlowColor", "Color");
                                changed |= DrawProp(_managedSO, "groundGlowIntensity",  "Intensity");
                                // OPEN path = glow STRIP (width / edge fade / core fill).  CLOSED = radial
                                // disc (inner/outer reach + inner softness only make sense for a ring).
                                bool ggOpenPath = hub.Shape != null && !hub.Shape.IsClosed;
                                if (ggOpenPath)
                                {
                                    changed |= DrawProp(_managedSO, "groundGlowWidth",     "Path Width");
                                    // THE BAND IS CLAMPED TO THE TURN RADIUS, and until now nothing said so.
                                    // A band wider than the curve's turn radius folds over itself into
                                    // streaks, so RebuildGroundGlowStrip caps each vertex at 0.85x the local
                                    // circumradius. A Wave's turn radius is R = lambda^2 / (4*pi^2*A), which
                                    // collapses as amplitude rises or wavelength shrinks — so switching on a
                                    // strong wave throttles the band to a sliver and it reads as "Ground Glow
                                    // stopped working". Report it against the control it contradicts.
                                    var ggLine = hub.ActiveOutput as VectorShapeLine;
                                    if (ggLine != null && ggAvailable && ggLine.GroundGlowWidthRatio < 0.6f)
                                        EditorGUILayout.HelpBox(
                                            $"This band is drawing at about {ggLine.GroundGlowWidthRatio * 100f:F0}% of Path "
                                            + "Width. The width is capped to the path's turn radius so the band cannot fold "
                                            + "over itself on tight bends — a strong Wave is the usual cause. Lower Wave "
                                            + "Amplitude, raise Wavelength, or reduce Path Width.",
                                            MessageType.Info);
                                    changed |= DrawProp(_managedSO, "groundGlowOuterSoft", "Edge Softness");
                                    changed |= DrawProp(_managedSO, "groundGlowInnerFill", "Core Fill");
                                }
                                else
                                {
                                    changed |= DrawProp(_managedSO, "groundGlowInnerReach", "Inner Reach");
                                    changed |= DrawProp(_managedSO, "groundGlowOuterReach", "Outer Reach");
                                    changed |= DrawProp(_managedSO, "groundGlowInnerSoft",  "Inner Softness");
                                    changed |= DrawProp(_managedSO, "groundGlowOuterSoft",  "Outer Softness");
                                    changed |= DrawProp(_managedSO, "groundGlowInnerFill",  "Inner Fill");
                                }
                                changed |= DrawProp(_managedSO, "groundGlowHeight",     "Surface Offset");
                                changed |= DrawProp(_managedSO, "groundGlowSortingOrder", "Sorting Order");
                                changed |= DrawProp(_managedSO, "groundGlowRenderOnTop", "Render On Top");
                                var _rot = _managedSO.FindProperty("groundGlowRenderOnTop");
                                if (_rot != null && !_rot.boolValue)
                                {
                                    EditorGUI.indentLevel++;
                                    changed |= DrawProp(_managedSO, "groundGlowDepthFade", "Occlusion Softness");
                                    EditorGUI.indentLevel--;
                                }
                                EditorGUI.indentLevel--;
                            }
                        }
                    }

                    // ── Cast Light (collapsible) ──
                    EditorGUILayout.Space(2);
                    if (SectionFoldout("castlight", "Cast Light"))
                    {
                        if (!glowActive)
                            EditorGUILayout.HelpBox("Cast Light follows the Glow — enable Glow (or 3D Tube) to use it.", MessageType.Info);
                        using (new EditorGUI.DisabledScope(!glowActive))
                        {
                            changed |= DrawProp(_managedSO, "castLight", "Cast Light");
                            var castLightProp = _managedSO.FindProperty("castLight");
                            if (castLightProp != null && castLightProp.boolValue)
                            {
                                EditorGUI.indentLevel++;
                                changed |= DrawProp(_managedSO, "castLightCount",     "Lights");
                                // THE URP PER-OBJECT LIMIT, said where the count is set.
                                //
                                // Past that limit the Forward path silently drops the extra lights on any
                                // one object, so the spill goes uneven and no amount of tuning Intensity or
                                // Range fixes it — the cause is in the URP asset, not on this component.
                                // It was warned once per domain reload in the console, which is gone as soon
                                // as the log is cleared and easy to miss entirely.
                                var clCountProp = _managedSO.FindProperty("castLightCount");
                                int urpLimit    = VectorShapeLine.GetUrpAdditionalLightLimit();
                                if (clCountProp != null && urpLimit > 0 && clCountProp.intValue > urpLimit)
                                    EditorGUILayout.HelpBox(
                                        $"This places {clCountProp.intValue} lights, but the active URP asset's Additional "
                                        + $"Lights \"Per Object Limit\" is {urpLimit}. In the Forward rendering path only "
                                        + $"{urpLimit} can affect any one object — the rest are dropped and the spill looks "
                                        + "uneven. Switch that renderer to Forward+, raise the limit, or use fewer lights.",
                                        MessageType.Warning);
                                changed |= DrawProp(_managedSO, "castLightNormalize", "Keep Total Energy");
                                changed |= DrawProp(_managedSO, "castLightIntensity", "Intensity (× Glow)");
                                changed |= DrawProp(_managedSO, "castLightFill", "Light The Fill");
                                changed |= DrawProp(_managedSO, "castLightRange",     "Range (0 = auto)");
                                changed |= DrawProp(_managedSO, "castLightHeight",    "Height");
                                changed |= DrawProp(_managedSO, "castLightAxis",      "Height Axis");
                                // A fixed axis pushes EVERY light the same way, which on a shape wrapped around a model throws them
                                // off the surface entirely.  Worth saying out loud — it reads as a broken feature, not a setting.
                                var axProp  = _managedSO.FindProperty("castLightAxis");
                                var lcAx    = _managedSO.FindProperty("lineConform");
                                var cdAx    = _managedSO.FindProperty("conformDirection");
                                if (axProp != null && axProp.enumValueIndex != 0 &&
                                    lcAx != null && lcAx.boolValue && cdAx != null && cdAx.enumValueIndex == 1)
                                    EditorGUILayout.HelpBox(
                                        "Height Axis is a FIXED direction, so every light is offset the same way. On a shape conformed " +
                                        "to a 3D object that lifts them off the surface and the spill looks scattered. Use Surface " +
                                        "Normal to raise each light perpendicular to the surface at its own point.",
                                        MessageType.Warning);
                                EditorGUI.indentLevel--;
                            }
                        }
                    }

                    // ── Wave (collapsible) ──
                    EditorGUILayout.Space(2);
                    // RULE: Wave is mutually exclusive with conforming — a wave pushes points off the
                    // conformed surface — so it's force-disabled while Conform To Surface has a Conform Target.
                    bool waveConformOn = (_managedSO.FindProperty("lineConform")?.boolValue ?? false)
                                         && (_managedSO.FindProperty("lineConformTarget")?.objectReferenceValue != null);
                    bool waveDisabled = svgImported || waveConformOn;
                    if (SectionFoldout("wave", "Wave"))
                    {
                        if (svgImported)
                            EditorGUILayout.HelpBox("Wave is disabled for an imported SVG shape (it's static art).", MessageType.Info);
                        else if (waveConformOn)
                            EditorGUILayout.HelpBox("Off while a Conform Target is set — a wave would push the line off the surface.", MessageType.Info);
                        using (new EditorGUI.DisabledScope(waveDisabled))
                        {
                            changed |= DrawProp(_managedSO, "noiseEnabled", "Enable Wave");
                            var noiseEnabledProp = _managedSO.FindProperty("noiseEnabled");
                            if (noiseEnabledProp != null && noiseEnabledProp.boolValue)
                            {
                                EditorGUI.indentLevel++;
                                changed |= DrawProp(_managedSO, "noiseAmplitude",  "Amplitude (A)");
                                changed |= DrawProp(_managedSO, "noiseWavelength", "Wavelength (λ)");
                                changed |= DrawProp(_managedSO, "noiseWaveSpeed",  "Wave Speed (v)");
                                changed |= DrawProp(_managedSO, "noisePhase",      "Phase (φ)");
                                changed |= DrawProp(_managedSO, "noiseRandom",     "Random");
                                EditorGUILayout.LabelField("Axes (none = perpendicular to path)");
                                EditorGUI.indentLevel++;
                                changed |= DrawProp(_managedSO, "noiseAxisX", "X");
                                changed |= DrawProp(_managedSO, "noiseAxisY", "Y");
                                changed |= DrawProp(_managedSO, "noiseAxisZ", "Z");
                                EditorGUI.indentLevel--;
                                EditorGUI.indentLevel--;
                            }
                        }
                    }
                    break;

                case VectorOutputMode.SpriteMask:
                    changed |= DrawProp(_managedSO, "pixelsPerUnit", "Pixels Per Unit");
                    break;

                case VectorOutputMode.Particle:
                    changed |= DrawProp(_managedSO, "particleAdditive", "Additive Glow");
                    var pAdditive = _managedSO.FindProperty("particleAdditive");
                    if (pAdditive != null && pAdditive.boolValue)
                    {
                        EditorGUI.indentLevel++;
                        changed |= DrawProp(_managedSO, "particleGlowIntensity", "Glow Intensity");
                        EditorGUI.indentLevel--;
                    }
                    break;
            }

            if (changed)
            {
                _managedSO.ApplyModifiedProperties();
                DeferRebuild(hub);
            }
        }

        /// <summary>
        /// True when the fill group should be drawn inside Conform To Surface rather than on its own.
        /// Shape Forward is the mode that drapes onto a prop; in Ground mode there is no surface region to
        /// fill, so it is an ordinary flat fill and belongs with the other flat-shape settings.
        /// </summary>
        // The "Tools ▸ Dudy Vector ▸ Trace Line Rebuild" menu that used to live here is gone with the
        // verbose ribbon trace it drove (VectorShapeLine.Rebuild). What it was written to find — a ribbon
        // sampled finer than it is wide — is fixed and documented at the fix site; the alarm that catches a
        // recurrence stays, and needs no switch because it fires on its own.

        private bool FillBelongsUnderConform()
        {
            var lc = _managedSO?.FindProperty("lineConform");
            var cd = _managedSO?.FindProperty("conformDirection");
            return lc != null && lc.boolValue && cd != null && cd.enumValueIndex == 1;
        }

        /// <summary>
        /// Every fill control, in ONE definition, called from whichever of the two locations is live — so
        /// the fill can never appear twice, and there is no second copy to keep in sync.
        ///
        /// `conformed` adds the rows that only mean something on a surface: the glow gradient is built from
        /// the conformed fill, and Invert Region exists because a closed loop on a CLOSED surface bounds two
        /// regions — a question a flat shape cannot even ask.
        /// </summary>
        private bool DrawFillGroup(bool conformed)
        {
            bool changed = DrawProp(_managedSO, "fillEnabled", "Filled");
            var fillProp = _managedSO.FindProperty("fillEnabled");
            if (fillProp == null || !fillProp.boolValue) return changed;

            EditorGUI.indentLevel++;
            changed |= DrawProp(_managedSO, "fillInheritColor", "Inherit Color");
            var inherit = _managedSO.FindProperty("fillInheritColor");
            if (inherit != null && !inherit.boolValue)
                changed |= DrawProp(_managedSO, "fillColor", "Fill Color");
            changed |= DrawProp(_managedSO, "fillOpacity", "Opacity");

            if (conformed)
            {
                changed |= DrawProp(_managedSO, "fillGlow", "Glow Fill");
                var glow = _managedSO.FindProperty("fillGlow");
                if (glow != null && glow.boolValue)
                {
                    EditorGUI.indentLevel++;
                    changed |= DrawProp(_managedSO, "fillGlowIntensity", "Brightness (x Glow)");
                    EditorGUI.indentLevel--;
                }
                changed |= DrawProp(_managedSO, "fillRegionInvert", "Invert Region");
            }
            EditorGUI.indentLevel--;

            return changed;
        }

        /// <summary>
        /// One short line per property, shown on hover.
        ///
        /// This replaced the help boxes.  Those explained a whole section at once, which meant reading a
        /// paragraph to find the sentence about the one control you were looking at — and they pushed the
        /// controls themselves off screen.  A tooltip answers exactly the question being asked, at the moment
        /// it is asked, and costs no layout.  Keyed by property name so every DrawProp call gets one for free
        /// and no call site has to pass it.
        /// </summary>
        private static readonly Dictionary<string, string> s_tips = new Dictionary<string, string>
        {
            { "color", "Solid colour of the line." },
            { "useGradient", "Colour the line with a gradient along its length instead of one solid colour." },
            { "colorGradient", "Gradient sampled from the start of the line to the end." },
            { "gradientAnimatable", "Simple two-colour gradient with keyframable Start/End, instead of the full gradient asset." },
            { "gradientColorA", "Colour at the start of the line. Keyframable." },
            { "gradientColorB", "Colour at the end of the line. Keyframable." },
            { "gradientLoop", "Run the gradient out and back so the two ends meet without a seam." },
            { "lineWidth", "Thickness of the line in world units. With 3D Tube on this is the tube diameter." },
            { "tube3D", "Sweep the path into a real tube mesh with true thickness, so it never goes edge-on and vanishes." },
            { "tubeSides", "Cross-section segments of the tube. Higher is rounder and heavier." },
            { "faceCamera", "Billboard the ribbon toward the camera. Off lays it flat in the object's plane for a decal look." },
            { "bakeMeshForParticles", "Bake the shape to a mesh a Particle System can emit from." },
            { "fillEnabled", "Fill the shape's interior. Hole-aware, so an SVG letter keeps its counter." },
            { "fillInheritColor", "Fill follows the Color/Gradient above. Off gives the fill its own colour." },
            { "fillColor", "Colour of the fill, independent of the outline. Keyframable as 'fillColor'." },
            { "fillOpacity", "Fades the fill only, not the outline. Keyframable as 'fillOpacity'." },
            { "fillGlow", "Light the fill with the outline's glow, brightest at the rim." },
            { "fillGlowIntensity", "Fill brightness as a multiple of Glow Intensity. A whole area needs far less than a thin line." },
            { "fillRegionInvert", "A closed loop on a surface bounds two regions. Fill the other one." },
            { "glowEnabled", "Additive neon glow around the line." },
            { "glowBlend", "Additive accumulates like neon on dark backgrounds. Alpha-Blended behaves on bright ones." },
            { "glowIntensity", "Glow brightness. Must exceed the Bloom threshold before Bloom picks it up." },
            { "glowFalloff", "How fast the glow fades from the line. Higher is tighter." },
            { "glowCoreBoost", "Extra brightness in the very centre, for a white-hot filament." },
            { "glowHalo", "Second wider lobe of glow that bleeds well past the core." },
            { "glowHaloWidth", "Spread of the outer halo." },
            { "groundGlowEnabled", "Spill light onto the floor beneath the line, like a real light source." },
            { "groundGlowInheritColor", "Floor spill follows the line's colour." },
            { "groundGlowColor", "Colour of the floor spill." },
            { "groundGlowIntensity", "Brightness of the floor spill." },
            { "groundGlowWidth", "How far the spill reaches from the line." },
            { "groundGlowHeight", "Height above the floor the spill is projected from." },
            { "groundGlowInnerFill", "Brightness in the middle of the spill. 0 lights only the edge." },
            { "groundGlowInnerReach", "How far the spill reaches inward." },
            { "groundGlowInnerSoft", "Falloff of the inward spill. Lower is wider and softer." },
            { "groundGlowOuterReach", "How far the spill reaches outward." },
            { "groundGlowOuterSoft", "Falloff of the outward spill. Lower is wider and softer." },
            { "groundGlowDepthFade", "Fades the spill where geometry occludes it, so it doesn't cut a hard edge." },
            { "groundGlowRenderOnTop", "Draw the spill over the floor regardless of depth, so uneven ground can't bury it." },
            { "groundGlowSortingOrder", "Draw order against other transparent surfaces." },
            { "castLight", "Place real point lights along the line so it lights nearby geometry." },
            { "castLightFill", "Also light the filled area, not just the outline." },
            { "castLightIntensity", "Light brightness as a multiple of Glow Intensity." },
            { "castLightCount", "Exactly how many real-time point lights are placed evenly along the line (1-64). Each one is a per-object shading pass, so keep it low on mobile; high counts need the Forward+ rendering path or URP silently drops the extras." },
            { "castLightRange", "Reach of each light." },
            { "castLightHeight", "Offset of the lights above the line, along Height Axis. Negative values are treated as 0 — the lights never sink below the line." },
            { "castLightAxis", "Direction the lights are offset along. Surface Normal needs Conform To Surface — without it there is no surface to read a normal from and it behaves as World Up." },
            { "castLightNormalize", "Keep total brightness constant as the light count changes." },
            { "dashEnabled", "Break the line into dashes." },
            { "dashLength", "Dash portion of the dash+gap cycle. This is a RATIO against Gap Length, not a world length — 2/1 and 0.2/0.1 give the same pattern. Use Density for how big the dashes are." },
            { "dashGap", "Gap portion of the dash+gap cycle. A RATIO against Dash Length, not a world length." },
            { "dashDensity", "How many dash cycles fit along the WHOLE shape, not per unit length — so the same value gives bigger dashes on a bigger shape. This is the control for dash size." },
            { "dashScrollSpeed", "Scroll the dashes along the line. 0 holds them still. No effect with 3D Tube on (those dashes are real geometry, not a shader cut)." },
            { "dashSoftCap", "Fade each dash's ends instead of cutting them square. Part of the glow shader, so it needs Glow on; a 3D tube's dashes are already round-capped geometry." },
            { "lineConform", "Drape the line onto a target surface: terrain, a prop, a character, any mesh with a collider." },
            { "lineConformTarget", "The surface to drape onto. Clearing this stops conforming." },
            { "conformDirection", "Ground drapes downward onto a floor. Shape Forward wraps the shape onto a prop." },
            { "conformDetail", "Sampling spacing along the line in world units. Smaller follows the surface more closely." },
            { "conformCornerRounding", "Round sharp corners into a real arc before draping." },
            { "conformDebugLog", "Print per-point conform diagnostics to the Console." },
            { "lineConformLift", "How far the line is held off the surface, to stop it z-fighting or sinking." },
            { "lineConformRayUp", "How far above the shape to start each drape ray." },
            { "lineConformRayDown", "How far the drape ray searches for the surface." },
            { "markersEnabled", "Show waypoint markers at each point." },
            { "markersInherit", "Markers follow the line's colour." },
            { "markersColor", "Colour of the markers." },
            { "markersSize", "Size of the markers." },
            { "markersLift", "How far markers sit off the surface." },
            { "markersEndpointDots", "Extra dots at the first and last point." },
            { "pathTrajectory", "Arc the path through the air toward a target, like a thrown object." },
            { "trajectoryTarget", "Transform the arc lands on." },
            { "trajectoryTargetLocal", "Landing offset in local space when no Transform is set." },
            { "trajectoryArcHeight", "Peak height of the arc." },
            { "trajectoryResolution", "Segments along the arc. Higher is smoother." },
            { "trajectoryGroundLand", "Drop the landing point onto the ground below the target." },
            { "noiseEnabled", "Displace the line with a travelling wave." },
            { "noiseAmplitude", "How far the wave pushes the line." },
            { "noiseWavelength", "Distance between wave crests." },
            { "noiseWaveSpeed", "How fast the wave travels along the line." },
            { "noisePhase", "Offset into the wave. Keyframe this to animate by hand." },
            { "noiseRandom", "Break up the wave with noise instead of a clean sine." },
            { "noiseAxisX", "Let the wave displace along X." },
            { "noiseAxisY", "Let the wave displace along Y." },
            { "noiseAxisZ", "Let the wave displace along Z." },
            { "particleAdditive", "Render the particles additively for a glowing look." },
            { "particleGlowIntensity", "Particle glow brightness." },
            { "shapeColor", "Colour of the generated shape." },
            { "strokeWidth", "Outline thickness of the generated shape." },
            { "pixelsPerUnit", "Sprite pixels per world unit. Higher is sharper and heavier." },
            { "textureResolution", "Resolution of the baked texture." },
            { "m_Color", "Tint applied to the graphic." },
            { "m_Maskable", "Let a UI Mask clip this graphic." },
            { "m_RaycastTarget", "Let this graphic receive UI raycasts (clicks)." },
        };

        private static bool DrawProp(SerializedObject so, string propName, string label)
        {
            var prop = so.FindProperty(propName);
            if (prop == null) return false;

            s_tips.TryGetValue(propName, out string tip);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(prop, new GUIContent(label, tip));
            return EditorGUI.EndChangeCheck();
        }

        private static GUIStyle s_sectionFoldStyle;
        // Collapsible bold section header whose expanded state persists (per category) via
        // EditorPrefs.  Returns true when the section is expanded (draw its contents).
        private static bool SectionFoldout(string key, string label)
        {
            if (s_sectionFoldStyle == null)
                s_sectionFoldStyle = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            string prefKey = "Dudy.VS.fold." + key;
            bool state = EditorPrefs.GetBool(prefKey, true);
            bool ns = EditorGUILayout.Foldout(state, label, true, s_sectionFoldStyle);
            if (ns != state) EditorPrefs.SetBool(prefKey, ns);
            return ns;
        }

        #endregion

        #region Helpers

        private static void DrawParticleSystemPauseButton()
        {
            // Check if any PSes exist in the scene (excluding ones managed by VectorShapeParticle,
            // which are stopped automatically in edit mode).
#if UNITY_2022_2_OR_NEWER
            var allPS = FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None);
#else
            var allPS = FindObjectsOfType<ParticleSystem>();
#endif
            bool hasExternalPS = false;
            foreach (var ps in allPS)
            {
                if (ps.GetComponent<VectorShapeParticle>() == null)
                { hasExternalPS = true; break; }
            }
            if (!hasExternalPS) return;

            EditorGUILayout.Space(2);
            Color prev = GUI.backgroundColor;

            if (s_psArePaused)
            {
                GUI.backgroundColor = new Color(0.4f, 1f, 0.5f);
                if (GUILayout.Button("▶ Resume Particle Previews"))
                    ResumeSceneParticleSystems();
            }
            else
            {
                GUI.backgroundColor = new Color(1f, 0.85f, 0.4f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("⏸ Pause Particle Previews (stops warnings)"))
                        PauseSceneParticleSystems();
                }
            }

            GUI.backgroundColor = prev;
            EditorGUILayout.Space(2);
        }

        private static void PauseSceneParticleSystems()
        {
            s_pausedParticleSystems.Clear();
#if UNITY_2022_2_OR_NEWER
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
#else
            foreach (var ps in FindObjectsOfType<ParticleSystem>())
#endif
            {
                if (ps.GetComponent<VectorShapeParticle>() != null) continue;
                if (ps.isPlaying || ps.isEmitting)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    s_pausedParticleSystems.Add(ps);
                }
            }
            s_psArePaused = true;
        }

        private static void ResumeSceneParticleSystems()
        {
            foreach (var ps in s_pausedParticleSystems)
            {
                if (ps != null) ps.Play();
            }
            s_pausedParticleSystems.Clear();
            s_psArePaused = false;
        }

        private static void EnsureGizmosVisible()
        {
            foreach (SceneView sv in SceneView.sceneViews)
            {
                if (!sv.drawGizmos)
                    sv.drawGizmos = true;
            }
        }

        private static bool IsGraphicMode(VectorShapeHub hub)
        {
            return hub.OutputMode == VectorOutputMode.Graphic;
        }

        private static void DeferRebuild(VectorShapeHub hub)
        {
            // Only a CONFORMING line is throttled — that is the expensive case (a raycast per sample).
            // Everything else keeps the original immediate path.
            bool throttle = hub != null && hub.ActiveOutput is VectorShapeLine l && l.LineConform;
            VectorShapeEditorUtility.DeferRebuildThrottled(hub, throttle, () => hub.RebuildActive());
        }

        private static void UpdateSelectionWire(VectorShapeHub hub)
        {
            if (hub == null) return;
            var renderer = hub.GetComponent<Renderer>();
            if (renderer == null) return;

            EditorUtility.SetSelectedRenderState(renderer,
                s_editMode
                    ? EditorSelectedRenderState.Hidden
                    : EditorSelectedRenderState.Highlight);
        }

        private static void SuppressSelectionWire(Component comp)
        {
            foreach (var r in comp.GetComponentsInChildren<Renderer>())
                EditorUtility.SetSelectedRenderState(r, EditorSelectedRenderState.Hidden);
        }

        private static void SyncAnimatableFromShape(GameObject go)
        {
            var animatable = go.GetComponent<VectorShapeAnimatable>();
            if (animatable == null) return;
            Undo.RecordObject(animatable, "Sync Animatable Points");
            animatable.SyncFromShape();
            EditorUtility.SetDirty(animatable);
        }

        private static void ForceGraphicRectSize(VectorShapeHub hub, float w, float h)
        {
            var rt = hub.GetComponent<RectTransform>();
            if (rt == null) return;
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);

            EditorApplication.delayCall += () =>
            {
                if (hub == null) return;
                var rtDelay = hub.GetComponent<RectTransform>();
                if (rtDelay != null && (rtDelay.rect.width < 2f || rtDelay.rect.height < 2f))
                {
                    rtDelay.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, w);
                    rtDelay.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
                }
            };
        }

        private void ResetShapeAndTransform(VectorShapeHub hub)
        {
            // A hidden SVG LAYER is edited through its own embedded editor, but Reset must clear the WHOLE
            // imported SVG — so redirect a layer's reset to its parent HOST.  The host's ClearSvgLayers()
            // then destroys every layer (including the one being inspected), so abort this GUI pass cleanly.
            if (hub.IsSvgLayerChild && hub.transform.parent != null)
            {
                var host = hub.transform.parent.GetComponent<VectorShapeHub>();
                if (host != null)
                {
                    ResetShapeAndTransform(host);
                    GUIUtility.ExitGUI();   // the inspected layer was just destroyed — stop drawing it
                    return;
                }
            }

            int undoGroup = Undo.GetCurrentGroup();
            Transform t = hub.transform;

            Undo.RecordObject(t, "Reset Shape & Transform");
            Undo.RecordObject(hub.Shape, "Reset Shape & Transform");
            Undo.RecordObject(hub, "Reset Shape & Transform");
            hub.SvgImported = false;   // a reset shape is no longer SVG art → Path/Wave usable again

            // FULL re-initialise — make Reset look EXACTLY like a freshly added Vector Shape, not whatever
            // "Configure As Path" / glow / markers / etc. last left behind:
            //  • every appearance field on the output component returns to its as-created default,
            //  • colour back to white (persistentColor survives mode switches, so reset it too),
            //  • drop any Particle System this shape was driving.
            // Use the TARGET hub's own SerializedObject (not this editor's) so a redirected host reset works.
            var so = new SerializedObject(hub);
            var pcProp = so.FindProperty("persistentColor");
            if (pcProp != null) pcProp.colorValue = Color.white;
            var psProp = so.FindProperty("svgParticleSystem");
            if (psProp != null) psProp.objectReferenceValue = null;
            so.ApplyModifiedProperties();

            // Drop any imported SVG so a reset is a plain default shape, not the SVG:
            //  • ClearSvgLayers destroys hidden host layers AND restores this hub's own output,
            //  • forget the remembered source (no stale Reload), and
            //  • clear a compound-path's extra sub-paths from the line (SetSvgExtraContours(null,null) = clear).
            hub.ClearSvgLayers();
            hub.SvgSource = null;
            (hub.ActiveOutput as VectorShapeLine)?.SetSvgExtraContours(null, null);

            ResetOutputToDefaults(hub);
            hub.Shape.SetClosed(true);   // a default shape is CLOSED — undo the open "path" state (Configure
                                         // As Path set it open; isClosed lives on the shape, not the output)

            if (IsGraphicMode(hub))
            {
                var graphic = hub.ActiveOutput as VectorShapeGraphic;
                if (graphic != null)
                {
                    RectTransform rt = graphic.rectTransform;
                    Undo.RecordObject(rt, "Reset Shape & Transform");

                    rt.anchoredPosition = Vector2.zero;
                    rt.localRotation = Quaternion.identity;
                    rt.localScale = Vector3.one;
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 100f);
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 100f);

                    hub.Shape.SetPoints(ShapePresets.CreateRectangle(100f, 100f));

                    s_prevBoundsCenter = Vector2.zero;
                    graphic.BoundsOffset = Vector2.zero;
                    graphic.SetVerticesDirty();
                }
            }
            else
            {
                var rt = hub.GetComponent<RectTransform>();
                if (rt != null)
                {
                    // Object is inside a Canvas — reset as a UI element.
                    bool isUI = hub.OutputMode == VectorOutputMode.RawImage;
                    float size = isUI ? 100f : 1f;
                    Undo.RecordObject(rt, "Reset Shape & Transform");
                    rt.anchoredPosition = Vector2.zero;
                    rt.localRotation = Quaternion.identity;
                    rt.localScale = Vector3.one;
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size);
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size);
                    hub.Shape.SetPoints(ShapePresets.CreateRectangle(size, size));
                }
                else
                {
                    t.localPosition = Vector3.zero;
                    t.localRotation = Quaternion.identity;
                    t.localScale = Vector3.one;
                    hub.Shape.SetPoints(ShapePresets.CreateRectangle(1f, 1f));
                }
            }

            VectorShapeEditorUtility.ClearSelection();
            SyncAnimatableFromShape(hub.gameObject);

            EditorUtility.SetDirty(hub.Shape);
            Undo.CollapseUndoOperations(undoGroup);
            DeferRebuild(hub);
        }

        // Resets the active output component's serialized appearance fields (glow, dash, path, markers,
        // conform, tube, cast-light, ground-glow, wave, bake-for-particles, colour, …) to their as-created
        // defaults — WITHOUT enumerating ~70 fields by hand (so new features reset automatically).  Reads
        // the inline field defaults from a throwaway INACTIVE instance of the same component type (inactive
        // so it never runs OnEnable/Rebuild — no side effects), pastes them onto the live output, then
        // re-links the shape reference (which the paste clears, since the output's shape is the Hub's).
        private static void ResetOutputToDefaults(VectorShapeHub hub)
        {
            var vb = hub.ActiveOutput as VectorShapeBase;
            if (vb == null) return;   // Graphic output resets within its own branch; null → nothing to do

            VectorShape savedShape = vb.Shape;   // appearance resets; the shape geometry reference is kept

            var tempGO = new GameObject("__vt_reset_defaults") { hideFlags = HideFlags.HideAndDontSave };
            tempGO.SetActive(false);   // inactive → the temp component never runs OnEnable / Rebuild
            try
            {
                var tempComp = tempGO.AddComponent(vb.GetType());   // fresh instance = inline field defaults
                UnityEditorInternal.ComponentUtility.CopyComponent(tempComp);
                Undo.RecordObject(vb, "Reset Shape & Transform");
                UnityEditorInternal.ComponentUtility.PasteComponentValues(vb);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGO);
            }

            vb.Shape = savedShape;        // PasteComponentValues cleared the shape ref — restore it
            EditorUtility.SetDirty(vb);
        }

        #endregion

        #region Non-Graphic RectTransform Fitting

        /// <summary>
        /// Fits the RectTransform (if present) to the current shape bounds.
        /// Used by all non-Graphic output modes (RawImage, Renderer, SpriteRenderer, Line, etc.)
        /// that may live inside a Canvas. Safely returns if no RectTransform exists.
        /// </summary>
        private static void FitRectForOutput(VectorShapeHub hub)
        {
            var shape = hub.Shape;
            if (shape == null || shape.PointCount < 2) return;

            var rt = hub.GetComponent<RectTransform>();
            if (rt == null) return;

            // Note: AutoScaleShapeForUI was removed from here.  The Hub's
            // MaybeRescaleShapeForMode handles family-switch rescaling cleanly with
            // round-trip preservation; calling AutoScaleShapeForUI here would keep
            // forcing the shape back up to size 100 even in mesh modes, breaking
            // the round-trip.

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

            Vector2 shapeCenter = (min + max) * 0.5f;
            Rect currentRect = rt.rect;
            float thresh = Mathf.Min(shapeSize.x, shapeSize.y) * 0.005f;

            bool sizeChanged = Mathf.Abs(shapeSize.x - currentRect.width) > thresh ||
                               Mathf.Abs(shapeSize.y - currentRect.height) > thresh;
            bool centerChanged = Mathf.Abs(shapeCenter.x) > thresh ||
                                 Mathf.Abs(shapeCenter.y) > thresh;

            if (!sizeChanged && !centerChanged) return;

            int undoGroup = Undo.GetCurrentGroup();
            Undo.RecordObject(rt, "Fit Rect to Shape");

            var childPositions = CaptureChildPositions(rt, true);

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

            RestoreChildPositions(rt, childPositions);
            Undo.CollapseUndoOperations(undoGroup);

            EditorUtility.SetDirty(shape);
            DeferRebuild(hub);
        }

        /// <summary>
        /// During an active drag, resize the RectTransform's sizeDelta (never shifts the anchor or recenters
        /// points) so it SMOOTHLY tracks the shape's pivot-aware enclosing bounds — both grow AND shrink — so the
        /// shape always stays inside the rect without the old grow-only ratchet that snapped outward in steps.
        /// Without this the RawImage fixed-viewport rasteriser would clip the texture at the rect edges and the
        /// rect would lag a point pulled inward.  After the drag releases, FitRectForOutput migrates this into a
        /// tight, recentred rect (the settle that CAN'T run mid-drag — it would recenter points).
        /// </summary>
        private static void FitRectGrowToWrapShape(VectorShapeHub hub)
        {
            if (hub == null) return;
            var rt = hub.GetComponent<RectTransform>();
            if (rt == null) return;
            var shape = hub.Shape;
            if (shape == null || shape.PointCount < 2) return;

            var polyline = PolylineGenerator.Generate(shape);
            if (polyline.Count < 2) return;

            Vector2 min = polyline[0], max = polyline[0];
            for (int i = 1; i < polyline.Count; i++)
            {
                min = Vector2.Min(min, polyline[i]);
                max = Vector2.Max(max, polyline[i]);
            }

            Vector2 pivot = rt.pivot;
            Rect cur = rt.rect;

            // Pivot-aware MINIMAL width/height so that, with the current pivot, the rect-local bounds just
            // enclose the shape on both sides:
            //   left edge of rect = -pivot.x * w   ≤ min.x      right edge = (1-pivot.x) * w ≥ max.x
            // Seeded from 0 (NOT cur.width/height) so the rect tracks the shape in BOTH directions — grow AND
            // shrink — instead of the old grow-only ratchet that snapped outward in steps and never followed a
            // point pulled back inward (the "jumpy re-scale").  Shrinking only to this enclosing size never
            // clips: it is by construction the minimal rect that still contains min/max for the current pivot.
            float wNeeded = 0f;
            if (pivot.x > 0.0001f) wNeeded = Mathf.Max(wNeeded, -min.x / pivot.x);
            if (pivot.x < 0.9999f) wNeeded = Mathf.Max(wNeeded,  max.x / (1f - pivot.x));

            float hNeeded = 0f;
            if (pivot.y > 0.0001f) hNeeded = Mathf.Max(hNeeded, -min.y / pivot.y);
            if (pivot.y < 0.9999f) hNeeded = Mathf.Max(hNeeded,  max.y / (1f - pivot.y));

            // Symmetric ~0.5px dead-band (fires on grow OR shrink, ignores sub-pixel jitter) — keeps the resize
            // smooth at handle scale while bounding per-frame Undo records / rasterises.
            bool changeW = Mathf.Abs(wNeeded - cur.width)  > 0.5f;
            bool changeH = Mathf.Abs(hNeeded - cur.height) > 0.5f;
            if (!changeW && !changeH) return;

            Undo.RecordObject(rt, "Fit Rect To Wrap Shape");
            if (changeW) rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, wNeeded);
            if (changeH) rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,   hNeeded);

            // NOTE: deliberately NO DeferRebuild here.  This runs EVERY frame of an ACTIVE point drag, and
            // DeferRebuild schedules an EditorApplication.delayCall → SceneView.RepaintAll() that fires an
            // OUT-OF-BAND scene repaint between the user's mouse events.  On that repaint GUIUtility.hotControl
            // is 0, which trips the point-drag safety-net (DrawPointsAndHandleDrag) and clears s_isDraggingPoints
            // for one frame — so the bounding box (correctly hidden during a drag) blinks ON then OFF, the
            // RawImage-only flicker.  The live preview is already covered: OnSceneGUI's GUI.changed →
            // hub.RebuildActive() rebuilds each accepted drag frame (its next throttled pass reads the freshly
            // grown rt.rect), and FitRectForOutput re-fits + rebuilds once on release.  Matches Graphic, which
            // schedules no off-event repaint mid-drag and never flickers.
        }

        #endregion

        #region Graphic RectTransform Fitting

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

            var childWorldPositions = CaptureChildPositions(rt);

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
            {
                RestoreChildPositions(rt, childWorldPositions);
                return;
            }

            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, needW);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, needH);

            RestoreChildPositions(rt, childWorldPositions);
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

            // AutoScaleShapeForUI removed: Hub's MaybeRescaleShapeForMode is the
            // single authority on family-switch rescaling, with proper round-trip
            // preservation of user-customised sizes.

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

            var childPositions = CaptureChildPositions(rt, true);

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

            RestoreChildPositions(rt, childPositions);

            Undo.CollapseUndoOperations(undoGroup);
        }

        private static List<Vector3> CaptureChildPositions(RectTransform parent, bool recordUndo = false)
        {
            var positions = new List<Vector3>(parent.childCount);
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i) as RectTransform;
                if (child != null)
                {
                    if (recordUndo) Undo.RecordObject(child, "Fit Rect to Shape");
                    positions.Add(child.position);
                }
                else
                {
                    positions.Add(Vector3.zero);
                }
            }
            return positions;
        }

        private static void RestoreChildPositions(RectTransform parent, List<Vector3> positions)
        {
            for (int i = 0; i < parent.childCount && i < positions.Count; i++)
            {
                var child = parent.GetChild(i) as RectTransform;
                if (child != null)
                    child.position = positions[i];
            }
        }

        #endregion
    }
}
