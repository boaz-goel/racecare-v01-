using System;
using UnityEngine;

namespace Dudy.VectorTool
{
    public enum PointMode
    {
        Corner,
        Smooth,
        Symmetric
    }

    [Serializable]
    public struct ShapePoint
    {
        public Vector3 position;
        public Vector2 inTangent;
        public Vector2 outTangent;
        public PointMode mode;

        /// <summary>
        /// Per-corner rounding override for a CONFORMED line.  When false (the default, and what every
        /// existing asset deserialises to) this corner uses the shape's global Corner Rounding, so nothing
        /// already authored changes.  When true, <see cref="cornerRounding"/> applies to THIS corner alone —
        /// 0 keeps it perfectly sharp while its neighbours stay round, and vice-versa.
        /// </summary>
        public bool overrideCornerRounding;
        /// <summary>This corner's rounding multiplier when <see cref="overrideCornerRounding"/> is on.</summary>
        public float cornerRounding;

        public ShapePoint(Vector3 position)
        {
            this.position = position;
            inTangent = Vector2.zero;
            outTangent = Vector2.zero;
            mode = PointMode.Corner;
            overrideCornerRounding = false;
            cornerRounding = 1f;
        }

        public ShapePoint(Vector3 position, Vector2 inTangent, Vector2 outTangent, PointMode mode = PointMode.Symmetric)
        {
            this.position = position;
            this.inTangent = inTangent;
            this.outTangent = outTangent;
            this.mode = mode;
            overrideCornerRounding = false;
            cornerRounding = 1f;
        }

        public Vector2 InTangentWorld => (Vector2)position + inTangent;
        public Vector2 OutTangentWorld => (Vector2)position + outTangent;
        public bool HasInTangent => inTangent.sqrMagnitude > 0.0001f;
        public bool HasOutTangent => outTangent.sqrMagnitude > 0.0001f;

        public void SetOutTangent(Vector2 tangent)
        {
            outTangent = tangent;
            EnforceMode();
        }

        public void SetInTangent(Vector2 tangent)
        {
            inTangent = tangent;
            EnforceMode();
        }

        public void EnforceMode()
        {
            if (mode == PointMode.Smooth && outTangent.sqrMagnitude > 0.0001f)
            {
                inTangent = -outTangent.normalized * inTangent.magnitude;
            }
            else if (mode == PointMode.Symmetric && outTangent.sqrMagnitude > 0.0001f)
            {
                inTangent = -outTangent;
            }
        }

        public void EnforceModeFromIn()
        {
            if (mode == PointMode.Smooth && inTangent.sqrMagnitude > 0.0001f)
            {
                outTangent = -inTangent.normalized * outTangent.magnitude;
            }
            else if (mode == PointMode.Symmetric && inTangent.sqrMagnitude > 0.0001f)
            {
                outTangent = -inTangent;
            }
        }
    }
}
