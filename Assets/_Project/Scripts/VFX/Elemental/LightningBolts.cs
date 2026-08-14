using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RacingProject.VFX.Elemental
{
    /// <summary>
    /// Procedural branching lightning, rebuilt on a fixed cadence.
    ///
    /// This exists because a particle system structurally cannot draw a bolt. Particles are
    /// independent points; a bolt is a *connected path* whose every segment depends on the
    /// previous one. Sprinkling bolt-shaped sprites around gives you confetti — which is
    /// exactly what the first version of this system did.
    ///
    /// Built by midpoint displacement: start with a straight segment, repeatedly split each
    /// segment and kick the midpoint sideways. That is the classic construction and it looks
    /// right because real discharge paths are self-similar at every scale.
    ///
    /// Geometry is a pure function of (time, seed), so the preview recorder can step it
    /// deterministically without play mode.
    /// </summary>
    public class LightningBolts : MonoBehaviour
    {
        private ElementalRecipe _cfg;
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private Material _mat;
        private int _lastEpoch = int.MinValue;
        private float _intensity = 1f;

        private const int Subdivisions = 5;   // 2^5 = 32 segments per bolt
        private const int MaxBranches  = 2;

        public void Init(ElementalRecipe cfg)
        {
            _cfg = cfg;

            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Sprites/Default");
            _mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            if (shader.name.StartsWith("Universal"))
            {
                _mat.SetFloat("_Surface", 1f);
                _mat.SetFloat("_ZWrite", 0f);
                _mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                _mat.SetFloat("_DstBlend", (float)BlendMode.One);   // additive: bolts are light
                _mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _mat.renderQueue = (int)RenderQueue.Transparent;
            }

            int need = Mathf.Max(1, cfg.boltCount) * (1 + MaxBranches);
            for (int i = 0; i < need; i++) _lines.Add(MakeLine(i));
        }

        private LineRenderer MakeLine(int index)
        {
            var go = new GameObject("Bolt_" + index);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace   = false;
            lr.sharedMaterial  = _mat;
            lr.textureMode     = LineTextureMode.Stretch;
            lr.numCapVertices  = 2;
            lr.alignment       = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows  = false;
            lr.positionCount   = 0;
            return lr;
        }

        public void SetIntensity(float t) => _intensity = Mathf.Clamp01(t);

        /// <summary>Rebuild if the epoch changed. Deterministic in <paramref name="time"/>.</summary>
        public void Advance(float time)
        {
            int epoch = Mathf.FloorToInt(time * Mathf.Max(0.01f, _cfg.boltHz));
            if (epoch == _lastEpoch) return;
            _lastEpoch = epoch;
            Rebuild(epoch);
        }

        private void Rebuild(int epoch)
        {
            int li = 0;
            int bolts = Mathf.Max(1, _cfg.boltCount);
            // Below full intensity, drop whole bolts rather than dimming them — electricity
            // is binary. A half-brightness arc looks like a bug; fewer arcs looks like less
            // power, which is the thing being communicated.
            int active = Mathf.CeilToInt(bolts * Mathf.Clamp01(_intensity));

            for (int b = 0; b < bolts; b++)
            {
                if (b >= active) { li = Hide(li, 1 + MaxBranches); continue; }

                var rnd = new System.Random(epoch * 7919 + b * 104729);

                // Each bolt fires in its own direction, biased upward and outward.
                float yaw   = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float pitch = Mathf.Lerp(0.15f, 1.15f, (float)rnd.NextDouble());
                var dir = new Vector3(Mathf.Cos(yaw) * Mathf.Cos(pitch),
                                      Mathf.Sin(pitch),
                                      Mathf.Sin(yaw) * Mathf.Cos(pitch)).normalized;

                float len = _cfg.boltLength * Mathf.Lerp(0.6f, 1.25f, (float)rnd.NextDouble());
                var pts = Displace(Vector3.zero, dir * len, _cfg.boltJitter, rnd);

                li = Draw(li, pts, 1f);

                int branches = rnd.Next(0, MaxBranches + 1);
                for (int k = 0; k < branches; k++)
                {
                    int at = pts.Count / 3 + rnd.Next(0, Mathf.Max(1, pts.Count / 2));
                    at = Mathf.Clamp(at, 1, pts.Count - 2);

                    var bdir = Quaternion.Euler(
                        (float)(rnd.NextDouble() - 0.5) * 90f,
                        (float)(rnd.NextDouble() - 0.5) * 90f,
                        0f) * dir;

                    var bpts = Displace(pts[at], pts[at] + bdir * len * 0.45f,
                                        _cfg.boltJitter * 0.6f, rnd);
                    li = Draw(li, bpts, 0.55f);   // branches are thinner and dimmer
                }
                li = Hide(li, (1 + MaxBranches) - (1 + branches));
            }

            Hide(li, _lines.Count - li);
        }

        /// <summary>Midpoint displacement: split every segment, kick the midpoint sideways.</summary>
        private static List<Vector3> Displace(Vector3 a, Vector3 b, float jitter, System.Random rnd)
        {
            var pts = new List<Vector3> { a, b };
            float amp = jitter;

            for (int s = 0; s < Subdivisions; s++)
            {
                var next = new List<Vector3>(pts.Count * 2);
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    var p0 = pts[i];
                    var p1 = pts[i + 1];
                    var mid = (p0 + p1) * 0.5f;

                    // Kick perpendicular to the segment, in a random roll around it.
                    var seg = (p1 - p0).normalized;
                    var any = Mathf.Abs(seg.y) > 0.9f ? Vector3.right : Vector3.up;
                    var n1 = Vector3.Cross(seg, any).normalized;
                    var n2 = Vector3.Cross(seg, n1).normalized;
                    float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    var push = (n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang)) *
                               ((float)rnd.NextDouble() - 0.5f) * 2f * amp;

                    next.Add(p0);
                    next.Add(mid + push);
                }
                next.Add(pts[pts.Count - 1]);
                pts = next;
                amp *= 0.55f;   // finer detail at each level
            }
            return pts;
        }

        private int Draw(int index, List<Vector3> pts, float scale)
        {
            if (index >= _lines.Count) return index;
            var lr = _lines[index];
            lr.enabled = true;
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);

            float w = 0.05f * scale;
            lr.widthCurve = new AnimationCurve(
                new Keyframe(0f, w), new Keyframe(0.75f, w * 0.6f), new Keyframe(1f, 0f));

            var c = _cfg.boltColor * Mathf.Max(1f, _cfg.boltGlow) * scale;
            c.a = 1f;
            lr.startColor = c;
            lr.endColor   = new Color(c.r, c.g, c.b, 0f);
            return index + 1;
        }

        private int Hide(int index, int count)
        {
            for (int i = 0; i < count && index < _lines.Count; i++, index++)
                _lines[index].enabled = false;
            return index;
        }
    }
}
