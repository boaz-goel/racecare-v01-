using UnityEngine;
using RacingProject.UI;

namespace RacingProject.GameFlow
{
    /// <summary>
    /// THE GARAGE GALLERY — pick any car in the fleet:
    ///  • lit rotating showcase of the selected car (spotlight + pedestal, spawned live)
    ///  • stat card: name, color-coded group badge (SPEED/GRIP/DRIFT), 3 stat bars
    ///  • full comparison list of all cars with mini-bars — differences at a glance
    /// Selection = look + physics group + tiny stat gaps, applied automatically at race
    /// start (PlayerSkinApplier). No editor menus needed.
    /// </summary>
    public class GarageCarSelector : MonoBehaviour
    {
        [SerializeField] private Transform _slotApex;
        [SerializeField] private Transform _slotCorner;
        [SerializeField] private Transform _slotGt;

        private int _selected;
        private GUIStyle _titleStyle, _nameStyle, _rowStyle, _badgeStyle;
        private GameObject _preview;
        private Transform _spin;
        private Light _spot;
        private Vector3 _stagePos;

        // ── Skin picker (V1: 10 liveries, AIAssetIntegrator.cs generates the materials) ──
        private struct SkinEntry { public string Key; public string Display; public Color Swatch; }
        private static readonly SkinEntry[] Skins =
        {
            new SkinEntry { Key = "Skin_HexgridViolet", Display = "HEXGRID",  Swatch = new Color(0.541f, 0.361f, 1.0f) },
            new SkinEntry { Key = "Skin_Holographic",   Display = "HOLO",     Swatch = new Color(1f, 1f, 1f) },
            new SkinEntry { Key = "Skin_MagentaFlame",  Display = "MAGENTA",  Swatch = new Color(1.0f, 0.122f, 0.42f) },
            new SkinEntry { Key = "Skin_CarbonStealth", Display = "CARBON",   Swatch = new Color(0.08f, 0.06f, 0.12f) },
            new SkinEntry { Key = "Skin_LimeLightning", Display = "LIME",     Swatch = new Color(0.776f, 1.0f, 0.239f) },
            new SkinEntry { Key = "Skin_AmberBlaze",    Display = "AMBER",    Swatch = new Color(1.0f, 0.541f, 0.0f) },
            new SkinEntry { Key = "Skin_XenonPulse",    Display = "XENON",    Swatch = new Color(0.961f, 0.941f, 1.0f) },
            new SkinEntry { Key = "Skin_SlatePhantom",  Display = "SLATE",    Swatch = new Color(0.431f, 0.384f, 0.533f) },
            new SkinEntry { Key = "Skin_VioletAmber",   Display = "VIOLET",   Swatch = new Color(0.541f, 0.361f, 1.0f) },
            new SkinEntry { Key = "Skin_NoirMagenta",   Display = "NOIR",     Swatch = new Color(0.043f, 0.031f, 0.071f) },
        };
        private int _selectedSkin;
        private const string ActiveLiveryPref = "ActiveLivery";

        // showcase framing: the car is normalized to this length so every model —
        // short buggy or long van — fills the same slice of screen between the
        // fleet list and the spec card (Boaz: car was oversized and clipped the UI)
        private const float ShowcaseCarLength = 2.6f;
        private const float PedestalRadius = 1.9f;
        private const float PedestalHeight = 0.14f;

