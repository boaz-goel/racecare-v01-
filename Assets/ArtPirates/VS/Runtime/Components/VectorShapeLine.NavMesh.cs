// OPTIONAL — Unity NavMesh integration for the Line output's path API.
// Uses UnityEngine.AI (the AI module, included in Unity by default).  If your project has
// the AI module stripped, just delete THIS FILE — the core path API (SetPath(worldPoints))
// keeps working with no dependency.
//
// Click-to-move example:
//
//   var line = GetComponent<Dudy.VectorTool.VectorShapeLine>();   // your "Vector Shape" Line output
//   if (Input.GetMouseButtonDown(0) &&
//       Physics.Raycast(Camera.main.ScreenPointToRay(Input.mousePosition), out var hit))
//   {
//       var nav = new UnityEngine.AI.NavMeshPath();
//       if (UnityEngine.AI.NavMesh.CalculatePath(unit.position, hit.point,
//                                                UnityEngine.AI.NavMesh.AllAreas, nav))
//           line.SetPath(nav);        // draped, dashed, glowing, flowing, with markers
//   }

using UnityEngine.AI;

namespace Dudy.VectorTool
{
    public partial class VectorShapeLine
    {
        /// <summary>Set the path from a Unity NavMesh result (uses its corners).</summary>
        public void SetPath(NavMeshPath navPath)
        {
            if (navPath == null || navPath.corners == null || navPath.corners.Length < 2)
            {
                ClearPath();
                return;
            }
            SetPath(navPath.corners);
        }
    }
}
