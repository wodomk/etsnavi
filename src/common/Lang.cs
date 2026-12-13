// Tlumaczenia: pliki lang\<kod>.txt (UTF-8, linie "klucz=tekst", "\n" = nowa linia, # komentarz).
// Wspolne dla programu na PC, serwera i aplikacji na nawigacji (.NET CF 3.5 - bez LINQ i nowszych API).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public static class Lang
{
    public static readonly string[] Codes = { "pl", "en", "de", "es", "fr", "ru" };
    public static readonly string[] Names = { "Polski", "English", "Deutsch", "Español", "Français", "Русский" };

    public static string Code = "pl";
    static Dictionary<string, string> text = new Dictionary<string, string>();
    static Dictionary<string, string> fallback = new Dictionary<string, string>();

    // dir: katalog z plikami <kod>.txt; brakujace klucze biora sie z angielskiego, potem z polskiego
    public static void Load(string dir, string code)
    {
        if (Array.IndexOf(Codes, code) < 0) code = "en";
        Code = code;
        var pl = Read(Path.Combine(dir, "pl.txt"));
        fallback = new Dictionary<string, string>(pl);
        foreach (var kv in Read(Path.Combine(dir, "en.txt"))) fallback[kv.Key] = kv.Value;   // angielski przed polskim
        text = code == "pl" ? pl : Read(Path.Combine(dir, code + ".txt"));
    }

    static Dictionary<string, string> Read(string file)
    {
        var d = new Dictionary<string, string>();
        if (!File.Exists(file)) return d;
        using (var r = new StreamReader(file, Encoding.UTF8))
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Replace("\\n", "\n");
            }
        }
        return d;
    }

    public static string T(string key)
    {
        string v;
        if (text.TryGetValue(key, out v) && v.Length > 0) return v;
        if (fallback.TryGetValue(key, out v)) return v;
        return key;
    }

    public static string F(string key, params object[] args)
    {
        try { return string.Format(T(key), args); } catch (FormatException) { return T(key); }
    }

    // jezyk systemu, jesli go obslugujemy, inaczej angielski
    public static string SystemDefault(string twoLetter)
    {
        return Array.IndexOf(Codes, twoLetter) >= 0 ? twoLetter : "en";
    }
}
