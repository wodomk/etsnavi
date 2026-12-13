using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace EtsNavi
{
    public class TileLine
    {
        public byte Cls, Flags;          // Flags: 1 = wielokat do wypelnienia, 2 = dziura w wielokacie
        public short[] Xy;              // pary (x, y) wzgledem rogu kafelka
        public short MinX, MinY, MaxX, MaxY;
    }

    public class TileLabel
    {
        public byte Kind, Rank;
        public short X, Y;
        public string Text;
    }

    public class Tile
    {
        public int Tx, Ty;
        public TileLine[] Lines;
        public TileLabel[] Labels;
        public int LastUsed;
    }

    // Czytnik map\europe.bin (opis formatu: docs/map-format.md). Kafelki laduje watek w tle.
    public class MapStore
    {
        public readonly int TileSize;
        readonly string path;
        readonly Dictionary<int, long> offsets = new Dictionary<int, long>();
        readonly Dictionary<int, int> lengths = new Dictionary<int, int>();
        readonly Dictionary<int, Tile> cache = new Dictionary<int, Tile>();
        readonly Queue<int> pending = new Queue<int>();
        readonly Dictionary<int, bool> queued = new Dictionary<int, bool>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        const int MaxCached = 60;
        public string Error;

        static int Key(int tx, int ty) { return (tx << 16) ^ (ty & 0xffff); }

        public static MapStore TryOpen(string file)
        {
            if (!File.Exists(file)) return null;
            try { return new MapStore(file); }
            catch (Exception) { return null; }
        }

        MapStore(string file)
        {
            path = file;
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read))
            using (var r = new BinaryReader(fs))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4), 0, 4) != "ETNM") throw new IOException("zly plik mapy");
                r.ReadUInt16();
                TileSize = r.ReadUInt16();
                int n = r.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    int tx = r.ReadInt16(), ty = r.ReadInt16();
                    long off = r.ReadUInt32();
                    int len = r.ReadInt32();
                    int k = Key(tx, ty);
                    offsets[k] = off; lengths[k] = len;
                }
            }
            var t = new Thread(LoadLoop);
            t.IsBackground = true;
            t.Start();
        }

        public int TileCount { get { return offsets.Count; } }

        // Zwraca kafelek, jesli jest w pamieci; w przeciwnym razie zleca wczytanie i zwraca null.
        public Tile Get(int tx, int ty)
        {
            int k = Key(tx, ty);
            lock (cache)
            {
                Tile t;
                if (cache.TryGetValue(k, out t)) { t.LastUsed = Environment.TickCount; return t; }
                if (!offsets.ContainsKey(k) || queued.ContainsKey(k)) return null;
                queued[k] = true;
                pending.Enqueue(k);
            }
            wake.Set();
            return null;
        }

        public bool Exists(int tx, int ty) { return offsets.ContainsKey(Key(tx, ty)); }

        void LoadLoop()
        {
            FileStream fs = null;
            try
            {
                fs = new FileStream(path, FileMode.Open, FileAccess.Read);
                while (true)
                {
                    int k;
                    lock (cache)
                    {
                        if (pending.Count == 0) k = int.MinValue;
                        else k = pending.Dequeue();
                    }
                    if (k == int.MinValue) { wake.WaitOne(); continue; }

                    fs.Seek(offsets[k], SeekOrigin.Begin);
                    byte[] buf = new byte[lengths[k]];
                    int got = 0;
                    while (got < buf.Length) { int n = fs.Read(buf, got, buf.Length - got); if (n <= 0) break; got += n; }
                    Tile tile = Parse(buf);
                    tile.Tx = (short)(k >> 16); tile.Ty = (short)(k & 0xffff);
                    tile.LastUsed = Environment.TickCount;

                    lock (cache)
                    {
                        cache[k] = tile;
                        queued.Remove(k);
                        if (cache.Count > MaxCached) Evict();
                    }
                }
            }
            catch (Exception e) { Error = e.GetType().Name; }
            finally { if (fs != null) fs.Close(); }
        }

        void Evict()
        {
            int oldestKey = 0, oldest = int.MaxValue; bool found = false;
            foreach (KeyValuePair<int, Tile> kv in cache)
                if (kv.Value.LastUsed < oldest) { oldest = kv.Value.LastUsed; oldestKey = kv.Key; found = true; }
            if (found) cache.Remove(oldestKey);
        }

        static Tile Parse(byte[] b)
        {
            int p = 0;
            var tile = new Tile();
            int nl = U16(b, ref p);
            tile.Lines = new TileLine[nl];
            for (int i = 0; i < nl; i++)
            {
                var l = new TileLine();
                l.Cls = b[p++]; l.Flags = b[p++];
                int n = U16(b, ref p);
                l.Xy = new short[n * 2];
                short minX = short.MaxValue, minY = short.MaxValue, maxX = short.MinValue, maxY = short.MinValue;
                for (int j = 0; j < n; j++)
                {
                    short x = I16(b, ref p), y = I16(b, ref p);
                    l.Xy[2 * j] = x; l.Xy[2 * j + 1] = y;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
                l.MinX = minX; l.MinY = minY; l.MaxX = maxX; l.MaxY = maxY;
                tile.Lines[i] = l;
            }
            int nb = U16(b, ref p);
            tile.Labels = new TileLabel[nb];
            for (int i = 0; i < nb; i++)
            {
                var lb = new TileLabel();
                lb.Kind = b[p++]; lb.Rank = b[p++];
                lb.X = I16(b, ref p); lb.Y = I16(b, ref p);
                int len = b[p++];
                lb.Text = Encoding.UTF8.GetString(b, p, len);
                p += len;
                tile.Labels[i] = lb;
            }
            return tile;
        }

        static int U16(byte[] b, ref int p) { int v = b[p] | (b[p + 1] << 8); p += 2; return v; }
        static short I16(byte[] b, ref int p) { short v = (short)(b[p] | (b[p + 1] << 8)); p += 2; return v; }
    }
}
