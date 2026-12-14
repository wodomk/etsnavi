// Zapis jazdy do pliku CSV (bin\traces\trace_<data>.csv), osobny plik dla kazdego zlecenia.
// Pierwszy wiersz: "# dest;<firma|miasto|nazwa miasta>;<cel do wyswietlenia>", potem co sekunde:
// czas;x;y;z;kurs(0..1 z gry);km/h;dystans GPS gry;skala gry;skala nasza;typ manewru;tekst;odleglosc;pasy
using System;
using System.IO;
using System.Linq;
using System.Text;

public class TraceWriter
{
    readonly string dir;
    StreamWriter w;

    public TraceWriter(string dir) { this.dir = dir; }

    public void Start(string destKey, string dest)
    {
        try
        {
            if (w != null) { w.Dispose(); w = null; }
            if (destKey == null) return;
            Directory.CreateDirectory(dir);
            // najwyzej 40 ostatnich zapisow
            foreach (var f in new DirectoryInfo(dir).GetFiles("trace_*.csv").OrderByDescending(f => f.Name).Skip(39)) f.Delete();
            w = new StreamWriter(Path.Combine(dir, "trace_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv"), false, new UTF8Encoding(false));
            w.AutoFlush = true;
            w.WriteLine("# dest;" + destKey + ";" + dest);
        }
        catch { w = null; }
    }

    public void Write(string line)
    {
        if (w == null) return;
        try { w.WriteLine(line); } catch { }
    }
}