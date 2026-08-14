using UnityEngine;
using RacingProject.Track;
using RacingProject.Utility;

namespace RacingProject.UI
{
    /// <summary>
    /// F1-style start lights: cars locked on the grid, three red lights fill one per second,
    /// then green — GO! Unlocks RaceStartGate and resets the LapTracker so lap 1 timing starts
    /// exactly at lights-out. Pure OnGUI + generated textures (no external assets), mobile-safe.
    /// </summary>
    public class RaceCountdownHud : MonoBehaviour
    {
        private const float SettleSeconds = 0.9f;   // let physics/spawn settle before the show
        private const float StepSeconds = 1f;       // per red light
        private const float FadeSeconds = 1.1f;     // green panel fade-out

        private static readonly Color RedOn = new Color(0.95f, 0.2f, 0.15f);
        private static readonly Color LightOff = new Color(0.16f, 0.1f, 0.1f, 0.9f);
        private static readonly Color GreenOn = new Color(0.25f, 0.95f, 0.35f);

        /// <summary>Red lights currently lit (0..3) — physical StartLightRig mirrors this.</summary>
        public static int LitLights { get; private set; }
        /// <summary>True from lights-out (green) onward.</summary>
        public static bool Released { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LitLights = 0;
            Released = false;
        }

        private float _elapsed;
        private bool _released;
        private float _releasedAt;
        private Texture2D _circle;
        private GUIStyle _numberStyle;

        private AudioSource _voice;
        private AudioClip _voGetReady, _voGo;
        private bool _saidGetReady;
        private bool _musicHandedOver;

        private void Awake()
        {
            RaceStartGate.IsLocked = true;
            LitLights = 0;
            Released = false;

            // ANNOUNCER (2026-08-03): this VO has been in the project unplayed since it
            // was recorded — see docs/AUDIO_INVENTORY_2026-08-03.md.
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 0f;
            _voGetReady = GameFlow.AudioAssets.Load("announcer get-ready", "Audio/Voice/Announcer_Get_Ready");
            _voGo       = GameFlow.AudioAssets.Load("announcer go",        "Audio/Voice/Announcer_Go");
        }

        private void Update()
        {
            // The pre-race camera intro owns the screen first — lights wait for it to finish.
            if (RacingProject.CameraRig.RaceIntroCinematic.Active) return;
            // The track-preview card owns the screen next — lights don't move a single
            // tick until the player actually taps START (Boaz: countdown was running
            // silently behind the card before this).
            if (TrackPreviewCard.WaitingForStart) return;

            // THE MUSIC HANDOVER (Boaz 2026-08-05): the menu bed has been playing unbroken
            // since launch; the moment the countdown actually starts ticking it crossfades
            // to the race track, which then runs gapless to the finish. Must be here and
            // not in Awake — the intro cinematic and the track-preview card both hold the
            // countdown, and the menu music should keep running behind them.
            if (!_musicHandedOver)
            {
                _musicHandedOver = true;
                GameFlow.RaceMusicSynth.BeginForCountdown();
            }

            _elapsed += Time.deltaTime;
            LitLights = Mathf.Clamp(Mathf.FloorToInt((_elapsed - SettleSeconds) / StepSeconds) + 1, 0, 3);
            Released = _released;

            // "Get ready" lands as the first light comes on, so the line finishes before GO.
            if (!_saidGetReady && _elapsed >= SettleSeconds * 0.35f)
            {
                _saidGetReady = true;
                if (_voGetReady != null) _voice.PlayOneShot(_voGetReady, 0.9f);
            }

            if (!_released && _elapsed >= SettleSeconds + 3f * StepSeconds)
            {
                _released = true;
                _releasedAt = _elapsed;
                RaceStartGate.IsLocked = false;
                // Detached: this HUD destroys itself 1.1 s from here, which would clip the line.
                GameFlow.AudioAssets.PlayDetached(_voGo, 1f);

                var rm = GameObject.Find("RaceManager");
                var lap = rm != null ? rm.GetComponent<LapTracker>() : null;
                if (lap != null) lap.ResetRace();
                GameLogger.Log("GO! Race started.", Tag.TRACK);
            }

            if (_released && _elapsed - _releasedAt > FadeSeconds)
                Destroy(gameObject);
        }

        private void OnGUI()
        {
            if (RacingProject.CameraRig.RaceIntroCinematic.Active) return;
            if (TrackPreviewCard.WaitingForStart) return; // hidden behind the track card until STARTed
            EnsureAssets();

            float alpha = 1f;
            if (_released)
                alpha = Mathf.Clamp01(1f - (_elapsed - _releasedAt) / FadeSeconds);
            if (alpha <= 0f) return;

            int litCount = Mathf.Clamp(Mathf.FloorToInt((_elapsed - SettleSeconds) / StepSeconds) + 1, 0, 3);

            const float w = 340f, h = 150f;
            var rect = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.16f, w, h);

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            RacingHudTheme.DrawRacingPanel(rect, "START");

            const float lightSize = 56f;
            const float gap = 26f;
            float totalW = 3f * lightSize + 2f * gap;
            float x0 = rect.x + (w - totalW) * 0.5f;
            float y = rect.y + 24f;

            for (int i = 0; i < 3; i++)
            {
                Color c = _released ? GreenOn : (i < litCount ? RedOn : LightOff);
                c.a *= alpha;
                GUI.color = c;
                GUI.DrawTexture(new Rect(x0 + i * (lightSize + gap), y, lightSize, lightSize), _circle);
            }

            string label = _released ? "GO!" : (litCount == 0 ? "READY" : (4 - litCount).ToString());
            _numberStyle.normal.textColor = _released
                ? new Color(GreenOn.r, GreenOn.g, GreenOn.b, alpha)
                : new Color(RacingHudTheme.TextPrimary.r, RacingHudTheme.TextPrimary.g,
                    RacingHudTheme.TextPrimary.b, alpha);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(rect.x, y + lightSize + 2f, w, 40f), label, _numberStyle);

            GUI.color = prev;
        }

        private void EnsureAssets()
        {
            if (_circle == null)
                _circle = MakeCircleTexture(64);
            if (_numberStyle == null)
            {
                _numberStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 30,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                RacingHudTheme.ApplyDisplayFont(_numberStyle);
            }
        }

        private static Texture2D MakeCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp
            };
            float r = size * 0.5f - 1f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float d = Vector2.Distance(new Vector2(px + 0.5f, py + 0.5f), center);
                    float a = Mathf.Clamp01(r - d + 0.5f); // 1px soft edge
                    pixels[py * size + px] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private void OnDestroy()
        {
            // Never leave the grid locked if the HUD is destroyed early (scene switch, rebuild).
            RaceStartGate.IsLocked = false;
            Released = true;
            LitLights = 3;
            if (_circle != null) Destroy(_circle);
        }
    }
}
