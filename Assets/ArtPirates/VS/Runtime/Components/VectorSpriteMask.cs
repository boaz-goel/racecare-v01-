using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Uses a VectorShape to drive a SpriteMask component.
    /// Generates a Sprite with custom geometry for masking.
    /// </summary>
    [RequireComponent(typeof(SpriteMask))]
    [AddComponentMenu("")]
    public class VectorSpriteMask : VectorShapeBase
    {
        [SerializeField] private float pixelsPerUnit = 512f;

        private SpriteMask _spriteMask;
        private Sprite _currentSprite;
        private Texture2D _currentTexture;

        public override void Rebuild()
        {
            if (shape == null) return;
            if (_spriteMask == null) _spriteMask = GetComponent<SpriteMask>();

            CleanupGenerated();

            _currentSprite = SpriteGenerator.Generate(shape, pixelsPerUnit);
            if (_currentSprite != null)
            {
                _currentTexture = _currentSprite.texture;
                _spriteMask.sprite = _currentSprite;
            }
        }

        private void CleanupGenerated()
        {
            if (_spriteMask != null && _spriteMask.sprite == _currentSprite)
                _spriteMask.sprite = null;

            SafeDestroy(_currentSprite);
            SafeDestroy(_currentTexture);
            _currentSprite = null;
            _currentTexture = null;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            CleanupGenerated();
        }
    }
}