        // Hero framing (Boaz: car should read at ~60% of screen height, dead center
        // in the gap between the fleet list and spec card — the old camera-relative
        // offset clipped the car into the fleet panel once the car got this big).
        // CarAnchor is a fixed world point in the garage room (under the middle
        // ceiling lamp); HeroCamOffset is LOW and to one side for the "looking up
        // from the bottom-left corner" hero-shot angle real car ads use — the low
        // vantage shoots past the fenders instead of down onto the roof.
        // Height math: 1.0m (hatchback baseline) / (2 * 4.33m * tan(11°)) ≈ 0.59 of
        // screen height at HeroFieldOfView=22°, with margin left on width so a full
        // 360° spin never clips off-frame. Re-check against the tallest car
        // (trucks/vans) once live in the editor.
        private static readonly Vector3 CarAnchor = new Vector3(0.6f, 1.0f, 1.5f);
        // BUG FIXED (Boaz: "can't see a thing"): aimed the camera at CarAnchor, which
        // is the car's WHEEL/base level (pedestal contact point), not its body —
        // with a shallow upward tilt that undershot everything above the wheels, so
        // only a sliver of roof ever entered frame. Aim at the car's vertical
        // MID-BODY instead. Also pulled back ~1m and raised, per Boaz's ask.
        private static readonly Vector3 CarAimPoint = CarAnchor + new Vector3(0f, 0.55f, 0f);
        // Live-checked in editor: the first pass (dist ~5.3m) was a great angle but
        // badly overflowed frame (roof/bumper both clipped) — the analytical estimate
        // undersold the car's actual screen size. Backed off to ~11m along the same
        // low-angle direction (same look character, just further away) empirically.
        private static readonly Vector3 HeroCamPos = new Vector3(-6.07f, 0.4f, -7.25f);
        /// <summary>Degrees the hero eye is orbited UP around the car (Boaz 2026-08-07).</summary>
        private const float GarageCamRaiseDeg = 30f;
        private const float HeroFieldOfView = 22f;

        private void Start()
        {
            MenuUiAudio.Ensure();
            _selected = Mathf.Clamp(GameSession.SelectedCarIndex, 0, CarCatalog.Cars.Length - 1);

            string savedKey = PlayerPrefs.GetString(ActiveLiveryPref, Skins[0].Key);
            _selectedSkin = 0;
            for (int i = 0; i < Skins.Length; i++)
                if (Skins[i].Key == savedKey) { _selectedSkin = i; break; }

            // legacy podium cars step aside — the gallery owns the stage
            foreach (var s in new[] { _slotApex, _slotCorner, _slotGt })
                if (s != null) s.gameObject.SetActive(false);

            // FIXED hero pose: low camera, off to one side, looking up at a fixed
            // world anchor — the car sits dead center in the screen gap between the
            // two panels no matter what the baked scene camera used to be.
            var cam = Camera.main;
            if (cam != null)
            {
                cam.fieldOfView = HeroFieldOfView;
                // RAISED 30° (Boaz 2026-08-07). Orbit the eye UP around the car rather than
                // just tilting the lens down: tilting alone keeps the camera at 0.4 m and
                // only crops the floor, while orbiting actually looks down ON the car and
                // shows its roof and stance — which is what a garage shot is for.
                //
                // The sign is DERIVED, not assumed. The first version picked one and got it
                // backwards: the camera went under the floor and the garage rendered as an
                // empty grey field. Rotating about a cross product is exactly the kind of
                // sign nobody should be confident about — so try both and keep the one that
                // actually ends up higher. Cannot be wrong, and needs no comment explaining
                // which way is which.
                Vector3 toCam = HeroCamPos - CarAimPoint;
                Vector3 axis = Vector3.Cross(Vector3.up, toCam).normalized;
                Vector3 a = Quaternion.AngleAxis(GarageCamRaiseDeg, axis) * toCam;
                Vector3 b = Quaternion.AngleAxis(-GarageCamRaiseDeg, axis) * toCam;
                Vector3 raised = a.y >= b.y ? a : b;

                Vector3 pos = CarAimPoint + raised;
                // and never below the car — a floor-level eye sees nothing but floor
                pos.y = Mathf.Max(pos.y, CarAimPoint.y + 0.3f);
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.LookRotation(CarAimPoint - pos, Vector3.up);
            }
            _stagePos = CarAnchor;

            GarageAtmosphere.Ensure();

            // showcase light: warm key spot from above-front + soft cyan fill
            var spotGo = new GameObject("GarageSpot");
            spotGo.transform.position = _stagePos + new Vector3(1.5f, 4.5f, -2.5f);
            spotGo.transform.LookAt(_stagePos + Vector3.up * 0.5f);
            _spot = spotGo.AddComponent<Light>();
            _spot.type = LightType.Spot;
            _spot.intensity = 14f;
            _spot.range = 18f;
            _spot.spotAngle = 55f;
            _spot.color = new Color(1f, 0.9f, 0.75f);
            var fillGo = new GameObject("GarageFill");
            fillGo.transform.position = _stagePos + new Vector3(-3f, 2f, 2f);
            fillGo.transform.LookAt(_stagePos + Vector3.up * 0.5f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Spot;
            fill.intensity = 5f;
            fill.range = 14f;
            fill.spotAngle = 70f;
            fill.color = new Color(0.5f, 0.75f, 1f);

            BuildPedestal();
            SpawnPreview();
        }

        /// <summary>The platform the showcase promises: a dark disc under the car so it
        /// stands ON something instead of floating — and the reference surface the car
        /// is seated on exactly (no sinking, no hovering).</summary>
        private void BuildPedestal()
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "GaragePedestal";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.position = _stagePos - Vector3.up * (PedestalHeight * 0.5f);
            disc.transform.localScale = new Vector3(PedestalRadius * 2f, PedestalHeight * 0.5f, PedestalRadius * 2f);
            var mr = disc.GetComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            { color = new Color(0.13f, 0.12f, 0.17f) }; // palette near-black, catches the spot
            mat.SetFloat("_Smoothness", 0.7f);
            mat.SetFloat("_Metallic", 0.2f);
            mr.sharedMaterial = mat;

            // spin pivot sits on the pedestal top — the car turns around ITS OWN centre
            var spinGo = new GameObject("GarageSpin");
            spinGo.transform.position = _stagePos;
            _spin = spinGo.transform;
        }

