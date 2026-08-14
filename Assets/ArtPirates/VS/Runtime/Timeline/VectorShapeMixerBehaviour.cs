using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using Dudy.VectorTool;

namespace Dudy.VectorTool.Timeline
{
    /// <summary>
    /// Mixer that blends between VectorShapeClip states by lerping point positions and tangents.
    /// All clips must have the same point count for correct blending.
    /// Creates a runtime clone of the shape to avoid modifying shared assets.
    /// </summary>
    public class VectorShapeMixerBehaviour : PlayableBehaviour
    {
        private VectorShape _runtimeShape;
        private VectorShape _originalShape;
        private VectorShapeBase _boundComponent;

        private ShapePoint[] _blendBuffer;
        private readonly List<ShapePoint> _setPointsCache = new List<ShapePoint>(32);

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            _boundComponent = playerData as VectorShapeBase;
            if (_boundComponent == null) return;

            EnsureRuntimeClone();
            if (_runtimeShape == null) return;

            int inputCount = playable.GetInputCount();
            if (inputCount == 0) return;

            int blendedPointCount = 0;
            float totalWeight = 0f;

            for (int i = 0; i < inputCount; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight < 0.001f) continue;

                var inputPlayable = (ScriptPlayable<VectorShapeBehaviour>)playable.GetInput(i);
                var behaviour = inputPlayable.GetBehaviour();

                if (behaviour.cachedPoints == null || behaviour.cachedPoints.Length == 0)
                    continue;

                if (blendedPointCount == 0)
                    blendedPointCount = behaviour.cachedPoints.Length;
                else
                    blendedPointCount = Mathf.Min(blendedPointCount, behaviour.cachedPoints.Length);

                totalWeight += weight;
            }

            if (blendedPointCount == 0 || totalWeight < 0.001f) return;

            if (_blendBuffer == null || _blendBuffer.Length != blendedPointCount)
                _blendBuffer = new ShapePoint[blendedPointCount];

            for (int p = 0; p < blendedPointCount; p++)
            {
                _blendBuffer[p].position = Vector3.zero;
                _blendBuffer[p].inTangent = Vector2.zero;
                _blendBuffer[p].outTangent = Vector2.zero;
                _blendBuffer[p].mode = PointMode.Corner;
            }

            bool modeSet = false;

            for (int i = 0; i < inputCount; i++)
            {
                float weight = playable.GetInputWeight(i);
                if (weight < 0.001f) continue;

                var inputPlayable = (ScriptPlayable<VectorShapeBehaviour>)playable.GetInput(i);
                var behaviour = inputPlayable.GetBehaviour();

                if (behaviour.cachedPoints == null || behaviour.cachedPoints.Length == 0)
                    continue;

                float normalizedWeight = weight / totalWeight;

                for (int p = 0; p < blendedPointCount; p++)
                {
                    var src = behaviour.cachedPoints[p];
                    _blendBuffer[p].position += src.position * normalizedWeight;
                    _blendBuffer[p].inTangent += src.inTangent * normalizedWeight;
                    _blendBuffer[p].outTangent += src.outTangent * normalizedWeight;
                }

                if (!modeSet && weight > 0.5f)
                {
                    for (int p = 0; p < blendedPointCount; p++)
                        _blendBuffer[p].mode = behaviour.cachedPoints[p].mode;
                    modeSet = true;
                }
            }

            if (!modeSet)
            {
                for (int i = 0; i < inputCount; i++)
                {
                    float weight = playable.GetInputWeight(i);
                    if (weight < 0.001f) continue;

                    var inputPlayable = (ScriptPlayable<VectorShapeBehaviour>)playable.GetInput(i);
                    var behaviour = inputPlayable.GetBehaviour();
                    if (behaviour.cachedPoints == null) continue;

                    for (int p = 0; p < blendedPointCount; p++)
                        _blendBuffer[p].mode = behaviour.cachedPoints[p].mode;
                    break;
                }
            }

            _setPointsCache.Clear();
            for (int i = 0; i < blendedPointCount; i++)
                _setPointsCache.Add(_blendBuffer[i]);
            _runtimeShape.SetPoints(_setPointsCache);
        }

        private void EnsureRuntimeClone()
        {
            if (_runtimeShape != null || _boundComponent == null) return;

            _originalShape = _boundComponent.Shape;
            if (_originalShape == null) return;

            _runtimeShape = Object.Instantiate(_originalShape);
            _runtimeShape.name = _originalShape.name + " (Timeline)";
            _boundComponent.Shape = _runtimeShape;
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            if (_boundComponent != null && _originalShape != null)
                _boundComponent.Shape = _originalShape;

            if (_runtimeShape != null)
                Object.DestroyImmediate(_runtimeShape);

            _runtimeShape = null;
            _originalShape = null;
        }
    }
}
