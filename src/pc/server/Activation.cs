// Miejsca, w ktorych gra prosi o Enter (aktywacje): bramki, porty promowe, stacje kolejowe (prom/pociag), stacje paliw.
// Nawigacja pokazuje przycisk Enter tylko, gdy ciezarowka stoi przy jednym z nich.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

public class ActivationSpots
{
    struct Spot { public double X, Y, R2; }
    readonly List<Spot> spots = new List<Spot>();
    public int Count { get { return spots.Count; } }

    public ActivationSpots(string parsedDir)
    {
        var ci = CultureInfo.InvariantCulture;
        // typy prefabow bramek: sciezka "prefab2/tollgate/..."
        var tollTokens = new HashSet<string>();
        string descr = Path.Combine(parsedDir, "europe-prefabDescriptions.json");
        if (File.Exists(descr))
            foreach (Match m in Regex.Matches(File.ReadAllText(descr), "\"token\":\\s*\"([^\"]+)\",\\s*\"path\":\\s*\"[^\"]*tollgate[^\"]*\""))
                tollTokens.Add(m.Groups[1].Value);
        string prefabs = Path.Combine(parsedDir, "europe-prefabs.json");
        if (File.Exists(prefabs) && tollTokens.Count > 0)
            foreach (Match m in Regex.Matches(File.ReadAllText(prefabs), "\"x\":\\s*([-\\d.]+),\\s*\"y\":\\s*([-\\d.]+),\\s*\"dlcGuard\":\\s*\\d+,\\s*\"token\":\\s*\"([^\"]+)\""))
                if (tollTokens.Contains(m.Groups[3].Value))
                    Add(double.Parse(m.Groups[1].Value, ci), double.Parse(m.Groups[2].Value, ci), 500);   // punkt prefabu bywa kilkaset metrow od budek (A4: 366 m)
        // porty promowe, stacje kolejowe i stacje paliw z punktow POI
        string pois = Path.Combine(parsedDir, "europe-pois.json");
        if (File.Exists(pois))
            foreach (Match m in Regex.Matches(File.ReadAllText(pois), "\"x\":\\s*([-\\d.]+),\\s*\"y\":\\s*([-\\d.]+),\\s*\"type\":\\s*\"(ferry|train|facility)\",\\s*\"icon\":\\s*\"([^\"]+)\""))
            {
                string type = m.Groups[3].Value, icon = m.Groups[4].Value;
                if (type == "facility" && icon != "gas_ico") continue;
                Add(double.Parse(m.Groups[1].Value, ci), double.Parse(m.Groups[2].Value, ci), type == "facility" ? 70 : 250);
            }
    }

    // wspolrzedne z parsera: (x, z gry); nawigacja liczy w (x, -z)
    void Add(double x, double z, double r) { spots.Add(new Spot { X = x, Y = -z, R2 = r * r }); }

    public bool Near(double x, double y)
    {
        foreach (var s in spots)
        {
            double dx = s.X - x, dy = s.Y - y;
            if (dx * dx + dy * dy <= s.R2) return true;
        }
        return false;
    }
}