        private void SpawnPreview()
        {
            if (_preview != null) Destroy(_preview);
            var entry = CarCatalog.Cars[_selected];
            var prefab = Resources.Load<GameObject>("Cars/" + entry.Id);
            if (prefab == null) return;

            // Keep the prefab's OWN scale ratios and multiply by a uniform fit factor —
            // overwriting with a flat uniform scale squashed non-uniformly-imported
            // models (Boaz: "car selection screen displays distorted").
            _preview = Instantiate(prefab, _spin);
            _preview.transform.localPosition = Vector3.zero;
            _preview.transform.localRotation = Quaternion.identity;
            foreach (var rb in _preview.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
            foreach (var col in _preview.GetComponentsInChildren<Collider>()) Destroy(col);

            var bounds = RendererBounds(_preview);
            if (bounds.size.sqrMagnitude > 0.0001f)
            {
                float length = Mathf.Max(bounds.size.x, bounds.size.z, 0.01f);
                float fit = ShowcaseCarLength / length;
                _preview.transform.localScale = prefab.transform.localScale * fit;

                // seat the VISUAL bounds on the pedestal: bottom exactly on the top
                // surface (no sinking), footprint centred on the disc (no orbiting) —
                // pivots vary per model (ground vs centre), bounds never lie.
                bounds = RendererBounds(_preview);
                Vector3 lift = _spin.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                _preview.transform.position += lift;
            }

            ApplySkinToPreview();
        }

        /// <summary>Live-previews the selected livery on the showcase car — the same
        /// Resources/Skins/&lt;key&gt; material PlayerSkinApplier applies at race start.
        ///
        /// The first version only looked at a direct child literally named "Body" and
        /// silently did nothing when the prefab nested it differently — which is why the
        /// skin appeared in-race but never in the garage. Now: any renderer named "body"
        /// at any depth, and if the prefab uses some other naming, the largest renderer
        /// (which is always the shell) so the preview can never come up blank.</summary>
        private void ApplySkinToPreview()
        {
            if (_preview == null) return;
            var mat = Resources.Load<Material>("Skins/" + Skins[_selectedSkin].Key);
            if (mat == null) return;

            var renderers = _preview.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) return;

            bool hit = false;
            foreach (var mr in renderers)
            {
                if (mr == null || !mr.name.ToLowerInvariant().Contains("body")) continue;
                mr.sharedMaterials = new[] { mat };
                hit = true;
            }
            if (hit) return;

            MeshRenderer biggest = renderers[0];
            float best = -1f;
            foreach (var mr in renderers)
            {
                if (mr == null) continue;
                float v = mr.bounds.size.sqrMagnitude;
                if (v > best) { best = v; biggest = mr; }
            }
            if (biggest != null) biggest.sharedMaterials = new[] { mat };
        }

