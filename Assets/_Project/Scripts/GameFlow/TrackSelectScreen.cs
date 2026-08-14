using UnityEngine;
using RacingProject.UI;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// TRACK SELECT — its own screen between the garage and the race (Boaz 2026-08-07:
    /// "take track selection out of the garage, add a screen with a table of tracks and a
    /// visual for each one").
    ///
    /// It used to be a 2×2 grid of grey text buttons tucked in the corner of the garage,
    /// competing with the car for attention and telling the player nothing about where
    /// they were about to drive. A track is a place — it deserves a card, a colour and a
    /// sentence, and it deserves the whole screen while you choose it.
    ///
    /// Each card carries:
    ///  · the world's own hue, so the tracks are told apart by COLOUR before any reading
    ///  · a drawn circuit outline, so the shape of the lap is visible at a glance
    ///  · a one-line character note — what this place asks of you, not what it looks like
    ///
    /// Drawn in IMGUI to match every other screen in this project, and opened as an overlay
    /// rather than a new scene so nothing has to be added to the build settings.
    /// </summary>
    public sealed class TrackSelectScreen : MonoBehaviour
    {
        public readonly struct Track
        {
            public readonly string Scene, Name, Note;
            public readonly Color Hue;
            public readonly int Shape;   // seed for the drawn outline
            public Track(string scene, string name, string note, Color hue, int shape)
            { Scene = scene; Name = name; Note = note; Hue = hue; Shape = shape; }
        }

        // Colours are each world's OWN identity hue, not the APEX accent set — those stay
        // reserved for meaning (ART_DIRECTION §1.2). Notes describe the DRIVING, because
        // that is the thing the player is actually choosing between.
        private static readonly Track[] Tracks =
        {
            new Track("Race_PirateIsland", "PIRATE ISLAND",
                      "Coast road. Long sight lines, sand on the exits.",
                      new Color(0.31f, 0.85f, 0.78f), 3),
            new Track("Race_TropicanaDownhill", "TROPICANA",
                      "Downhill. Speed you did not ask for.",
                      new Color(0.56f, 0.83f, 0.18f), 5),
            new Track("Race_VulturePass", "VULTURE PASS",
                      "Mountain pass. Blind crests, no room.",
                      new Color(0.79f, 0.48f, 0.27f), 7),
            new Track("Race_DriftwoodBay", "DRIFTWOOD BAY",
                      "Bay circuit. Wide, flowing, forgiving.",
                      new Color(0.36f, 0.60f, 0.90f), 2),
            new Track("Race_VolcanoLava", "VOLCANO",
                      "Basalt. Dark road, bright cracks.",
                      new Color(0.90f, 0.35f, 0.24f), 11),
            new Track("Race_StaticAlley", "STATIC ALLEY",
                      "Tight street loop. Every metre is a decision.",
                      new Color(0.62f, 0.42f, 0.95f), 13),
        };

        private static bool _open;
        /// <summary>True while this screen owns the display. GarageCarSelector checks it
        /// and skips its own OnGUI — two IMGUI screens drawing at once left the garage
        /// panels sitting on top of the cards (Boaz 2026-08-07). IMGUI has no z-order
        /// between components, so the one underneath has to stand down deliberately.</summary>
        public static bool IsOpen => _open;

        private int _hover = -1;
        private GUIStyle _title, _cardName, _note;

        public static void Open()
        {
            if (_open) return;
            var go = new GameObject("TrackSelectScreen");
            go.AddComponent<TrackSelectScreen>();
            _open = true;
        }

        private void OnDestroy() => _open = false;

        private void EnsureStyles(float h)
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.048f),
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            _cardName = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.026f),
                alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold,
                normal = { textColor = RacingHudTheme.TextPrimary }
            };
            _note = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(h * 0.017f),
                alignment = TextAnchor.UpperLeft, wordWrap = true,
                normal = { textColor = RacingHudTheme.TextMuted }
            };
        }

        private void OnGUI()
        {
            float w = Screen.width, h = Screen.height;
            EnsureStyles(h);

            // full-screen dim — this screen owns the moment, nothing behind it competes
            GUI.color = new Color(0.043f, 0.031f, 0.075f, 0.97f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(0, h * 0.04f, w, h * 0.08f), "CHOOSE YOUR ROAD", _title);

            // 3 × 2 grid of cards
            const int cols = 3, rows = 2;
            float padX = w * 0.05f, padY = h * 0.16f;
            float gapX = w * 0.02f, gapY = h * 0.04f;
            float cw = (w - padX * 2f - gapX * (cols - 1)) / cols;
            float ch = (h * 0.66f - gapY * (rows - 1)) / rows;

            for (int i = 0; i < Tracks.Length && i < cols * rows; i++)
            {
                var r = new Rect(padX + (i % cols) * (cw + gapX),
                                 padY + (i / cols) * (ch + gapY), cw, ch);
                DrawCard(r, Tracks[i], i);
            }

            float bw = w * 0.20f, bh = h * 0.09f;
            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.5f - bw * 0.5f, h * 0.87f, bw, bh),
                "START RACE", RacingHudTheme.AccentOrange))
            {
                MenuUiAudio.PlayConfirm();
                LoadingScreenController.NextScene = GameSession.SelectedTrack;
                var s = GameFlowSettings.Instance;
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    s != null ? s.loadingScene : "Loading");
            }
            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.03f, h * 0.87f, w * 0.12f, bh),
                "BACK", new Color(0.4f, 0.12f, 0.2f)))
            {
                MenuUiAudio.PlayClick();
                Destroy(gameObject);
            }
        }

        private void DrawCard(Rect r, Track t, int index)
        {
            bool selected = GameSession.SelectedTrack == t.Scene;
            bool hover = r.Contains(Event.current.mousePosition);
            if (hover) _hover = index;

            // card body — dark, so the world hue on it reads
            GUI.color = selected ? new Color(0.13f, 0.11f, 0.20f, 1f)
                                 : new Color(0.09f, 0.075f, 0.135f, 1f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);

            // the world's hue as a top band + a full border when chosen: colour is the
            // fastest thing the eye sorts, faster than any label
            GUI.color = t.Hue;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, r.height * 0.035f), Texture2D.whiteTexture);
            if (selected || hover)
            {
                float b = selected ? 3f : 1.5f;
                GUI.DrawTexture(new Rect(r.x, r.yMax - b, r.width, b), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.x, r.y, b, r.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.xMax - b, r.y, b, r.height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            DrawCircuit(new Rect(r.x + r.width * 0.10f, r.y + r.height * 0.10f,
                                 r.width * 0.80f, r.height * 0.52f), t, selected);

            GUI.Label(new Rect(r.x + 14f, r.y + r.height * 0.66f, r.width - 28f, r.height * 0.14f),
                      t.Name, _cardName);
            GUI.Label(new Rect(r.x + 14f, r.y + r.height * 0.80f, r.width - 28f, r.height * 0.18f),
                      t.Note, _note);

            if (hover && Event.current.type == EventType.MouseDown)
            {
                GameSession.SelectedTrack = t.Scene;
                PlayerPrefs.Save();
                MenuUiAudio.PlayClick();
                Event.current.Use();
            }
        }

        /// <summary>
        /// A circuit outline drawn from the track's shape seed.
        ///
        /// HONEST LABEL: this is a distinctive placeholder, not the real lap. Each track
        /// gets a stable, recognisably different loop so the cards are told apart at a
        /// glance — but the real outline lives in the generator's `_waypoints.txt` sidecar
        /// and is not readable from here yet. Wiring that in is the next step, and until it
        /// is, nothing on this card claims to be a measured racing line.
        /// </summary>
        private static void DrawCircuit(Rect box, Track t, bool selected)
        {
            const int N = 72;
            var pts = new Vector2[N];
            float cx = box.center.x, cy = box.center.y;
            float rx = box.width * 0.42f, ry = box.height * 0.42f;

            for (int i = 0; i < N; i++)
            {
                float a = (i / (float)N) * Mathf.PI * 2f;
                // two harmonics keyed off the seed — enough to make every loop distinct
                float wob = 1f
                    + 0.22f * Mathf.Sin(a * (2 + t.Shape % 3) + t.Shape)
                    + 0.13f * Mathf.Sin(a * (3 + t.Shape % 4) + t.Shape * 1.7f);
                pts[i] = new Vector2(cx + Mathf.Cos(a) * rx * wob,
                                     cy + Mathf.Sin(a) * ry * wob);
            }

            // dark casing under a bright ribbon — the same two-pass trick the minimap uses,
            // so the line survives wherever it crosses the card's own colour
            // Thicker (Boaz 2026-08-07). At 2.6 px the outline was a hairline on a phone —
            // the card's whole job is to be readable at a glance, and a track shape you
            // have to lean in for is not doing it.
            for (int pass = 0; pass < 2; pass++)
            {
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, 0.6f)
                                      : (selected ? Color.white : new Color(0.78f, 0.78f, 0.85f, 0.95f));
                float th = pass == 0 ? 11f : 6.5f;
                for (int i = 0; i < N; i++) Line(pts[i], pts[(i + 1) % N], th);
            }

            // start marker in the world's hue
            GUI.color = t.Hue;
            GUI.DrawTexture(new Rect(pts[0].x - 4f, pts[0].y - 4f, 8f, 8f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Line(Vector2 a, Vector2 b, float thickness)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - thickness * 0.5f, len, thickness),
                            Texture2D.whiteTexture);
            GUI.matrix = m;
        }
    }
}
