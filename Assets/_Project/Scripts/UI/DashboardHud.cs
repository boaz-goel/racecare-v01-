using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    /// <summary>
    /// The DASHBOARD CLUSTER — one cute instrument pod, bottom-center (the free thumb
    /// gap between steer and pedals on phone):
    ///  • circular speedometer: colored arc, white needle, big digital km/h
    ///  • boost arc above the gauge
    ///  • LAP x/y chip with a bouncy pop animation on every lap change
    ///  • FINAL LAP: electric center banner (jittering copies + flicker + mini bolts)
    ///  • F1 countdown BEEPS (one per red light, long high beep at green)
    /// Sizes follow kart-racer conventions: gauge ≈ 23% of screen height diameter.
    /// Auto-spawned by RaceAnalytics — no scene rebuild needed.
    /// </summary>
    public class DashboardHud : MonoBehaviour
    {
        public static void Ensure()
        {
            if (FindAnyObjectByType<DashboardHud>() != null) return;
            new GameObject("DashboardHud").AddComponent<DashboardHud>();
        }

        private VehicleController _vc;
        private LapTracker _lap;
        private AudioSource _beepSrc;
        private AudioClip _beepShort, _beepLong;
        private int _lastLit;
        private bool _beepedGreen;

        private int _shownLap = -1;
        private float _lapPopT = 10f;
        private float _finalLapT = 10f;
        private float _checkpointFlashT = 10f; // ART_DIRECTION §3.2: gate flash + HUD pulse, 0.2s
        private Transform _playerRoot;
        private GUIStyle _kmh, _kmhUnit, _lapStyle, _finalStyle;
        private Texture2D _circle;

        private void Start()
        {
            var carGo = GameObject.Find("PlayerCar");
            _vc = carGo != null ? carGo.GetComponent<VehicleController>() : null;
            _playerRoot = carGo != null ? carGo.transform : null;
            var rm = GameObject.Find("RaceManager");
            _lap = rm != null ? rm.GetComponent<LapTracker>() : null;

            _beepSrc = gameObject.AddComponent<AudioSource>();
            _beepSrc.playOnAwake = false;
            _beepSrc.spatialBlend = 0f;
            _beepSrc.volume = 0f; // audio disabled

            foreach (var cp in FindObjectsByType<RacingProject.Track.Checkpoint>(FindObjectsSortMode.None))
                cp.Passed += OnCheckpointPassed;
        }

        private void OnDestroy()
        {
            foreach (var cp in FindObjectsByType<RacingProject.Track.Checkpoint>(FindObjectsSortMode.None))
                if (cp != null) cp.Passed -= OnCheckpointPassed;
        }

        // ── Cached per-frame text (GC: the HUD was allocating ~44 MB per perf window) ──
        private readonly string[] _dialNumerals = new string[9];
        private float _numeralsForMaxKmh = -1f;
        private int _shownKmh = int.MinValue;
        private string _kmhText = "0";
        private int _shownGear = -1;
        private string _gearText = "1";

        private void EnsureDialNumerals(float maxKmh)
        {
            if (Mathf.Approximately(maxKmh, _numeralsForMaxKmh)) return;
            _numeralsForMaxKmh = maxKmh;
            for (int i = 0; i <= 8; i++)
                _dialNumerals[i] = (Mathf.RoundToInt(maxKmh * (i / 8f) / 10f) * 10).ToString();
        }

        /// <summary>Whole-number readouts change a few hundred times a race but are drawn
        /// 120×/second — so the string is only rebuilt when the number actually moves.</summary>
        private string KmhText(float kmh)
        {
            int v = Mathf.RoundToInt(kmh);
            if (v != _shownKmh) { _shownKmh = v; _kmhText = v.ToString(); }
            return _kmhText;
        }

        private string GearText(int gear)
        {
            if (gear != _shownGear) { _shownGear = gear; _gearText = gear.ToString(); }
            return _gearText;
        }

        private void OnCheckpointPassed(RacingProject.Track.Checkpoint cp, Collider other)
        {
            if (cp.IsFinishLine) return; // finish line gets its own race-end juice
            if (other == null || _playerRoot == null || other.transform.root != _playerRoot) return;
            _checkpointFlashT = 0f;
        }

        private void Update()
        {
            // F1 countdown beeps off the countdown HUD's public state
            int lit = RaceCountdownHud.LitLights;
            if (lit > _lastLit && !RaceCountdownHud.Released)
                _beepSrc.PlayOneShot(_beepShort);
            _lastLit = lit;
            if (RaceCountdownHud.Released && !_beepedGreen)
            {
                _beepedGreen = true;
                _beepSrc.PlayOneShot(_beepLong);
            }

            // lap change → pop animation (+ FINAL LAP banner on the last one)
            if (_lap != null && _lap.CurrentLap != _shownLap)
            {
                bool isFinal = _lap.CurrentLap == _lap.TotalLaps - 1 && _lap.CurrentLap > 0;
                if (_shownLap >= 0) _lapPopT = 0f;
                if (isFinal) _finalLapT = 0f;
                _shownLap = _lap.CurrentLap;
            }
            _lapPopT += Time.deltaTime;
            _finalLapT += Time.deltaTime;
            _checkpointFlashT += Time.deltaTime;
        }

        private void OnGUI()
        {
            if (_vc == null) return;
            float w = Screen.width, h = Screen.height;
            EnsureStyles(h);

            // ── WATCH CHRONOGRAPH SPEEDOMETER ──
            float R = h * 0.095f;
            Vector2 c = new Vector2(w * 0.56f, h * 0.87f);
            // APEX (Boaz: "the colors need to become much more professional and
            // correct") — the dial had a WHITE face, flatly violating "silhouette on
            // deep carbon, never a bright dominant field." Flips to a dark Panel
            // Indigo face with light (not dark) text, Ignition Magenta needle.
            var silver = new Color(0.82f, 0.83f, 0.85f);
            var faceCol = new Color(0.137f, 0.102f, 0.220f, 0.97f); // Panel Indigo #231A38
            var darkText = new Color(0.961f, 0.941f, 1f);           // Xenon White (light-on-dark now)
            var needleCol = new Color(1f, 0.122f, 0.42f);           // Ignition Magenta #FF1F6B
            var orange = RacingHudTheme.AccentOrange;

            // watch case shadow + face
            GUI.DrawTexture(new Rect(c.x - R * 1.05f, c.y - R * 1.05f + 4f, R * 2.1f, R * 2.1f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0f, 0f, 0.02f, 0.45f), 0f, R * 1.05f);
            // outer bezel (dark ring)
            GUI.DrawTexture(new Rect(c.x - R * 1.05f, c.y - R * 1.05f, R * 2.1f, R * 2.1f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.12f, 0.11f, 0.13f), 0f, R * 1.05f);
            // inner chrome ring
            GUI.DrawTexture(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0f, silver, 0f, R);
            // white face
            GUI.DrawTexture(new Rect(c.x - R * 0.94f, c.y - R * 0.94f, R * 1.88f, R * 1.88f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, faceCol, 0f, R * 0.94f);

            float maxKmh = (_vc.Data != null ? _vc.Data.maxSpeed : 91.7f) * 3.6f;
            float kmh = _vc.CurrentSpeed * 3.6f;
            float t01 = Mathf.Clamp01(kmh / maxKmh);

            // tick marks — fine watch style
            for (int i = 0; i <= 40; i++)
            {
                float f = i / 40f;
                float ang = Mathf.Lerp(-225f, 45f, f);
                bool major = i % 5 == 0;
                Color tc = f > 0.85f ? new Color(1f, 0.231f, 0.231f, 0.9f) : darkText; // APEX danger red #FF3B3B
                if (!major) tc = new Color(tc.r, tc.g, tc.b, 0.35f);
                DrawRotatedRect(c, ang, major ? R * 0.78f : R * 0.84f,
                    new Vector2(major ? R * 0.12f : R * 0.06f, major ? R * 0.025f : R * 0.015f), tc);
            }

            // numerals at major positions
            _kmhUnit.fontSize = Mathf.RoundToInt(R * 0.16f);
            _kmhUnit.normal.textColor = darkText;
            // Dial numerals: fixed for a given top speed, but this loop was calling
            // val.ToString() nine times per OnGUI event — ~1 080 throwaway strings a
            // second for text that never changes. Built once, rebuilt only if the car's
            // top speed does.
            EnsureDialNumerals(maxKmh);
            for (int i = 0; i <= 8; i++)
            {
                float f = i / 8f;
                float rad = Mathf.Lerp(-225f, 45f, f) * Mathf.Deg2Rad;
                Vector2 p = c + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * R * 0.62f;
                GUI.Label(new Rect(p.x - R * 0.18f, p.y - R * 0.1f, R * 0.36f, R * 0.2f),
                    _dialNumerals[i], _kmhUnit);
            }

            // thin orange arc showing current speed
            for (int i = 0; i <= 60; i++)
            {
                float f = i / 60f;
                if (f > t01) break;
                float ang = Mathf.Lerp(-225f, 45f, f);
                DrawRotatedRect(c, ang, R * 0.90f,
                    new Vector2(R * 0.03f, R * 0.018f), orange);
            }

            // needle — thin, elegant, watch-style
            float nAng = Mathf.Lerp(-225f, 45f, t01);
            DrawRotatedRect(c, nAng, R * 0.08f, new Vector2(R * 0.72f, R * 0.018f), needleCol);
            // center axis
            GUI.DrawTexture(new Rect(c.x - R * 0.055f, c.y - R * 0.055f, R * 0.11f, R * 0.11f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.12f, 0.11f, 0.13f), 0f, R * 0.055f);
            GUI.DrawTexture(new Rect(c.x - R * 0.035f, c.y - R * 0.035f, R * 0.07f, R * 0.07f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, silver, 0f, R * 0.035f);

            // digital speed readout — below center. Checkpoint pulses it 1.15→1.0 over 0.2s
            // (ART_DIRECTION §3.2 "HUD timer pulses") since this is the live numeric readout.
            float cpPulse = _checkpointFlashT < 0.2f
                ? Mathf.Lerp(1.15f, 1.0f, _checkpointFlashT / 0.2f) : 1f;
            _kmh.normal.textColor = darkText;
            int baseKmhSize = _kmh.fontSize;
            _kmh.fontSize = Mathf.RoundToInt(baseKmhSize * cpPulse);
            GUI.Label(new Rect(c.x - R, c.y + R * 0.22f, R * 2f, R * 0.42f),
                KmhText(kmh), _kmh);
            _kmh.fontSize = baseKmhSize;
            _kmhUnit.fontSize = Mathf.RoundToInt(R * 0.13f);
            _kmhUnit.normal.textColor = RacingHudTheme.TextMuted; // Slate Haze — was dark-on-white, now needs light-on-dark
            GUI.Label(new Rect(c.x - R, c.y + R * 0.56f, R * 2f, R * 0.2f), "KM/H", _kmhUnit);

            // ── GEAR INDICATOR (auto-gear SLD) — small sub-dial at 3 o'clock ──
            // Read the gear from the engine's OWN model, so the dial and the sound agree.
            // These were two unrelated formulas until 2026-08-06 — the dial said 3 while
            // the engine glided through a rev range that had no gears in it at all.
            var rpmModel = GameFlow.ProceduralEngineAudio.PlayerRpm;
            int gear = rpmModel != null
                ? rpmModel.GearDisplay
                : Mathf.Clamp(Mathf.FloorToInt(t01 * 6f) + 1, 1, 6);
            float gr = R * 0.22f;
            Vector2 gc = new Vector2(c.x + R * 0.45f, c.y - R * 0.35f);
            GUI.DrawTexture(new Rect(gc.x - gr, gc.y - gr, gr * 2f, gr * 2f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                faceCol, 0f, gr); // APEX: same dark Panel Indigo as the main dial
            GUI.DrawTexture(new Rect(gc.x - gr, gc.y - gr, gr * 2f, gr * 2f),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, gr * 0.08f,
                new Color(0.6f, 0.59f, 0.62f), gr, 0f);
            _kmh.fontSize = Mathf.RoundToInt(gr * 1.1f);
            _kmh.normal.textColor = darkText;
            GUI.Label(new Rect(gc.x - gr, gc.y - gr * 0.7f, gr * 2f, gr * 1.4f),
                GearText(gear), _kmh);
            _kmhUnit.fontSize = Mathf.RoundToInt(gr * 0.4f);
            _kmhUnit.normal.textColor = RacingHudTheme.TextMuted; // Slate Haze — was dark-on-white, now needs light-on-dark
            GUI.Label(new Rect(gc.x - gr, gc.y + gr * 0.5f, gr * 2f, gr * 0.6f), "GEAR", _kmhUnit);

            // ── ENERGY battery arc — above the dial ──
            float energy01 = _vc.Energy != null ? _vc.Energy.Energy01 : 0f;
            bool energyFull = _vc.Energy != null && _vc.Energy.HasCharge;
            bool energyBurst = _vc.Energy != null && _vc.Energy.BurstActive;
            Color energyCol = energyBurst
                ? Color.Lerp(RacingHudTheme.AccentCyan, Color.white, Mathf.PingPong(Time.time * 3f, 1f))
                : energyFull
                    ? Color.Lerp(RacingHudTheme.AccentCyan, Color.white, Mathf.PingPong(Time.time * 1.6f, 0.6f))
                    : RacingHudTheme.AccentCyan;
            for (int i = 0; i < 12; i++)
            {
                float f = i / 11f;
                float ang = Mathf.Lerp(-165f, -15f, f);
                Color bc = f <= energy01 ? energyCol : new Color(1f, 1f, 1f, 0.12f); // dim on dark face now
                DrawRotatedRect(c, ang, R * 1.12f, new Vector2(R * 0.08f, R * 0.03f), bc);
            }

            // FLOW halo
            var flow = RacingProject.Vehicle.CleanFlowSystem.Player;
            if (flow != null && flow.Flow01 > 0.01f)
            {
                int fticks = Mathf.CeilToInt(flow.Flow01 * 26f);
                for (int i = 0; i < fticks; i++)
                {
                    float ff = i / 25f;
                    DrawRotatedRect(c, Mathf.Lerp(-225f, 45f, ff), R * 1.22f,
                        new Vector2(R * 0.06f, R * 0.02f), new Color(1f, 0.541f, 0f, 0.7f));
                }
                _kmhUnit.fontSize = Mathf.RoundToInt(R * 0.15f);
                _kmhUnit.normal.textColor = new Color(1f, 0.541f, 0f); // Afterburn Amber
                GUI.Label(new Rect(c.x - R, c.y + R * 0.96f, R * 2f, R * 0.25f),
                    $"FLOW +{Mathf.RoundToInt(flow.Flow01 * 20f)}%", _kmhUnit);
            }

            // ---------- LAP chip with pop ----------
            if (_lap != null && _lap.TotalLaps > 0)
            {
                float pop = _lapPopT < 0.7f
                    ? 1f + Mathf.Sin(Mathf.Clamp01(_lapPopT / 0.7f) * Mathf.PI) * 0.55f : 1f;
                float wob = _lapPopT < 0.7f ? Mathf.Sin(_lapPopT * 28f) * 7f * (0.7f - _lapPopT) : 0f;
                int shownNum = Mathf.Clamp(_lap.CurrentLap + 1, 1, _lap.TotalLaps);
                string txt = $"LAP {shownNum}/{_lap.TotalLaps}";
                // parked LEFT of the cluster — it was clipping the dial's corner on phone
                var chip = new Rect(c.x - R * (2.35f + 0.85f * (pop - 1f)), c.y - R * 1.42f - (pop - 1f) * 14f,
                    R * 1.7f * pop, R * 0.42f * pop);
                Color face = _lapPopT < 0.7f ? RacingHudTheme.AccentYellow
                    : new Color(0.08f, 0.06f, 0.12f, 0.88f);
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(wob, chip.center);
                GUI.DrawTexture(chip, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    face, 0f, chip.height * 0.5f);
                _lapStyle.fontSize = Mathf.RoundToInt(chip.height * 0.62f);
                _lapStyle.normal.textColor = _lapPopT < 0.7f
                    ? new Color(0.1f, 0.05f, 0.02f) : RacingHudTheme.TextPrimary;
                GUI.Label(chip, txt, _lapStyle);
                GUI.matrix = m;
            }

            // ---------- FINAL LAP electric banner ----------
            if (_finalLapT < 2.6f) DrawFinalLap(w, h, _finalLapT);

            // ---------- CHECKPOINT gate flash: Electric Violet, fades over 0.2s ----------
            if (_checkpointFlashT < 0.2f)
            {
                float a = (1f - _checkpointFlashT / 0.2f) * 0.28f;
                GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture,
                    ScaleMode.StretchToFill, true, 0f, RacingHudTheme.AccentCyan * new Color(1, 1, 1, a), 0f, 0f);
            }

            // (wheel calibration UI removed — confirmed fixed 2026-07-06; O key still
            // cycles orientations in the editor if a future wheel mesh ever needs it)
        }

        private void DrawFinalLap(float w, float h, float t)
        {
            float inT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f));
            float outA = t > 2.1f ? 1f - (t - 2.1f) / 0.5f : 1f;
            float scale = Mathf.Lerp(2.6f, 1f, inT);
            var rect = new Rect(0f, h * 0.24f - (1f - outA) * 30f, w, h * 0.16f);
            _finalStyle.fontSize = Mathf.RoundToInt(h * 0.105f * scale);

            var rng = new System.Random((int)(Time.time * 30f));
            // electric ghost copies
            for (int i = 0; i < 4; i++)
            {
                float dx = (float)(rng.NextDouble() * 2 - 1) * 7f;
                float dy = (float)(rng.NextDouble() * 2 - 1) * 5f;
                _finalStyle.normal.textColor = (i % 2 == 0
                    ? RacingHudTheme.AccentCyan : RacingHudTheme.AccentYellow)
                    * new Color(1, 1, 1, 0.35f * outA);
                GUI.Label(new Rect(rect.x + dx, rect.y + dy, rect.width, rect.height),
                    "FINAL LAP", _finalStyle);
            }
            // core text, flickering
            float flick = rng.NextDouble() > 0.12 ? 1f : 0.55f;
            _finalStyle.normal.textColor = Color.white * new Color(1, 1, 1, flick * outA);
            GUI.Label(rect, "FINAL LAP", _finalStyle);

            // little lightning bolts around the words
            for (int i = 0; i < 7; i++)
            {
                float bx = w * 0.5f + (float)(rng.NextDouble() * 2 - 1) * w * 0.24f;
                float by = rect.y + (float)rng.NextDouble() * rect.height;
                float ang = (float)rng.NextDouble() * 360f;
                DrawRotatedRect(new Vector2(bx, by), ang, 12f,
                    new Vector2(20f + (float)rng.NextDouble() * 26f, 2.4f),
                    RacingHudTheme.AccentCyan * new Color(1, 1, 1, 0.8f * outA));
            }
        }

        /// <summary>Rect rotated around a pivot at distance along the angle — the gauge
        /// tick / needle / lightning primitive.</summary>
        private static void DrawRotatedRect(Vector2 pivot, float angleDeg, float dist,
            Vector2 size, Color color)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(angleDeg, pivot);
            GUI.DrawTexture(new Rect(pivot.x + dist, pivot.y - size.y * 0.5f, size.x, size.y),
                Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, size.y * 0.4f);
            GUI.matrix = m;
        }

        private void EnsureStyles(float h)
        {
            if (_kmh != null) return;
            _kmh = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(h * 0.052f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _kmhUnit = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(h * 0.02f), alignment = TextAnchor.MiddleCenter };
            _kmhUnit.normal.textColor = RacingHudTheme.TextMuted;
            _lapStyle = new GUIStyle(GUI.skin.label)
            { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _finalStyle = new GUIStyle(GUI.skin.label)
            { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            // Speed, lap chip and FINAL LAP are headline numbers — the display face.
            // `_kmhUnit` ("KM/H", "GEAR") is a label and stays on the neutral body face.
            foreach (var s in new[] { _kmh, _lapStyle, _finalStyle })
                RacingHudTheme.ApplyDisplayFont(s);
        }

        private static AudioClip MakeBeep(float hz, float seconds)
        {
            int rate = 44100;
            int n = Mathf.Max(1, (int)(rate * seconds));
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(1f - i / (float)n) * Mathf.Clamp01(i / (rate * 0.005f));
                data[i] = Mathf.Sin(2f * Mathf.PI * hz * t) * env * 0.5f;
            }
            var clip = AudioClip.Create($"beep{hz}", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
