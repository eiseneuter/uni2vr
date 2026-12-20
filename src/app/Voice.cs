// Spoken notes while a game is tested: the default microphone goes into a plain WAV file, 16 kHz mono (small, and what speech recognition wants).
// Windows' own wave input, no extra software. The file is readable at any time, also if GUVR ends unexpectedly.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace GUVR
{
    sealed class Voice : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Format { public ushort tag, channels; public uint rate, bytesPerSec; public ushort align, bits, extra; }
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint device, ref Format f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        const int Rate = 16000, BufBytes = Rate, Bufs = 4, Hdr = 48;   // half a second each; WAVEHDR of a 64-bit process: data 0, length 8, recorded 12, flags 24
        const int Done = 1;
        IntPtr dev; readonly IntPtr[] hdr = new IntPtr[Bufs]; FileStream file; Thread pump; volatile bool stop; long data; readonly object gate = new object();
        public string File_ { get; private set; }
        public DateTime Started { get; private set; }
        public bool Running { get { return file != null; } }

        // null when it runs, else why not
        public string Start(string path)
        {
            Format f = new Format { tag = 1, channels = 1, rate = Rate, bytesPerSec = Rate * 2, align = 2, bits = 16 };
            int r = waveInOpen(out dev, 0xFFFFFFFF, ref f, IntPtr.Zero, IntPtr.Zero, 0); if (r != 0) { dev = IntPtr.Zero; return Lang.T("No microphone found (error") + " " + r + ")."; }
            Directory.CreateDirectory(Path.GetDirectoryName(path)); file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read); File_ = path; data = 0; Header();
            for (int i = 0; i < Bufs; i++)
            {
                hdr[i] = Marshal.AllocHGlobal(Hdr); for (int b = 0; b < Hdr; b += 4) Marshal.WriteInt32(hdr[i], b, 0);
                Marshal.WriteIntPtr(hdr[i], 0, Marshal.AllocHGlobal(BufBytes)); Marshal.WriteInt32(hdr[i], 8, BufBytes);
                waveInPrepareHeader(dev, hdr[i], Hdr); waveInAddBuffer(dev, hdr[i], Hdr);
            }
            if (waveInStart(dev) != 0) { Stop(); return Lang.T("The microphone cannot be started."); }
            Started = DateTime.Now; stop = false; pump = new Thread(Pump) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; pump.Start(); return null;
        }
        void Pump()
        {
            int sinceHeader = 0;
            while (!stop) { Thread.Sleep(100); lock (gate) { if (file == null) return; for (int i = 0; i < Bufs; i++) Take(i, true); if ((sinceHeader += 1) >= 50) { sinceHeader = 0; Header(); } } }
        }
        // a filled buffer goes into the file and back to the microphone
        void Take(int i, bool again)
        {
            if ((Marshal.ReadInt32(hdr[i], 24) & Done) == 0) return; int n = Marshal.ReadInt32(hdr[i], 12);
            if (n > 0) { byte[] b = new byte[n]; Marshal.Copy(Marshal.ReadIntPtr(hdr[i], 0), b, 0, n); file.Write(b, 0, n); data += n; }
            Marshal.WriteInt32(hdr[i], 12, 0); Marshal.WriteInt32(hdr[i], 24, Marshal.ReadInt32(hdr[i], 24) & ~Done); if (again) waveInAddBuffer(dev, hdr[i], Hdr);
        }
        // RIFF header with the length so far: written now and then, so the file always plays
        void Header()
        {
            long at = file.Position; file.Position = 0; BinaryWriter w = new BinaryWriter(file);
            w.Write(0x46464952); w.Write((int)(36 + data)); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(0x61746164); w.Write((int)data);
            w.Flush(); file.Position = Math.Max(at, 44); file.Flush();
        }
        public void Stop()
        {
            stop = true; if (pump != null) pump.Join(1000); pump = null;
            lock (gate)
            {
                if (dev != IntPtr.Zero) { waveInReset(dev); for (int i = 0; i < Bufs; i++) if (hdr[i] != IntPtr.Zero) { if (file != null) Take(i, false); waveInUnprepareHeader(dev, hdr[i], Hdr); } waveInClose(dev); dev = IntPtr.Zero; }
                for (int i = 0; i < Bufs; i++) if (hdr[i] != IntPtr.Zero) { Marshal.FreeHGlobal(Marshal.ReadIntPtr(hdr[i], 0)); Marshal.FreeHGlobal(hdr[i]); hdr[i] = IntPtr.Zero; }
                if (file != null) { Header(); file.Dispose(); file = null; }
            }
        }
        public void Dispose() { Stop(); }
    }
}
