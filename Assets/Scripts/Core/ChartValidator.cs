using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>v40: editor-side static chart audit with grid-row numbers (no gameplay mutation).</summary>
    public static class ChartValidator
    {
        public static string Run(ChartData c, out int errors, out int warnings)
        {
            int ec = 0, wc = 0;
            errors = 0; warnings = 0;
            if (c == null) { errors = 1; return "没有谱面。"; }
            c.EnsureDefaults();
            var log = new List<string>();
            Action<string> err = m => { ec++; if (log.Count < 24) log.Add("✕ " + m); };
            Action<string> warn = m => { wc++; if (log.Count < 24) log.Add("△ " + m); };
            float eps = 0.001f;
            float len = c.lengthBeats;
            float step = Mathf.Max(0.01f, c.rowStepBeats);

            // Out-of-range beats.
            for (int i = 0; i < c.notes.Length; i++) { var n = c.notes[i]; if (n == null || n.beat < -eps || n.beat > len + eps || n.lane < c.LaneMin || n.lane > c.LaneMax) err("光块 #" + (i + 1) + " 越界拍或轨道 " + (n != null ? n.beat.ToString("0.###") : "null")); }
            for (int i = 0; i < c.holds.Length; i++) { var h = c.holds[i]; if (h == null || h.lane < c.LaneMin || h.lane > c.LaneMax || h.beat < -eps || h.beat + h.lengthBeats > len + eps || h.lengthBeats <= 0f) err("长条 #" + (i + 1) + " 越界（" + (h != null ? h.beat.ToString("0.##") + ".." + (h.beat + h.lengthBeats).ToString("0.##") : "null") + "）"); }
            float minReach = ChartData.LaneCenterX(c.LaneMin) - ChartData.LaneWidth * 1.15f;
            float maxReach = ChartData.LaneCenterX(c.LaneMax) + ChartData.LaneWidth * 1.15f;
            for (int i = 0; i < c.yellowNotes.Length; i++)
            {
                var y = c.yellowNotes[i];
                if (y == null || y.beat < -eps || y.beat > len + eps) { err("黄符 #" + (i + 1) + " 越界拍"); continue; }
                if (y.x < minReach - eps || y.x > maxReach + eps) { err("黄符 #" + (i + 1) + " 横坐标不可达：X " + y.x.ToString("0.##")); continue; }
                if (!c.IsAirBeat(y.beat))
                {
                    int yr = c.RowOfBeat(y.beat);
                    int yl = Mathf.Clamp(Mathf.RoundToInt(y.x / ChartData.LaneWidth + ChartData.CenterLane), c.LaneMin, c.LaneMax);
                    if (!c.HasTile(yr, yl)) err("黄符 #" + (i + 1) + " 位于虚空：第 " + (yr + 1) + " 行 轨 " + (yl + 1));
                }
            }
            for (int i = 0; i < c.pads.Length; i++) { var p = c.pads[i]; if (p == null || p.lane < c.LaneMin || p.lane > c.LaneMax || p.beat < -eps || p.beat > len + eps) err("跳板 #" + (i + 1) + " 越界拍或轨道"); }
            for (int i = 0; i < c.tileEffects.Length; i++) { var e = c.tileEffects[i]; if (e == null || e.row < 0 || e.row >= c.RowCount || e.lane < c.LaneMin || e.lane > c.LaneMax) err("地砖动效 #" + (i + 1) + " 行/轨越界"); }

            // Duplicate notes in the same cell (an intentional red+blue chord is allowed).
            var seen = new Dictionary<string, int>();
            for (int i = 0; i < c.notes.Length; i++)
            {
                var n = c.notes[i]; if (n == null) continue;
                string key = Mathf.RoundToInt(n.beat * 1000f) + "|" + n.lane + "|" + n.color;
                int was; seen.TryGetValue(key, out was);
                if (was > 0) err("同格重叠光块：第 " + (Mathf.FloorToInt(n.beat / step) + 1) + " 行 轨 " + (n.lane + 1) + " 拍 " + n.beat.ToString("0.###") + " 色 " + n.color);
                seen[key] = was + 1;
            }
            for (int i = 0; i < c.yellowNotes.Length; i++)
            {
                var y = c.yellowNotes[i]; if (y == null) continue;
                string key = "y|" + Mathf.RoundToInt(y.beat * 1000f) + "|" + Mathf.RoundToInt(y.x * 100f);
                int was; seen.TryGetValue(key, out was);
                if (was > 0) err("同拍同位置重叠黄符：第 " + (Mathf.FloorToInt(y.beat / step) + 1) + " 行 X " + y.x.ToString("0.##"));
                seen[key] = was + 1;
            }

            // HOLD lanes must have solid ground for their whole span.
            for (int i = 0; i < c.holds.Length; i++)
            {
                var h = c.holds[i]; if (h == null) continue;
                int first = Mathf.Max(0, Mathf.FloorToInt(h.beat / step + 0.0001f));
                int last = Mathf.Max(first, Mathf.FloorToInt((h.beat + h.lengthBeats - 0.0001f) / step + 0.0001f));
                for (int r = first; r <= last && r < c.RowCount; r++)
                    if (!c.HasTile(r, h.lane)) { err("长条穿空：第 " + (r + 1) + " 行 轨 " + (h.lane + 1) + " 拍 " + h.beat.ToString("0.##") + ".." + (h.beat + h.lengthBeats).ToString("0.##")); break; }
            }

            // A pad must land on a real tile.
            for (int i = 0; i < c.pads.Length; i++)
            {
                var p = c.pads[i]; if (p == null) continue;
                float landBeat = p.beat + c.rowStepBeats * 0.5f + c.PadAirBeats(p);
                int row = Mathf.FloorToInt((landBeat + 0.0001f) / step);
                if (row < 0 || row >= c.RowCount || !c.HasTile(row, p.lane))
                    err("跳板落点无砖：跳板拍 " + p.beat.ToString("0.##") + " 轨 " + (p.lane + 1) + " → 落点行 " + (row + 1) + " 拍 " + landBeat.ToString("0.##"));
            }

            // Dense consecutive chords (a soft warning; thresholds are deliberately conservative).
            var chords = new List<float>();
            var grouped = new Dictionary<int, int>();
            for (int i = 0; i < c.notes.Length; i++)
            {
                var n = c.notes[i]; if (n == null) continue;
                int key = Mathf.RoundToInt(n.beat * 1000f) * 16 + n.lane;
                int mask; grouped.TryGetValue(key, out mask); grouped[key] = mask | (1 << Mathf.Clamp(n.color, 0, 1));
            }
            foreach (var kv in grouped) if (kv.Value == 3) chords.Add(kv.Key / 16f / 1000f);
            chords.Sort();
            int run = 1;
            for (int i = 0; i < chords.Count; i++)
            {
                if (i > 0 && chords[i] - chords[i - 1] <= 0.501f) run++; else run = 1;
                if (run == 5)
                {
                    int row = Mathf.FloorToInt(chords[i] / step) + 1;
                    warn("连续双押过密：到第 " + row + " 行为止有 " + run + " 组间隔 ≤ 半拍；检查第 " + Mathf.FloorToInt(chords[Mathf.Max(0, i - 4)] / step + 1) + "–" + row + " 行");
                    run = 0;
                }
            }

            errors = ec; warnings = wc;
            var sb = new StringBuilder();
            sb.Append(errors == 0 && warnings == 0 ? "✓ 谱面检查通过" : "谱面检查结果").Append("：错误 ").Append(errors).Append(" · 提醒 ").Append(warnings);
            for (int i = 0; i < log.Count; i++) sb.Append("\n").Append(log[i]);
            if (errors + warnings > log.Count) sb.Append("\n…还有 ").Append(errors + warnings - log.Count).Append(" 条");
            return sb.ToString();
        }
    }
}
