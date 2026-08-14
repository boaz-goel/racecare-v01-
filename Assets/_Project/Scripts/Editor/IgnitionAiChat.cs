using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RacingProject.Editor
{
    /// <summary>
    /// Ignition AI Design Assistant — dockable Editor panel backed by local Ollama.
    /// Open via Tools → Racing Project → AI Design Chat.
    /// </summary>
    public class IgnitionAiChat : EditorWindow
    {
        // ── Model & endpoint ──────────────────────────────────────────────
        private const string OllamaUrl    = "http://localhost:11434/api/chat";
        private const string PrefModel    = "rq_ai_model";
        private const string PrefHistory  = "rq_ai_history_count";
        private static readonly string[] KnownModels =
            { "llama3.1", "mistral", "llama3.2", "gemma2", "phi3", "deepseek-r1:8b" };
        // num_ctx 4096 keeps KV-cache small enough to fit in 16GB RAM with Unity running
        private const int OllamaNumCtx = 4096;

        // ── State ─────────────────────────────────────────────────────────
        private readonly List<ChatEntry> _history = new();
        private string   _input        = "";
        private bool     _waiting      = false;
        private bool     _includeScene = false;
        private string   _status       = "";
        private int      _modelIndex   = 0;
        private string   _customModel  = "";
        private bool     _useCustom    = false;
        private Vector2  _scroll;

        // ── Threading bridge ──────────────────────────────────────────────
        private string   _pendingResponse = null;
        private bool     _pendingError    = false;
        private CancellationTokenSource _cts;

        // ── GUI ───────────────────────────────────────────────────────────
        private static GUIStyle _bubbleUser;
        private static GUIStyle _bubbleAi;
        private static GUIStyle _bubbleSystem;
        private static GUIStyle _inputStyle;
        private static bool     _stylesInit = false;

        [MenuItem("Tools/Racing Project/AI Design Chat %#a", priority = 95)]
        public static void Open()
        {
            var w = GetWindow<IgnitionAiChat>("Ignition AI");
            w.minSize = new Vector2(300, 400);
        }

        // ─────────────────────────────────────────────────────────────────
        private void OnEnable()
        {
            // If the saved pref is llama3.2 (OOM on 16GB), reset to default llama3.1
            string saved = EditorPrefs.GetString(PrefModel, KnownModels[0]);
            if (saved == "llama3.2") { saved = KnownModels[0]; EditorPrefs.SetString(PrefModel, saved); }
            _modelIndex = Mathf.Clamp(Array.IndexOf(KnownModels, saved), 0, KnownModels.Length - 1);
            AddSystem("Ignition AI ready. Ask anything about the game design, car feel, art direction, or track rules.");
        }

        private void OnDisable() => _cts?.Cancel();

        // ─────────────────────────────────────────────────────────────────
        private void OnGUI()
        {
            EnsureStyles();
            DrawToolbar();
            DrawHistory();
            DrawInput();
            PollResponse();
        }

        // ── Toolbar ───────────────────────────────────────────────────────
        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            // Model selector
            GUILayout.Label("Model:", EditorStyles.miniLabel, GUILayout.Width(40));
            if (_useCustom)
            {
                _customModel = EditorGUILayout.TextField(_customModel,
                    EditorStyles.toolbarTextField, GUILayout.Width(120));
            }
            else
            {
                int prev = _modelIndex;
                _modelIndex = EditorGUILayout.Popup(_modelIndex, KnownModels,
                    EditorStyles.toolbarPopup, GUILayout.Width(120));
                if (_modelIndex != prev)
                    EditorPrefs.SetString(PrefModel, KnownModels[_modelIndex]);
            }
            _useCustom = GUILayout.Toggle(_useCustom, "Custom", EditorStyles.toolbarButton, GUILayout.Width(50));

            GUILayout.FlexibleSpace();

            // Include scene toggle
            _includeScene = GUILayout.Toggle(_includeScene, "📍 Scene", EditorStyles.toolbarButton, GUILayout.Width(60));

            // Clear
            if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(40)))
            {
                _history.Clear();
                AddSystem("Chat cleared.");
            }

            EditorGUILayout.EndHorizontal();

            // Status bar
            if (!string.IsNullOrEmpty(_status))
            {
                var style = new GUIStyle(EditorStyles.miniLabel)
                { normal = { textColor = _pendingError ? new Color(1f, 0.4f, 0.3f) : new Color(0.5f, 0.9f, 0.5f) } };
                EditorGUILayout.LabelField(_status, style);
            }
        }

        // ── History scroll view ───────────────────────────────────────────
        private void DrawHistory()
        {
            float inputH  = EditorGUIUtility.singleLineHeight * 3f + 32f;
            float toolbarH = 18f + (_status != "" ? EditorGUIUtility.singleLineHeight : 0);
            float scrollH  = position.height - inputH - toolbarH - 8f;

            _scroll = EditorGUILayout.BeginScrollView(_scroll,
                GUILayout.Height(Mathf.Max(scrollH, 60)));

            foreach (var e in _history)
            {
                GUIStyle style = e.Role switch
                {
                    "user"   => _bubbleUser,
                    "system" => _bubbleSystem,
                    _        => _bubbleAi,
                };

                string prefix = e.Role switch
                {
                    "user"   => "▶ You",
                    "system" => "ℹ",
                    _        => "◈ Ignition AI",
                };

                EditorGUILayout.LabelField($"{prefix}:", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(e.Content, style);
                EditorGUILayout.Space(4);
            }

            if (_waiting)
            {
                EditorGUILayout.LabelField("◈ Ignition AI:", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Thinking…", _bubbleAi);
            }

            EditorGUILayout.EndScrollView();
        }

        // ── Input bar ─────────────────────────────────────────────────────
        private void DrawInput()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            GUI.SetNextControlName("ChatInput");
            _input = EditorGUILayout.TextArea(_input, _inputStyle,
                GUILayout.MinHeight(EditorGUIUtility.singleLineHeight * 2.5f));

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            bool canSend = !_waiting && !string.IsNullOrWhiteSpace(_input);
            GUI.enabled = canSend;

            if (GUILayout.Button("Send  ▶", GUILayout.Width(80), GUILayout.Height(22))
                || (Event.current.type == EventType.KeyDown
                    && Event.current.keyCode == KeyCode.Return
                    && Event.current.shift
                    && canSend))
            {
                Send();
                Event.current.Use();
            }

            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        // ── Send ──────────────────────────────────────────────────────────
        private void Send()
        {
            string msg = _input.Trim();
            _input = "";
            GUI.FocusControl(null);

            _history.Add(new ChatEntry("user", msg));
            _waiting  = true;
            _status   = "Sending to Ollama…";
            _pendingError = false;
            _pendingResponse = null;
            _scroll = new Vector2(0, float.MaxValue);
            Repaint();

            string model   = _useCustom ? _customModel : KnownModels[_modelIndex];
            var    payload = BuildPayload(model, msg);

            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            // Fire HTTP off the main thread; bridge back via _pendingResponse
            Task.Run(async () =>
            {
                try
                {
                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
                    var content  = new StringContent(payload, Encoding.UTF8, "application/json");
                    var response = await client.PostAsync(OllamaUrl, content, token);
                    var body     = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                        throw new Exception($"HTTP {(int)response.StatusCode}: {body}");

                    string reply = ParseOllamaResponse(body);
                    lock (this) _pendingResponse = reply;
                }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    lock (this) { _pendingResponse = ex.Message; _pendingError = true; }
                }
            }, token);
        }

        // ── Poll for response (called each OnGUI) ─────────────────────────
        private void PollResponse()
        {
            if (!_waiting) return;
            Repaint(); // keep animating "Thinking…"

            string resp;
            bool   isErr;
            lock (this)
            {
                if (_pendingResponse == null) return;
                resp  = _pendingResponse;
                isErr = _pendingError;
                _pendingResponse = null;
            }

            _waiting = false;
            if (isErr)
            {
                _status = $"Error: {resp}";
                AddSystem($"⚠ {resp}");
            }
            else
            {
                _status = "✓ Response received";
                _history.Add(new ChatEntry("assistant", resp));
                _scroll = new Vector2(0, float.MaxValue);
            }
        }

        // ── Payload builder ───────────────────────────────────────────────
        private string BuildPayload(string model, string userMsg)
        {
            var messages = new System.Text.StringBuilder();

            // System prompt — compact game context
            string system = BuildSystemPrompt();
            AppendMsg(messages, "system", system, isFirst: true);

            // Rolling history (last 12 turns to stay within context)
            int start = Mathf.Max(0, _history.Count - 12);
            for (int i = start; i < _history.Count; i++)
            {
                var e = _history[i];
                if (e.Role == "system") continue;
                AppendMsg(messages, e.Role, e.Content);
            }

            // Current user message
            AppendMsg(messages, "user", userMsg);

            return $"{{\"model\":\"{Escape(model)}\",\"messages\":[{messages}],\"stream\":false,\"options\":{{\"num_ctx\":{OllamaNumCtx}}}}}";
        }

        private static void AppendMsg(StringBuilder sb, string role, string content, bool isFirst = false)
        {
            if (!isFirst && sb.Length > 0) sb.Append(',');
            sb.Append($"{{\"role\":\"{role}\",\"content\":\"{Escape(content)}\"}}");
        }

        private string BuildSystemPrompt()
        {
            var sb = new StringBuilder();
            sb.Append("You are the Ignition AI Design Assistant, embedded inside Unity Editor for the Ignition mobile racing game (formerly RaceQuest). ");
            sb.Append("Be concise, practical, and always reference the project's design laws when relevant.\n\n");

            sb.Append("GAME: Skill-based arcade mobile racer. One-liner: '90 seconds. Same car as everyone. Only skill wins.'\n");
            sb.Append("CURRENT PHASE: V0 — vertical slice. One track (Sunset Loop), one car, Time Trial + bot Ghost Duel.\n");
            sb.Append("HARD RULES: no pay-to-win, no RNG in outcomes, no forced ads, no car stat upgrades.\n\n");

            sb.Append("DRIVING MODEL: auto-accelerate, hold steer 0.4s = drift (15–35°), drift charges boost (3 tiers), tap to fire boost (+25% speed). Skill = line + drift timing + boost placement.\n");
            sb.Append("FEEL TARGETS: 0-100 km/h in ~2.2s, top speed ~160 km/h, bot gap 8–12%, lap 45–75s.\n\n");

            sb.Append("PALETTE (Sunset Circuit): Asphalt Indigo #46425A (60% dominant), Dune Sand #D9B380, Horizon Teal #2EC4B6, Sunset Peach #FFB86B, Ignition Orange #FF5E3A (player car/boost/CTA), Signal Cyan #35E0FF (UI/interactive only). NEVER use Orange or Cyan on environment art.\n\n");

            sb.Append("V0 DONE WHEN: core loop runs on-device 60fps, feel targets verified, ghost record/replay works, juice stack passes ART_DIRECTION §3 checklist, 5 humans play and ≥4 restart voluntarily.\n\n");

            if (_includeScene)
            {
                sb.Append("CURRENT SCENE: ");
                sb.Append(SceneManager.GetActiveScene().name);
                sb.Append(". Selected object: ");
                sb.Append(Selection.activeGameObject != null ? Selection.activeGameObject.name : "none");
                sb.Append(".\n");
            }

            sb.Append("Answer in the same language the user writes (Hebrew or English). Keep answers short and actionable.");
            return sb.ToString();
        }

        // ── JSON helpers ──────────────────────────────────────────────────
        private static string ParseOllamaResponse(string json)
        {
            // Minimal parser — avoids a full JSON dependency
            const string key = "\"content\":\"";
            int start = json.IndexOf(key, StringComparison.Ordinal);
            if (start < 0) return json;
            start += key.Length;
            var sb = new StringBuilder();
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == start || json[i - 1] != '\\')) break;
                if (c == '\\' && i + 1 < json.Length)
                {
                    char next = json[++i];
                    sb.Append(next switch { 'n' => '\n', 'r' => '\r', 't' => '\t', _ => next });
                    continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static string Escape(string s) =>
            s.Replace("\\", "\\\\").Replace("\"", "\\\"")
             .Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

        // ── Styles ────────────────────────────────────────────────────────
        private static void EnsureStyles()
        {
            if (_stylesInit) return;
            _stylesInit = true;

            _bubbleUser = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                padding   = new RectOffset(8, 8, 4, 4),
                normal    = { background = MakeTex(new Color(0.18f, 0.35f, 0.50f, 0.35f)) },
                wordWrap  = true,
                richText  = true,
            };

            _bubbleAi = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                padding   = new RectOffset(8, 8, 4, 4),
                normal    = { background = MakeTex(new Color(0.22f, 0.20f, 0.28f, 0.5f)) },
                wordWrap  = true,
                richText  = true,
            };

            _bubbleSystem = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                padding   = new RectOffset(8, 8, 4, 4),
                normal    = { textColor = new Color(0.6f, 0.6f, 0.6f) },
                wordWrap  = true,
                fontStyle = FontStyle.Italic,
            };

            _inputStyle = new GUIStyle(EditorStyles.textArea)
            {
                wordWrap = true,
            };
        }

        private static Texture2D MakeTex(Color col)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, col);
            tex.Apply();
            return tex;
        }

        // ── Helpers ───────────────────────────────────────────────────────
        private void AddSystem(string msg) => _history.Add(new ChatEntry("system", msg));

        private class ChatEntry
        {
            public string Role;
            public string Content;
            public ChatEntry(string role, string content) { Role = role; Content = content; }
        }
    }
}
