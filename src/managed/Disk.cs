// Files through Windows itself. Many games ship a .NET reduced to what they use themselves (code stripping): File.ReadAllLines, File.GetLastWriteTimeUtc and the like
// may be missing there, and GUVR would not even start (Golden Light). Windows has them always.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace GUVR
{
    static class Disk
    {
        [StructLayout(LayoutKind.Sequential)] struct Info { public uint attr, cLo, cHi, aLo, aHi, wLo, wHi, sizeHi, sizeLo; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool GetFileAttributesExW(string path, int level, out Info info);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string path, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll")] static extern bool ReadFile(IntPtr h, byte[] b, int n, out int got, IntPtr ov);
        [DllImport("kernel32.dll")] static extern bool WriteFile(IntPtr h, byte[] b, int n, out int done, IntPtr ov);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool CreateDirectoryW(string path, IntPtr sec);
        const uint Dir = 0x10; static readonly IntPtr Bad = new IntPtr(-1);

        public static bool Exists(string p) { Info i; return GetFileAttributesExW(p, 0, out i) && (i.attr & Dir) == 0; }
        // the time of the last change, 0 when the file is not there
        public static long Changed(string p) { Info i; return GetFileAttributesExW(p, 0, out i) && (i.attr & Dir) == 0 ? (long)(((ulong)i.wHi << 32) | i.wLo) : 0; }

        public static byte[] Read(string p)
        {
            Info i; if (!GetFileAttributesExW(p, 0, out i) || (i.attr & Dir) != 0) return null; long size = ((long)i.sizeHi << 32) | i.sizeLo; if (size > 256 << 20) return null;
            IntPtr h = CreateFileW(p, 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == Bad) return null;   // read, shared with everyone, open existing
            try
            {
                byte[] b = new byte[(int)size]; int n = 0; byte[] part = new byte[Math.Min(Math.Max(b.Length, 1), 1 << 20)];
                while (n < b.Length) { int got; if (!ReadFile(h, part, Math.Min(part.Length, b.Length - n), out got, IntPtr.Zero) || got <= 0) break; Array.Copy(part, 0, b, n, got); n += got; }
                if (n == b.Length) return b; byte[] r = new byte[n]; Array.Copy(b, r, n); return r;
            }
            finally { CloseHandle(h); }
        }
        public static bool Write(string p, byte[] b)
        {
            IntPtr h = CreateFileW(p, 0x40000000, 1, IntPtr.Zero, 2, 0x80, IntPtr.Zero); if (h == Bad) return false;   // write, others may read, always new, normal file
            try { int done; return b.Length == 0 || (WriteFile(h, b, b.Length, out done, IntPtr.Zero) && done == b.Length); } finally { CloseHandle(h); }
        }

        // lines as File.ReadAllLines gives them: UTF-8 with or without mark, \n or \r\n, no empty line after the last break
        public static string[] Lines(string p)
        {
            byte[] b = Read(p); if (b == null) return null; int s = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0; string t = Encoding.UTF8.GetString(b, s, b.Length - s);
            System.Collections.Generic.List<string> l = new System.Collections.Generic.List<string>(); int a = 0;
            for (int i = 0; i < t.Length; i++) if (t[i] == '\n') { l.Add(t.Substring(a, i > a && t[i - 1] == '\r' ? i - 1 - a : i - a)); a = i + 1; }
            if (a < t.Length) l.Add(t.Substring(a).TrimEnd('\r')); return l.ToArray();
        }
        public static bool WriteLines(string p, string[] lines) { StringBuilder s = new StringBuilder(); foreach (string l in lines) s.Append(l).Append("\r\n"); return Write(p, Encoding.UTF8.GetBytes(s.ToString())); }

        // with every folder above it
        public static void MakeDir(string d)
        {
            if (string.IsNullOrEmpty(d)) return; Info i; if (GetFileAttributesExW(d, 0, out i) && (i.attr & Dir) != 0) return;
            string up = d.TrimEnd('\\', '/'); int k = Math.Max(up.LastIndexOf('\\'), up.LastIndexOf('/')); if (k > 2) MakeDir(up.Substring(0, k)); CreateDirectoryW(up, IntPtr.Zero);
        }
    }
}
