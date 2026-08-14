using UnityEngine;

namespace RacingProject.Environment
{
    /// <summary>
    /// Remembers an object's pre-giant scale so the Giant World kit is idempotent:
    /// re-applying never compounds, and Reset restores the original exactly.
    /// </summary>
    public class GiantScaleMarker : MonoBehaviour
    {
        public Vector3 OriginalScale = Vector3.one;
        public float OriginalY = float.NaN; // pre-snap height, restored on Reset
    }
}
