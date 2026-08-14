using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RacingProject.EditorTools
{
    /// <summary>
    /// AI Scene Designer interview: the local LLM asks you questions (with clickable
    /// answers) to pin down the scene you imagine — theme, mood, surface, difficulty,
    /// scale — then composes the full scene spec and builds + installs it.
    /// If the LLM misbehaves at any step there is always a scripted fallback, so the
    /// wizard can never dead-end.
    /// </summary>
    public class GeneratedSceneWizard : EditorWindow
    {
        private const string LlmUrl = "http://localhost:8000/generate";
        private const int MaxQuestions = 7;
        private const int MinQuestions = 3;

        // scripted ladder — coverage guarantee when the LLM's question is unusable
        private static readonly (string q, string[] opts)[] Fallback =
        {
            ("What kind of world should the track live in?",
                new[] { "Huge snowy mountains", "Pirate coast with teal sea", "Dark dragon lands with lava", "Deep humid jungle with waterfalls", "Surprise me" }),
            ("How dramatic should the landscape feel?",
                new[] { "Gentle and open", "Big and impressive", "Overwhelming — giant peaks everywhere" }),
            ("What should the road be made of?",
                new[] { "Classic dark asphalt", "Old stone blocks", "Pale worn cement", "Packed sand", "Packed snow" }),
            ("How hard should the lap be to drive?",
                new[] { "Relaxed cruising", "Balanced — some bite", "Hard: hairpins and steep dives" }),
            ("How long should one lap feel?",
                new[] { "Short and punchy (~1 min)", "Medium", "Long endurance lap" }),
            ("How busy should the scenery be?",
                new[] { "Clean and minimal", "Normal", "Dense — boulders, trees and statues everywhere" }),
            ("Should the lap have jumps?",
                new[] { "No jumps", "One big jump", "Several jumps — send it" }),
        };

        [Serializable] private class GenResponse { public string response; public string model; }
        [Serializable] private class QuestionMsg { public string question; public string[] options; public bool done; }

        private enum Stage { Concept, Interview, Done }

        private Stage _stage = Stage.Concept;
        private string _concept = "";
        private string _freeAnswer = "";
        private QuestionMsg _current;
        private readonly List<string> _transcript = new List<string>();
        private int _asked;
        private string _log = "";
        private Vector2 _scroll;

        [MenuItem("Tools/Racing Project/92 · Scene Designer (AI Interview)…")]
        public static void Open() => GetWindow<GeneratedSceneWizard>("Scene Designer");

        private void OnGUI()
        {
            switch (_stage)
            {
                case Stage.Concept: DrawConcept(); break;
                case Stage.Interview: DrawInterview(); break;
                case Stage.Done: DrawDone(); break;
            }
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(160));
            EditorGUILayout.TextArea(_log, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void DrawConcept()
        {
            EditorGUILayout.LabelField("Describe your idea in one line (or leave empty):", EditorStyles.boldLabel);
            _concept = EditorGUILayout.TextArea(_concept, GUILayout.MinHeight(40));
            if (GUILayout.Button("START INTERVIEW", GUILayout.Height(34)))
            {
                _transcript.Clear();
                _asked = 0;
                if (!string.IsNullOrWhiteSpace(_concept))
                    _transcript.Add("Initial idea: " + _concept.Trim());
                NextQuestion();
            }
        }

        private void DrawInterview()
        {
            EditorGUILayout.LabelField($"Question {_asked} of ~{MaxQuestions}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField(_current.question, EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(4);
            foreach (var opt in _current.options ?? Array.Empty<string>())
                if (GUILayout.Button(opt))
                    Answer(opt);
            EditorGUILayout.BeginHorizontal();
            _freeAnswer = EditorGUILayout.TextField(_freeAnswer);
            if (GUILayout.Button("Answer", GUILayout.Width(70)) && !string.IsNullOrWhiteSpace(_freeAnswer))
            {
                Answer(_freeAnswer.Trim());
                _freeAnswer = "";
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6);
            if (_asked > MinQuestions && GUILayout.Button("Enough questions — BUILD IT NOW", GUILayout.Height(28)))
                Compose();
        }

        private void DrawDone()
        {
            EditorGUILayout.HelpBox("Scene built and installed. Press Play — or start a new interview.", MessageType.Info);
            if (GUILayout.Button("New scene interview", GUILayout.Height(30)))
            {
                _stage = Stage.Concept;
                _log = "";
            }
        }

        private void Answer(string a)
        {
            _transcript.Add($"Q: {_current.question}\nA: {a}");
            if (_asked >= MaxQuestions) Compose();
            else NextQuestion();
        }

        private void NextQuestion()
        {
            _asked++;
            string system =
                "You are interviewing a player to design a racing scene. Based on the conversation so far, " +
                "ask ONE next short question that most narrows down the scene, with 3-5 short answer options. " +
                "Cover over the interview: world theme, landscape drama, road surface, difficulty, lap length, scenery density. " +
                "Never repeat a topic already answered. Output ONLY JSON: " +
                "{\"question\":\"...\",\"options\":[\"...\"],\"done\":false}. " +
                "Set done=true instead when everything needed is known.";
            string llm = CallLlm(string.Join("\n", _transcript) + "\n(Questions asked so far: " + (_asked - 1) + ")",
                                 system, 0.6f);
            _current = ParseJson<QuestionMsg>(llm);
            if (_current == null || string.IsNullOrWhiteSpace(_current.question) || _current.options == null || _current.options.Length == 0)
            {
                if (_current != null && _current.done && _asked > MinQuestions) { Compose(); return; }
                var fb = Fallback[Mathf.Min(_asked - 1, Fallback.Length - 1)];
                _current = new QuestionMsg { question = fb.q, options = fb.opts };
                _log += $"(scripted question {_asked} — LLM answer was unusable)\n";
            }
            else if (_current.done && _asked > MinQuestions) { Compose(); return; }
            _stage = Stage.Interview;
            Repaint();
        }

        private void Compose()
        {
            string system =
                "You are a race scene compiler. From the interview transcript, output the FINAL scene spec as ONLY JSON:\n" +
                "{\"theme\":\"snow_mountain\"|\"pirate_shore\"|\"dragon_nest\"|\"amazon_forest\"|\"highland_castle\"|\"volcano_lava\",\"surface\":\"asphalt\"|\"cement\"|\"stone\"|\"sand\"|\"snow\"," +
                "\"seed\":<int 1-99>,\"rock_density\":<0.3-2.2>,\"peak_scale\":<0.5-1.5>,\"flora_density\":<0.0-2.5>," +
                "\"obstacles\":<0.0-1.5, logs+barrels on the road, ONLY for hard/obstacle races, else 0>,\"pieces\":[...]}\n" +
                "pieces: {\"trackType\":\"straight\",\"length\":20-400,\"elevation_change\":0} | " +
                "{\"trackType\":\"hill_up\",\"length\":20-400,\"elevation_change\": meters as a plain number, " +
                "positive climb or negative dive (example: 18 or -18), magnitude at most 15% of length} | " +
                "{\"trackType\":\"turn\",\"angle\":45|90,\"dir\":\"right\"|\"left\",\"radius\":18-60 (18-25 sharp hairpin)} | " +
                "{\"trackType\":\"jump\",\"length\":70-180,\"gap\":8-22,\"kick\":2.5-4.5} (only if the player wants jumps) | " +
                "{\"trackType\":\"bridge\",\"length\":50-180,\"elevation_change\":max 10% of length} (thin deck on stone towers over a chasm — spatial drama)\n" +
                "STRICT JSON: plain numbers only (never a plus-minus symbol), no comments, no trailing commas. " +
                "Themes and surfaces must be from the lists above.\n" +
                "Signed turn angles (right positive, left negative) must SUM to +360 — S-curves and chicanes welcome. " +
                "Total climb equals total descent. 8-16 pieces. " +
                "Map the player's answers faithfully: harder = sharper turns and steeper hills; " +
                "denser scenery = higher rock_density; more drama = higher peak_scale.";
            string llm = CallLlm(string.Join("\n", _transcript), system, 0.4f);
            string spec = ExtractJsonObject(llm);
            if (spec != null) spec = spec.Replace("±", "");
            bool viaSpec = spec != null && spec.Contains("\"pieces\"");
            try
            {
                EditorUtility.DisplayProgressBar("Scene Designer", "Blender is building your world…", 0.5f);
                string script = Path.Combine(Directory.GetCurrentDirectory(), "tools-blender", "generate_lap.ps1");
                string summary = string.Join("; ", _transcript).Replace("\"", "'").Replace("\n", " ");
                string promptArgs = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Prompt \"{summary}\"";
                bool ok;
                if (viaSpec)
                {
                    string specPath = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "lap_params_wizard.json");
                    File.WriteAllText(specPath, spec, new UTF8Encoding(false));
                    _log += "Spec: " + spec + "\n";
                    ok = RunPipeline($"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -SpecFile \"{specPath}\"");
                    if (!ok)
                    {
                        _log += "\n(spec build failed — retrying via one-shot AI design)\n";
                        ok = RunPipeline(promptArgs);
                    }
                }
                else
                {
                    _log += "(spec unusable — using one-shot AI design)\n";
                    ok = RunPipeline(promptArgs);
                }
                if (!ok)
                {
                    _log += "\nBUILD FAILED — see log above.";
                    Debug.LogError("[SCENE-WIZARD] build failed — see Scene Designer window log.");
                    _stage = Stage.Concept;
                    return;
                }
                EditorUtility.DisplayProgressBar("Scene Designer", "Importing + installing…", 0.85f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                GeneratedTrackInstaller.Install();
                _log += "\nDONE — scene installed. Press Play!";
                _stage = Stage.Done;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private bool RunPipeline(string args)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = args,
                WorkingDirectory = Directory.GetCurrentDirectory(),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(300000);
                _log += stdout;
                if (!string.IsNullOrEmpty(stderr)) _log += "\n[stderr]\n" + stderr;
                return p.ExitCode == 0;
            }
        }

        // ---------- helpers ----------

        private string CallLlm(string prompt, string system, float temperature)
        {
            try
            {
                EditorUtility.DisplayProgressBar("Scene Designer", "Asking the local AI…", 0.3f);
                using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(120) })
                {
                    string body = "{\"prompt\":\"" + Escape(prompt) + "\",\"system\":\"" + Escape(system) +
                                  "\",\"temperature\":" + temperature.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";
                    var content = new StringContent(body, Encoding.UTF8, "application/json");
                    var resp = client.PostAsync(LlmUrl, content).Result;
                    string text = resp.Content.ReadAsStringAsync().Result;
                    var parsed = JsonUtility.FromJson<GenResponse>(text);
                    return parsed?.response ?? "";
                }
            }
            catch (Exception e)
            {
                _log += "(LLM unreachable: " + e.Message + ")\n";
                return "";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static string Escape(string s) =>
            s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");

        private static string ExtractJsonObject(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            int a = raw.IndexOf('{');
            int b = raw.LastIndexOf('}');
            return (a < 0 || b <= a) ? null : raw.Substring(a, b - a + 1);
        }

        private static T ParseJson<T>(string raw) where T : class
        {
            string json = ExtractJsonObject(raw);
            if (json == null) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch { return null; }
        }
    }
}
