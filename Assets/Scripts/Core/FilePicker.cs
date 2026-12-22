using System;
using System.Diagnostics;
using System.Text;

namespace LumenLeap
{
    /// <summary>Native Windows open-file dialog for importing a custom song / jacket.
    /// Win32 GetOpenFileName blocks Unity's Mono main thread before it even creates a window,
    /// so the dialog is hosted by a small STA Windows PowerShell (System.Windows.Forms) helper
    /// process and only the chosen path comes back over stdout.</summary>
    public static class FilePicker
    {
        private static string PsQuote(string s)
        {
            return "'" + (s ?? "").Replace("'", "''") + "'";
        }

        public static string OpenFile(string title, string filterPairs, string defaultExtension)
        {
            string filter = string.IsNullOrEmpty(filterPairs) ? "所有文件|*.*" : filterPairs;
            if (filter.EndsWith("|")) filter = filter.Substring(0, filter.Length - 1);
            string script =
                "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8;" +
                "Add-Type -AssemblyName System.Windows.Forms;" +
                "$d=New-Object System.Windows.Forms.OpenFileDialog;" +
                "$d.Title=" + PsQuote(title ?? "选择文件") + ";" +
                "$d.Filter=" + PsQuote(filter) + ";" +
                "$d.CheckFileExists=$true;" +
                "if($d.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK){[Console]::Out.Write($d.FileName)}";
            return RunPowerShellDialog(script);
        }

        /// <summary>Save-file dialog for exporting a portable .llchart package.</summary>
        public static string SaveFile(string title, string filterPairs, string defaultName, string defaultExtension)
        {
            string filter = string.IsNullOrEmpty(filterPairs) ? "所有文件|*.*" : filterPairs;
            if (filter.EndsWith("|")) filter = filter.Substring(0, filter.Length - 1);
            string script =
                "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8;" +
                "Add-Type -AssemblyName System.Windows.Forms;" +
                "$d=New-Object System.Windows.Forms.SaveFileDialog;" +
                "$d.Title=" + PsQuote(title ?? "保存文件") + ";" +
                "$d.Filter=" + PsQuote(filter) + ";" +
                "$d.FileName=" + PsQuote(defaultName ?? "chart.llchart") + ";" +
                "$d.DefaultExt=" + PsQuote(defaultExtension ?? "llchart") + ";" +
                "$d.AddExtension=$true;$d.OverwritePrompt=$true;" +
                "if($d.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK){[Console]::Out.Write($d.FileName)}";
            return RunPowerShellDialog(script);
        }

        private static string RunPowerShellDialog(string script)
        {
            try
            {
                string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -STA -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    string output = p.StandardOutput.ReadToEnd();
                    string err = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0 && !string.IsNullOrEmpty(err)) UnityEngine.Debug.LogWarning("[LumenLeap] FilePicker helper stderr: " + err);
                    return (output ?? "").Trim().Trim('"');
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[LumenLeap] FilePicker failed: " + e);
                return "";
            }
        }
    }
}
