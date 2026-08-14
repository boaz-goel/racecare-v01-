// Dudy Vector Tool — dependency-free SVG → shape contours parser.
//
// Converts an SVG document into one or more SvgContour objects, each a closed/open
// list of ShapePoint (cubic-Bézier anchors) ready to drop into a VectorShape so that
// EVERY existing closed-shape capability (glow, ground-glow disc, cast light, conform,
// dash, wave, 3D tube, fill, edit handles) works on it with zero special-casing.
//
// Coverage:
//   • <path d="…">  — M m L l H h V v C c S s Q q T t A a Z z (multiple sub-paths)
//   • <rect> <circle> <ellipse> <line> <polyline> <polygon>
//   • element + group <g> transforms: matrix/translate/scale/rotate/skewX/skewY (composed)
//   • paint via <style> CSS classes + presentation attrs + inline style: stroke, stroke-width,
//     fill (#rgb, #rrggbb, rgb(), basic named, "none") → per-layer colour + line width
//
// Conversions performed:
//   • quadratic → cubic (degree elevation), elliptical arc → chained cubics (≤ arcTolerance°)
//   • S/T smooth-reflection of the previous control point
//   • SVG y-down → Unity y-up (flipY), combined-bounds fit/centre (all contours stay aligned),
//   • winding normalised to the tool's clockwise convention (matches ShapePresets).
//
// No third-party libraries — System.Xml only — so it stays Asset-Store-clean and ships in
// player builds for the runtime LoadSvg() API.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;

namespace Dudy.VectorTool
{
    /// <summary>Tunables for <see cref="SvgPathParser.Parse"/>.</summary>
    [Serializable]
    public struct SvgImportOptions
    {
        [Tooltip("Fit the longest side of the whole drawing to this many world units. <= 0 leaves SVG units untouched.")]
        public float targetSize;
        [Tooltip("SVG is Y-down; Unity is Y-up. Leave ON unless your art is already authored Y-up.")]
        public bool  flipY;
        [Tooltip("Centre the combined bounds of all contours at the local origin.")]
        public bool  recenter;
        [Tooltip("0 = keep every anchor. Otherwise decimate contours with more anchors than this.")]
        public int   maxPointsPerContour;
        [Tooltip("Max angle (degrees) per cubic when flattening elliptical arcs. Smaller = smoother arcs.")]
        public float arcToleranceDeg;
        [Tooltip("Import as FILLED shapes (hole-aware — a letter keeps its counter), like the source art in Illustrator. OFF = the classic outline / 3D-tube look.")]
        public bool  importFilled;

        public static SvgImportOptions Default => new SvgImportOptions
        {
            targetSize          = 1f,
            flipY               = true,
            recenter            = true,
            maxPointsPerContour = 0,
            arcToleranceDeg     = 45f,
            importFilled        = false
        };
    }

    /// <summary>One sub-path of an SVG: anchors + closed flag + the resolved paint (colour/width).</summary>
    public sealed class SvgContour
    {
        public readonly List<ShapePoint> points = new List<ShapePoint>();
        public bool   closed;
        public Color  color   = Color.white;   // paint to draw the line with (stroke preferred, else fill)
        public bool   hasColor;
        public float  lineWidth = -1f;         // world-space stroke width after Parse; < 0 = use caller default
        public string id;
        public int    elementIndex;            // which source SVG element produced this contour (a compound <path>
                                               // with N sub-paths shares ONE elementIndex → groups into one layer)
    }

    public static class SvgPathParser
    {
        // ───────────────────────── Public entry points ─────────────────────────

        /// <summary>Parse an SVG document (full &lt;svg&gt; XML text) into contours.</summary>
        public static List<SvgContour> Parse(string svgText, SvgImportOptions options)
        {
            var contours = new List<SvgContour>();
            if (string.IsNullOrEmpty(svgText)) return contours;
            if (options.arcToleranceDeg <= 0f) options.arcToleranceDeg = 45f;

            XmlDocument doc = new XmlDocument { XmlResolver = null };
            try
            {
                doc.LoadXml(StripBom(svgText));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Dudy SVG] Could not parse SVG XML: {e.Message}");
                return contours;
            }

            XmlElement root = doc.DocumentElement;
            if (root == null) return contours;

            var css = ParseCssRules(root);
            // Registry of every element carrying an id, so <use xlink:href="#id"> can be resolved.  Built
            // across the WHOLE document — the targets usually live inside <defs>/<symbol>, which the walk
            // deliberately never descends into.
            var ids = new Dictionary<string, XmlElement>();
            CollectIds(root, ids);
            WalkElement(root, Mat2D.Identity, new SvgStyle(), css, contours, options, new int[] { 0 },
                        ids, new HashSet<string>());

            if (contours.Count == 0) return contours;

            NormalizeContours(contours, options);
            for (int c = 0; c < contours.Count; c++)
            {
                if (options.maxPointsPerContour > 0)
                    Decimate(contours[c], options.maxPointsPerContour);
                if (contours[c].closed)
                    EnsureClockwise(contours[c]);
                FinalizeModes(contours[c]);
            }
            return contours;
        }

        public static List<SvgContour> Parse(string svgText) => Parse(svgText, SvgImportOptions.Default);

        // ───────────────────────── Element walking ─────────────────────────

        /// <summary>Index every element that has an id, so &lt;use&gt; references can be looked up.</summary>
        private static void CollectIds(XmlElement el, Dictionary<string, XmlElement> ids)
        {
            string id = el.GetAttribute("id");
            if (!string.IsNullOrEmpty(id) && !ids.ContainsKey(id)) ids[id] = el;
            foreach (XmlNode child in el.ChildNodes)
                if (child is XmlElement childEl) CollectIds(childEl, ids);
        }

