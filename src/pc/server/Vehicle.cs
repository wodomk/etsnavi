// Sterowanie ETS2 z nawigacji (klawisze z profilu gracza), stan pojazdu i katalog celow.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using SCSSdkClient.Object;

// Klawisze przypisane w grze (controls.sii najnowszego profilu) i wysylanie ich do ETS2 przez SendInput.
public class GameKeys
{
    // akcje, ktore nawigacja moze wywolac (nazwy jak w controls.sii)
    public static readonly string[] Actions = {
        "light", "hblight", "beacon", "flasher4way", "wipers", "cruiectrl", "cruiectrlinc", "cruiectrldec",
        "retarderup", "retarderdown", "parkingbrake", "engine", "motorbrake", "diflock", "liftaxle",
        "horn", "lighthorn", "quicksave", "screenshot", "activate" };

    readonly Dictionary<string, ushort> scan = new Dictionary<string, ushort>();
    public string Profile = "";

    public GameKeys()
    {
        string docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Euro Truck Simulator 2");
        if (!Directory.Exists(docs)) return;
        var f = Directory.GetFiles(docs, "controls.sii", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
        if (f == null) return;
        Profile = f;
        var re = new Regex("mix (\\w+) `([^`]*)`");
        foreach (string line in File.ReadAllLines(f))
        {
            var m = re.Match(line);
            if (!m.Success || Array.IndexOf(Actions, m.Groups[1].Value) < 0) continue;
            // pierwszy pojedynczy klawisz (bez kombinacji z '&' / '+')
            foreach (string alt in m.Groups[2].Value.Split('|'))
            {
                string a = alt.Trim();
                var k = Regex.Match(a, "^keyboard\\.(\\w+)\\?0$");
                ushort sc;
                if (k.Success && ScanCodes.TryGetValue(k.Groups[1].Value, out sc)) { scan[m.Groups[1].Value] = sc; break; }
            }
        }
    }

    // aktywacja (bramka, prom, pociag, oplaty) to w grze zwykle Enter: gdy profil go nie przypisuje jawnie, uzywamy Entera
    void DefaultActivate() { if (Profile.Length > 0 && !scan.ContainsKey("activate")) scan["activate"] = ScanCodes["enter"]; }

    public IEnumerable<string> Available { get { DefaultActivate(); return scan.Keys; } }

    public bool Press(string action)
    {
        ushort sc;
        if (!scan.TryGetValue(action, out sc)) return false;
        FocusGame();
        var t = new Thread(() =>
        {
            Send(sc, false);
            Thread.Sleep(action == "horn" ? 600 : 70);
            Send(sc, true);
        }) { IsBackground = true };
        t.Start();
        return true;
    }

    static void FocusGame()
    {
        foreach (var p in Process.GetProcessesByName("eurotrucks2"))
            if (p.MainWindowHandle != IntPtr.Zero && GetForegroundWindow() != p.MainWindowHandle)
                SetForegroundWindow(p.MainWindowHandle);
    }

    static void Send(ushort sc, bool up)
    {
        bool ext = (sc & 0xE000) == 0xE000;
        var inp = new INPUT { type = 1 };
        inp.ki.wScan = (ushort)(sc & 0xFF);
        inp.ki.dwFlags = 0x0008 | (up ? 0x0002u : 0u) | (ext ? 0x0001u : 0u);   // SCANCODE | KEYUP | EXTENDED
        SendInput(1, new[] { inp }, Marshal.SizeOf(typeof(INPUT)));
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)]
    struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; [FieldOffset(8)] long pad0; [FieldOffset(16)] long pad1; [FieldOffset(24)] long pad2; [FieldOffset(32)] long pad3; }   // x64: 40 B
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    // nazwy klawiszy ETS2 -> kody skanowania (zestaw podstawowy)
    static readonly Dictionary<string, ushort> ScanCodes = BuildScanCodes();
    static Dictionary<string, ushort> BuildScanCodes()
    {
        var d = new Dictionary<string, ushort>();
        string row1 = "qwertyuiop", row2 = "asdfghjkl", row3 = "zxcvbnm";
        for (int i = 0; i < row1.Length; i++) d[row1[i].ToString()] = (ushort)(0x10 + i);
        for (int i = 0; i < row2.Length; i++) d[row2[i].ToString()] = (ushort)(0x1E + i);
        for (int i = 0; i < row3.Length; i++) d[row3[i].ToString()] = (ushort)(0x2C + i);
        for (int i = 1; i <= 9; i++) d[i.ToString()] = (ushort)(0x01 + i);
        d["0"] = 0x0B; d["minus"] = 0x0C; d["equal"] = 0x0D; d["tab"] = 0x0F; d["lbracket"] = 0x1A; d["rbracket"] = 0x1B;
        d["enter"] = 0x1C; d["semicolon"] = 0x27; d["apostrophe"] = 0x28; d["grave"] = 0x29; d["backslash"] = 0x2B;
        d["comma"] = 0x33; d["period"] = 0x34; d["slash"] = 0x35; d["space"] = 0x39; d["scrollock"] = 0x46;
        for (int i = 1; i <= 10; i++) d["f" + i] = (ushort)(0x3A + i);
        d["f11"] = 0x57; d["f12"] = 0x58;
        d["num0"] = 0x52; d["num1"] = 0x4F; d["num2"] = 0x50; d["num3"] = 0x51; d["num4"] = 0x4B; d["num5"] = 0x4C;
        d["num6"] = 0x4D; d["num7"] = 0x47; d["num8"] = 0x48; d["num9"] = 0x49; d["nummul"] = 0x37; d["numsub"] = 0x4A;
        d["numadd"] = 0x4E; d["numdec"] = 0x53; d["numenter"] = 0xE01C; d["numdiv"] = 0xE035;
        d["insert"] = 0xE052; d["delete"] = 0xE053; d["home"] = 0xE047; d["end"] = 0xE04F; d["pgup"] = 0xE049; d["pgdn"] = 0xE051;
        d["up"] = 0xE048; d["down"] = 0xE050; d["left"] = 0xE04B; d["right"] = 0xE04D;
        return d;
    }
}

