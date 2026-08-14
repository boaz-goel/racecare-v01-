using UnityEngine;

namespace RacingProject.UI
{
    /// <summary>
    /// THE LAYOUT AUTHORITY — one place that decides WHERE anything on the race screen
    /// goes. `RacingHudTheme` stays the drawing layer (colors, panels, buttons); this is
    /// the placement layer. Nothing in the race HUD should read `Screen.width/height`
    /// directly any more — ask for a slot.
    ///
    /// WHY (Boaz 2026-08-03): "the buttons are just placed, with no design logic, no
    /// focus, no hierarchy." That was literally true — seventeen scripts each invented
    /// their own magic numbers, `TrackMinimapHud` hardcoded `RaceTimerHud`'s 300px width
    /// to dodge it, and two pairs of elements overlapped outright. Independent guesses
    /// cannot produce a composition, however nice each one looks alone.
    ///
    /// THE COMPOSITION
    ///   ┌── SKY BAND ─────────────────────────────────────────┐  the dead upper strip:
    ///   │ Positions      Timer + Energy          Minimap      │  information lives here
    ///   ├─────────────────────────────────────────────────────┤
    ///   │                                                     │
    ///   │                  CENTER STAGE                       │  transient, high-drama:
    ///   │            (countdown · FINISHED! · praise)          │  countdown, finish, praise
    ///   │                                                     │
    ///   ├──────────┬───────────────────────┬──────────────────┤
    ///   │  STEER   │       CLUSTER         │     CONTROL      │  the two thumbs and the
    ///   └──────────┴───────────────────────┴──────────────────┘  dial they frame
    ///
    /// Three rules the slots encode:
    ///   1. INFORMATION UP, CONTROL DOWN. Anything you read sits in the sky band;
    ///      anything you touch sits along the bottom. No element does both.
    ///   2. THE THUMBS ARE SACRED. Nothing is ever drawn inside SteerZone/ControlZone
    ///      except the controls themselves — that is what makes them findable in a corner.
    ///   3. THE CENTER IS FOR MOMENTS. Empty while driving, so when something does appear
    ///      there it means something.
    /// </summary>
    public static class HudLayout
    {
        /// <summary>Call once per OnGUI pass before reading any slot.</summary>
        public static void Refresh()
        {
            float w = Screen.width, h = Screen.height;
            if (Mathf.Approximately(w, _w) && Mathf.Approximately(h, _h)) return;
            _w = w; _h = h;
            Rebuild();
        }

        private static float _w, _h;

        // ── The measurements everything else derives from ─────────────────────
        /// <summary>Screen edge margin. One value, so every edge reads the same.</summary>
        public static float Margin { get; private set; }
        /// <summary>Height of the top information strip (the "sky band").</summary>
        public static float SkyBandHeight { get; private set; }
        /// <summary>Height of the bottom control strip.</summary>
        public static float ControlBandHeight { get; private set; }

        // ── SKY BAND: read-only information ───────────────────────────────────
        /// <summary>Standings table — top-left of the sky band.</summary>
        public static Rect Positions { get; private set; }
        /// <summary>Lap time / lap counter — top-center, the anchor of the band.</summary>
        public static Rect Timer { get; private set; }
        /// <summary>Nitro battery — directly under the timer, same column.</summary>
        public static Rect Energy { get; private set; }
        /// <summary>Track map — top-right of the sky band.</summary>
        public static Rect Minimap { get; private set; }
        /// <summary>⚙ / RESET stack — far right, clear of the minimap.</summary>
        public static Rect TopButtons { get; private set; }

        // ── CENTER STAGE: transient, one at a time ────────────────────────────
        /// <summary>Countdown, FINISHED! banner, wrong-way warning. Kept empty otherwise.</summary>
        public static Rect CenterStage { get; private set; }
        /// <summary>Praise / flow callouts — low center, above the cluster, out of the dial.</summary>
        public static Rect LowerBanner { get; private set; }

        // ── CONTROL BAND: the two thumbs and the instrument they frame ────────
        /// <summary>Left thumb: steering.</summary>
        public static Rect SteerZone { get; private set; }
        /// <summary>Right thumb: throttle / brake / nitro.</summary>
        public static Rect ControlZone { get; private set; }
        /// <summary>Speedometer cluster — centered BETWEEN the thumbs, never under one.</summary>
        public static Rect Cluster { get; private set; }

