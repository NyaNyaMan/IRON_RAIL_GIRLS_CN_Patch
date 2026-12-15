using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace IronRailGirls.ChinesePatch
{
    internal sealed class StageTranslation
    {
        public string Title = "";
        public string SubTitle = "";
        public string Description = "";
    }

    internal static class TranslationStore
    {
        private static readonly Dictionary<string, string> _dialogue = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _staticTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _standaloneTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _characterSpeeches = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, StageTranslation> _stages = new Dictionary<string, StageTranslation>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _bossNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _codeStrings = new Dictionary<string, string>(StringComparer.Ordinal);

        private static readonly Regex EndlessBossJpRegex = new Regex(@"^(\d+)周目\s+(.+)$", RegexOptions.Compiled);
        private static readonly Regex EndlessBossEnRegex = new Regex(@"^Loop\s+(\d+)\s+(.+)$", RegexOptions.Compiled);

        internal static IReadOnlyDictionary<string, string> DialogueMap => _dialogue;

        internal static string GetAllUsedCharacters()
        {
            var seen = new HashSet<char>();
            var sb = new StringBuilder(2048);

            void AddStr(string s)
            {
                if (string.IsNullOrEmpty(s)) return;
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c >= 0x20 && seen.Add(c))
                    {
                        sb.Append(c);
                    }
                }
            }

            for (char c = (char)0x20; c <= (char)0x7E; c++) AddStr(c.ToString());
            AddStr("，。！？、；：“”‘’（）《》【】『』「」…—·～％℃");

            foreach (var v in _dialogue.Values) AddStr(v);
            foreach (var v in _staticTexts.Values) AddStr(v);
            foreach (var v in _standaloneTexts.Values) AddStr(v);
            foreach (var v in _characterSpeeches.Values) AddStr(v);
            foreach (var v in _bossNames.Values) AddStr(v);
            foreach (var v in _codeStrings.Values) AddStr(v);
            foreach (var st in _stages.Values)
            {
                AddStr(st.Title);
                AddStr(st.SubTitle);
                AddStr(st.Description);
            }

            return sb.ToString();
        }

        internal static void Load(string pluginDir)
        {
            string transDir = Path.Combine(pluginDir, "translations");
            LoadDialogueCsv(Path.Combine(transDir, "dialogue.csv"));
            LoadUiAndDataJson(Path.Combine(transDir, "ui_and_data.json"));

            Plugin.Log.LogInfo(
                $"Loaded translations: dialogue={_dialogue.Count}, static={_staticTexts.Count}, " +
                $"standalone={_standaloneTexts.Count}, speeches={_characterSpeeches.Count}, " +
                $"stages={_stages.Count}, bosses={_bossNames.Count}, code={_codeStrings.Count}");
        }

        private static void LoadDialogueCsv(string path)
        {
            _dialogue.Clear();
            if (!File.Exists(path))
            {
                Plugin.Log.LogError($"Missing translation file: {path}");
                return;
            }

            string raw = File.ReadAllText(path, Encoding.UTF8);
            var rows = ParseCsv(raw);
            for (int i = 1; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.Count < 4) continue;
                string key = row[0].Trim();
                string zh = row[3].Replace("\\n", "\n").Trim();
                if (!string.IsNullOrEmpty(key))
                {
                    _dialogue[key] = zh;
                }
            }
        }

        private static void LoadUiAndDataJson(string path)
        {
            _staticTexts.Clear();
            _standaloneTexts.Clear();
            _characterSpeeches.Clear();
            _stages.Clear();
            _bossNames.Clear();
            _codeStrings.Clear();

            if (!File.Exists(path))
            {
                Plugin.Log.LogError($"Missing translation file: {path}");
                return;
            }

            JObject root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));

            LoadStringDict(root["static_texts"] as JObject, _staticTexts);
            LoadStringDict(root["standalone_texts"] as JObject, _standaloneTexts);
            LoadStringDict(root["character_speeches"] as JObject, _characterSpeeches);
            LoadStringDict(root["boss_names"] as JObject, _bossNames);
            LoadStringDict(root["code_strings"] as JObject, _codeStrings);

            // Also index EN speech variants into _characterSpeeches so CharacterChatManager fallback is caught immediately
            if (root["stage_data"] is JObject stagesObj)
            {
                foreach (var prop in stagesObj.Properties())
                {
                    if (prop.Value is JObject so)
                    {
                        _stages[prop.Name] = new StageTranslation
                        {
                            Title = Normalize(so.Value<string>("stageTitle") ?? ""),
                            SubTitle = Normalize(so.Value<string>("stageSubTitle") ?? ""),
                            Description = Normalize(so.Value<string>("description") ?? "")
                        };
                    }
                }
            }
        }

        private static void LoadStringDict(JObject obj, Dictionary<string, string> target)
        {
            if (obj == null) return;
            foreach (var prop in obj.Properties())
            {
                string k = Normalize(prop.Name);
                string v = Normalize(prop.Value?.ToString() ?? "");
                if (!string.IsNullOrEmpty(k))
                {
                    target[k] = v;
                }
            }
        }

        internal static string Normalize(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        internal static bool TryGetStatic(string jp, string en, out string zh)
        {
            string jpNorm = Normalize(jp);
            if (!string.IsNullOrEmpty(jpNorm))
            {
                if (_staticTexts.TryGetValue(jpNorm, out zh)) return true;
                if (_bossNames.TryGetValue(jpNorm, out zh)) return true;

                Match m = EndlessBossJpRegex.Match(jpNorm);
                if (m.Success && TryGetBoss(m.Groups[2].Value, out string bossZh))
                {
                    zh = string.Format(GetCode("StageManager.EndlessBossPrefix", "第{0}轮 {1}"), m.Groups[1].Value, bossZh);
                    return true;
                }
            }

            string enNorm = Normalize(en);
            if (!string.IsNullOrEmpty(enNorm))
            {
                if (_staticTexts.TryGetValue(enNorm, out zh)) return true;

                Match m = EndlessBossEnRegex.Match(enNorm);
                if (m.Success && TryGetBoss(m.Groups[2].Value, out string bossZh))
                {
                    zh = string.Format(GetCode("StageManager.EndlessBossPrefix", "第{0}轮 {1}"), m.Groups[1].Value, bossZh);
                    return true;
                }
            }

            zh = null;
            return false;
        }

        internal static bool TryGetStandalone(string raw, out string zh)
        {
            string norm = Normalize(raw);
            if (string.IsNullOrEmpty(norm))
            {
                zh = null;
                return false;
            }
            if (_standaloneTexts.TryGetValue(norm, out zh)) return true;
            if (_staticTexts.TryGetValue(norm, out zh)) return true;
            if (_characterSpeeches.TryGetValue(norm, out zh)) return true;
            if (_bossNames.TryGetValue(norm, out zh)) return true;
            return false;
        }

        internal static bool TryGetSpeech(string raw, out string zh)
        {
            string norm = Normalize(raw);
            if (_characterSpeeches.TryGetValue(norm, out zh)) return true;
            if (_standaloneTexts.TryGetValue(norm, out zh)) return true;
            zh = null;
            return false;
        }

        internal static bool TryGetStage(string sceneName, out StageTranslation st)
        {
            if (!string.IsNullOrEmpty(sceneName) && _stages.TryGetValue(sceneName, out st))
            {
                return true;
            }
            st = null;
            return false;
        }

        internal static bool TryGetBoss(string name, out string zh)
        {
            string norm = Normalize(name);
            if (_bossNames.TryGetValue(norm, out zh)) return true;
            if (_staticTexts.TryGetValue(norm, out zh)) return true;
            zh = null;
            return false;
        }

        internal static string GetCode(string key, string fallback)
        {
            return _codeStrings.TryGetValue(key, out string val) ? val : fallback;
        }

        private static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool inQuotes = false;

            int i = 0;
            if (text.Length > 0 && text[0] == '\ufeff') i = 1;

            while (i < text.Length)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            cell.Append('"');
                            i += 2;
                            continue;
                        }
                        inQuotes = false;
                        i++;
                        continue;
                    }
                    cell.Append(c);
                    i++;
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                        i++;
                    }
                    else if (c == ',')
                    {
                        row.Add(cell.ToString());
                        cell.Clear();
                        i++;
                    }
                    else if (c == '\r' || c == '\n')
                    {
                        row.Add(cell.ToString());
                        cell.Clear();
                        if (row.Count > 1 || !string.IsNullOrEmpty(row[0]))
                        {
                            rows.Add(row);
                        }
                        row = new List<string>();
                        if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i += 2;
                        else i++;
                    }
                    else
                    {
                        cell.Append(c);
                        i++;
                    }
                }
            }

            if (cell.Length > 0 || row.Count > 0)
            {
                row.Add(cell.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