        private static void WalkElement(XmlElement el, Mat2D parent, SvgStyle inherited,
                                        Dictionary<string, Dictionary<string, string>> css,
                                        List<SvgContour> outContours, SvgImportOptions opt, int[] elementCounter,
                                        Dictionary<string, XmlElement> ids, HashSet<string> useStack)
        {
            string tag = el.LocalName != null ? el.LocalName.ToLowerInvariant() : "";

            // NON-RENDERED CONTAINERS ARE SKIPPED ENTIRELY — not emitted, not descended into.
            //
            // Element walking used to match on tag and then recurse into EVERY child unconditionally, with
            // no skip list at all.  A <clipPath>, <mask> or <symbol> is a definition: it shapes or is
            // referenced by other art and is never itself drawn.  Descending into one imports its paths as
            // real contours, which is where the phantom rectangles and duplicate outlines came from —
            // Illustrator and Figma both emit <defs><clipPath> as a matter of course, so this hit ordinary
            // exports, not exotic ones.
            //
            // <symbol> is here for the same reason, though it also needs <use> support before its contents
            // can appear in the right place at all; skipping it is strictly better than drawing it wrong.
            switch (tag)
            {
                case "defs": case "clippath": case "mask": case "marker": case "pattern":
                case "symbol": case "filter": case "style": case "metadata":
                case "title": case "desc": case "lineargradient": case "radialgradient":
                    return;
            }

            // <use> — an INSTANCE of art defined elsewhere.  Previously unhandled, so anything drawn only
            // through <use> silently never imported: the geometry sits in <defs>/<symbol>, which is not
            // rendered directly, and nothing expanded the reference.  Illustrator emits this for symbols and
            // for repeated art, so a file could import as visibly incomplete with no warning.
            if (tag == "use")
            {
                string href = el.GetAttribute("href");
                if (string.IsNullOrEmpty(href)) href = el.GetAttribute("xlink:href");
                if (string.IsNullOrEmpty(href) || href.Length < 2 || href[0] != '#') return;
                string targetId = href.Substring(1);

                // A <use> whose target contains it would recurse forever; the id set makes that impossible.
                if (useStack.Contains(targetId)) return;
                if (!ids.TryGetValue(targetId, out XmlElement target) || target == null) return;

                Mat2D useM = parent * ParseTransform(el.GetAttribute("transform"));
                // x / y are an extra translation on the instance.  width / height only resize a <symbol>'s
                // own viewport, which needs viewBox handling — not supported, so they are ignored.
                float ux = F(el, "x"), uy = F(el, "y");
                if (ux != 0f || uy != 0f) useM = useM * Mat2D.Translate(ux, uy);

                SvgStyle useStyle = ResolveStyle(el, css, inherited);
                if (useStyle.hidden) return;

                useStack.Add(targetId);
                string tTag = target.LocalName != null ? target.LocalName.ToLowerInvariant() : "";
                if (tTag == "symbol" || tTag == "svg")
                {
                    // A <symbol>/<svg> is a container: its CHILDREN are the art. Walking the element itself
                    // would hit the skip list above and produce nothing.
                    foreach (XmlNode child in target.ChildNodes)
                        if (child is XmlElement childEl)
                            WalkElement(childEl, useM, useStyle, css, outContours, opt, elementCounter, ids, useStack);
                }
                else WalkElement(target, useM, useStyle, css, outContours, opt, elementCounter, ids, useStack);
                useStack.Remove(targetId);
                return;
            }

            Mat2D local = parent * ParseTransform(el.GetAttribute("transform"));
            SvgStyle style = ResolveStyle(el, css, inherited);

            // HIDDEN ART IS SKIPPED.  display / visibility / opacity were not read at all, so a layer
            // switched off in the source art imported as visible geometry.  display:none removes the whole
            // subtree; the others are inherited by the same Clone(), so a hidden group stays hidden.
            if (style.hidden) return;

            int start = outContours.Count;
            switch (tag)
            {
                case "path":     EmitPath(el.GetAttribute("d"), local, style, el.GetAttribute("id"), outContours, opt); break;
                case "rect":     EmitRect(el, local, style, outContours); break;
                case "circle":   EmitEllipse(el, local, style, outContours, circle: true); break;
                case "ellipse":  EmitEllipse(el, local, style, outContours, circle: false); break;
                case "line":     EmitLine(el, local, style, outContours); break;
                case "polyline": EmitPoly(el, local, style, outContours, close: false); break;
                case "polygon":  EmitPoly(el, local, style, outContours, close: true); break;
            }
            // Tag every contour THIS element produced with one shared elementIndex (a compound <path> with
            // many sub-paths gets ONE index → the host groups them into a single layer).
            if (outContours.Count > start)
            {
                for (int k = start; k < outContours.Count; k++) outContours[k].elementIndex = elementCounter[0];
                elementCounter[0]++;
            }

            // Recurse into children (handles <g>, <svg>, <symbol>, etc.).
            foreach (XmlNode child in el.ChildNodes)
                if (child is XmlElement childEl)
                    WalkElement(childEl, local, style, css, outContours, opt, elementCounter, ids, useStack);
        }

        // ───────────────────────── Path 'd' parsing ─────────────────────────

        // Mutable anchor used while building a sub-path; tangents are offsets from pos.
        private sealed class Anchor { public Vector2 pos, inT, outT; }

