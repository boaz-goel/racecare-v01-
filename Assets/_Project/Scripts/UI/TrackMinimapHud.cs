using UnityEngine;
using RacingProject.Track;
using RacingProject.Vehicle;

namespace RacingProject.UI
{
    /// <summary>
    /// TOP-BAND minimap: the track outline baked ONCE into a small texture from the
    /// waypoints, with live car dots on top (player white + halo, bots in their colors).
    /// Lives in the empty top pocket between the race timer's speed badge and the
    /// AUTO/CAM/STEER toggle column (~66-82% of screen width) — it used to sit
    /// bottom-left, ON TOP of the steering/drift touch zones (Boaz, phone test).
    /// Position is computed from the neighbors' own layout formulas, so it cannot
    /// overlap them at any resolution; the panel shrinks if the gap is narrow.
    /// </summary>
    public class TrackMinimapHud : MonoBehaviour
    {
        private const int TexSize = 192;
        private const float PanelSize = 170f;

        // ── THE MINIMAP REFERENCE PALETTE (Boaz 2026-08-03) ────────────────────
        // "It has to go back to its original colors — white, off-white and red — and it
        // is the primary reference for the whole game's design." Anything new that needs
        // a map/diagram read should start from these three.
        private static readonly Color MinimapPlate  = new Color(0.961f, 0.953f, 0.933f, 0.93f); // off-white plate
        // DARK track line, not white (Boaz 2026-08-09: "fix the minimap, you can't see
        // anything"). The line was white at 0.95 alpha drawn on an off-white plate — the two
        // colours differ by about 4% luminance, so the route was technically being rendered
        // and was still invisible. A minimap is read in a glance at 200 km/h: it needs the
        // highest contrast on screen, not the prettiest. Deep ink-navy on the pale plate.
        private static readonly Color MinimapRoad   = new Color(0.10f, 0.09f, 0.16f, 1f);
        private static readonly Color MinimapPlayer = new Color(0.86f, 0.13f, 0.16f, 1f);       // red = you
        private static readonly Color MinimapRival  = new Color(0.30f, 0.28f, 0.33f, 0.85f);    // slate = traffic

        private Texture2D _outline;
        private Texture2D _dot;
        private TrackPathWaypoints _path;
        private Vector2 _boundsMin;
        private float _boundsScale;
        private VehicleController[] _cars;
        private Color[] _carColors;
        private float _nextCarScan;

        private void Start()
        {
            _path = FindFirstObjectByType<TrackPathWaypoints>();
            if (_path == null || _path.Count < 4) { enabled = false; return; }
            BakeOutline();
            _dot = MakeDot(16);
        }

        private void BakeOutline()
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < _path.Count; i++)
            {
                Vector3 c = _path.GetCenter(i);
                min = Vector2.Min(min, new Vector2(c.x, c.z));
                max = Vector2.Max(max, new Vector2(c.x, c.z));
            }
            Vector2 size = max - min;
            float scale = (TexSize - 22f) / Mathf.Max(size.x, size.y);
            Vector2 pad = (new Vector2(TexSize, TexSize) - size * scale) * 0.5f;
            _boundsMin = min;
            _boundsScale = scale;
            _padOffset = pad;

            _outline = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[TexSize * TexSize];
            _outline.SetPixels32(px); // transparent

