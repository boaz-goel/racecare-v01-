using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Bridges a VectorShape to Unity's SpriteShapeController.
    /// Requires the com.unity.2d.spriteshape package to be installed.
    /// Enable the VECTOR_TOOL_SPRITESHAPE scripting define to activate.
    /// </summary>
    [AddComponentMenu("")]
    public class VectorSpriteShape : VectorShapeBase
    {
#if VECTOR_TOOL_SPRITESHAPE
        private UnityEngine.U2D.SpriteShapeController _spriteShapeController;

        protected override void OnEnable()
        {
            _spriteShapeController = GetComponent<UnityEngine.U2D.SpriteShapeController>();
            base.OnEnable();
        }

        public override void Rebuild()
        {
            if (shape == null || _spriteShapeController == null) return;

            var spline = _spriteShapeController.spline;
            spline.Clear();

            for (int i = 0; i < shape.PointCount; i++)
            {
                var point = shape.Points[i];
                spline.InsertPointAt(i, new Vector3(point.position.x, point.position.y, 0f));

                if (point.HasInTangent || point.HasOutTangent)
                {
                    spline.SetTangentMode(i, UnityEngine.U2D.ShapeTangentMode.Continuous);
                    spline.SetLeftTangent(i, new Vector3(point.inTangent.x, point.inTangent.y, 0f));
                    spline.SetRightTangent(i, new Vector3(point.outTangent.x, point.outTangent.y, 0f));
                }
                else
                {
                    spline.SetTangentMode(i, UnityEngine.U2D.ShapeTangentMode.Linear);
                }
            }

            spline.isOpenEnded = !shape.IsClosed;
        }
#else
        public override void Rebuild()
        {
            if (shape != null)
            {
                Debug.LogWarning(
                    "VectorSpriteShape requires the com.unity.2d.spriteshape package. " +
                    "Install it via Package Manager and add VECTOR_TOOL_SPRITESHAPE to " +
                    "Project Settings > Player > Scripting Define Symbols.",
                    this);
            }
        }
#endif
    }
}
