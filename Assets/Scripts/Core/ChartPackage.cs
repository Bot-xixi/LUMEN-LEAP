using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace LumenLeap
{
    /// <summary>Portable .llchart file (a ZIP) = chart.json + bundled custom audio + cover bytes.
    /// Built-in audio/cover names stay as resource names because they already ship with the game.</summary>
    public static class ChartPackage
    {
        public const string Extension = ".llchart";
        public const string Marker = "package:";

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
                if (File.Exists(targetPath)) File.Delete(targetPath);
                File.Move(tmp, targetPath);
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
            try
            {
                using (var fs = new FileStream(sourcePath, FileMode.Open, FileAccess.Read))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    var mf = zip.GetEntry("manifest.json");
                    if (mf != null)
                    {
                        var mi = JsonUtility.FromJson<Manifest>(ReadText(mf));
                        if (mi != null && !string.IsNullOrEmpty(mi.format) && mi.format != "LumenLeapChartPackage")
                        { message = "不是鲸跃光轨的谱面包格式"; return false; }
                        if (mi != null && mi.version > 1) { message = "这个谱面包来自更新版本（version " + mi.version + "），当前版本无法读取"; return false; }
                    }
                    var ce = zip.GetEntry("chart.json");
                    if (ce == null) { message = "文件里没有 chart.json，可能不是 .llchart 谱面包"; return false; }
                    var chart = JsonUtility.FromJson<ChartData>(ReadText(ce));
                    if (chart == null) { message = "谱面数据损坏"; return false; }
                    chart.EnsureDefaults();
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
                        var e = zip.GetEntry(en);
                        if (e != null)
                        {
                            string ext = Path.GetExtension(en);
                            string dest = Path.Combine(assetDir, newId + "_song" + ext);
                            ExtractTo(e, dest);
                            chart.audioName = dest;
                        }
                        else { chart.audioName = ""; missing++; }
                    }
                    string j = chart.jacket ?? "";
                    if (j.StartsWith(Marker))
                    {
                        string en = j.Substring(Marker.Length);
                        var e = zip.GetEntry(en);
                        if (e != null)
                        {
                            string ext = Path.GetExtension(en);
                            string dest = Path.Combine(assetDir, newId + "_cover" + ext);
                            ExtractTo(e, dest);
                            chart.jacket = dest;
                        }
                        else { chart.jacket = ""; missing++; }
                    }
                    string routeErr;
                    if (RunnerGame.RebuildAutoRoute(chart, out routeErr)) { chart.autoRouteValid = true; chart.autoRouteError = ""; }
                    else { chart.autoRouteValid = false; chart.autoRouteError = routeErr; }
                    string path = SaveSystem.SaveCustom(chart);
                    imported = chart;
                    int notes = (chart.notes != null ? chart.notes.Length : 0) + (chart.holds != null ? chart.holds.Length : 0);
                    message = "已导入「" + chart.title + "」 · " + chart.difficulty + " · " + notes + " 音符 / " +
                              (chart.pads != null ? chart.pads.Length : 0) + " 跳板" +
                              (missing > 0 ? " · 有 " + missing + " 个资源在包内缺失" : "") +
                              " · 已保存到 " + Path.GetFileName(path);
                    return true;
                }
            }
            catch (Exception e)
            {
                message = "导入失败：" + e.Message;
                return false;
            }
        }

        private static string ReadText(ZipArchiveEntry e)
        {
            using (var s = e.Open())
            using (var r = new StreamReader(s, Encoding.UTF8, true))
                return r.ReadToEnd();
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

        private static void ExtractTo(ZipArchiveEntry e, string dest)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            using (var dst = new FileStream(dest, FileMode.Create, FileAccess.Write))
            using (var src = e.Open())
                src.CopyTo(dst);
        }
    }
}
