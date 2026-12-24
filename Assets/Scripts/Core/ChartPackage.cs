using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>Portable .llchart file (a ZIP) = chart.json + bundled custom audio + cover bytes.
    /// Built-in audio/cover names stay as resource names because they already ship with the game.
    /// Packages are treated as untrusted input: archive, JSON and chart coordinates are bounded before use.</summary>
    public static class ChartPackage
    {
        public const string Extension = ".llchart";
        public const string Marker = "package:";

        private const int MaxArchiveEntries = 32;
        private const int MaxManifestBytes = 64 * 1024;
        private const int MaxChartBytes = 4 * 1024 * 1024;
        private const long MaxAudioBytes = 256L * 1024 * 1024;
        private const long MaxCoverBytes = 16L * 1024 * 1024;
        private const long MaxArchiveUncompressedBytes = MaxManifestBytes + MaxChartBytes + MaxAudioBytes + MaxCoverBytes + 1024L * 1024;
        private const int MaxRows = 500000;
        private const int MaxNotes = 150000;
        private const int MaxPads = 50000;
        private const int MaxHolds = 50000;
        private const int MaxTileEffects = 150000;
        private const int MaxSlides = 150000;
        private const int MaxAutoRoute = 500000;
        private const int MaxBpmChanges = 10000;
        private const int MaxTextLength = 512;
        private const int MaxPathLength = 1024;

        [Serializable]
        private class Manifest
        {
            public string format = "LumenLeapChartPackage";
            public int version = 1;
            public string exportedAt = "";
        }

        public static bool Export(ChartData chart, string targetPath, out string message)
        {
            message = "";
            if (chart == null) { message = "没有谱面"; return false; }
            if (string.IsNullOrEmpty(targetPath)) { message = "没有选择保存位置"; return false; }
            string tmp = targetPath + ".tmp";
            try
            {
                chart.EnsureDefaults();
                chart.EnsureRowBuffer();
                var export = chart.Clone();
                string audioPath = null, coverPath = null;
                string audioEntry = null, coverEntry = null;
                int warnings = 0;

                string a = chart.audioName ?? "";
                if (!string.IsNullOrEmpty(a) && AudioManager.IsFileAudio(a))
                {
                    string ext = Path.GetExtension(a);
                    if (string.IsNullOrEmpty(ext)) ext = ".bin";
                    audioPath = a;
                    audioEntry = "audio" + ext.ToLowerInvariant();
                    export.audioName = Marker + audioEntry;
                }
                else if (!string.IsNullOrEmpty(a) && (a.IndexOf('/') >= 0 || a.IndexOf('\\') >= 0 || a.IndexOf(':') >= 0))
                {
                    export.audioName = "";
                    warnings++;
                }
                // else: a plain name like song_normal is a built-in resource and stays as-is

                string j = chart.jacket ?? "";
                if (!string.IsNullOrEmpty(j) && File.Exists(j) && (j.IndexOf('/') >= 0 || j.IndexOf('\\') >= 0 || j.IndexOf(':') >= 0))
                {
                    string ext = Path.GetExtension(j);
                    if (string.IsNullOrEmpty(ext)) ext = ".png";
                    coverPath = j;
                    coverEntry = "cover" + ext.ToLowerInvariant();
                    export.jacket = Marker + coverEntry;
                }
                else if (!string.IsNullOrEmpty(j) && (j.IndexOf('/') >= 0 || j.IndexOf('\\') >= 0 || j.IndexOf(':') >= 0))
                {
                    export.jacket = "";
                    warnings++;
                }
                // else: a plain built-in art name like jacket-neon-warmup stays as-is

                if (File.Exists(tmp)) File.Delete(tmp);
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    AddText(zip, "manifest.json", JsonUtility.ToJson(new Manifest { exportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") }, true));
                    AddText(zip, "chart.json", JsonUtility.ToJson(export, true));
                    if (audioPath != null) AddFile(zip, audioEntry, audioPath);
                    if (coverPath != null) AddFile(zip, coverEntry, coverPath);
                }
                SaveSystem.ReplaceFileAtomically(tmp, targetPath);
                long size = new FileInfo(targetPath).Length;
                message = "已导出：" + Path.GetFileName(targetPath) + "（" + (size / 1024f).ToString("0.0") + " KB；谱面信息 + "
                          + (audioPath != null ? "音频" : (string.IsNullOrEmpty(a) ? "无音频/节拍器" : "内置音频")) + " + "
                          + (coverPath != null ? "曲绘" : (string.IsNullOrEmpty(j) ? "无曲绘" : "内置曲绘")) + "）"
                          + (warnings > 0 ? " · 有 " + warnings + " 个资源文件缺失未打包" : "");
                return true;
            }
            catch (Exception e)
            {
                message = e.Message;
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                return false;
            }
        }

        public static bool Import(string sourcePath, out ChartData imported, out string message)
        {
            imported = null;
            message = "";
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) { message = "找不到谱面文件"; return false; }
            var createdAssets = new List<string>();
            try
            {
                using (var fs = new FileStream(sourcePath, FileMode.Open, FileAccess.Read))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    ValidateArchiveBudgets(zip);

                    var mf = zip.GetEntry("manifest.json");
                    if (mf != null)
                    {
                        var mi = JsonUtility.FromJson<Manifest>(ReadTextLimited(mf, MaxManifestBytes));
                        if (mi != null && !string.IsNullOrEmpty(mi.format) && mi.format != "LumenLeapChartPackage")
                        { message = "不是鲸跃光轨的谱面包格式"; return false; }
                        if (mi != null && mi.version > 1) { message = "这个谱面包来自更新版本（version " + mi.version + "），当前版本无法读取"; return false; }
                    }
                    var ce = zip.GetEntry("chart.json");
                    if (ce == null) { message = "文件里没有 chart.json，可能不是 .llchart 谱面包"; return false; }
                    string chartError;
                    var chart = JsonUtility.FromJson<ChartData>(ReadTextLimited(ce, MaxChartBytes));
                    if (chart == null) { message = "谱面数据损坏"; return false; }
                    if (!ValidateImportedChart(chart, out chartError))
                    {
                        message = "谱面内容无效：" + chartError;
                        return false;
                    }

                    string newId = "imported-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 4);
                    chart.id = newId;
                    chart.songId = newId;       // standalone song group: never merges with or overwrites an existing song
                    chart.songOrder = 9000;
                    chart.isBuiltIn = false;
                    chart.filePath = null;
                    chart.autoRouteValid = false;
                    chart.autoRouteError = "";
                    string assetDir = SaveSystem.CustomAssetsDir;
                    int missing = 0;

                    string a = chart.audioName ?? "";
                    if (a.StartsWith(Marker))
                    {
                        string en = a.Substring(Marker.Length);
                        string ext;
                        var e = ResolvePackageAsset(zip, en, true, out ext);
                        if (e != null)
                        {
                            string dest = Path.Combine(assetDir, newId + "_song" + ext);
                            ExtractTo(e, dest, MaxAudioBytes);
                            createdAssets.Add(dest);
                            chart.audioName = dest;
                        }
                        else { chart.audioName = ""; missing++; }
                    }
                    string j = chart.jacket ?? "";
                    if (j.StartsWith(Marker))
                    {
                        string en = j.Substring(Marker.Length);
                        string ext;
                        var e = ResolvePackageAsset(zip, en, false, out ext);
                        if (e != null)
                        {
                            string dest = Path.Combine(assetDir, newId + "_cover" + ext);
                            ExtractTo(e, dest, MaxCoverBytes);
                            createdAssets.Add(dest);
                            chart.jacket = dest;
                        }
                        else { chart.jacket = ""; missing++; }
                    }
                    string routeErr;
                    if (RunnerGame.RebuildAutoRoute(chart, out routeErr)) { chart.autoRouteValid = true; chart.autoRouteError = ""; }
                    else { chart.autoRouteValid = false; chart.autoRouteError = routeErr; }
                    string path = SaveSystem.SaveCustom(chart);
                    imported = chart;
                    createdAssets.Clear();
                    int notes = (chart.notes != null ? chart.notes.Length : 0) + (chart.holds != null ? chart.holds.Length : 0) +
                                (chart.yellowNotes != null ? chart.yellowNotes.Length : 0);
                    message = "已导入「" + chart.title + "」 · " + chart.difficulty + " · " + notes + " 音符 / " +
                              (chart.pads != null ? chart.pads.Length : 0) + " 跳板" +
                              (missing > 0 ? " · 有 " + missing + " 个资源在包内缺失" : "") +
                              " · 已保存到 " + Path.GetFileName(path);
                    return true;
                }
            }
            catch (Exception e)
            {
                for (int i = 0; i < createdAssets.Count; i++)
                    try { if (File.Exists(createdAssets[i])) File.Delete(createdAssets[i]); } catch { }
                message = "导入失败：" + e.Message;
                return false;
            }
        }

        private static void ValidateArchiveBudgets(ZipArchive zip)
        {
            if (zip.Entries.Count > MaxArchiveEntries)
                throw new InvalidDataException("谱面包内文件数量过多");
            long total = 0;
            for (int i = 0; i < zip.Entries.Count; i++)
            {
                long len = zip.Entries[i].Length;
                if (len < 0 || len > MaxArchiveUncompressedBytes - total)
                    throw new InvalidDataException("谱面包解压后超过 277 MB 安全上限");
                total += len;
            }
        }

        private static bool ValidateImportedChart(ChartData c, out string error)
        {
            error = "";
            if (!Finite(c.bpm) || c.bpm < 20f || c.bpm > 400f) { error = "BPM 必须在 20–400 之间"; return false; }
            if (!Finite(c.sourceBpm) || c.sourceBpm < 1f || c.sourceBpm > 400f) { error = "原始 BPM 无效"; return false; }
            if (!Finite(c.rowStepBeats) || c.rowStepBeats < 0.01f || c.rowStepBeats > 16f) { error = "行步长无效"; return false; }
            if (!Finite(c.jumpAirBeats) || c.jumpAirBeats < 0.1f || c.jumpAirBeats > 64f) { error = "默认腾空拍数无效"; return false; }
            if (!Finite(c.lengthBeats) || c.lengthBeats < 1f || c.lengthBeats > 1000000f) { error = "总拍数无效或过大"; return false; }
            if (!Finite(c.musicOffsetMs) || Mathf.Abs(c.musicOffsetMs) > 2000.1f) { error = "音乐偏移无效"; return false; }
            if (TooLong(c.title) || TooLong(c.subtitle) || TooLong(c.artist) || TooLong(c.difficulty) ||
                TooLong(c.difficultyKey) || TooLong(c.colorHex) || TooLong(c.description)) { error = "文字字段超过 512 字符上限"; return false; }
            if (TooLongPath(c.audioName) || TooLongPath(c.jacket)) { error = "资源路径过长"; return false; }
            if (!ValidPortableReference(c.audioName) || !ValidPortableReference(c.jacket)) { error = "资源引用包含不可移植的本机绝对路径"; return false; }
            if (Count(c.rows) > MaxRows || Count(c.notes) > MaxNotes || Count(c.yellowNotes) > MaxNotes || Count(c.stageEvents) > MaxNotes || Count(c.pads) > MaxPads || Count(c.holds) > MaxHolds ||
                Count(c.bpmChanges) > MaxBpmChanges ||
                Count(c.slides) > MaxSlides || Count(c.tileEffects) > MaxTileEffects || Count(c.tileColors) > MaxTileEffects || Count(c.autoRoute) > MaxAutoRoute)
            { error = "谱面数组超过安全数量上限"; return false; }
            double neededRows = Math.Ceiling(c.lengthBeats / c.rowStepBeats) + 12d;
            if (!Finite((float)Math.Min(double.MaxValue, neededRows)) || neededRows > MaxRows)
            { error = "总拍数与行步长需要超过 500000 行"; return false; }
            if (c.bpmChanges != null) for (int i = 0; i < c.bpmChanges.Length; i++)
            {
                var bc = c.bpmChanges[i];
                if (bc == null || !Finite(bc.beat) || !Finite(bc.bpm) || bc.beat < 0f || bc.beat > c.lengthBeats + 0.001f || bc.bpm < 40f || bc.bpm > 300f)
                { error = "第 " + (i + 1) + " 个分段 BPM 含无效拍号或速度"; return false; }
            }

            c.EnsureDefaults();
            float eps = 0.001f;
            for (int i = 0; i < c.notes.Length; i++)
            {
                var n = c.notes[i];
                if (n == null || !Finite(n.beat) || !Finite(n.height) || n.lane < c.LaneMin || n.lane > c.LaneMax ||
                    n.color < 0 || n.color > 1 || n.beat < -eps || n.beat > c.lengthBeats + eps || n.height < 0f || n.height > 20f)
                { error = "第 " + (i + 1) + " 个音符含无效拍号、轨道、颜色或高度"; return false; }
            }
            for (int i = 0; i < c.holds.Length; i++)
            {
                var h = c.holds[i];
                if (h == null || !Finite(h.beat) || !Finite(h.lengthBeats) || !Finite(h.height) ||
                    h.lane < c.LaneMin || h.lane > c.LaneMax || h.color < 0 || h.color > 1 ||
                    h.beat < -eps || h.beat + h.lengthBeats > c.lengthBeats + eps || h.lengthBeats <= 0f || h.height < 0f || h.height > 20f)
                { error = "第 " + (i + 1) + " 个长条越界或参数无效"; return false; }
            }
            for (int i = 0; i < c.yellowNotes.Length; i++)
            {
                var y = c.yellowNotes[i];
                float minReach = ChartData.LaneCenterX(c.LaneMin) - ChartData.LaneWidth * 1.15f;
                float maxReach = ChartData.LaneCenterX(c.LaneMax) + ChartData.LaneWidth * 1.15f;
                if (y == null || !Finite(y.beat) || !Finite(y.x) || !Finite(y.height) ||
                    y.beat < -eps || y.beat > c.lengthBeats + eps || y.x < minReach - eps ||
                    y.x > maxReach + eps || y.height < 0f || y.height > 20f)
                { error = "第 " + (i + 1) + " 个黄色音符含无效拍号、横坐标或高度"; return false; }
            }
            for (int i = 0; i < c.stageEvents.Length; i++)
            {
                var e = c.stageEvents[i];
                if (e == null || !Finite(e.beat) || !Finite(e.value) || !Finite(e.durationBeats) || e.beat < -eps || e.beat > c.lengthBeats + eps ||
                    (e.kind != "brightness" && e.kind != "background" && e.kind != "tilecolor") ||
                    e.value < 0.25f || e.value > 2.2f || e.durationBeats < 0f || e.durationBeats > 64f || TooLong(e.text))
                { error = "第 " + (i + 1) + " 个演出事件无效"; return false; }
            }
            for (int i = 0; i < c.pads.Length; i++)
            {
                var p = c.pads[i];
                if (p == null || !Finite(p.beat) || !Finite(p.airBeats) || p.lane < c.LaneMin || p.lane > c.LaneMax ||
                    p.beat < -eps || p.beat > c.lengthBeats + eps || p.airBeats < 0f || p.airBeats > 64f)
                { error = "第 " + (i + 1) + " 个跳板越界或参数无效"; return false; }
            }
            for (int i = 0; i < c.slides.Length; i++)
            {
                var s = c.slides[i];
                if (s == null || s.row < 0 || s.row >= c.RowCount || s.fromLane < 0 || s.fromLane >= ChartData.MaxLanes ||
                    s.toLane < 0 || s.toLane >= ChartData.MaxLanes || !Finite(s.startBeat) || !Finite(s.endBeat) ||
                    s.startBeat < -eps || s.endBeat < s.startBeat || s.endBeat > c.lengthBeats + eps)
                { error = "第 " + (i + 1) + " 个平移地砖配置无效"; return false; }
            }
            for (int i = 0; i < c.tileEffects.Length; i++)
            {
                var e = c.tileEffects[i];
                if (e == null || e.row < 0 || e.row >= c.RowCount || e.lane < c.LaneMin || e.lane > c.LaneMax ||
                    !Finite(e.startBeat) || !Finite(e.endBeat) || !Finite(e.startX) || !Finite(e.startY) || !Finite(e.startZ) ||
                    !Finite(e.endX) || !Finite(e.endY) || !Finite(e.endZ) || !Finite(e.speed) ||
                    e.startBeat < -eps || e.endBeat < -eps || e.endBeat > c.lengthBeats + eps || e.speed < -1000f || e.speed > 1000f ||
                    (e.kind != "move" && e.kind != "flyup" && e.kind != "fall" && e.kind != "flyin") ||
                    e.direction < 0 || e.direction > 3 || (e.posture != 0 && e.posture != 1) ||
                    (e.loop != 0 && e.loop != 1) || e.easing < 0 || e.easing > 3)
                { error = "第 " + (i + 1) + " 个地砖动效配置无效"; return false; }
            }
            for (int i = 0; i < c.tileColors.Length; i++)
            {
                var tc = c.tileColors[i];
                Color parsed;
                if (tc == null || tc.row < 0 || tc.row >= c.RowCount || tc.lane < 0 || tc.lane >= ChartData.MaxLanes ||
                    string.IsNullOrEmpty(tc.colorHex) || tc.colorHex.Length != 7 || tc.colorHex[0] != '#' ||
                    !ColorUtility.TryParseHtmlString(tc.colorHex, out parsed))
                { error = "第 " + (i + 1) + " 个地砖颜色配置无效"; return false; }
            }
            return true;
        }

        private static ZipArchiveEntry ResolvePackageAsset(ZipArchive zip, string entryName, bool audio, out string ext)
        {
            ext = "";
            if (string.IsNullOrEmpty(entryName) || entryName.Length > 128 || Path.GetFileName(entryName) != entryName) return null;
            ext = (Path.GetExtension(entryName) ?? "").ToLowerInvariant();
            if (audio)
            {
                if (ext != ".mp3" && ext != ".ogg" && ext != ".wav") return null;
            }
            else
            {
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") return null;
            }
            return zip.GetEntry(entryName);
        }

        private static bool ValidPortableReference(string value)
        {
            if (string.IsNullOrEmpty(value) || value.StartsWith(Marker)) return true;
            return value.IndexOf('/') < 0 && value.IndexOf('\\') < 0 && value.IndexOf(':') < 0;
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool TooLong(string s) => !string.IsNullOrEmpty(s) && s.Length > MaxTextLength;
        private static bool TooLongPath(string s) => !string.IsNullOrEmpty(s) && s.Length > MaxPathLength;
        private static int Count(Array a) => a != null ? a.Length : 0;

        private static string ReadTextLimited(ZipArchiveEntry e, int maxBytes)
        {
            byte[] bytes = ReadBytesLimited(e, maxBytes);
            using (var m = new MemoryStream(bytes))
            using (var r = new StreamReader(m, Encoding.UTF8, true))
                return r.ReadToEnd();
        }

        private static byte[] ReadBytesLimited(ZipArchiveEntry e, int maxBytes)
        {
            if (e.Length > maxBytes) throw new InvalidDataException(e.FullName + " 超过大小上限");
            using (var s = e.Open())
            using (var m = new MemoryStream(e.Length > 0 ? (int)Math.Min(e.Length, maxBytes) : 0))
            {
                byte[] buffer = new byte[16384];
                long total = 0;
                int n;
                while ((n = s.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += n;
                    if (total > maxBytes) throw new InvalidDataException(e.FullName + " 解压后超过大小上限");
                    m.Write(buffer, 0, n);
                }
                return m.ToArray();
            }
        }

        private static void AddText(ZipArchive zip, string name, string text)
        {
            var e = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using (var s = e.Open())
            {
                var b = Encoding.UTF8.GetBytes(text ?? "");
                s.Write(b, 0, b.Length);
            }
        }

        private static void AddFile(ZipArchive zip, string name, string path)
        {
            var e = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using (var dst = e.Open())
            using (var src = File.OpenRead(path))
                src.CopyTo(dst);
        }

        private static void ExtractTo(ZipArchiveEntry e, string dest, long maxBytes)
        {
            if (e.Length > maxBytes) throw new InvalidDataException(e.FullName + " 解压后超过大小上限");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            try
            {
                using (var dst = new FileStream(dest, FileMode.CreateNew, FileAccess.Write))
                using (var src = e.Open())
                {
                    byte[] buffer = new byte[65536];
                    long total = 0;
                    int n;
                    while ((n = src.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        total += n;
                        if (total > maxBytes) throw new InvalidDataException(e.FullName + " 解压后超过大小上限");
                        dst.Write(buffer, 0, n);
                    }
                }
            }
            catch
            {
                try { if (File.Exists(dest)) File.Delete(dest); } catch { }
                throw;
            }
        }
    }
}