public static class VehicleState
{
    static string B(bool v) { return v ? "1" : "0"; }

    // VS|...: kolejnosc pol opisana w ce/etsnavi/State.cs (Vehicle)
    // I|termin_min|odpoczynek_min|zarobek|ladunek|kg|spalanie_l_km|zasieg_km|tempomat|tempomat_kmh|ostrzezenia|zlecenie
    public static string InfoLine(SCSTelemetry d)
    {
        var ci = CultureInfo.InvariantCulture;
        var dash = d.TruckValues.CurrentValues.DashboardValues;
        var w = dash.WarningValues;
        string warn = (w.FuelW ? "F" : "") + (w.AdBlue ? "A" : "") + (w.OilPressure ? "O" : "") + (w.WaterTemperature ? "W" : "") +
                      (w.BatteryVoltage ? "B" : "") + (w.AirPressureEmergency ? "E" : w.AirPressure ? "P" : "");
        bool job = d.SpecialEventsValues.OnJob;
        var cargo = d.JobValues.CargoValues;
        return string.Join("|", new[] {
            "I",
            (job ? d.JobValues.RemainingDeliveryTime.Value : -1).ToString(ci),
            d.CommonValues.NextRestStop.Value.ToString(ci),
            (job ? d.JobValues.Income : 0).ToString(ci),
            (job ? (cargo.Name ?? "") : "").Replace("|", " "),
            (job ? cargo.Mass : 0).ToString("0", ci),
            dash.FuelValue.AverageConsumption.ToString("0.000", ci),
            dash.FuelValue.Range.ToString("0", ci),
            dash.CruiseControl ? "1" : "0",
            dash.CruiseControlSpeed.Kph.ToString("0", ci),
            warn,
            job ? "1" : "0" });
    }

    public static string Line(SCSTelemetry d)
    {
        var ci = CultureInfo.InvariantCulture;
        var cur = d.TruckValues.CurrentValues;
        var dash = cur.DashboardValues;
        var l = cur.LightsValues;
        var br = cur.MotorValues.BrakeValues;
        var dm = cur.DamageValues;
        float truckDmg = Math.Max(Math.Max(dm.Engine, dm.Transmission), Math.Max(Math.Max(dm.Cabin, dm.Chassis), dm.WheelsAvg));
        float trailerDmg = 0;
        bool trailer = false;
        if (d.TrailerValues != null && d.TrailerValues.Length > 0 && d.TrailerValues[0].Attached)
        {
            var td = d.TrailerValues[0].DamageValues;
            trailer = true;
            trailerDmg = Math.Max(Math.Max(td.Body, td.Chassis), td.Wheels);
        }
        var cap = d.TruckValues.ConstantsValues.CapacityValues;
        string cargo = d.JobValues.CargoLoaded ? d.JobValues.CargoValues.Name : "";
        return string.Join("|", new[] {
            "VS",
            B(l.Parking), B(l.BeamLow), B(l.BeamHigh), B(l.Beacon), B(l.HazardWarningLights),
            B(dash.Wipers), B(cur.EngineEnabled), B(dash.CruiseControl), dash.CruiseControlSpeed.Kph.ToString("0", ci),
            br.RetarderLevel.ToString(ci), d.TruckValues.ConstantsValues.MotorValues.RetarderStepCount.ToString(ci),
            B(br.ParkingBrake), B(br.MotorBrake), B(cur.DifferentialLock), B(cur.LiftAxle),
            dash.FuelValue.Amount.ToString("0", ci), cap.Fuel.ToString("0", ci), dash.FuelValue.Range.ToString("0", ci),
            dash.AdBlue.ToString("0", ci), cap.AdBlue.ToString("0", ci),
            br.AirPressure.ToString("0", ci), B(dash.WarningValues.AirPressure),
            dash.OilTemperature.ToString("0", ci), dash.WaterTemperature.ToString("0", ci),
            (truckDmg * 100).ToString("0", ci), trailer ? (trailerDmg * 100).ToString("0", ci) : "-1",
            cargo.Replace("|", "/"), (d.JobValues.CargoValues.Mass / 1000).ToString("0.0", ci),
            (d.JobValues.CargoValues.CargoDamage * 100).ToString("0", ci),
            dash.Odometer.ToString("0", ci) });
    }
}

