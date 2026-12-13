// Ustawienia programu ETSNavi (plik etsnavi.ini w katalogu projektu) i sciezki.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

static class Paths
{
    // bin\ETSNavi.exe -> katalog projektu to katalog wyzej (tam sa data\ i third_party\)
    public static readonly string Bin = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
    public static readonly string Root = Path.GetFullPath(Path.Combine(Bin, ".."));
    public static string Data(string rel) { return Path.Combine(Root, "data", rel); }
    public static string InBin(string rel) { return Path.Combine(Bin, rel); }
    public static string Voices { get { return Data("voices"); } }

    public static List<string> VoiceNames()
    {
        var l = new List<string>();
        if (Directory.Exists(Voices))
            foreach (string d in Directory.GetDirectories(Voices))
                if (Directory.GetFiles(d, "*.wav").Length > 0) l.Add(Path.GetFileName(d));
        return l;
    }

    // glos z AutoMapy ma nazwane pliki (witam.wav ...), TomTom: numerowane
    public static string VoiceMode(string voice)
    {
        if (string.IsNullOrEmpty(voice)) return "automapa";
        return File.Exists(Path.Combine(Voices, voice, "witam.wav")) ? "automapa" : "tomtom";
    }
}

class Settings
{
    readonly string file = Path.Combine(Paths.Root, "etsnavi.ini");
    readonly Dictionary<string, string> v = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public Settings()
    {
        if (!File.Exists(file)) return;
        foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
        {
            int i = line.IndexOf('=');
            if (i > 0 && !line.StartsWith("#")) v[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
        }
    }

    public string Get(string key, string def) { string r; return v.TryGetValue(key, out r) ? r : def; }
    public bool GetBool(string key, bool def) { string r = Get(key, def ? "1" : "0"); return r == "1" || r == "true"; }
    public void Set(string key, string value) { v[key] = value ?? ""; Save(); }
    public void SetBool(string key, bool value) { Set(key, value ? "1" : "0"); }

    void Save()
    {
        var sb = new StringBuilder("# ustawienia ETSNavi (zapisuje program)\r\n");
        foreach (var kv in v) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
        try { File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false)); } catch { }
    }

    // ---- ustawienia ----
    public string Voice { get { return Get("glos", ""); } set { Set("glos", value); } }
    public string Language
    {
        get { return Get("jezyk", Lang.SystemDefault(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)); }
        set { Set("jezyk", value); }
    }
    public bool AutoStart { get { return GetBool("serwer_od_razu", true); } set { SetBool("serwer_od_razu", value); } }
    public bool StartInTray { get { return GetBool("start_w_zasobniku", false); } set { SetBool("start_w_zasobniku", value); } }
    public string DeployMethod { get { return Get("wgrywanie", "agent"); } set { Set("wgrywanie", value); } }
    public string DevicePath { get { return Get("folder_na_nawigacji", ""); } set { Set("folder_na_nawigacji", value); } }
}

// dokumentacja w jezyku programu (docs\<kod>\<nazwa>.md), w razie braku angielska
static class Docs
{
    public static string Path(string name)
    {
        string p = System.IO.Path.Combine(Paths.Root, "docs\\" + Lang.Code + "\\" + name + ".md");
        return File.Exists(p) ? p : System.IO.Path.Combine(Paths.Root, "docs\\en\\" + name + ".md");
    }
}