        private static void EmitPath(string d, Mat2D m, SvgStyle style, string id,
                                     List<SvgContour> outContours, SvgImportOptions opt)
        {
            if (string.IsNullOrEmpty(d)) return;
            var r = new PathReader(d);

            List<Anchor> anchors = null;          // current sub-path
            Vector2 cur = Vector2.zero, start = Vector2.zero;
            Vector2 prevCubicCtrl = Vector2.zero; // for S/s reflection
            Vector2 prevQuadCtrl  = Vector2.zero; // for T/t reflection
            char prevCmd = '\0';
            bool started = false;                 // has the FIRST moveto of the whole 'd' been seen?

            void Flush(bool closed)
            {
                if (anchors != null && anchors.Count >= 2)
                    outContours.Add(BuildContour(anchors, closed, m, style, id));
                anchors = null;
            }
            void EnsureSubpath()
            {
                if (anchors == null)
                {
                    anchors = new List<Anchor>();
                    anchors.Add(new Anchor { pos = cur });
                }
            }

            char cmd;
            while (r.TryReadCommand(out cmd))
            {
                bool rel = char.IsLower(cmd);
                char C = char.ToUpperInvariant(cmd);

                switch (C)
                {
                    case 'M':
                    {
                        // A relative moveto is relative to the current point — EXCEPT the very first
                        // moveto in the whole 'd' string, which is absolute even when written 'm'.
                        // (Must key off 'started', NOT 'anchors', because Z/Flush null 'anchors'
                        //  between closed sub-paths while the current point stays valid.)
                        Vector2 p = r.ReadVec();
                        cur = (rel && started) ? cur + p : p;
                        started = true;
                        // Starting a new sub-path: flush the previous (open).
                        Flush(false);
                        anchors = new List<Anchor>();
                        start = cur;
                        anchors.Add(new Anchor { pos = cur });
                        // Implicit LineTos that follow an M.
                        while (r.PeekIsNumber())
                        {
                            Vector2 q = r.ReadVec();
                            cur = rel ? cur + q : q;
                            anchors.Add(new Anchor { pos = cur });
                        }
                        break;
                    }
                    case 'L':
                    {
                        EnsureSubpath();
                        do
                        {
                            Vector2 p = r.ReadVec();
                            cur = rel ? cur + p : p;
                            anchors.Add(new Anchor { pos = cur });
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'H':
                    {
                        EnsureSubpath();
                        do
                        {
                            float x = r.ReadFloat();
                            cur = new Vector2(rel ? cur.x + x : x, cur.y);
                            anchors.Add(new Anchor { pos = cur });
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'V':
                    {
                        EnsureSubpath();
                        do
                        {
                            float y = r.ReadFloat();
                            cur = new Vector2(cur.x, rel ? cur.y + y : y);
                            anchors.Add(new Anchor { pos = cur });
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'C':
                    {
                        EnsureSubpath();
                        do
                        {
                            Vector2 c1 = r.ReadVec(); if (rel) c1 += cur;
                            Vector2 c2 = r.ReadVec(); if (rel) c2 += cur;
                            Vector2 end = r.ReadVec(); if (rel) end += cur;
                            CubicTo(anchors, cur, c1, c2, end);
                            prevCubicCtrl = c2; cur = end;
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'S':
                    {
                        EnsureSubpath();
                        do
                        {
                            bool smoothPrev = prevCmd == 'C' || prevCmd == 'S';
                            Vector2 c1 = smoothPrev ? (2f * cur - prevCubicCtrl) : cur;
                            Vector2 c2 = r.ReadVec(); if (rel) c2 += cur;
                            Vector2 end = r.ReadVec(); if (rel) end += cur;
                            CubicTo(anchors, cur, c1, c2, end);
                            prevCubicCtrl = c2; cur = end; prevCmd = 'S';
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'Q':
                    {
                        EnsureSubpath();
                        do
                        {
                            Vector2 qc = r.ReadVec(); if (rel) qc += cur;
                            Vector2 end = r.ReadVec(); if (rel) end += cur;
                            QuadTo(anchors, cur, qc, end);
                            prevQuadCtrl = qc; cur = end;
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'T':
                    {
                        EnsureSubpath();
                        do
                        {
                            bool smoothPrev = prevCmd == 'Q' || prevCmd == 'T';
                            Vector2 qc = smoothPrev ? (2f * cur - prevQuadCtrl) : cur;
                            Vector2 end = r.ReadVec(); if (rel) end += cur;
                            QuadTo(anchors, cur, qc, end);
                            prevQuadCtrl = qc; cur = end; prevCmd = 'T';
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'A':
                    {
                        EnsureSubpath();
                        do
                        {
                            float rx = r.ReadFloat();
                            float ry = r.ReadFloat();
                            float xrot = r.ReadFloat();
                            bool large = r.ReadFlag();
                            bool sweep = r.ReadFlag();
                            Vector2 end = r.ReadVec(); if (rel) end += cur;
                            ArcTo(anchors, cur, rx, ry, xrot, large, sweep, end, opt.arcToleranceDeg);
                            cur = end;
                        } while (r.PeekIsNumber());
                        break;
                    }
                    case 'Z':
                    {
                        if (anchors != null && anchors.Count >= 2)
                        {
                            // If the path explicitly returned to the start, merge the duplicate
                            // so there's no zero-length closing segment (preserve its in-tangent).
                            Anchor last = anchors[anchors.Count - 1];
                            if ((last.pos - start).sqrMagnitude < 1e-10f && anchors.Count > 2)
                            {
                                anchors[0].inT = last.inT;
                                anchors.RemoveAt(anchors.Count - 1);
                            }
                            Flush(true);
                        }
                        else anchors = null;
                        cur = start;
                        break;
                    }
                }

                // Track previous command for S/T reflection (set per-iteration; S/T set their own).
                if (C != 'S' && C != 'T') prevCmd = C;
            }

            Flush(false); // trailing open sub-path
        }

        private static void CubicTo(List<Anchor> anchors, Vector2 from, Vector2 c1, Vector2 c2, Vector2 end)
        {
            Anchor a = anchors[anchors.Count - 1];
            a.outT = c1 - from;
            anchors.Add(new Anchor { pos = end, inT = c2 - end });
        }

        private static void QuadTo(List<Anchor> anchors, Vector2 from, Vector2 qc, Vector2 end)
        {
            // Degree-elevate quadratic to cubic.
            Vector2 c1 = from + (2f / 3f) * (qc - from);
            Vector2 c2 = end  + (2f / 3f) * (qc - end);
            CubicTo(anchors, from, c1, c2, end);
        }

        // ───────────────────────── Elliptical arc → cubics ─────────────────────────

        private static void ArcTo(List<Anchor> anchors, Vector2 p0, float rx, float ry, float xAxisDeg,
                                  bool largeArc, bool sweep, Vector2 p1, float maxSegDeg)
        {
            rx = Mathf.Abs(rx); ry = Mathf.Abs(ry);
            if ((p0 - p1).sqrMagnitude < 1e-12f) return;     // coincident endpoints → arc vanishes (SVG spec)
            if (rx < 1e-6f || ry < 1e-6f)
            {
                anchors.Add(new Anchor { pos = p1 });        // zero radius → straight line
                return;
            }

            double phi = xAxisDeg * Mathf.Deg2Rad;
            double cosP = Math.Cos(phi), sinP = Math.Sin(phi);

            // Step 1: transform to ellipse-aligned space.
            double dx = (p0.x - p1.x) * 0.5, dy = (p0.y - p1.y) * 0.5;
            double x1p =  cosP * dx + sinP * dy;
            double y1p = -sinP * dx + cosP * dy;

            // Correct out-of-range radii.
            double lambda = (x1p * x1p) / (rx * rx) + (y1p * y1p) / (ry * ry);
            if (lambda > 1.0)
            {
                double s = Math.Sqrt(lambda);
                rx = (float)(rx * s); ry = (float)(ry * s);
            }

            double rx2 = (double)rx * rx, ry2 = (double)ry * ry;
            double num = rx2 * ry2 - rx2 * y1p * y1p - ry2 * x1p * x1p;
            double den = rx2 * y1p * y1p + ry2 * x1p * x1p;
            double coef = Math.Sqrt(Math.Max(0.0, num / den));
            if (largeArc == sweep) coef = -coef;

            double cxp = coef * (rx * y1p) / ry;
            double cyp = coef * -(ry * x1p) / rx;

            double cx = cosP * cxp - sinP * cyp + (p0.x + p1.x) * 0.5;
            double cy = sinP * cxp + cosP * cyp + (p0.y + p1.y) * 0.5;

            double ux = (x1p - cxp) / rx, uy = (y1p - cyp) / ry;
            double vx = (-x1p - cxp) / rx, vy = (-y1p - cyp) / ry;

            double theta1 = AngleBetween(1, 0, ux, uy);
            double dtheta = AngleBetween(ux, uy, vx, vy);
            if (!sweep && dtheta > 0) dtheta -= 2 * Math.PI;
            else if (sweep && dtheta < 0) dtheta += 2 * Math.PI;

            int segs = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs((float)(dtheta * Mathf.Rad2Deg)) / maxSegDeg));
            double delta = dtheta / segs;
            double t = (4.0 / 3.0) * Math.Tan(delta / 4.0);

            Vector2 from = p0;
            double ang = theta1;
            for (int i = 0; i < segs; i++)
            {
                double a0 = ang, a1 = ang + delta;
                EllipsePoint(cx, cy, rx, ry, cosP, sinP, a0, out double e0x, out double e0y, out double d0x, out double d0y);
                EllipsePoint(cx, cy, rx, ry, cosP, sinP, a1, out double e1x, out double e1y, out double d1x, out double d1y);

                Vector2 c1  = new Vector2((float)(e0x + t * d0x), (float)(e0y + t * d0y));
                Vector2 c2  = new Vector2((float)(e1x - t * d1x), (float)(e1y - t * d1y));
                Vector2 end = new Vector2((float)e1x, (float)e1y);

                CubicTo(anchors, from, c1, c2, end);
                from = end;
                ang = a1;
            }
        }

        private static void EllipsePoint(double cx, double cy, double rx, double ry, double cosP, double sinP,
                                         double ang, out double ex, out double ey, out double dx, out double dy)
        {
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            // Point on the (rotated) ellipse.
            double px = rx * ca, py = ry * sa;
            ex = cosP * px - sinP * py + cx;
            ey = sinP * px + cosP * py + cy;
            // Derivative w.r.t. angle (un-normalised tangent direction).
            double pdx = -rx * sa, pdy = ry * ca;
            dx = cosP * pdx - sinP * pdy;
            dy = sinP * pdx + cosP * pdy;
        }

        private static double AngleBetween(double ux, double uy, double vx, double vy)
        {
            double dot = ux * vx + uy * vy;
            double len = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
            double c = len < 1e-12 ? 1.0 : Math.Max(-1.0, Math.Min(1.0, dot / len));
            double ang = Math.Acos(c);
            if (ux * vy - uy * vx < 0) ang = -ang;
            return ang;
        }

        // ───────────────────────── Primitive elements ─────────────────────────

        private static void EmitRect(XmlElement el, Mat2D m, SvgStyle style, List<SvgContour> outC)
        {
            float x = F(el, "x"), y = F(el, "y"), w = F(el, "width"), h = F(el, "height");
            if (w <= 0 || h <= 0) return;
            float rx = el.HasAttribute("rx") ? F(el, "rx") : -1f;
            float ry = el.HasAttribute("ry") ? F(el, "ry") : -1f;
            if (rx < 0 && ry >= 0) rx = ry;
            if (ry < 0 && rx >= 0) ry = rx;
            rx = Mathf.Clamp(rx, 0, w * 0.5f);
            ry = Mathf.Clamp(ry, 0, h * 0.5f);

            var anchors = new List<Anchor>();
            if (rx <= 0 || ry <= 0)
            {
                anchors.Add(new Anchor { pos = new Vector2(x,     y)     });
                anchors.Add(new Anchor { pos = new Vector2(x + w, y)     });
                anchors.Add(new Anchor { pos = new Vector2(x + w, y + h) });
                anchors.Add(new Anchor { pos = new Vector2(x,     y + h) });
            }
            else
            {
                // Rounded rect via 4 arc corners (kappa for a quarter ellipse).
                float k = 0.5522847498f;
                Vector2 tl = new Vector2(x, y), tr = new Vector2(x + w, y),
                        br = new Vector2(x + w, y + h), bl = new Vector2(x, y + h);
                // top edge: from (x+rx,y) to (x+w-rx,y)
                AddCorner(anchors, new Vector2(tr.x - rx, tr.y), new Vector2(tr.x, tr.y + ry), tr, k);
                AddCorner(anchors, new Vector2(br.x, br.y - ry), new Vector2(br.x - rx, br.y), br, k);
                AddCorner(anchors, new Vector2(bl.x + rx, bl.y), new Vector2(bl.x, bl.y - ry), bl, k);
                AddCorner(anchors, new Vector2(tl.x, tl.y + ry), new Vector2(tl.x + rx, tl.y), tl, k);
            }
            outC.Add(BuildContour(anchors, true, m, style, el.GetAttribute("id")));
        }

        // Builds a single rounded corner: the straight-edge start anchor plus a cubic to the next edge.
        private static void AddCorner(List<Anchor> anchors, Vector2 segStart, Vector2 segEnd, Vector2 corner, float k)
        {
            // Straight-then-arc: add the straight segment start anchor, then arc to segEnd.
            anchors.Add(new Anchor { pos = segStart });
            Vector2 c1 = Vector2.Lerp(segStart, corner, k);
            Vector2 c2 = Vector2.Lerp(segEnd,   corner, k);
            CubicTo(anchors, segStart, c1, c2, segEnd);
        }

        private static void EmitEllipse(XmlElement el, Mat2D m, SvgStyle style, List<SvgContour> outC, bool circle)
        {
            float cx = F(el, "cx"), cy = F(el, "cy");
            float rx, ry;
            if (circle) { rx = ry = F(el, "r"); }
            else { rx = F(el, "rx"); ry = F(el, "ry"); }
            if (rx <= 0 || ry <= 0) return;

            float k = 0.5522847498f;
            var a = new List<Anchor>
            {
                new Anchor { pos = new Vector2(cx + rx, cy), inT = new Vector2(0,  ry * k), outT = new Vector2(0, -ry * k) },
                new Anchor { pos = new Vector2(cx, cy - ry), inT = new Vector2( rx * k, 0), outT = new Vector2(-rx * k, 0) },
                new Anchor { pos = new Vector2(cx - rx, cy), inT = new Vector2(0, -ry * k), outT = new Vector2(0,  ry * k) },
                new Anchor { pos = new Vector2(cx, cy + ry), inT = new Vector2(-rx * k, 0), outT = new Vector2( rx * k, 0) },
            };
            outC.Add(BuildContour(a, true, m, style, el.GetAttribute("id")));
        }

        private static void EmitLine(XmlElement el, Mat2D m, SvgStyle style, List<SvgContour> outC)
        {
            var a = new List<Anchor>
            {
                new Anchor { pos = new Vector2(F(el, "x1"), F(el, "y1")) },
                new Anchor { pos = new Vector2(F(el, "x2"), F(el, "y2")) },
            };
            outC.Add(BuildContour(a, false, m, style, el.GetAttribute("id")));
        }

        private static void EmitPoly(XmlElement el, Mat2D m, SvgStyle style, List<SvgContour> outC, bool close)
        {
            var nums = ReadNumberList(el.GetAttribute("points"));
            var a = new List<Anchor>();
            for (int i = 0; i + 1 < nums.Count; i += 2)
                a.Add(new Anchor { pos = new Vector2(nums[i], nums[i + 1]) });
            if (a.Count >= 2) outC.Add(BuildContour(a, close, m, style, el.GetAttribute("id")));
        }

        // ───────────────────────── Contour finishing ─────────────────────────

        private static SvgContour BuildContour(List<Anchor> anchors, bool closed, Mat2D m, SvgStyle style, string id)
        {
            var c = new SvgContour { closed = closed, id = id };
            // Line art is usually a STROKE, so prefer the stroke paint + width; otherwise fall back to fill.
            if (style.strokeSet && !style.strokeNone)
            {
                c.color = style.stroke; c.hasColor = true;
                c.lineWidth = style.strokeWidth;   // raw SVG units → scaled to world in NormalizeContours
            }
            else if (!style.fillNone)
            {
                c.color = style.fill; c.hasColor = true;
            }
            for (int i = 0; i < anchors.Count; i++)
            {
                Anchor a = anchors[i];
                Vector2 pos  = m.MultiplyPoint(a.pos);
                Vector2 inT  = m.MultiplyVector(a.inT);
                Vector2 outT = m.MultiplyVector(a.outT);
                c.points.Add(new ShapePoint((Vector3)pos, inT, outT, PointMode.Corner));
            }
            return c;
        }

        private static void NormalizeContours(List<SvgContour> contours, SvgImportOptions opt)
        {
            // Combined bounds across ALL contours (so multi-layer art stays aligned).
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in contours)
                foreach (var p in c.points)
                {
                    Vector2 xy = p.position;
                    // Skip non-finite coordinates (malformed SVG) — one NaN/Inf would poison the bounds and
                    // scale EVERY contour to NaN. (float.IsFinite is .NET 2.1+, absent in Unity 2020.3's default profile.)
                    if (float.IsNaN(xy.x) || float.IsInfinity(xy.x) || float.IsNaN(xy.y) || float.IsInfinity(xy.y)) continue;
                    min = Vector2.Min(min, xy);
                    max = Vector2.Max(max, xy);
                }
            if (min.x > max.x) return;

            Vector2 center = (min + max) * 0.5f;
            Vector2 size = max - min;
            float maxExtent = Mathf.Max(size.x, size.y);
            float scale = (opt.targetSize > 0f && maxExtent > 1e-6f) ? opt.targetSize / maxExtent : 1f;
            if (float.IsNaN(scale) || float.IsInfinity(scale)) scale = 1f;
            float fy = opt.flipY ? -1f : 1f;
            Vector2 off = opt.recenter ? center : Vector2.zero;

            for (int ci = 0; ci < contours.Count; ci++)
            {
                if (contours[ci].lineWidth >= 0f) contours[ci].lineWidth *= scale;   // stroke width → world units
                var pts = contours[ci].points;
                for (int i = 0; i < pts.Count; i++)
                {
                    ShapePoint sp = pts[i];
                    Vector2 pos = (Vector2)sp.position;
                    pos = (pos - off) * scale;
                    pos.y *= fy;
                    sp.position = new Vector3(pos.x, pos.y, 0f);
                    sp.inTangent  = new Vector2(sp.inTangent.x  * scale, sp.inTangent.y  * scale * fy);
                    sp.outTangent = new Vector2(sp.outTangent.x * scale, sp.outTangent.y * scale * fy);
                    pts[i] = sp;
                }
            }
        }

        // Replicates ShapePresets.EnsureClockwise so loaded shapes match built-in winding
        // (fill handedness + stroke normals). Reverses order AND swaps in/out tangents.
        private static void EnsureClockwise(SvgContour c)
        {
            var pts = c.points;
            int n = pts.Count;
            if (n < 3) return;
            float signedArea = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = (Vector2)pts[i].position;
                Vector2 b = (Vector2)pts[(i + 1) % n].position;
                signedArea += (b.x - a.x) * (b.y + a.y);
            }
            if (signedArea >= 0f) return;

            var rev = new List<ShapePoint>(n);
            for (int i = n - 1; i >= 0; i--)
            {
                ShapePoint p = pts[i];
                Vector2 swap = p.inTangent; p.inTangent = p.outTangent; p.outTangent = swap;
                rev.Add(p);
            }
            pts.Clear();
            pts.AddRange(rev);
        }

        // Classify each anchor's PointMode from its tangents so edit-handles behave naturally.
        private static void FinalizeModes(SvgContour c)
        {
            var pts = c.points;
            for (int i = 0; i < pts.Count; i++)
            {
                ShapePoint p = pts[i];
                bool hasIn = p.inTangent.sqrMagnitude > 1e-6f;
                bool hasOut = p.outTangent.sqrMagnitude > 1e-6f;
                if (hasIn && hasOut)
                {
                    Vector2 inDir = (-p.inTangent).normalized;   // direction leaving the point on the in side
                    Vector2 outDir = p.outTangent.normalized;
                    float align = Vector2.Dot(inDir, outDir);
                    if (align > 0.999f)
                    {
                        float dm = Mathf.Abs(p.inTangent.magnitude - p.outTangent.magnitude);
                        p.mode = dm < 1e-4f ? PointMode.Symmetric : PointMode.Smooth;
                    }
                    else p.mode = PointMode.Corner;
                }
                else p.mode = PointMode.Corner;
                pts[i] = p;
            }
        }

        private static void Decimate(SvgContour c, int maxPoints)
        {
            var pts = c.points;
            if (pts.Count <= maxPoints || maxPoints < 3) return;
            var keep = new List<ShapePoint>(maxPoints);
            int last = -1;
            float step = (float)pts.Count / maxPoints;
            for (int i = 0; i < maxPoints; i++)
            {
                int idx = Mathf.Min(pts.Count - 1, Mathf.RoundToInt(i * step));
                if (idx == last) continue;                   // skip duplicate picks when step < 1.5
                last = idx;
                ShapePoint sp = pts[idx];
                // Dropping neighbours invalidates the original Bézier handles → emit clean corners
                // rather than mis-sized tangents that would kink/flatten the curve.
                sp.inTangent = Vector2.zero;
                sp.outTangent = Vector2.zero;
                sp.mode = PointMode.Corner;
                keep.Add(sp);
            }
            pts.Clear();
            pts.AddRange(keep);
        }

        // ───────────────────────── transform attribute ─────────────────────────

        private static Mat2D ParseTransform(string s)
        {
            if (string.IsNullOrEmpty(s)) return Mat2D.Identity;
            Mat2D m = Mat2D.Identity;
            int i = 0;
            while (i < s.Length)
            {
                // read function name
                while (i < s.Length && !char.IsLetter(s[i])) i++;
                int nameStart = i;
                while (i < s.Length && char.IsLetter(s[i])) i++;
                string name = s.Substring(nameStart, i - nameStart).ToLowerInvariant();
                int open = s.IndexOf('(', i);
                if (open < 0) break;
                int close = s.IndexOf(')', open);
                if (close < 0) break;
                var args = ReadNumberList(s.Substring(open + 1, close - open - 1));
                i = close + 1;

                switch (name)
                {
                    case "matrix":
                        if (args.Count >= 6) m = m * new Mat2D(args[0], args[1], args[2], args[3], args[4], args[5]);
                        break;
                    case "translate":
                        m = m * Mat2D.Translate(args.Count > 0 ? args[0] : 0, args.Count > 1 ? args[1] : 0);
                        break;
                    case "scale":
                        float sx = args.Count > 0 ? args[0] : 1;
                        float sy = args.Count > 1 ? args[1] : sx;
                        m = m * Mat2D.Scale(sx, sy);
                        break;
                    case "rotate":
                        if (args.Count >= 3) m = m * Mat2D.Translate(args[1], args[2]) * Mat2D.Rotate(args[0]) * Mat2D.Translate(-args[1], -args[2]);
                        else if (args.Count >= 1) m = m * Mat2D.Rotate(args[0]);
                        break;
                    case "skewx":
                        if (args.Count >= 1) m = m * Mat2D.SkewX(args[0]);
                        break;
                    case "skewy":
                        if (args.Count >= 1) m = m * Mat2D.SkewY(args[0]);
                        break;
                }
            }
            return m;
        }

        // ───────────────────────── fill / colour ─────────────────────────

        // Resolved paint state, inherited down the tree (fill / stroke / stroke-width all inherit in SVG).
        private sealed class SvgStyle
        {
            public Color fill = Color.black;   // SVG default fill = black
            public bool  fillNone = false;
            public Color stroke = Color.black;
            public bool  strokeSet = false;    // an explicit stroke colour was given somewhere up the tree
            public bool  strokeNone = false;
            public float strokeWidth = 1f;     // SVG default stroke-width = 1 (user units)
            public bool  hidden = false;       // display:none / visibility:hidden / opacity:0, inherited
            public SvgStyle Clone() => (SvgStyle)MemberwiseClone();
        }

        // Collect '.class { … }' (and tag/#id) rules from every <style> element — Illustrator's
        // default SVG export puts all paint there as classes.
        private static Dictionary<string, Dictionary<string, string>> ParseCssRules(XmlElement root)
        {
            var rules = new Dictionary<string, Dictionary<string, string>>();
            foreach (XmlNode node in root.GetElementsByTagName("style"))
            {
                string css = StripCssComments(node.InnerText);
                if (string.IsNullOrEmpty(css)) continue;
                int i = 0;
                while (i < css.Length)
                {
                    int brace = css.IndexOf('{', i);
                    if (brace < 0) break;
                    int close = css.IndexOf('}', brace);
                    if (close < 0) break;
                    string selectors = css.Substring(i, brace - i);
                    var decls = ParseDeclarations(css.Substring(brace + 1, close - brace - 1));
                    foreach (string sel in selectors.Split(','))
                    {
                        string key = sel.Trim();
                        if (key.Length == 0) continue;
                        if (!rules.TryGetValue(key, out var d)) { d = new Dictionary<string, string>(); rules[key] = d; }
                        foreach (var kv in decls) d[kv.Key] = kv.Value;
                    }
                    i = close + 1;
                }
            }
            return rules;
        }

        private static string StripCssComments(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int idx;
            while ((idx = s.IndexOf("/*", StringComparison.Ordinal)) >= 0)
            {
                int end = s.IndexOf("*/", idx + 2, StringComparison.Ordinal);
                if (end < 0) return s.Substring(0, idx);
                s = s.Substring(0, idx) + s.Substring(end + 2);
            }
            return s;
        }

        private static Dictionary<string, string> ParseDeclarations(string body)
        {
            var d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(body)) return d;
            foreach (string part in body.Split(';'))
            {
                int colon = part.IndexOf(':');
                if (colon <= 0) continue;
                string k = part.Substring(0, colon).Trim().ToLowerInvariant();
                string v = part.Substring(colon + 1).Trim();
                if (k.Length > 0 && v.Length > 0) d[k] = v;
            }
            return d;
        }

        // Precedence (low → high): inherited → presentation attrs → tag → class → #id → inline style.
        private static SvgStyle ResolveStyle(XmlElement el, Dictionary<string, Dictionary<string, string>> css, SvgStyle inherited)
        {
            SvgStyle s = inherited.Clone();

            ApplyProp(s, "fill", el.GetAttribute("fill"));
            ApplyProp(s, "stroke", el.GetAttribute("stroke"));
            ApplyProp(s, "stroke-width", el.GetAttribute("stroke-width"));
            ApplyProp(s, "display", el.GetAttribute("display"));
            ApplyProp(s, "visibility", el.GetAttribute("visibility"));
            ApplyProp(s, "opacity", el.GetAttribute("opacity"));

            if (css.Count > 0)
            {
                if (el.LocalName != null && css.TryGetValue(el.LocalName, out var tagDecls))
                    foreach (var kv in tagDecls) ApplyProp(s, kv.Key, kv.Value);

                string cls = el.GetAttribute("class");
                if (!string.IsNullOrEmpty(cls))
                    foreach (string token in cls.Split(' '))
                    {
                        string t = token.Trim();
                        if (t.Length > 0 && css.TryGetValue("." + t, out var clsDecls))
                            foreach (var kv in clsDecls) ApplyProp(s, kv.Key, kv.Value);
                    }

                string id = el.GetAttribute("id");
                if (!string.IsNullOrEmpty(id) && css.TryGetValue("#" + id, out var idDecls))
                    foreach (var kv in idDecls) ApplyProp(s, kv.Key, kv.Value);
            }

            string inline = el.GetAttribute("style");
            if (!string.IsNullOrEmpty(inline))
                foreach (var kv in ParseDeclarations(inline)) ApplyProp(s, kv.Key, kv.Value);

            return s;
        }

        private static void ApplyProp(SvgStyle s, string name, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            value = value.Trim();
            switch (name)
            {
                case "fill":
                    if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) s.fillNone = true;
                    else if (TryParseColor(value, out Color fc)) { s.fill = fc; s.fillNone = false; }
                    break;
                case "stroke":
                    if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) { s.strokeNone = true; s.strokeSet = true; }
                    else if (TryParseColor(value, out Color sc)) { s.stroke = sc; s.strokeSet = true; s.strokeNone = false; }
                    break;
                case "stroke-width":
                    s.strokeWidth = Mathf.Max(0f, ParseFloat(value));
                    break;
                case "display":
                    if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) s.hidden = true;
                    else if (value.Length > 0) s.hidden = false;      // display:inline re-shows a hidden group
                    break;
                case "visibility":
                    if (value.Equals("hidden", StringComparison.OrdinalIgnoreCase) ||
                        value.Equals("collapse", StringComparison.OrdinalIgnoreCase)) s.hidden = true;
                    else if (value.Equals("visible", StringComparison.OrdinalIgnoreCase)) s.hidden = false;
                    break;
                case "opacity":
                    // Fully transparent only. A partly transparent layer is still art the user can see.
                    if (ParseFloat(value) <= 0.0001f) s.hidden = true;
                    break;
            }
        }

        private static bool TryParseColor(string s, out Color c)
        {
            c = Color.white;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s[0] == '#')
            {
                string hex = s.Substring(1);
                if (hex.Length == 3)
                    hex = "" + hex[0] + hex[0] + hex[1] + hex[1] + hex[2] + hex[2];
                if (hex.Length >= 6 &&
                    int.TryParse(hex.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rr) &&
                    int.TryParse(hex.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int gg) &&
                    int.TryParse(hex.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int bb))
                {
                    c = new Color(rr / 255f, gg / 255f, bb / 255f, 1f);
                    return true;
                }
                return false;
            }
            if (s.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
            {
                int o = s.IndexOf('('), cl = s.IndexOf(')');
                if (o >= 0 && cl > o)
                {
                    var nums = ReadNumberList(s.Substring(o + 1, cl - o - 1));
                    if (nums.Count >= 3)
                    {
                        c = new Color(nums[0] / 255f, nums[1] / 255f, nums[2] / 255f, nums.Count >= 4 ? nums[3] : 1f);
                        return true;
                    }
                }
                return false;
            }
            switch (s.ToLowerInvariant())
            {
                case "black":   c = Color.black; return true;
                case "white":   c = Color.white; return true;
                case "red":     c = Color.red; return true;
                case "green":   c = new Color(0, 0.5f, 0); return true;
                case "lime":    c = Color.green; return true;
                case "blue":    c = Color.blue; return true;
                case "yellow":  c = Color.yellow; return true;
                case "cyan":    c = Color.cyan; return true;
                case "magenta": c = Color.magenta; return true;
                case "gray":
                case "grey":    c = Color.gray; return true;
                case "orange":  c = new Color(1f, 0.65f, 0f); return true;
            }
            return false;
        }

        // ───────────────────────── helpers ─────────────────────────

        private static float F(XmlElement el, string attr)
        {
            string v = el.GetAttribute(attr);
            if (string.IsNullOrEmpty(v)) return 0f;
            // Strip unit suffixes (px, etc.) — keep the leading number.
            return ParseFloat(v);
        }

        private static float ParseFloat(string v)
        {
            int end = 0;
            bool seenDigit = false, seenDot = false, seenE = false;
            if (end < v.Length && (v[end] == '+' || v[end] == '-')) end++;
            while (end < v.Length)
            {
                char ch = v[end];
                if (ch >= '0' && ch <= '9') { seenDigit = true; end++; }
                else if (ch == '.' && !seenDot && !seenE) { seenDot = true; end++; }
                else if ((ch == 'e' || ch == 'E') && seenDigit && !seenE)
                {
                    seenE = true; end++;
                    if (end < v.Length && (v[end] == '+' || v[end] == '-')) end++;
                }
                else break;
            }
            return float.TryParse(v.Substring(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 0f;
        }

        private static List<float> ReadNumberList(string s)
        {
            var list = new List<float>();
            if (string.IsNullOrEmpty(s)) return list;
            var r = new PathReader(s);
            while (r.PeekIsNumber()) list.Add(r.ReadFloat());
            return list;
        }

        private static string StripBom(string s)
        {
            if (!string.IsNullOrEmpty(s) && s[0] == '﻿') return s.Substring(1);
            return s;
        }

        // ───────────────────────── number/command reader ─────────────────────────

        // Tokenizes SVG path data and number lists: handles packed numbers ("1.5.3",
        // "10-20"), exponents, and comma/whitespace separators.
        private sealed class PathReader
        {
            private readonly string s;
            private int i;
            public PathReader(string str) { s = str ?? ""; i = 0; }

            private void SkipSep()
            {
                while (i < s.Length)
                {
                    char ch = s[i];
                    if (ch == ' ' || ch == ',' || ch == '\t' || ch == '\n' || ch == '\r') i++;
                    else break;
                }
            }

            public bool TryReadCommand(out char cmd)
            {
                SkipSep();
                while (i < s.Length && !char.IsLetter(s[i])) i++; // skip stray chars
                if (i < s.Length && char.IsLetter(s[i])) { cmd = s[i]; i++; return true; }
                cmd = '\0'; return false;
            }

            public bool PeekIsNumber()
            {
                SkipSep();
                if (i >= s.Length) return false;
                char ch = s[i];
                return (ch >= '0' && ch <= '9') || ch == '+' || ch == '-' || ch == '.';
            }

            public float ReadFloat()
            {
                SkipSep();
                int startE = i;
                bool seenDigit = false, seenDot = false, seenE = false;
                if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                while (i < s.Length)
                {
                    char ch = s[i];
                    if (ch >= '0' && ch <= '9') { seenDigit = true; i++; }
                    else if (ch == '.' && !seenDot && !seenE) { seenDot = true; i++; }
                    else if ((ch == 'e' || ch == 'E') && seenDigit && !seenE)
                    {
                        seenE = true; i++;
                        if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                    }
                    else break;
                }
                string tok = s.Substring(startE, i - startE);
                return float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 0f;
            }

            public Vector2 ReadVec() => new Vector2(ReadFloat(), ReadFloat());

            // Arc flags are a single '0' or '1' and may be packed with no separator.
            public bool ReadFlag()
            {
                SkipSep();
                if (i < s.Length && (s[i] == '0' || s[i] == '1'))
                {
                    bool v = s[i] == '1'; i++;
                    if (i < s.Length && s[i] == ',') i++;
                    return v;
                }
                return ReadFloat() != 0f; // fallback (malformed input)
            }
        }

        // ───────────────────────── 2D affine matrix (SVG convention) ─────────────────────────

        // [ a c e ]   x' = a*x + c*y + e
        // [ b d f ]   y' = b*x + d*y + f
        private struct Mat2D
        {
            public float a, b, c, d, e, f;
            public Mat2D(float a, float b, float c, float d, float e, float f)
            { this.a = a; this.b = b; this.c = c; this.d = d; this.e = e; this.f = f; }

            public static Mat2D Identity => new Mat2D(1, 0, 0, 1, 0, 0);
            public static Mat2D Translate(float tx, float ty) => new Mat2D(1, 0, 0, 1, tx, ty);
            public static Mat2D Scale(float sx, float sy) => new Mat2D(sx, 0, 0, sy, 0, 0);
            public static Mat2D Rotate(float deg)
            {
                float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
                return new Mat2D(cs, sn, -sn, cs, 0, 0);
            }
            public static Mat2D SkewX(float deg) => new Mat2D(1, 0, Mathf.Tan(deg * Mathf.Deg2Rad), 1, 0, 0);
            public static Mat2D SkewY(float deg) => new Mat2D(1, Mathf.Tan(deg * Mathf.Deg2Rad), 0, 1, 0, 0);

            // this * other  (apply 'other' first, then 'this')
            public static Mat2D operator *(Mat2D m, Mat2D o) => new Mat2D(
                m.a * o.a + m.c * o.b,
                m.b * o.a + m.d * o.b,
                m.a * o.c + m.c * o.d,
                m.b * o.c + m.d * o.d,
                m.a * o.e + m.c * o.f + m.e,
                m.b * o.e + m.d * o.f + m.f);

            public Vector2 MultiplyPoint(Vector2 p)  => new Vector2(a * p.x + c * p.y + e, b * p.x + d * p.y + f);
            public Vector2 MultiplyVector(Vector2 v) => new Vector2(a * v.x + c * v.y,     b * v.x + d * v.y);
        }
    }
}