        private void SelectSkin(int index)
        {
            if (index == _selectedSkin) return;
            _selectedSkin = index;
            PlayerPrefs.SetString(ActiveLiveryPref, Skins[_selectedSkin].Key);
            PlayerPrefs.Save();
            MenuUiAudio.PlayClick();
            // Full respawn, not just a material poke: if the prefab carries its own
            // PlayerSkinApplier it re-reads the pref on Start and dresses the car exactly
            // the way the race scene will — so the garage cannot lie about what you'll drive.
            SpawnPreview();
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        private void Update()
        {
            if (_spin != null)
                _spin.rotation = Quaternion.Euler(0f, Time.time * 28f, 0f);
        }

        private void OnGUI()
        {
            // Stand down while track select owns the screen (Boaz 2026-08-07: "the garage
            // menu stays and hides this screen"). IMGUI components have no z-order between
            // them, so an overlay cannot draw itself on top — the screen underneath has to
            // stop drawing. The 3D garage stays visible behind the overlay's dim, which is
            // what makes it read as a layer rather than a scene change.
            if (TrackSelectScreen.IsOpen) return;

            var settings = GameFlowSettings.Instance;
            float w = Screen.width, h = Screen.height;
            EnsureStyles(h);
            var entry = CarCatalog.Cars[_selected];

            // header
            var top = new Rect(w * 0.05f, h * 0.03f, w * 0.9f, h * 0.1f);
            RacingHudTheme.DrawRacingPanel(top, "GARAGE");
            GUI.Label(new Rect(top.x, top.y + 12f, top.width, 40f), "CHOOSE YOUR CAR", _titleStyle);

            // ---------- LEFT: full comparison list ----------
            // Shrunk ~60% (Boaz: "cant see a thing" — the car was hidden behind these
            // panels). Corner-anchored now instead of eating the center third, so the
            // showcase has the whole middle of the screen to itself.
            float listW = w * 0.19f;
            var list = new Rect(w * 0.02f, h * 0.17f, listW, h * 0.46f);
            RacingHudTheme.DrawRacingPanel(list, "THE FLEET");
            float rowH = (list.height - 30f) / CarCatalog.Cars.Length;
            for (int i = 0; i < CarCatalog.Cars.Length; i++)
            {
                var e = CarCatalog.Cars[i];
                var row = new Rect(list.x + 6f, list.y + 22f + i * rowH, list.width - 12f, rowH - 2f);
                if (i == _selected)
                    GUI.DrawTexture(row, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                        e.GroupColor * new Color(1, 1, 1, 0.25f), 0f, 6f);
                // group dot
                GUI.DrawTexture(new Rect(row.x + 3f, row.center.y - 4f, 8f, 8f),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, e.GroupColor, 0f, 4f);
                _rowStyle.normal.textColor = i == _selected
                    ? RacingHudTheme.TextPrimary : RacingHudTheme.TextMuted;
                _rowStyle.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(row.x + 14f, row.y, row.width * 0.5f, row.height), e.Display, _rowStyle);
                // mini bars S/G/D
                DrawMiniBars(new Rect(row.x + row.width * 0.55f, row.y, row.width * 0.43f, row.height), e);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) Select(i);
            }

