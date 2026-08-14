using System.Text;
using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// Reports every renderer on the player car: size, shader and colour.
    ///
    /// Boaz, 2026-08-11: a screenshot where the car reads as one large white blocky
    /// shape instead of a vehicle. Menu 97 ruled out particles — both exhaust systems
    /// are emitting nothing — so whatever is white is GEOMETRY, and the two candidates
    /// look identical from the driver's seat:
    ///
    ///   * a material problem — the mesh is right, but a null/!!missing!! or plain-white
    ///     shader flattens every panel into one silhouette. This is the family that
    ///     produced the magenta wheels: a static Material cache surviving Play-mode exit
    ///     with its Materials already destroyed.
    ///   * a mesh problem — an unskinned bind pose, a collider proxy left visible, or a
    ///     stray primitive parented to the car and scaled up.
    ///
    /// Size separates them. A renderer whose bounds are several times the car's is the
    /// blocky shape itself; if every bound is car-sized then the geometry is fine and the
    /// fault is in the materials. Reporting both together means one run answers it rather
    /// than a guess per cycle.
    /// </summary>
    public static class CarRenderAudit
    {
        [MenuItem("Tools/Racing Project/70 Diagnostics/99 · Car Renderers — list")]
        public static void List()
        {
            var car = GameObject.Find("PlayerCar");
            if (car == null) { Debug.LogError("[CAR] No PlayerCar in this scene."); return; }

            var all = car.GetComponentsInChildren<Renderer>(true);
            var sb = new StringBuilder($"\n[CAR] {all.Length} renderer(s) on PlayerCar\n");

            // The car's own footprint, for judging what counts as oversized below.
            //
            // Seed from the FIRST RENDERER, not from car.transform.position. Seeding from
            // the transform stretched the box from the root's spawn height down to the
            // geometry and reported a 102m-tall car even after the real fault was fixed —
            // an alarming number invented by the instrument rather than found in the scene.
            Bounds total = new Bounds(all[0].bounds.center, Vector3.zero);
            foreach (var r in all) total.Encapsulate(r.bounds);
            sb.AppendLine($"  combined bounds size = {total.size} (centre {total.center})\n");

            foreach (var r in all)
            {
                Vector3 s = r.bounds.size;
                // Centre as well as size. A renderer can be tiny and still blow the combined
                // box wide open by sitting far from the car — which is exactly what a
                // zero-size particle renderer with stale world bounds does, and twice now I
                // have explained the resulting number wrongly for want of this one column.
                Vector3 c0 = r.bounds.center;
                sb.Append($"  {r.name,-22} at=({c0.x,7:F1},{c0.y,7:F1},{c0.z,7:F1}) " +
                          $"size=({s.x,6:F2},{s.y,6:F2},{s.z,6:F2}) " +
                          $"on={(r.enabled && r.gameObject.activeInHierarchy ? "yes" : "NO ")} ");

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { sb.AppendLine("mats=NONE"); continue; }

                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) { sb.Append("[NULL MAT] "); continue; }
                    string shader = m.shader == null ? "NULL SHADER" : m.shader.name;
                    string col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F2")
                               : m.HasProperty("_Color")     ? m.GetColor("_Color").ToString("F2")
                               : "(no colour prop)";
                    sb.Append($"[{m.name} | {shader} | {col}] ");
                }
                sb.AppendLine();
            }
            Debug.Log(sb.ToString());
        }
    }
}