        private static void Rebuild()
        {
            float w = _w, h = _h;

            // Safe area in GUI space (y-down). On a notched phone this pulls every slot
            // inward; on a plain screen it is the full rect and changes nothing.
            Rect safe = Screen.safeArea;
            float sx = safe.x;
            float sy = h - (safe.y + safe.height);
            float sw = safe.width;
            float sh = safe.height;

            Margin = Mathf.Round(Mathf.Min(w, h) * 0.025f);
            SkyBandHeight = h * 0.15f;
            ControlBandHeight = h * 0.52f;

            float bandTop = sy + Margin;
            float contentW = sw - Margin * 2f;
            float left = sx + Margin;

            // ── Sky band: three columns. Center column is widest because the timer is
            // the thing you glance at most; the two flanks are equal so the band reads
            // symmetrical even though their contents differ.
            float sideW = contentW * 0.24f;
            float centerW = contentW - sideW * 2f - Margin * 2f;

            Positions = new Rect(left, bandTop, sideW, SkyBandHeight * 0.78f);

            float centerX = left + sideW + Margin;
            float timerH = SkyBandHeight * 0.62f;
            Timer = new Rect(centerX, bandTop, centerW, timerH);
            Energy = new Rect(centerX + centerW * 0.18f, bandTop + timerH + Margin * 0.35f,
                centerW * 0.64f, SkyBandHeight * 0.22f);

            // Minimap is square and right-aligned, with the button stack tucked beside it.
            float btnW = Mathf.Min(sideW * 0.42f, w * 0.09f);
            float mapSize = Mathf.Min(SkyBandHeight * 1.15f, sideW - btnW - Margin * 0.5f);
            float rightEdge = left + contentW;
            TopButtons = new Rect(rightEdge - btnW, bandTop, btnW, SkyBandHeight * 0.86f);
            Minimap = new Rect(TopButtons.xMin - Margin * 0.5f - mapSize, bandTop, mapSize, mapSize);

            // ── Control band: thumbs pinned to the bottom corners.
            float thumbH = h * 0.46f;
            float thumbY = h - Margin - h * 0.03f - thumbH;
            float steerW = w * 0.34f;
            float controlW = w * 0.17f;
            SteerZone = new Rect(left, thumbY, steerW, thumbH);
            ControlZone = new Rect(rightEdge - controlW, thumbY, controlW, thumbH);

            // Cluster owns the gap BETWEEN the thumbs and is centered in it — not on the
            // screen. That is why it used to look off-axis: it was centered on the screen
            // while the two controls beside it are different widths.
            float gapL = SteerZone.xMax + Margin;
            float gapR = ControlZone.xMin - Margin;
            float clusterSize = Mathf.Min(h * 0.30f, gapR - gapL);
            Cluster = new Rect((gapL + gapR - clusterSize) * 0.5f, h - Margin - clusterSize,
                clusterSize, clusterSize);

            // ── Center stage: the whole space between the two bands.
            float stageTop = bandTop + SkyBandHeight + Margin;
            float stageBottom = Cluster.yMin - Margin;
            CenterStage = Rect.MinMaxRect(left, stageTop, rightEdge,
                Mathf.Max(stageTop + h * 0.1f, stageBottom));
            LowerBanner = new Rect(CenterStage.center.x - contentW * 0.28f,
                CenterStage.yMax - h * 0.11f, contentW * 0.56f, h * 0.08f);
        }

        /// <summary>Center a fixed-size box inside a slot — for elements with a natural
        /// pixel size (badges, cards) that should sit in a slot without stretching.</summary>
        public static Rect CenterIn(Rect slot, float width, float height) =>
            new Rect(slot.center.x - width * 0.5f, slot.center.y - height * 0.5f, width, height);

        /// <summary>Top-align a fixed-height box inside a slot, full slot width.</summary>
        public static Rect TopOf(Rect slot, float height) =>
            new Rect(slot.x, slot.y, slot.width, Mathf.Min(height, slot.height));
    }
}
