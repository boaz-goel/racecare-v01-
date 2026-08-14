using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Abstract base class for all components that render or use a VectorShape.
    /// Handles shape reference management, change notifications, and cleanup.
    /// </summary>
    [ExecuteAlways]
    public abstract class VectorShapeBase : MonoBehaviour
    {
        [SerializeField] protected VectorShape shape;

        private bool _needsRebuild;

        public VectorShape Shape
        {
            get => shape;
            set
            {
                if (shape != null) shape.OnShapeChanged -= OnShapeUpdated;
                shape = value;
                if (shape != null) shape.OnShapeChanged += OnShapeUpdated;
                OnShapeReferenceChanged();
                Rebuild();
            }
        }

        /// <summary>
        /// Called when the Shape REFERENCE is reassigned via the property setter. Subclasses that cache
        /// the last-rendered shape Version must invalidate that cache here — a DIFFERENT shape can happen to
        /// share the same Version number, which would otherwise make the rebuild skip and render the old mesh.
        /// </summary>
        protected virtual void OnShapeReferenceChanged() { }

        protected virtual void OnEnable()
        {
            if (shape != null)
            {
                shape.OnShapeChanged += OnShapeUpdated;
                _needsRebuild = true;
            }
#if UNITY_EDITOR
            // A QUEUED REBUILD IS USELESS IF NOTHING TICKS.
            //
            // The rebuild is consumed in LateUpdate, and outside Play mode the editor does not run the
            // player loop continuously — it runs it when something asks.  Re-enabling a GameObject is not
            // one of those things, so the component came back showing whatever the renderer held before,
            // and stayed that way until any edit (a ticked checkbox, a nudged field) caused a tick and the
            // pending rebuild finally ran.  That is the "wake it up" step.
            //
            // Asking for one loop iteration makes the rebuild that was already queued actually happen.  It
            // adds no work — the same single rebuild runs, just now instead of whenever the editor next
            // felt like ticking.
            if (!Application.isPlaying) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }

        protected virtual void OnDisable()
        {
            if (shape != null)
                shape.OnShapeChanged -= OnShapeUpdated;
        }

        protected virtual void OnValidate()
        {
            if ((hideFlags & HideFlags.HideInInspector) == 0)
                _needsRebuild = true;
        }

        private void OnShapeUpdated()
        {
            if (this == null) return;
            _needsRebuild = true;
        }

        protected virtual void LateUpdate()
        {
            if (_needsRebuild)
            {
                _needsRebuild = false;
                Rebuild();
            }
        }

        public abstract void Rebuild();

        /// <summary>
        /// Clears the pending-rebuild flag.  A shape was rebuilding TWICE per frame while dragging: the
        /// editor's OnSceneGUI rebuilds immediately on GUI.changed, and the property setters had also set
        /// _needsRebuild, so LateUpdate rebuilt the very same state again a moment later — full conform
        /// drape and fill, twice, for one mouse move.  Any completed rebuild now consumes the request.
        /// </summary>
        protected void MarkRebuilt() => _needsRebuild = false;

        protected void SafeDestroy(Object obj)
        {
            if (obj == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(obj);
            else
#endif
                Destroy(obj);
        }
    }
}