            // ---------- RIGHT: stat card for the selected car ----------
            var card = new Rect(w * 0.79f, h * 0.17f, w * 0.19f, h * 0.32f);
            RacingHudTheme.DrawRacingPanel(card, "SPEC SHEET");
            _nameStyle.normal.textColor = RacingHudTheme.TextPrimary;
            GUI.Label(new Rect(card.x, card.y + 22f, card.width, 36f), entry.Display, _nameStyle);
            // group badge
            string gname = entry.Group.ToString().ToUpper();
            var badge = new Rect(card.center.x - 70f, card.y + 62f, 140f, 26f);
            GUI.DrawTexture(badge, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                entry.GroupColor, 0f, 13f);
            _badgeStyle.normal.textColor = new Color(0.08f, 0.05f, 0.02f);
            GUI.Label(badge, gname, _badgeStyle);
            // big bars
            DrawBigBar(card, 0, "SPEED", entry.BarSpeed, new Color(1f, 0.45f, 0.25f));
            DrawBigBar(card, 1, "GRIP", entry.BarGrip, new Color(0.3f, 0.75f, 1f));
            DrawBigBar(card, 2, "DRIFT", entry.BarDrift, new Color(1f, 0.85f, 0.3f));

            // ---------- BOTTOM-LEFT: skin picker (10 liveries, 5x2 swatch grid) ----------
            var skinPanel = new Rect(w * 0.02f, h * 0.65f, listW, h * 0.19f);
            RacingHudTheme.DrawRacingPanel(skinPanel, "SKIN: " + Skins[_selectedSkin].Display);
            const int cols = 5, rows = 2;
            float cellW = (skinPanel.width - 16f) / cols;
            float cellH = (skinPanel.height - 26f) / rows;
            for (int i = 0; i < Skins.Length; i++)
            {
                int col = i % cols, row = i / cols;
                var cell = new Rect(skinPanel.x + 8f + col * cellW, skinPanel.y + 22f + row * cellH,
                    cellW - 6f, cellH - 6f);
                bool sel = i == _selectedSkin;
                if (sel)
                {
                    var ring = Rect.MinMaxRect(cell.xMin - 3f, cell.yMin - 3f, cell.xMax + 3f, cell.yMax + 3f);
                    GUI.DrawTexture(ring, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                        RacingHudTheme.AccentOrange, 0f, 8f);
                }
                GUI.DrawTexture(cell, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    Skins[i].Swatch, 0f, 6f);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none)) SelectSkin(i);
            }

            // nav + race
            float btnH = h * 0.1f, btnW = w * 0.14f;
            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.4f, h * 0.86f, btnW, btnH), "◀",
                new Color(0.16f, 0.24f, 0.5f)))
                Select((_selected + CarCatalog.Cars.Length - 1) % CarCatalog.Cars.Length);
            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.56f, h * 0.86f, btnW, btnH), "▶",
                new Color(0.16f, 0.24f, 0.5f)))
                Select((_selected + 1) % CarCatalog.Cars.Length);
            // MODE toggle — sits just above RACE, cycles compete vs solo cruise
            bool freeRide = GameSession.FreeRide;
            string modeLabel = freeRide ? "MODE: FREE RIDE" : "MODE: RACE BOTS";
            Color modeColor = freeRide ? new Color(0.2f, 0.55f, 0.35f) : new Color(0.35f, 0.28f, 0.55f);
            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.73f, h * 0.70f, w * 0.22f, h * 0.10f),
                modeLabel, modeColor))
            {
                GameSession.FreeRide = !freeRide;
                MenuUiAudio.PlayClick();
            }
            // TRACK PICKER REMOVED (Boaz 2026-08-07: "take track selection out of the
            // garage"). It was a 2×2 grid of grey text buttons in the corner, competing
            // with the car for attention and saying nothing about where you were going.
            // It now has its own screen — TrackSelectScreen — which RACE! opens.
            // The garage is for the car. One screen, one decision.

            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.73f, h * 0.84f, w * 0.22f, h * 0.13f),
                "RACE!", RacingHudTheme.AccentOrange))
                StartRace();
            if (RacingHudTheme.ChunkyButton(new Rect(w * 0.03f, h * 0.86f, w * 0.12f, btnH), "BACK",
                new Color(0.4f, 0.12f, 0.2f)))
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    settings != null ? settings.mainMenuScene : "MainMenu");
        }

        private void DrawMiniBars(Rect area, CarCatalog.Entry e)
        {
            float bw = area.width / 3f - 4f;
            int[] vals = { e.BarSpeed, e.BarGrip, e.BarDrift };
            Color[] cols = { new Color(1f, 0.45f, 0.25f), new Color(0.3f, 0.75f, 1f), new Color(1f, 0.85f, 0.3f) };
            for (int b = 0; b < 3; b++)
            {
                var bg = new Rect(area.x + b * (bw + 4f), area.center.y - 4f, bw, 8f);
                RacingHudTheme.DrawSegmentedBar(bg, vals[b], 5, cols[b]); // APEX: segmented ticks, not smooth fill
            }
        }

        private void DrawBigBar(Rect card, int i, string label, int val, Color color)
        {
            float y = card.y + 108f + i * 42f;
            _rowStyle.alignment = TextAnchor.MiddleLeft;
            _rowStyle.normal.textColor = RacingHudTheme.TextMuted;
            GUI.Label(new Rect(card.x + 18f, y, 80f, 20f), label, _rowStyle);
            var bg = new Rect(card.x + 100f, y + 4f, card.width - 130f, 14f);
            RacingHudTheme.DrawSegmentedBar(bg, val, 5, color); // APEX: segmented ticks, not smooth fill
        }

        private void Select(int index)
        {
            if (index == _selected) return;
            _selected = index;
            GameSession.SelectedCarIndex = index;
            MenuUiAudio.PlayClick();
            SpawnPreview();
        }

        // The baked tracks (the ugly Prototype scene is retired from Start Race).
        // NOTE: "VOLCANO" is a PLACEHOLDER label — STORY_WORLD.md owns player-facing
        // names and has not been given one for this track yet.
        private static readonly (string scene, string name)[] Tracks =
        {
            ("Race_StaticAlley",       "STATIC ALLEY"),
            ("Race_VulturePass",       "VULTURE PASS"),
            ("Race_DriftwoodBay",      "DRIFTWOOD BAY"),
            ("Race_TropicanaDownhill", "TROPICANA"),
            ("Race_VolcanoLava",       "VOLCANO"),
            ("Race_PirateIsland",      "PIRATE ISLAND"),   // placeholder label, STORY_WORLD owns names
        };

        private void StartRace()
        {
            // THE GARAGE PICKS THE CAR AND NOTHING ELSE (Boaz 2026-08-09: "I still need the
            // track selection taken out of the garage menu"). It used to hand off to
            // TrackSelectScreen, which made the garage a two-step gate on racing and left the
            // picker with no door of its own. Now START RACE on the main menu opens the picker
            // directly, so the garage just commits the car and steps back to the menu -- one
            // screen, one decision.
            GameSession.SelectedCarIndex = _selected;
            PlayerPrefs.Save();
            MenuUiAudio.PlayConfirm();
            var settings = GameFlowSettings.Instance;
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                settings != null ? settings.mainMenuScene : "MainMenu");
        }

        private void EnsureStyles(float h)
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(h * 0.038f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _titleStyle.normal.textColor = RacingHudTheme.TextPrimary;
            _nameStyle = new GUIStyle(_titleStyle) { fontSize = Mathf.RoundToInt(h * 0.026f) };
            _rowStyle = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(h * 0.015f), fontStyle = FontStyle.Bold };
            _badgeStyle = new GUIStyle(GUI.skin.label)
            { fontSize = Mathf.RoundToInt(h * 0.018f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (RacingHudTheme.UiFont != null)
                foreach (var s in new[] { _titleStyle, _nameStyle, _rowStyle, _badgeStyle })
                { s.font = RacingHudTheme.UiFont; s.fontStyle = FontStyle.Normal; }
        }
    }
}
