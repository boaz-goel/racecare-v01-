using UnityEngine;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    /// <summary>
    /// ENERGY METER — the big, unmistakable battery readout (Boaz: "show the energy
    /// fill clearly to the player"). A wide bar centered just under the race timer.
    /// The small dial arc (DashboardHud) and the Remote's edge column stay as
    /// glanceable hints; THIS is the headline gauge:
    ///   · charging  → cyan fill, live % on the right
    ///   · FULL      → gold pulse + "READY — TAP NITRO" and a soft halo (tap-ready)
    ///   · bursting  → white-hot, draining live with the timer
    ///   · after a hit → the fill flashes red during the earn-freeze
    /// Cyan→gold→white is the energy colour language, kept distinct from the red UI
    /// chrome so it reads instantly. Hidden until the lights go green so it never
    /// clashes with the countdown. Auto-spawned by RaceAnalytics next to DashboardHud
    /// — no scene rebuild needed.
    /// </summary>
    public class EnergyMeterHud : MonoBehaviour
    {
        public static void Ensure()
        {
            if (FindAnyObjectByType<EnergyMeterHud>() != null) return;
            new GameObject("EnergyMeterHud").AddComponent<EnergyMeterHud>();
        }

        private VehicleController _vc;
        private GUIStyle _label, _status;

        // WEB-STYLE FLOW (Boaz): the fill is a seamless scrolling gradient — the
        // energy visibly STREAMS through the bar instead of sitting as flat color.
        private static Texture2D _flowTex;
        private static Texture2D FlowTex()
        {
            if (_flowTex != null) return _flowTex;
            const int W = 128;
            _flowTex = new Texture2D(W, 1, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[W];
            for (int x = 0; x < W; x++)
            {
                float t = x / (float)W;
                float wave = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f); // seamless loop
                px[x] = Color.Lerp(new Color(0.16f, 0.68f, 0.82f), new Color(0.55f, 1f, 1f), wave);
            }
            _flowTex.SetPixels(px);
            _flowTex.Apply();
            return _flowTex;
        }

        private void EnsureCar()
        {
            if (_vc != null) return;
            var go = GameObject.Find("PlayerCar");
            _vc = go != null ? go.GetComponent<VehicleController>() : null;
        }

        private void EnsureStyles(float h)
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.023f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _status = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.023f),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            if (RacingHudTheme.UiFont != null)
            {
                _label.font = RacingHudTheme.UiFont;
                _status.font = RacingHudTheme.UiFont;
            }
        }

        private void OnGUI()
        {
            EnsureCar();
            var battery = _vc != null ? _vc.Energy : null;
            if (battery == null) return;
            if (RacingProject.Track.RaceStartGate.IsLocked) return;

            float w = Screen.width, h = Screen.height;
            EnsureStyles(h);

            float energy01 = Mathf.Clamp01(battery.Energy01);
            bool full = battery.HasCharge; // ready-to-fire glow, not "bank maxed"
            bool bursting = battery.BurstActive;
            bool hitFreeze = battery.HitCooldownRemaining > 0f;

            var cyan = RacingHudTheme.AccentCyan;
            var gold = RacingHudTheme.AccentLime; // APEX: "boost-ready" reads as Redline Lime, not gold

            // geometry: compact cell battery, centered below race timer
            const int CELLS = 10;
            float cellH = Mathf.Max(14f, h * 0.022f);
            float cellW = Mathf.Max(8f, h * 0.013f);
            float gap = Mathf.Max(2f, cellW * 0.18f);
            float totalW = CELLS * cellW + (CELLS - 1) * gap;
            float frameP = 3f;
            float frameW = totalW + frameP * 2f;
            float frameH = cellH + frameP * 2f;
            float bx = (w - frameW) * 0.5f;
            float by = h * 0.125f;
            float tipW = 4f;
            float tipH = frameH * 0.4f;
            float rad = 4f;

            // state color
            Color cellCol = bursting
                ? Color.Lerp(cyan, Color.white, Mathf.PingPong(Time.time * 4f, 1f))
                : full
                    ? Color.Lerp(gold, Color.white, Mathf.PingPong(Time.time * 2f, 0.5f))
                    : cyan;
            if (hitFreeze)
                cellCol = Color.Lerp(cellCol, new Color(1f, 0.25f, 0.20f), 0.6f);

            // ready glow behind frame
            if (full && !bursting)
            {
                float g = 0.15f + Mathf.PingPong(Time.time * 1.5f, 0.25f);
                GUI.DrawTexture(new Rect(bx - 6f, by - 6f, frameW + tipW + 12f, frameH + 12f),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(gold.r, gold.g, gold.b, g), 0f, rad + 6f);
            }

            // metallic frame
            var frameDark = new Color(0.12f, 0.11f, 0.13f, 0.95f);
            var frameSilver = new Color(0.72f, 0.73f, 0.76f);
            GUI.DrawTexture(new Rect(bx - 1f, by - 1f, frameW + 2f, frameH + 2f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, frameSilver, 0f, rad + 1f);
            GUI.DrawTexture(new Rect(bx, by, frameW, frameH),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, frameDark, 0f, rad);
            // battery tip (positive terminal)
            GUI.DrawTexture(new Rect(bx + frameW, by + (frameH - tipH) * 0.5f, tipW, tipH),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, frameSilver, 0f, 2f);

            // individual cells
            int litCells = Mathf.RoundToInt(energy01 * CELLS);
            for (int i = 0; i < CELLS; i++)
            {
                float cx = bx + frameP + i * (cellW + gap);
                float cy = by + frameP;
                bool lit = i < litCells;
                Color cc;
                if (lit)
                {
                    float f = i / (float)(CELLS - 1);
                    cc = Color.Lerp(cellCol * 0.7f, cellCol, f);
                    if (bursting)
                        cc = Color.Lerp(cc, Color.white, Mathf.PingPong(Time.time * 5f + i * 0.3f, 0.4f));
                }
                else
                {
                    cc = new Color(0.2f, 0.2f, 0.22f, 0.5f);
                }
                GUI.DrawTexture(new Rect(cx, cy, cellW, cellH),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, cc, 0f, 2f);
            }

            // percentage / status text right of battery — CHARGE BANK: show how many
            // turbo charges are banked (x0-x5) once at least one is ready; otherwise the
            // live % progress toward the next one.
            float textX = bx + frameW + tipW + 6f;
            string status = bursting ? "BOOST!"
                : full ? $"x{battery.Charges} READY"
                : Mathf.RoundToInt(energy01 * 100f) + "%";
            _status.normal.textColor = bursting ? Color.white : full ? gold : new Color(0.78f, 0.95f, 1f, 0.9f);
            _status.fontSize = Mathf.RoundToInt(frameH * 0.55f);
            _status.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(textX, by, h * 0.12f, frameH), status, _status);
        }
    }
}
