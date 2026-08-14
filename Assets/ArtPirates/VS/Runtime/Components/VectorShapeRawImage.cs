using UnityEngine;
using UnityEngine.UI;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Renders a VectorShape as a rasterized texture on a UI RawImage.
    /// Uses TextureGenerator to produce a Texture2D from the vector shape.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    [AddComponentMenu("")]
    public class VectorShapeRawImage : VectorShapeBase
    {
        [SerializeField, Range(32, 1024)] private int textureResolution = 256;
        [SerializeField] private Color shapeColor = Color.white;

        private RawImage _rawImage;
        private Texture2D _currentTexture;

#if UNITY_EDITOR
        // Texture generation is expensive (GPU draw + CPU readback ≈ several ms per call).
        // During scene-view drags Rebuild() may fire 60×/s — that causes visible lag.
        // We debounce: do at most one full rebuild every k_DragThrottleSec while changes
        // are arriving, then a final rebuild after they settle.
        private const double k_DragThrottleSec   = 0.033; // ~30 fps preview during drag
        private const double k_SettleDelaySec    = 0.03;  // final rebuild after this idle window
        private double _lastRebuildTime;
        private bool   _settlePending;
#endif

        public int TextureResolution
        {
            get => textureResolution;
            set { textureResolution = Mathf.Clamp(value, 32, 1024); Rebuild(); }
        }

        public Color ShapeColor
        {
            get => shapeColor;
            set { shapeColor = value; Rebuild(); }
        }

        public override void Rebuild()
        {
            if (shape == null) return;
            if (_rawImage == null) _rawImage = GetComponent<RawImage>();

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ThrottledRebuildEditor();
                return;
            }
#endif

            DoRebuild();
        }

        private void DoRebuild()
        {
            if (shape == null) return;
            if (_rawImage == null) _rawImage = GetComponent<RawImage>();

            SafeDestroy(_currentTexture);

            // Use the RectTransform's local rect as a fixed rasterisation viewport so
            // the shape's *position* within the rect actually shows up in the texture
            // (matches mesh modes: dragging the shape visibly moves it inside its rect
            // instead of being silently renormalised away).
            Rect? viewport = null;
            var rt = transform as RectTransform;
            if (rt != null)
            {
                var r = rt.rect;
                if (r.width > 0.0001f && r.height > 0.0001f)
                    viewport = r;
            }

            _currentTexture = TextureGenerator.Generate(shape, textureResolution, shapeColor, viewport);
            if (_currentTexture != null)
                _rawImage.texture = _currentTexture;
        }

#if UNITY_EDITOR
        private void ThrottledRebuildEditor()
        {
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            double sinceLast = now - _lastRebuildTime;

            // Run an intermediate rebuild only if enough time has passed.  This gives
            // the user ~10 fps live preview during drag without melting the editor.
            if (sinceLast >= k_DragThrottleSec)
            {
                _lastRebuildTime = now;
                DoRebuild();
            }

            // Always schedule a "settle" rebuild so the final shape state is captured
            // exactly once after all changes stop arriving.  delayCall coalesces multiple
            // pending requests into one — the flag prevents stacking duplicate callbacks.
            if (!_settlePending)
            {
                _settlePending = true;
                UnityEditor.EditorApplication.delayCall += SettleRebuild;
            }
        }

        private void SettleRebuild()
        {
            _settlePending = false;
            if (this == null) return;

            double now = UnityEditor.EditorApplication.timeSinceStartup;
            // If new changes arrived very recently, push the settle a bit further out.
            if (now - _lastRebuildTime < k_SettleDelaySec)
            {
                _settlePending = true;
                UnityEditor.EditorApplication.delayCall += SettleRebuild;
                return;
            }
            _lastRebuildTime = now;
            DoRebuild();
        }
#endif

        protected override void OnDisable()
        {
#if UNITY_EDITOR
            // Cancel any pending settle rebuild so it can't fire after teardown and orphan a Texture2D.
            UnityEditor.EditorApplication.delayCall -= SettleRebuild;
            _settlePending = false;
#endif
            base.OnDisable();
            SafeDestroy(_currentTexture);
            _currentTexture = null;
        }
    }
}
