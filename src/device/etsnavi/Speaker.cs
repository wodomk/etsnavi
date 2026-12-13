using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace EtsNavi
{
    // Lektor: sekwencje nagran (voice\NN.wav obok exe) sklejane w jeden WAV i odtwarzane PlaySound.
    public static class Speaker
    {
        [DllImport("coredll.dll")]
        static extern bool PlaySound(byte[] data, IntPtr hmod, int flags);
        const int SND_SYNC = 0x0, SND_NODEFAULT = 0x2, SND_MEMORY = 0x4;

        static readonly Queue<string[]> queue = new Queue<string[]>();
        static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static readonly Dictionary<string, byte[]> cache = new Dictionary<string, byte[]>();
        static string dir;
        static Thread thread;

        public static void Init(string voiceDir)
        {
            dir = voiceDir;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Start();
        }

        public static bool Available { get { return dir != null && Directory.Exists(dir); } }
        public static bool Muted;

        [DllImport("coredll.dll")] static extern int waveOutSetVolume(IntPtr h, uint v);
        [DllImport("coredll.dll")] static extern int waveOutGetVolume(IntPtr h, out uint v);

        // glosnosc 0..10
        public static int Volume
        {
            get { uint v; waveOutGetVolume(IntPtr.Zero, out v); return (int)Math.Round((v & 0xFFFF) / 6553.5); }
            set
            {
                int x = Math.Max(0, Math.Min(10, value));
                uint l = (uint)(x * 6553.5);
                waveOutSetVolume(IntPtr.Zero, l | (l << 16));
            }
        }

        public static void Say(string seq)
        {
            if (!Available || Muted) return;
            string[] s = seq.Split('.');           // nazwy plikow bez .wav (TomTom: "00", AutoMapa: "w_prawo")
            lock (queue)
            {
                while (queue.Count > 1) queue.Dequeue();   // nie zalegac starymi komunikatami
                queue.Enqueue(s);
            }
            wake.Set();
        }

        static void Loop()
        {
            while (true)
            {
                string[] s = null;
                lock (queue) if (queue.Count > 0) s = queue.Dequeue();
                if (s == null) { wake.WaitOne(); continue; }
                try
                {
                    byte[] wav = Build(s);
                    if (wav != null) PlaySound(wav, IntPtr.Zero, SND_MEMORY | SND_SYNC | SND_NODEFAULT);
                }
                catch (Exception) { }
            }
        }

        // pliki maja kanoniczny naglowek 44 B (tools/voice/extract.mjs), ten sam format w obrebie glosu
        static byte[] Build(string[] s)
        {
            var parts = new List<byte[]>();
            int total = 0;
            byte[] header = null;
            foreach (string n in s)
            {
                byte[] w;
                if (!cache.TryGetValue(n, out w))
                {
                    string f = Path.Combine(dir, n + ".wav");
                    w = File.Exists(f) ? ReadAll(f) : null;
                    cache[n] = w;
                }
                if (w == null || w.Length <= 44) continue;
                if (header == null) header = w;
                parts.Add(w);
                total += w.Length - 44;
            }
            if (header == null) return null;
            var o = new byte[44 + total];
            Array.Copy(header, o, 44);
            WriteInt(o, 4, 36 + total);
            WriteInt(o, 40, total);
            int p = 44;
            foreach (byte[] w in parts) { Array.Copy(w, 44, o, p, w.Length - 44); p += w.Length - 44; }
            return o;
        }

        static byte[] ReadAll(string f)
        {
            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read))
            {
                var b = new byte[fs.Length];
                int got = 0;
                while (got < b.Length) { int n = fs.Read(b, got, b.Length - got); if (n <= 0) break; got += n; }
                return b;
            }
        }

        static void WriteInt(byte[] b, int at, int v)
        {
            b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24);
        }
    }
}
