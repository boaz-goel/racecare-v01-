using System;
using UnityEngine;
using UnityEngine.Playables;
using Dudy.VectorTool;

namespace Dudy.VectorTool.Timeline
{
    /// <summary>
    /// Per-clip playable behaviour that stores the target shape state for a Timeline clip.
    /// </summary>
    [Serializable]
    public class VectorShapeBehaviour : PlayableBehaviour
    {
        [Tooltip("The target VectorShape asset defining the shape state for this clip.")]
        public VectorShape templateShape;

        [HideInInspector]
        public ShapePoint[] cachedPoints;

        public override void OnPlayableCreate(Playable playable)
        {
            CachePoints();
        }

        public void CachePoints()
        {
            if (templateShape == null || templateShape.PointCount == 0)
            {
                cachedPoints = null;
                return;
            }

            cachedPoints = new ShapePoint[templateShape.PointCount];
            for (int i = 0; i < templateShape.PointCount; i++)
                cachedPoints[i] = templateShape.GetPoint(i);
        }
    }
}
