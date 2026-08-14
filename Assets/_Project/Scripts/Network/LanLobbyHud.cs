using UnityEngine;
using RacingProject.UI;

namespace RacingProject.Network
{
    /// <summary>
    /// LAN RACE lobby — chunky touch-first overlay in the main menu:
    ///  HOST A RACE  → open a session, show your IP, wait for friends, START RACE.
    ///  JOIN A RACE  → auto-discovered host list (tap to join) + manual IP entry.
    /// During the race a slim status line shows connected players.
    /// </summary>
    public class LanLobbyHud : MonoBehaviour
    {
        public static bool Open { get; set; }

        private string _manualIp = "192.168.1.";

        public static void Ensure()
        {
            if (FindFirstObjectByType<LanLobbyHud>() != null) return;
            var go = new GameObject("LanLobbyHud");
            DontDestroyOnLoad(go);
            go.AddComponent<LanLobbyHud>();
        }

        private void OnGUI()
        {
            GUI.depth = -100; // always on top — lower depth draws over other IMGUI HUDs

            var session = LanRaceSession.Instance;

            // in-race status strip
            if (session != null && session.RaceStarted && LanRaceSession.Active)
            {
                var style = RacingHudTheme.LabelStyle(15);
                GUI.Label(new Rect(12f, 8f, 600f, 24f),
                    "LAN RACE · " + session.Players.Count + " players · " + session.StatusLine, style);
                return;
            }

            if (!Open) return;

            float w = Screen.width, h = Screen.height;
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float pw = Mathf.Min(w * 0.72f, 900f);
            float ph = h * 0.8f;
            var panel = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                new Color(0.07f, 0.1f, 0.18f, 0.97f), 0f, 22f);

            // COPY before mutating: LabelStyle now returns a SHARED cached instance, so
            // setting fontStyle on it here would have turned every other label at this
            // size bold, everywhere in the game, from the next frame on.
            var head = new GUIStyle(RacingHudTheme.LabelStyle(Mathf.RoundToInt(h * 0.045f)))
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.Label(new Rect(panel.x, panel.y + 10f, panel.width, 46f), "LAN RACE — SAME WI-FI", head);

            var label = RacingHudTheme.LabelStyle(Mathf.RoundToInt(h * 0.024f));
            GUI.Label(new Rect(panel.x + 24f, panel.y + 62f, panel.width - 48f, 30f),
                session != null && session.StatusLine.Length > 0
                    ? session.StatusLine
                    : "Everyone must be on the same Wi-Fi / router.", label);

            float bx = panel.x + pw * 0.06f;
            float bw = pw * 0.4f;
            float bh = h * 0.09f;
            float by = panel.y + ph * 0.2f;

            bool idle = session == null || session.CurrentRole == LanRaceSession.Role.None;

            if (idle)
            {
                if (RacingHudTheme.ChunkyButton(new Rect(bx, by, bw, bh), "HOST A RACE",
                    RacingHudTheme.AccentOrange))
                    LanRaceSession.Ensure().StartHosting();
                if (RacingHudTheme.ChunkyButton(new Rect(bx + bw + pw * 0.08f, by, bw, bh), "JOIN A RACE",
                    new Color(0.16f, 0.24f, 0.5f)))
                    LanRaceSession.Ensure().StartDiscovery();
            }
            else if (session.CurrentRole == LanRaceSession.Role.Host)
            {
                GUI.Label(new Rect(bx, by, pw * 0.9f, 30f),
                    "YOUR IP:  " + LanRaceSession.LocalIp() + "   (friends can type this)", label);
                float ry = by + 44f;
                foreach (var p in session.Players)
                {
                    GUI.Label(new Rect(bx, ry, pw * 0.8f, 28f), "•  " + p.Name, label);
                    ry += 30f;
                }
                if (session.Players.Count >= 2 &&
                    RacingHudTheme.ChunkyButton(new Rect(bx, panel.yMax - ph * 0.24f, pw * 0.55f, bh),
                        "START RACE (" + session.Players.Count + ")", RacingHudTheme.AccentOrange))
                    session.BeginRace();
            }
            else // client
            {
                float ry = by;
                foreach (var host in session.Discovered)
                {
                    if (RacingHudTheme.ChunkyButton(new Rect(bx, ry, pw * 0.6f, bh * 0.8f),
                        host.Name + "  (" + host.PlayerCount + " in lobby)", new Color(0.1f, 0.4f, 0.35f)))
                        session.JoinHost(host.EndPoint);
                    ry += bh * 0.9f;
                }
                if (session.Discovered.Count == 0)
                {
                    GUI.Label(new Rect(bx, ry, pw * 0.8f, 30f), "Searching this Wi-Fi…", label);
                    ry += 40f;
                }
                // manual IP fallback
                GUI.Label(new Rect(bx, ry + 8f, pw * 0.2f, 30f), "HOST IP:", label);
                _manualIp = GUI.TextField(new Rect(bx + pw * 0.16f, ry + 6f, pw * 0.3f, 34f), _manualIp);
                if (RacingHudTheme.ChunkyButton(new Rect(bx + pw * 0.48f, ry, pw * 0.22f, bh * 0.75f),
                    "CONNECT", new Color(0.16f, 0.24f, 0.5f)))
                    session.JoinByIp(_manualIp);
            }

            // leave / close
            float cw = pw * 0.24f;
            if (!idle && RacingHudTheme.ChunkyButton(
                new Rect(panel.x + pw * 0.06f, panel.yMax - ph * 0.12f, cw, ph * 0.09f),
                "LEAVE", new Color(0.4f, 0.12f, 0.2f)))
                session.Leave();
            if (RacingHudTheme.ChunkyButton(
                new Rect(panel.xMax - cw - pw * 0.06f, panel.yMax - ph * 0.12f, cw, ph * 0.09f),
                "CLOSE", new Color(0.16f, 0.24f, 0.5f)))
                Open = false;
        }
    }
}
