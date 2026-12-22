using System;
using System.Runtime.InteropServices;
using System.Text;

namespace LumenLeap
{
    /// <summary>Native Windows open-file dialog for importing a custom song / jacket.</summary>
    public static class FilePicker
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public uint lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpstrFilter;
            public string lpstrCustomFilter;
            public uint nMaxCustFilter;
            public uint nFilterIndex;
            public StringBuilder lpstrFile;
            public uint nMaxFile;
            public StringBuilder lpstrFileTitle;
            public uint nMaxFileTitle;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpstrInitialDir;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpstrTitle;
            public uint Flags;
            public ushort nFileOffset;
            public ushort nFileExtension;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            [MarshalAs(UnmanagedType.LPWStr)] public string lpTemplateName;
            public IntPtr pvReserved;
            public uint dwReserved;
            public uint FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileName(ref OpenFileName ofn);

        public static string OpenFile(string title, string filterPairs, string defaultExtension)
        {
            try
            {
                var ofn = new OpenFileName();
                ofn.lStructSize = (uint)Marshal.SizeOf(typeof(OpenFileName));
                ofn.hwndOwner = IntPtr.Zero;
                ofn.lpstrFilter = filterPairs.Replace("|", "\0") + "\0";
                ofn.nFilterIndex = 1;
                const int max = 4096;
                ofn.lpstrFile = new StringBuilder(max);
                ofn.nMaxFile = max;
                ofn.lpstrFileTitle = new StringBuilder(512);
                ofn.nMaxFileTitle = 512;
                ofn.lpstrTitle = title;
                ofn.lpstrDefExt = defaultExtension;
                ofn.Flags = 0x00080000u | 0x00001000u | 0x00000800u | 0x00000008u | 0x02000000u; // EXPLORER | FILEMUSTEXIST | PATHMUSTEXIST | NOCHANGEDIR | DONTADDTORECENT
                bool ok = GetOpenFileName(ref ofn);
                if (!ok) return "";
                return ofn.lpstrFile != null ? ofn.lpstrFile.ToString() : "";
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[LumenLeap] FilePicker failed: " + e.Message);
                return "";
            }
        }
    }
}
