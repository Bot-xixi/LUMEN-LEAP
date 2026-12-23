using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>Handles built-in + user charts, settings and best scores.</summary>
    public static class SaveSystem
    {
        public static readonly string[] BuiltInIds =
        {
            "neon-warmup-off", "neon-warmup-low", "neon-warmup",
            "lumen-leap-off", "lumen-leap-low", "lumen-leap-high", "lumen-leap",
            "overclock-nebula-off", "overclock-nebula-low", "overclock-nebula-high", "overclock-nebula"
        };
        private static List<ChartData> _cachedCharts;
        private static SettingsData _settings;

        public static string CustomDir
        {
            get
            {
                var dir = Path.Combine(Application.persistentDataPath, "Charts");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        /// <summary>Local folder that stores audio/cover files imported for custom charts. Created on demand (and at startup).</summary>
        public static string CustomAssetsDir
        {
            get
            {
                var dir = Path.Combine(Application.persistentDataPath, "CustomAssets");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static void InvalidateChartCache()
        {
            _cachedCharts = null;
        }

        public static ChartData LoadBuiltIn(string id)
        {
            var ta = Resources.Load<TextAsset>("Charts/" + id);
            if (ta == null)
            {
                Debug.LogError("Missing built-in chart: " + id);
                return null;
            }
            var chart = JsonUtility.FromJson<ChartData>(ta.text);
            if (chart == null) return null;
            chart.EnsureDefaults();
            chart.isBuiltIn = true;
            chart.filePath = null;
            return chart;
        }

        public static ChartData LoadFromFile(string path, bool builtIn)
        {
            try
            {
                var json = File.ReadAllText(path);
                var chart = JsonUtility.FromJson<ChartData>(json);
                if (chart == null) return null;
                chart.EnsureDefaults();
                chart.isBuiltIn = builtIn;
                chart.filePath = builtIn ? null : path;
                if (!builtIn) NormalizeBpmChangedAudioChart(chart);
                return chart;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read chart " + path + ": " + e.Message);
                return null;
            }
        }

        /// <summary>v15: older builds saved the original length when BPM was edited (sourceBpm stayed at the import BPM)
        /// and then fell back to a metronome. Repair such custom audio charts on load: stretch the beat length by the
        /// BPM ratio so the natural-speed recording covers the whole chart, then mark it as synced at the new BPM.</summary>
        private static void NormalizeBpmChangedAudioChart(ChartData chart)
        {
            if (chart == null || string.IsNullOrEmpty(chart.audioName)) return;
            if (Mathf.Abs(chart.bpm - chart.sourceBpm) <= 0.01f) return;
            float step = Mathf.Max(0.0001f, chart.rowStepBeats);
            float ratio = Mathf.Max(1f, chart.bpm) / Mathf.Max(1f, chart.sourceBpm);
            float newLength = chart.lengthBeats * ratio;
            newLength = Mathf.Max(step * 4f, Mathf.Round(newLength / step) * step);
            float authored = 0f;
            if (chart.notes != null) for (int i = 0; i < chart.notes.Length; i++) if (chart.notes[i] != null) authored = Mathf.Max(authored, chart.notes[i].beat);
            if (chart.holds != null) for (int i = 0; i < chart.holds.Length; i++) if (chart.holds[i] != null) authored = Mathf.Max(authored, chart.holds[i].beat + Mathf.Max(0f, chart.holds[i].lengthBeats));
            if (chart.pads != null) for (int i = 0; i < chart.pads.Length; i++) if (chart.pads[i] != null) authored = Mathf.Max(authored, chart.pads[i].beat);
            if (authored > 0f) newLength = Mathf.Max(newLength, Mathf.Ceil((authored + step * 4f) / step) * step);
            Debug.Log("[LumenLeap] bpm auto-audio sync chart=" + chart.id + " sourceBpm " + chart.sourceBpm + " -> " + chart.bpm +
                      " length " + chart.lengthBeats + " -> " + newLength + " (natural speed song; no metronome fallback)");
            chart.lengthBeats = newLength;
            chart.sourceBpm = chart.bpm;
            chart.EnsureRowBuffer();
        }

        public static List<ChartData> LoadAllCharts(bool refresh = false)
        {
            if (_cachedCharts != null && !refresh) return _cachedCharts;
            var order = new List<string>(BuiltInIds);
            var map = new Dictionary<string, ChartData>();
            foreach (var id in BuiltInIds)
            {
                var c = LoadBuiltIn(id);
                if (c != null) map[id] = c;
            }
            try
            {
                var dir = CustomDir;
                var files = Directory.GetFiles(dir, "*.json");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (var f in files)
                {
                    var c = LoadFromFile(f, false);
                    if (c == null) continue;
                    if (map.ContainsKey(c.id))
                    {
                        map[c.id] = c; // custom version overrides the built-in chart
                    }
                    else
                    {
                        map[c.id] = c;
                        order.Add(c.id);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Custom chart scan failed: " + e.Message);
            }
            _cachedCharts = new List<ChartData>();
            foreach (var id in order)
            {
                if (map.ContainsKey(id) && map[id] != null) _cachedCharts.Add(map[id]);
            }
            return _cachedCharts;
        }

        public static ChartData GetChart(string id)
        {
            var all = LoadAllCharts();
            for (int i = 0; i < all.Count; i++) if (all[i].id == id) return all[i];
            return all.Count > 0 ? all[0] : null;
        }

        private static string SafeFileName(string id)
        {
            var s = string.IsNullOrEmpty(id) ? "chart" : id;
            foreach (var ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
            s = Regex.Replace(s, @"\s+", "_");
            return s;
        }

        /// <summary>Replace a file only after the complete new version exists beside it on the same volume.</summary>
        internal static void ReplaceFileAtomically(string tempPath, string targetPath)
        {
            if (string.IsNullOrEmpty(tempPath) || string.IsNullOrEmpty(targetPath))
                throw new ArgumentException("临时文件路径和目标路径不能为空");
            if (!File.Exists(tempPath)) throw new FileNotFoundException("找不到待提交的临时文件", tempPath);
            if (File.Exists(targetPath)) File.Replace(tempPath, targetPath, null);
            else File.Move(tempPath, targetPath);
        }

        public static string SaveCustom(ChartData chart, bool autoRenameIfCollision = false)
        {
            chart.EnsureDefaults();
            if (string.IsNullOrEmpty(chart.id)) chart.id = "custom-" + DateTime.Now.ToString("MMdd-HHmmss");
            chart.noteCount = (chart.notes != null ? chart.notes.Length : 0) + (chart.holds != null ? chart.holds.Length : 0) +
                              (chart.yellowNotes != null ? chart.yellowNotes.Length : 0);
            chart.padCount = chart.pads != null ? chart.pads.Length : 0;
            if (string.IsNullOrEmpty(chart.audioName) || Mathf.Abs(chart.bpm - chart.sourceBpm) > 0.01f)
            {
                // Metronome-authored charts do not carry a song recording.
            }
            string path = Path.Combine(CustomDir, SafeFileName(chart.id) + ".json");
            string temp = path + ".tmp";
            try
            {
                File.WriteAllText(temp, JsonUtility.ToJson(chart, true));
                ReplaceFileAtomically(temp, path);
            }
            catch
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                throw;
            }
            chart.isBuiltIn = false;
            chart.filePath = path;
            InvalidateChartCache();
            return path;
        }

        public static ChartData CreateBlankChart()
        {
            var c = new ChartData
            {
                id = "custom-" + DateTime.Now.ToString("MMdd-HHmmss"),
                title = "未命名曲目",
                subtitle = "UNTITLED TRACK",
                artist = "我的原创谱面",
                difficulty = "自定义",
                difficultyKey = "custom",
                colorHex = "#3EDCFF",
                audioName = "",
                description = "在制谱工坊里写下的全新光轨。",
                bpm = 120f,
                sourceBpm = 120f,
                lengthBeats = 64f,
                rowStepBeats = 0.5f,
                jumpAirBeats = 2f,
                stars = 3,
                seed = 1,
                noteCount = 0,
                padCount = 0,
                format = 2,
                leftExtra = 0,
                rightExtra = 0
            };
            int rows = Mathf.CeilToInt(c.lengthBeats / c.rowStepBeats) + 12;
            c.rows = new RowData[rows];
            for (int r = 0; r < rows; r++) c.rows[r] = new RowData { mask = c.ActiveMask(), fx = c.DefaultFx() };
            c.notes = new NoteData[0];
            c.pads = new PadData[0];
            c.holds = new HoldData[0];
            return c;
        }

        // ------------------------------------------------------------------
        // Settings
        // ------------------------------------------------------------------

        public static SettingsData Settings
        {
            get
            {
                if (_settings == null) LoadSettings();
                return _settings;
            }
        }

        public static SettingsData LoadSettings()
        {
            _settings = new SettingsData
            {
                sensitivity = PlayerPrefs.GetFloat("ll_sens", 1.2f),
                master = PlayerPrefs.GetFloat("ll_master", 0.88f),
                music = PlayerPrefs.GetFloat("ll_music", 0.84f),
                sfx = PlayerPrefs.GetFloat("ll_sfx", 0.86f),
                offsetMs = PlayerPrefs.GetFloat("ll_offset", 0f),
                chordGlow = PlayerPrefs.GetInt("ll_chord_glow", 1) != 0,
                runSpeed = PlayerPrefs.GetFloat("ll_runspeed", 1f),
                leftKey1 = PlayerPrefs.GetString("ll_key_l1", "A"),
                leftKey2 = PlayerPrefs.GetString("ll_key_l2", "LeftArrow"),
                rightKey1 = PlayerPrefs.GetString("ll_key_r1", "D"),
                rightKey2 = PlayerPrefs.GetString("ll_key_r2", "RightArrow"),
                controlMode = PlayerPrefs.GetInt("ll_control_mode", 0),
                slashBlue = PlayerPrefs.GetString("ll_key_sb", "Q"),
                slashRed = PlayerPrefs.GetString("ll_key_sr", "E"),
                slashBlueC = PlayerPrefs.GetString("ll_key_sb_c", "J"),
                slashRedC = PlayerPrefs.GetString("ll_key_sr_c", "L")
            };
            _settings.sensitivity = Mathf.Clamp(_settings.sensitivity, 0.5f, 2.4f);
            _settings.master = Mathf.Clamp01(_settings.master);
            _settings.music = Mathf.Clamp01(_settings.music);
            _settings.sfx = Mathf.Clamp01(_settings.sfx);
            _settings.offsetMs = Mathf.Clamp(_settings.offsetMs, -120f, 120f);
            _settings.runSpeed = Mathf.Clamp(_settings.runSpeed <= 0f ? 1f : _settings.runSpeed, 0.5f, 3.0f);
            // v4 speed re-base (one-time): old tuning below 1.0 (the ~0.8-0.9 setting where the old deck looked
            // square-ish) becomes the new 1.00x square-tile reference. Slider afterwards stays 0.5..3.0.
            if (PlayerPrefs.HasKey("ll_runspeed") && PlayerPrefs.GetInt("ll_v4_runbase", 0) == 0)
            {
                if (_settings.runSpeed < 1.0f) _settings.runSpeed = 1.0f;
                PlayerPrefs.SetInt("ll_v4_runbase", 1);
                PlayerPrefs.SetFloat("ll_runspeed", _settings.runSpeed);
                PlayerPrefs.Save();
            }
            _settings.leftKey1 = MoveKeys.Parse(_settings.leftKey1, KeyCode.A).ToString();
            _settings.leftKey2 = MoveKeys.Parse(_settings.leftKey2, KeyCode.LeftArrow).ToString();
            _settings.rightKey1 = MoveKeys.Parse(_settings.rightKey1, KeyCode.D).ToString();
            _settings.rightKey2 = MoveKeys.Parse(_settings.rightKey2, KeyCode.RightArrow).ToString();
            _settings.controlMode = Mathf.Clamp(_settings.controlMode, 0, 3);
            _settings.slashBlue = MoveKeys.Parse(_settings.slashBlue, KeyCode.Q).ToString();
            _settings.slashRed = MoveKeys.Parse(_settings.slashRed, KeyCode.E).ToString();
            _settings.slashBlueC = MoveKeys.Parse(_settings.slashBlueC, KeyCode.J).ToString();
            _settings.slashRedC = MoveKeys.Parse(_settings.slashRedC, KeyCode.L).ToString();
            return _settings;
        }

        public static void SaveSettings()
        {
            var s = Settings;
            PlayerPrefs.SetFloat("ll_sens", s.sensitivity);
            PlayerPrefs.SetFloat("ll_master", s.master);
            PlayerPrefs.SetFloat("ll_music", s.music);
            PlayerPrefs.SetFloat("ll_sfx", s.sfx);
            PlayerPrefs.SetFloat("ll_offset", s.offsetMs);
            PlayerPrefs.SetInt("ll_chord_glow", s.chordGlow ? 1 : 0);
            PlayerPrefs.SetFloat("ll_runspeed", s.runSpeed);
            PlayerPrefs.SetString("ll_key_l1", s.leftKey1);
            PlayerPrefs.SetString("ll_key_l2", s.leftKey2);
            PlayerPrefs.SetString("ll_key_r1", s.rightKey1);
            PlayerPrefs.SetString("ll_key_r2", s.rightKey2);
            PlayerPrefs.SetInt("ll_control_mode", s.controlMode);
            PlayerPrefs.SetString("ll_key_sb", s.slashBlue);
            PlayerPrefs.SetString("ll_key_sr", s.slashRed);
            PlayerPrefs.SetString("ll_key_sb_c", s.slashBlueC);
            PlayerPrefs.SetString("ll_key_sr_c", s.slashRedC);
            PlayerPrefs.Save();
        }

        public static string SelectedChartId
        {
            get { return PlayerPrefs.GetString("ll_selected_chart", "lumen-leap"); }
            set { PlayerPrefs.SetString("ll_selected_chart", value); PlayerPrefs.Save(); }
        }

        // ------------------------------------------------------------------
        // Best records
        // ------------------------------------------------------------------

        public static BestRecord GetBest(string chartId)
        {
            string p = "ll_best_" + chartId + "_";
            var r = new BestRecord
            {
                score = PlayerPrefs.GetInt(p + "score", 0),
                accuracy = PlayerPrefs.GetFloat(p + "acc", 0f),
                maxCombo = PlayerPrefs.GetInt(p + "combo", 0),
                rank = PlayerPrefs.GetString(p + "rank", "-"),
                fullCombo = PlayerPrefs.GetInt(p + "fc", 0) == 1,
                hasRecord = PlayerPrefs.GetInt(p + "has", 0) == 1
            };
            return r;
        }

        public static bool RecordBest(ResultData r)
        {
            if (r == null || r.chart == null || r.failed || r.isTest || r.isAutoplay) return false;
            string p = "ll_best_" + r.chart.id + "_";
            var old = GetBest(r.chart.id);
            bool better = !old.hasRecord || r.score > old.score || (r.score == old.score && r.accuracy > old.accuracy);
            if (!better) return false;
            PlayerPrefs.SetInt(p + "has", 1);
            PlayerPrefs.SetInt(p + "score", r.score);
            PlayerPrefs.SetFloat(p + "acc", r.accuracy);
            PlayerPrefs.SetInt(p + "combo", r.maxCombo);
            PlayerPrefs.SetString(p + "rank", r.RankLetter);
            PlayerPrefs.SetInt(p + "fc", r.fullCombo ? 1 : 0);
            PlayerPrefs.Save();
            return true;
        }
    }
}
