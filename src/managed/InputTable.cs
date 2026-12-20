// Unity's old input manager has no API for its axis table, so it is read from the game's data file (read only).
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace GUVR
{
    static class InputTable
    {
        static byte[] d; static int p;
        static bool Str(out string s) { s = ""; if (p + 4 > d.Length) return false; int n = BitConverter.ToInt32(d, p); if (n < 0 || n > 200 || p + 4 + n > d.Length) return false; for (int i = 0; i < n; i++) if (d[p + 4 + i] < 32) return false; s = Encoding.UTF8.GetString(d, p + 4, n); p = (p + 4 + n + 3) & ~3; return true; }
        struct Entry { public string name, a, b, neg, pos, aneg, apos; public float grav, dead, sens; public byte snap, inv; public int type, axis, joy; }
        // some games enter 'infinity' so that keys act at once: valid, but nothing to multiply with
        static bool Fits(ref float v) { if (float.IsInfinity(v)) { v = v > 0 ? 1000 : -1000; return true; } return Mathf.Abs(v) <= 1e6f; }
        static bool Read(out Entry e)
        {
            e = new Entry(); if (!Str(out e.name) || !Str(out e.a) || !Str(out e.b) || !Str(out e.neg) || !Str(out e.pos) || !Str(out e.aneg) || !Str(out e.apos) || p + 28 > d.Length) return false;
            e.grav = BitConverter.ToSingle(d, p); e.dead = BitConverter.ToSingle(d, p + 4); e.sens = BitConverter.ToSingle(d, p + 8); e.snap = d[p + 12]; e.inv = d[p + 13]; e.type = BitConverter.ToInt32(d, p + 16); e.axis = BitConverter.ToInt32(d, p + 20); e.joy = BitConverter.ToInt32(d, p + 24); p += 28;
            return e.snap < 2 && e.inv < 2 && e.type >= 0 && e.type <= 3 && e.axis >= -1 && e.axis < 64 && e.joy >= 0 && e.joy < 32 && Fits(ref e.sens) && e.dead >= 0 && e.dead < 1e4f;
        }
        // Games since 2017 may pack all their data into one archive, data.unity3d: a list of blocks (LZ4) and a list of the files in it
        static int Be(byte[] b, ref int o) { int v = b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]; o += 4; return v; }
        static string Z(byte[] b, ref int o) { int s = o; while (b[o] != 0) o++; return Encoding.ASCII.GetString(b, s, o++ - s); }
        static byte[] Part(Stream s, long at, int n) { byte[] b = new byte[n]; s.Position = at; int i = 0, k; while (i < n && (k = s.Read(b, i, n - i)) > 0) i += k; return b; }
        static byte[] Unpack(byte[] c, int size, int how)
        {
            if (how == 0) return c; if (how != 2 && how != 3) return null; byte[] r = new byte[size]; int i = 0, o = 0;
            while (i < c.Length)
            {
                int t = c[i++], n = t >> 4, x; if (n == 15) do { x = c[i++]; n += x; } while (x == 255); Buffer.BlockCopy(c, i, r, o, n); i += n; o += n; if (i + 1 >= c.Length) break;
                int back = c[i] | c[i + 1] << 8; i += 2; n = (t & 15) + 4; if (n == 19) do { x = c[i++]; n += x; } while (x == 255); for (; n > 0; n--, o++) r[o] = r[o - back];
            }
            return r;
        }
        static byte[] Packed(string file, string want)
        {
            if (!File.Exists(file)) return null;
            using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] h = Part(s, 0, 256); int o = 0; if (Z(h, ref o) != "UnityFS") return null; int version = Be(h, ref o); Z(h, ref o); Z(h, ref o); o += 8; int packed = Be(h, ref o), size = Be(h, ref o), flags = Be(h, ref o); if (version >= 7) o = (o + 15) & ~15;
                bool atEnd = (flags & 0x80) != 0; byte[] b = Unpack(Part(s, atEnd ? s.Length - packed : o, packed), size, flags & 63); if (b == null) return null; long at = atEnd ? o : o + packed; if ((flags & 0x200) != 0) at = (at + 15) & ~15L;
                int q = 16, n = Be(b, ref q), first = q; q += n * 10; int files = Be(b, ref q); long from = -1, len = 0; for (int i = 0; i < files; i++) { long hi = (uint)Be(b, ref q), lo = (uint)Be(b, ref q), hi2 = (uint)Be(b, ref q), lo2 = (uint)Be(b, ref q); q += 4; if (Z(b, ref q) == want) { from = hi << 32 | lo; len = hi2 << 32 | lo2; } }
                if (from < 0 || len > 64 << 20) return null; byte[] r = new byte[(int)len]; long u = 0; q = first;
                for (int i = 0; i < n && u < from + len; i++)
                {
                    int full = Be(b, ref q), small = Be(b, ref q), how = b[q + 1] & 63; q += 2;
                    if (u + full > from) { byte[] c = Unpack(Part(s, at, small), full, how); if (c == null) return null; long a = Math.Max(u, from), e = Math.Min(u + full, from + len); Buffer.BlockCopy(c, (int)(a - u), r, (int)(a - from), (int)(e - a)); }
                    u += full; at += small;
                }
                return r;
            }
        }
        public static void Load()
        {
            foreach (string f in new[] { "globalgamemanagers", "mainData", "data.unity3d" })
            {
                string file = Path.Combine(Application.dataPath, f); if (!File.Exists(file)) continue;
                if (f == "data.unity3d") { d = Packed(file, "globalgamemanagers"); if (d == null) { Native.guvr_log("input manager: the archive uses an unknown packing"); continue; } }
                else using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { d = new byte[(int)Math.Min(s.Length, 64 << 20)]; int n = 0, k; while (n < d.Length && (k = s.Read(d, n, d.Length - n)) > 0) n += k; }
                // no object table needed: the axis array is recognised by its strict structure
                int best = -1, most = 1;
                for (int o = 0; o + 64 < d.Length; o += 4)
                {
                    int count = BitConverter.ToInt32(d, o); if (count < 2 || count > 1000) continue; int len = BitConverter.ToInt32(d, o + 4); if (len < 1 || len > 100) continue;   // later entries may have an empty name
                    p = o + 4; Entry e; bool ok = true; for (int i = 0; i < count && ok; i++) ok = Read(out e); if (ok && count > most) { best = o; most = count; }   // an entry's own numbers can look like a short table, the real one is the longest
                }
                if (best >= 0)
                {
                    Entry e; p = best + 4; for (int i = 0; i < most; i++) { Read(out e); if (e.name.Length > 0 && e.type < 3 && (e.axis >= 0 || e.type != 2)) Native.guvr_axis(e.name, e.pos, e.neg, e.apos, e.aneg, e.dead, e.sens, e.inv, e.type, e.axis, e.joy); }
                    Native.guvr_log("input manager: " + most + " axes"); d = null; return;
                }
                d = null;
            }
            Native.guvr_log("input manager: axis table not found, gamepad axes only through XInput");
        }
    }
}