            var road = MinimapRoad;
            for (int i = 0; i < _path.Count; i++)
            {
                Vector3 a = _path.GetCenter(i);
                Vector3 b = _path.GetCenter((i + 1) % _path.Count);
                int steps = Mathf.CeilToInt(Vector3.Distance(a, b) * scale) + 1;
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = Vector3.Lerp(a, b, s / (float)steps);
                    Vector2 t = ToTex(p);
                    // 7px-thick stroke, not 3. The map is drawn into a ~110 px widget on a
                    // phone, so a 3 px stroke in a 256 px texture lands at barely one screen
                    // pixel after downscaling — thin enough that mip filtering washes it out
                    // even once the colour contrasts. Width is what survives downscaling.
                    for (int dx = -3; dx <= 3; dx++)
                        for (int dy = -3; dy <= 3; dy++)
                        {
                            if (dx * dx + dy * dy > 10) continue;   // round cap, no square blobs
                            int x = (int)t.x + dx, y = (int)t.y + dy;
                            if (x >= 0 && x < TexSize && y >= 0 && y < TexSize)
                                _outline.SetPixel(x, y, road);
                        }
                }
            }
            _outline.Apply();
        }

        private Vector2 _padOffset;

        private Vector2 ToTex(Vector3 world) =>
            new Vector2((world.x - _boundsMin.x) * _boundsScale + _padOffset.x,
                        (world.z - _boundsMin.y) * _boundsScale + _padOffset.y);

        private static Texture2D MakeDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) / (size * 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1.1f - d * 1.2f)));
                }
            tex.Apply();
            return tex;
        }

        private void Update()
        {
            if (Time.time < _nextCarScan) return;
            _nextCarScan = Time.time + 3f;
            _cars = FindObjectsByType<VehicleController>(FindObjectsSortMode.None);
            _carColors = new Color[_cars.Length];
            for (int i = 0; i < _cars.Length; i++)
            {
                _carColors[i] = Color.white;
                var body = _cars[i].transform.Find("Body");
                var r = body != null ? body.GetComponent<MeshRenderer>() : null;
                if (r != null && r.sharedMaterials.Length > 0 && r.sharedMaterials[0] != null)
                {
                    var mat = r.sharedMaterials[0];
                    _carColors[i] = mat.HasProperty("_Color") ? mat.color
                                  : mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor")
                                  : Color.white;
                }
            }
        }

        private void OnGUI()
        {
            if (_outline == null || RacingProject.CameraRig.RaceIntroCinematic.Active) return;

            // free pocket: right of the race panel (300px, centered) + speed badge
            // (10px gap + 88px), left of the mobile toggle column (pad 3% + 15.3%)
            float pocketLeft = (Screen.width + 300f) * 0.5f + 10f + 88f + 12f;
            float pocketRight = Screen.width * (1f - 0.03f - 0.17f * 0.9f) - 12f;
            float size = Mathf.Min(PanelSize, pocketRight - pocketLeft);
            if (size < 60f) size = 60f; // degenerate ultra-narrow screens: stay tiny, stay put
            float x = (pocketLeft + pocketRight - size) * 0.5f;
            float y = 12f; // aligned with the race panel's top edge
            var rect = new Rect(x, y, size, size);
            // ORIGINAL MINIMAP READ (Boaz 2026-08-03): white / off-white / red. The dark
            // Plum Carbon plate made the track line hard to pick out at a glance; a light
            // plate with a red player dot is the reference this HUD is meant to match.
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                MinimapPlate, 0f, 14f);
            GUI.DrawTexture(rect, _outline);

            if (_cars == null) return;

            // texture y-up → GUI y-down flip; scale by the LIVE rect (panel may shrink)
            float k = rect.width / TexSize;
            System.Func<Vector3, Vector2> toGui = p =>
            {
                Vector2 t = ToTex(p);
                return new Vector2(rect.x + t.x * k, rect.y + (TexSize - t.y) * k);
            };

            // RIVALS FIRST, PLAYER LAST. Boaz, 2026-08-11: "show me on the minimap where I
            // am." The red dot was already here, but it was drawn in array order, so any
            // rival later in the list painted straight over it — at thirteen pixels on a
            // track this dense, "am I the red one or is that one behind me" is a question
            // the player should never have to ask mid-corner. Draw order settles it.
            Transform player = null;
            foreach (var car in _cars)
            {
                if (car == null) continue;
                if (car.gameObject.name == "PlayerCar") { player = car.transform; continue; }
                Vector2 g = toGui(car.transform.position);
                GUI.color = MinimapRival;   // slate = other traffic against the light plate
                GUI.DrawTexture(new Rect(g.x - 4.5f, g.y - 4.5f, 9f, 9f), _dot);
            }

            if (player != null)
            {
                Vector2 g = toGui(player.position);

                // A slow halo, not a strobe. It has to pull the eye back after the player
                // has been watching the road, without becoming another thing that flashes.
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
                float halo = 22f + pulse * 5f;
                GUI.color = new Color(MinimapPlayer.r, MinimapPlayer.g, MinimapPlayer.b,
                                      0.20f + pulse * 0.14f);
                GUI.DrawTexture(new Rect(g.x - halo / 2f, g.y - halo / 2f, halo, halo), _dot);

                // A nose pip a few metres ahead of the car, rather than a rotated sprite:
                // it needs no rotation maths and it answers the second question the minimap
                // is actually asked — not just where am I, but which way am I pointed.
                Vector2 nose = toGui(player.position + player.forward * 26f);
                GUI.color = MinimapPlayer;
                GUI.DrawTexture(new Rect(nose.x - 3.5f, nose.y - 3.5f, 7f, 7f), _dot);

                GUI.DrawTexture(new Rect(g.x - 8f, g.y - 8f, 16f, 16f), _dot);
            }
            GUI.color = Color.white;
        }
    }
}
