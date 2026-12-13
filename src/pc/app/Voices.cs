// Lektor: lista glosow w data\voices, nazwy do wyswietlenia, odsluch i dodawanie z plikow uzytkownika.
using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

class VoiceInfo
{
    public string Id, Name, Source;   // Source: "AutoMapa" albo "TomTom"
    public int Count;
    public string Dir { get { return Path.Combine(Paths.Voices, Id); } }
}

static class Voices
{
    public static List<VoiceInfo> List()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string meta = Path.Combine(Paths.Voices, "voices.json");    // opis glosow TomTom (z extract.mjs)
        if (File.Exists(meta))
            try
            {
                var arr = new JavaScriptSerializer().Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(meta));
                foreach (var d in arr) if (d.ContainsKey("id") && d.ContainsKey("name")) names[(string)d["id"]] = (string)d["name"];
            }
            catch { }
        var res = new List<VoiceInfo>();
        foreach (string id in Paths.VoiceNames())
        {
            var v = new VoiceInfo { Id = id, Count = Directory.GetFiles(Path.Combine(Paths.Voices, id), "*.wav").Length };
            v.Source = Paths.VoiceMode(id) == "automapa" ? "AutoMapa" : "TomTom";
            string n;
            if (names.TryGetValue(id, out n) && n != "silent") v.Name = n;
            else if (names.ContainsKey(id)) continue;                 // "silent": pusty glos TomToma, pomijamy
            else v.Name = id.Length > 0 ? char.ToUpper(id[0]) + id.Substring(1) : id;
            res.Add(v);
        }
        res.Sort((a, b) => a.Source == b.Source ? string.Compare(a.Name, b.Name, StringComparison.CurrentCulture) : a.Source == "AutoMapa" ? -1 : 1);
        return res;
    }

    // probka do odsluchu: powitanie AutoMapy albo polecenie "skrec w prawo" TomToma
    public static string Sample(VoiceInfo v)
    {
        foreach (string f in new[] { "witam.wav", "za.wav", "21.wav", "20.wav" })
        {
            string p = Path.Combine(v.Dir, f);
            if (File.Exists(p)) return p;
        }
        string[] all = Directory.GetFiles(v.Dir, "*.wav");
        return all.Length > 0 ? all[0] : null;
    }

    public static void Play(VoiceInfo v)
    {
        string s = Sample(v);
        if (s == null) return;
        try { new System.Media.SoundPlayer(s).Play(); } catch { }
    }

    // rozpakowanie glosu z pliku .voice AutoMapy (np. "Kinga (pl).voice") do data\voices\<nazwa>
    public static int AddAutomapa(string file, string name, Action<string, string> log)
    {
        string script = Path.Combine(Paths.Root, @"src\tools\voice\extract_automapa.mjs");
        return ProcRunner.Run("node", "\"" + script + "\" \"" + file + "\" \"" + Path.Combine(Paths.Voices, name) + "\"", log, "lektor", 300000);
    }

    // glosy TomTom (.vif + .chk) z katalogu do data\voices\dataNN
    public static int AddTomTom(string dir, Action<string, string> log)
    {
        string script = Path.Combine(Paths.Root, @"src\tools\voice\extract.mjs");
        if (!Directory.Exists(Path.Combine(Paths.Root, @"src\tools\voice\node_modules")))
        {
            log("lektor", Lang.T("voice.npm"));
            ProcRunner.RunIn(Path.Combine(Paths.Root, @"src\tools\voice"), "cmd.exe", "/c npm install --no-audit --no-fund", log, "lektor", 300000);
        }
        return ProcRunner.Run("node", "\"" + script + "\" \"" + dir + "\" \"" + Paths.Voices + "\"", log, "lektor", 600000);
    }

    // nazwa katalogu z nazwy pliku: "Kinga (pl).voice" -> "kinga"
    public static string IdFromFile(string file)
    {
        string n = Path.GetFileNameWithoutExtension(file);
        int i = n.IndexOf('(');
        if (i > 0) n = n.Substring(0, i);
        var sb = new System.Text.StringBuilder();
        foreach (char c in n.Trim().ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.Length > 0 ? sb.ToString() : "glos";
    }
}