// Kraje / miasta / firmy z wyjscia parsera: do wyboru celu na nawigacji
public class Catalog
{
    class City { public string Token, Name, Country; public double X, Y; }
    readonly List<KeyValuePair<string, string>> countries = new List<KeyValuePair<string, string>>();
    readonly List<City> cities = new List<City>();
    readonly Dictionary<string, List<KeyValuePair<string, string>>> companies = new Dictionary<string, List<KeyValuePair<string, string>>>();
    public readonly Dictionary<string, string> CityNames = new Dictionary<string, string>();

    public Catalog(string dir)
    {
        var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        Func<string, System.Collections.ArrayList> read = n =>
            js.Deserialize<System.Collections.ArrayList>(File.ReadAllText(Path.Combine(dir, n), Encoding.UTF8));
        var withCities = new HashSet<string>();
        foreach (Dictionary<string, object> c in read("europe-cities.json"))
        {
            var city = new City { Token = (string)c["token"], Name = (string)c["name"], Country = (string)c["countryToken"],
                X = Convert.ToDouble(c["x"]), Y = -Convert.ToDouble(c["y"]) };
            cities.Add(city); CityNames[city.Token] = city.Name; withCities.Add(city.Country);
        }
        foreach (Dictionary<string, object> c in read("europe-countries.json"))
            if (withCities.Contains((string)c["token"])) countries.Add(new KeyValuePair<string, string>((string)c["token"], (string)c["name"]));
        countries.Sort((a, b) => string.Compare(a.Value, b.Value, StringComparison.CurrentCulture));
        cities.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
        var defs = new Dictionary<string, string>();
        foreach (Dictionary<string, object> c in read("europe-companyDefs.json")) defs[(string)c["token"]] = (string)c["name"];
        foreach (Dictionary<string, object> c in read("europe-companies.json"))
        {
            string city = (string)c["cityToken"], tok = (string)c["token"];
            List<KeyValuePair<string, string>> l;
            if (!companies.TryGetValue(city, out l)) companies[city] = l = new List<KeyValuePair<string, string>>();
            if (l.All(x => x.Key != tok)) l.Add(new KeyValuePair<string, string>(tok, defs.ContainsKey(tok) ? defs[tok] : tok));
        }
        foreach (var l in companies.Values) l.Sort((a, b) => string.Compare(a.Value, b.Value, StringComparison.CurrentCulture));
    }

    // ruch lewostronny: najblizsze miasto lezy w Wielkiej Brytanii (wspolrzedne nawigacji: y = -z)
    public bool LeftHand(double x, double y)
    {
        City best = null; double bd = double.MaxValue;
        foreach (var c in cities) { double d = (c.X - x) * (c.X - x) + (c.Y - y) * (c.Y - y); if (d < bd) { bd = d; best = c; } }
        return best != null && best.Country == "uk";
    }

    public string CompanyName(string city, string token)
    {
        List<KeyValuePair<string, string>> l;
        if (companies.TryGetValue(city, out l))
            foreach (var kv in l) if (kv.Key == token) return kv.Value;
        return token;
    }

    static string Join(IEnumerable<KeyValuePair<string, string>> items)
    {
        return string.Join(";", items.Select(i => i.Key + "=" + i.Value.Replace(";", ",").Replace("|", "/").Replace("=", "-")).ToArray());
    }

    // odpowiedz na zapytanie nawigacji (Q|...)
    public string Answer(string[] q)
    {
        if (q.Length > 1 && q[1] == "countries") return "LC|" + Join(countries);
        if (q.Length > 2 && q[1] == "cities")
            return "LT|" + q[2] + "|" + Join(cities.Where(c => c.Country == q[2]).Select(c => new KeyValuePair<string, string>(c.Token, c.Name)));
        if (q.Length > 2 && q[1] == "companies")
        {
            List<KeyValuePair<string, string>> l;
            return "LF|" + q[2] + "|" + (companies.TryGetValue(q[2], out l) ? Join(l) : "");
        }
        return null;
    }
}
