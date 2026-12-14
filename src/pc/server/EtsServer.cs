// ETSNavi: serwer telemetrii ETS2. Czyta dane z wtyczki scs-sdk-plugin (pamiec wspoldzielona)
// i wysyla je do nawigacji tym samym protokolem co symulator (patrz pc/sim/Simulator.cs).
//
// Ukad wspolrzednych wysylany do nawigacji: x = game X (wschod), y = -game Z (polnoc),
// kurs w stopniach zgodnie z ruchem wskazowek zegara od polnocy.
//
// Uzycie: EtsServer.exe [--port 47001] [--rate 15]
using System;
using System.Globalization;
using System.Threading;
using SCSSdkClient;
using SCSSdkClient.Object;

static class Program
{
    static int RunFake(int port, int rate, double x, double y)
    {
        var ci = CultureInfo.InvariantCulture;
        var srv = new Server(port, new System.Collections.Generic.List<string> { "W|ets2", "L|" + Lang.Code });
        Server.Log(Lang.F("srv.fake", x.ToString("0", ci), y.ToString("0", ci)));
        double h = 0, speed = 0, t = 0;
        while (true)
        {
            Thread.Sleep(1000 / rate);
            t += 1.0 / rate;
            h = (h + 6.0 / rate) % 360;                       // pelny obrot w minute
            speed = 45 + 45 * Math.Sin(t / 10);                // zmiana zoomu
            srv.Broadcast(string.Join("|", new[] { "T", speed.ToString("0.0", ci), "50", "6", "1200", "300", "600",
                x.ToString("0.0", ci), y.ToString("0.0", ci), h.ToString("0.0", ci), "0", "0", "0", "", "", "", "-1" }));
        }
    }

    // Trasa dla nawigacji w kawalkach: R0 (nowa trasa), R+|x,y;... (dopisz punkty).
    static System.Collections.Generic.List<string> RouteLines(RouteData r)
    {
        var ci = CultureInfo.InvariantCulture;
        var lines = new System.Collections.Generic.List<string> { "W|ets2", KbLine, "R0" };
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < r.X.Length; i++)
        {
            if (sb.Length == 0) sb.Append("R+|"); else sb.Append(';');
            sb.Append(r.X[i].ToString("0.0", ci)).Append(',').Append(r.Y[i].ToString("0.0", ci));
            if ((i + 1) % 1000 == 0) { lines.Add(sb.ToString()); sb.Length = 0; }
        }
        if (sb.Length > 0) lines.Add(sb.ToString());
        return lines;
    }

    static SCSTelemetry last;
    static string KbLine = "KB|";
    static string manualComp = "", manualCity;
    static readonly object sync = new object();

    static int Main(string[] args)
    {
        Lang.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lang"), Environment.GetEnvironmentVariable("ETSNAVI_LANG") ?? "pl");
        try { Console.OutputEncoding = new System.Text.UTF8Encoding(false); } catch { }
        int port = 47001, rate = 20;
        double fakeX = double.NaN, fakeY = 0;
        string root = null, voice = "automapa";
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--port") port = int.Parse(args[++i]);
            else if (args[i] == "--rate") rate = int.Parse(args[++i]);
            else if (args[i] == "--sendquit") return Server.SendQuit(port);
            else if (args[i] == "--root") root = args[++i];         // katalog projektu (z data\ i third_party\)
            else if (args[i] == "--voice") voice = args[++i];       // automapa | tomtom
            else if (args[i] == "tomtom") voice = "tomtom";         // stara skladnia
            else if (args[i] == "--fake")      // test bez gry: stoi w punkcie (x, y_polnoc) i powoli sie obraca
            {
                fakeX = double.Parse(args[++i], CultureInfo.InvariantCulture);
                fakeY = double.Parse(args[++i], CultureInfo.InvariantCulture);
            }
        }
        if (!double.IsNaN(fakeX)) return RunFake(port, rate, fakeX, fakeY);

        var telemetry = new SCSSdkTelemetry();
        telemetry.Data += (data, updated) => { lock (sync) last = data; };
        if (telemetry.Error != null)
            Server.Log(Lang.F("srv.telemetry_error", telemetry.Error.Message));

        // router (Node): trasa do celu zlecenia
        if (root == null) root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
        RouterClient router = null;
        try { router = new RouterClient(System.IO.Path.Combine(root, "third_party\\maps"), System.IO.Path.Combine(root, "data\\parsed")); }
        catch (Exception e) { Server.Log(Lang.F("srv.router_failed", e.Message)); }
        AppDomain.CurrentDomain.ProcessExit += (s, e) => { if (router != null) router.Kill(); };
        // port otwieramy dopiero po starcie routera: proces potomny nie moze odziedziczyc gniazda (blokowalby port po zamknieciu serwera)
        var srv = new Server(port, new System.Collections.Generic.List<string> { "W|ets2", "L|" + Lang.Code });
        Server.Log(Lang.F("srv.started", port));
        string jobKey = null;
        RouteTracker tracker = null;
        RouteData newRoute = null;
        bool routing = false;
        double lastRequest = -100, lastGameRoute = 0;
        double scale = 19, scaleRem = -1, scaleNav = 0;
        bool evFined = false, evToll = false, evFerry = false, evTrain = false, evRefuel = false;
        IAnnouncer announcer = voice == "tomtom" ? (IAnnouncer)new TomTomAnnouncer() : new AutomapaAnnouncer();
        Action<System.Collections.Generic.List<string>> speak = words =>
        {
            if (words == null || words.Count == 0) return;
            string w = string.Join(".", words.ToArray());
            srv.Broadcast("V|" + w);
            Server.Log(Lang.F("srv.voice", w));
        };

        // sterowanie gra z nawigacji, katalog celow, cel reczny (jazda bez zlecenia)
        var keys = new GameKeys();
        Server.Log(Lang.F("srv.keys", string.Join(", ", System.Linq.Enumerable.ToArray(keys.Available)), keys.Profile));
        KbLine = "KB|" + string.Join(",", System.Linq.Enumerable.ToArray(keys.Available));
        Catalog catalog = null;
        ActivationSpots spots = null;
        try { spots = new ActivationSpots(System.IO.Path.Combine(root, "data\\parsed")); } catch (Exception) { }
        bool enterHint = false;
        try { catalog = new Catalog(System.IO.Path.Combine(root, "data\\parsed")); var cat = catalog; RouteTracker.LeftHandAt = (x, y) => cat.LeftHand(x, y); } catch (Exception e) { Server.Log(Lang.F("srv.no_catalog", e.Message)); }
        srv.SetWelcome(new System.Collections.Generic.List<string> { "W|ets2", "L|" + Lang.Code, KbLine });
        srv.OnLine = line =>
        {
            string[] p = line.Split('|');
            switch (p[0])
            {
                case "C":
                    Server.Log(Lang.F(keys.Press(p[1]) ? "srv.key_pressed" : "srv.key_missing", p[1]));
                    return null;
                case "Q":
                    return catalog == null ? null : catalog.Answer(p);
                case "D":
                    lock (sync)
                    {
                        manualComp = p.Length > 1 ? p[1] : "";
                        manualCity = p.Length > 2 && p[2].Length > 0 ? p[2] : null;
                    }
                    Server.Log(manualCity == null ? Lang.T("srv.manual_cancel") : Lang.F("srv.manual_dest", (manualCity + " " + manualComp).Trim()));
                    return null;
            }
            return null;
        };

        var ci = CultureInfo.InvariantCulture;
        bool wasActive = false;
        var trace = new TraceWriter(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "traces"));
        double lastTrace = -1;
        int tick = 0;
        long lastLog = 0, lastKeepAlive = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            Thread.Sleep(1000 / rate);
            SCSTelemetry d;
            lock (sync) d = last;
            bool active = d != null && d.SdkActive;
            if (active != wasActive)
            {
                Server.Log(Lang.T(active ? "srv.game_on" : "srv.game_off"));
                wasActive = active;
            }
            if (!active)
            {
                // podtrzymanie polaczenia, zeby watchdog nawigacji nie zrywal go, gdy gra nie dziala
                if (sw.ElapsedMilliseconds - lastKeepAlive > 1000) { srv.Broadcast("K"); lastKeepAlive = sw.ElapsedMilliseconds; }
                continue;
            }

            var cur = d.TruckValues.CurrentValues;
            var dash = cur.DashboardValues;
            var pos = cur.PositionValue.Position;
            double x = pos.X, y = -pos.Z;
            double heading = (1.0 - cur.PositionValue.Orientation.Heading) * 360.0;
            heading = ((heading % 360) + 360) % 360;

            float kmh = Math.Abs(dash.Speed.Kph);
            int limit = (int)Math.Round(d.NavigationValues.SpeedLimit.Kph);
            int gear = dash.GearDashboards;
            float navDist = d.NavigationValues.NavigationDistance;
            float navTime = d.NavigationValues.NavigationTime;

            string dest = "";
            if (!string.IsNullOrEmpty(d.JobValues.CityDestination))
                dest = d.JobValues.CityDestination +
                       (string.IsNullOrEmpty(d.JobValues.CompanyDestination) ? "" : ", " + d.JobValues.CompanyDestination);

            // ---- trasa ----
            double now = sw.Elapsed.TotalSeconds;
            string comp = d.JobValues.CompanyDestinationId, city = d.JobValues.CityDestinationId;
            // transport specjalny ma tylko miasto docelowe (bez firmy): wtedy trasa do miasta
            if (comp == null) comp = "";
            if (city == null) city = "";
            string cityName = d.JobValues.CityDestination ?? "";
            // po wczytaniu zapisu bez zlecenia wtyczka potrafi trzymac stare dane celu: liczy sie flaga OnJob,
            // a dodatkowo brak trasy w grze przez 10 s
            bool onJob = d.SpecialEventsValues.OnJob;
            if (navDist > 0) lastGameRoute = now;
            if (now - lastGameRoute > 60) onJob = false;     // gra potrafi na chwile zgubic swoja trase
            string key = onJob && (city.Length > 0 || cityName.Length > 0) ? comp + "." + city + "." + cityName : null;
            // bez zlecenia: cel wybrany na nawigacji
            string mComp, mCity;
            lock (sync) { mComp = manualComp; mCity = manualCity; }
            if (key == null && mCity != null)
            {
                comp = mComp ?? ""; city = mCity; cityName = "";
                string cn = catalog != null && catalog.CityNames.ContainsKey(mCity) ? catalog.CityNames[mCity] : mCity;
                dest = cn + (comp.Length > 0 ? ", " + (catalog != null ? catalog.CompanyName(city, comp) : comp) : "");
                key = "manual." + comp + "." + city;
            }

            if (++tick % 5 == 0) { srv.Broadcast(VehicleState.Line(d)); srv.Broadcast(VehicleState.InfoLine(d)); }   // stan pojazdu i dane z gry ~4 Hz

            // zdarzenia z gry (flagi sa ustawione przez chwile): mandat, bramka, prom, pociag, tankowanie
            var se = d.SpecialEventsValues; var gp = d.GamePlay;
            if (se.Fined && !evFined) { srv.Broadcast("EV|fine|" + gp.FinedEvent.Amount + "|" + gp.FinedEvent.Offence); Server.Log(Lang.F("srv.ev_fine", gp.FinedEvent.Amount, gp.FinedEvent.Offence)); }
            if (se.Tollgate && !evToll) { srv.Broadcast("EV|toll|" + gp.TollgateEvent.PayAmount); Server.Log(Lang.F("srv.ev_toll", gp.TollgateEvent.PayAmount)); }
            if (se.Ferry && !evFerry) { srv.Broadcast("EV|ferry|" + gp.FerryEvent.SourceName + "|" + gp.FerryEvent.TargetName + "|" + gp.FerryEvent.PayAmount); Server.Log(Lang.F("srv.ev_ferry", gp.FerryEvent.SourceName, gp.FerryEvent.TargetName, gp.FerryEvent.PayAmount)); }
            if (se.Train && !evTrain) { srv.Broadcast("EV|train|" + gp.TrainEvent.SourceName + "|" + gp.TrainEvent.TargetName + "|" + gp.TrainEvent.PayAmount); Server.Log(Lang.F("srv.ev_train", gp.TrainEvent.SourceName, gp.TrainEvent.TargetName, gp.TrainEvent.PayAmount)); }
            if (se.RefuelPayed && !evRefuel) { string l = gp.RefuelEvent.Amount.ToString("0", ci); srv.Broadcast("EV|refuel|" + l); Server.Log(Lang.F("srv.ev_refuel", l)); }
            // przycisk Enter na nawigacji: tylko gdy ciezarowka stoi przy bramce, porcie, stacji kolejowej albo stacji paliw
            if (tick % 10 == 0)
            {
                bool hint = spots != null && kmh < 3 && spots.Near(x, y);
                if (hint != enterHint || tick % 100 == 0) { enterHint = hint; srv.Broadcast("EN|" + (hint ? "1" : "0")); }
            }
            evFined = se.Fined; evToll = se.Tollgate; evFerry = se.Ferry; evTrain = se.Train; evRefuel = se.RefuelPayed;
            Action requestRoute = () =>
            {
                if (router == null || !router.Ready || routing) return;
                routing = true; lastRequest = now;
                router.Request(pos.X, pos.Y, pos.Z, cur.PositionValue.Orientation.Heading, comp, city, cityName, (r, err) =>
                {
                    if (r != null) { lock (sync) newRoute = r; Server.Log(Lang.F("srv.route", (r.Total / 1000).ToString("0.0", ci), r.Steps.Count)); }
                    else Server.Log(Lang.F("srv.no_route", err));
                    routing = false;
                });
            };
            if (key != jobKey)
            {
                jobKey = key; tracker = null; announcer.Reset();
                trace.Start(key == null ? null : comp + "|" + city + "|" + cityName, dest);
                Server.Log(key == null ? Lang.T("srv.no_job") : Lang.F("srv.job", dest));
                srv.SetWelcome(new System.Collections.Generic.List<string> { "W|ets2", KbLine, "R0" });
                srv.Broadcast("R0");
                if (key != null) requestRoute();
            }
            if (routing && now - lastRequest > 30) { Server.Log(Lang.T("srv.router_timeout")); routing = false; }
            if (key != null && tracker == null && !routing && now - lastRequest > 10) requestRoute();   // router mogl jeszcze sie ladowac
            RouteData got;
            lock (sync) { got = newRoute; newRoute = null; }
            if (got != null && key != null)
            {
                tracker = new RouteTracker(got);
                // diagnostyka: ostatnia trasa z pozycja ciezarowki (bin\last_route.txt)
                try
                {
                    var sbd = new System.Text.StringBuilder();
                    sbd.AppendLine(string.Format(ci, "truck {0:0.0} {1:0.0} heading {2:0.0}", x, y, heading));
                    foreach (var st in got.Steps) sbd.AppendLine(string.Format(ci, "step dir {0} keep {1} angle {2:0} pi {3} at {4:0.0} xy {5:0.0} {6:0.0} text {7}", st.Dir, st.Keep, st.Angle, st.PointIndex, got.Cum[st.PointIndex], got.X[st.PointIndex], got.Y[st.PointIndex], st.Text));
                    for (int i = 0; i < got.X.Length && i < 400; i++) sbd.AppendLine(string.Format(ci, "pt {0} {1:0.0} {2:0.0} {3:0.0}", i, got.X[i], got.Y[i], got.Cum[i]));
                    System.IO.File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "last_route.txt"), sbd.ToString());
                }
                catch { }
                scaleRem = -1;
                var lines = RouteLines(got);
                srv.SetWelcome(lines);
                foreach (string l in lines) srv.Broadcast(l);
            }

            if (!d.Paused) speak(announcer.Speeding(kmh, limit));

            float nextDist = 0; string nextType = navDist > 0 ? "F" : "", nextText = dest, street = "";
            int routeIdx = -1;
            string lanes = "";
            if (tracker != null)
            {
                tracker.Update(x, y, now);
                if (tracker.OffRoute(now) && kmh > 3 && now - lastRequest > 8)
                {
                    Server.Log(Lang.F("srv.off_route", tracker.OffDist.ToString("0", ci)));
                    if (!d.Paused && tracker.OffDist < 2000) speak(announcer.OffRoute());   // nie przy teleporcie
                    requestRoute();
                }
                // skala odleglosci gry: ulamek pozostalej trasy jak w GPS-ie gry (gra miesza skale 19 na trasie i 3 w miastach,
                // wiec skala chwilowa skakalaby); wygladzona, zeby liczby malaly plynnie
                if (navDist > 0 && tracker.Remaining > 100)
                {
                    double k = Math.Max(1, Math.Min(40, navDist / tracker.Remaining));
                    scale = scaleRem < 0 ? k : scale + (k - scale) * 0.05;
                    scaleRem = 1;
                }
                else if (d.CommonValues.Scale >= 1) scale = d.CommonValues.Scale;
                announcer.Scale = scale;
                if (!d.Paused) speak(announcer.Next(tracker, kmh / 3.6));
                // cel reczny osiagniety: kasujemy go
                if (key.StartsWith("manual.") && tracker.Remaining < 40 && kmh < 10)
                {
                    lock (sync) manualCity = null;
                    Server.Log(Lang.T("srv.manual_reached"));
                }
                double dn;
                RouteStep step = tracker.NextStep(out dn);
                if (step != null) { RouteTracker.Describe(step, out nextType, out nextText); lanes = step.Lanes; }
                else { nextType = "F"; nextText = Lang.F("man.dest", dest); }
                if (nextType == "F") nextText = Lang.F("man.dest", dest);
                nextDist = (float)dn;
                // dystans do celu i czas jak w grze (mapa jest pomniejszona ~1:19, gra pokazuje km "rzeczywiste");
                // gdy gra nie ma trasy: przyblizenie z naszej trasy
                if (navDist <= 0)
                {
                    navDist = (float)(tracker.Remaining * scale);
                    navTime = (float)(tracker.Eta * 19);
                }
                routeIdx = tracker.Segment;
                street = dest;
            }

            string line = string.Join("|", new[] {
                "T",
                kmh.ToString("0.0", ci),
                limit.ToString(ci),
                gear.ToString(ci),
                ((int)dash.RPM).ToString(ci),
                dash.FuelValue.Amount.ToString("0.0", ci),
                d.TruckValues.ConstantsValues.CapacityValues.Fuel.ToString("0", ci),
                x.ToString("0.0", ci), y.ToString("0.0", ci), heading.ToString("0.0", ci),
                navDist.ToString("0", ci), navTime.ToString("0", ci),
                nextDist.ToString("0", ci),
                nextType,
                nextText,
                street,
                routeIdx.ToString(ci),
                d.CommonValues.GameTime.Value.ToString(ci),        // czas gry: minuty od poniedzialku dnia 0
                lanes,                                             // pasy nastepnego manewru (Routing.cs: RouteStep.Lanes)
                scale.ToString("0.00", ci) });                     // skala odleglosci gry: odleglosc do manewru razy skala = km jak w GPS-ie gry                                          // pasy nastepnego manewru (Routing.cs: RouteStep.Lanes)
            srv.Broadcast(line);

            // zapis jazdy co sekunde (bin\traces): test tras odtwarza go bez gry (src/tools/routetest)
            if (now - lastTrace >= 1 && !d.Paused)
            {
                lastTrace = now;
                trace.Write(string.Join(";", new[] {
                    now.ToString("0.0", ci), pos.X.ToString("0.0", ci), pos.Y.ToString("0.0", ci), pos.Z.ToString("0.0", ci),
                    cur.PositionValue.Orientation.Heading.ToString("0.00000", ci), kmh.ToString("0.0", ci),
                    d.NavigationValues.NavigationDistance.ToString("0", ci), d.CommonValues.Scale.ToString("0.0", ci), scale.ToString("0.00", ci),
                    nextType, nextText, nextDist.ToString("0", ci), lanes }));
            }

            if (sw.ElapsedMilliseconds - lastLog > 10000)
            {
                lastLog = sw.ElapsedMilliseconds;
                if (tracker != null) Server.Log(string.Format(ci, Lang.T("srv.scale"), d.CommonValues.Scale, scale));
                Server.Log(string.Format(ci, Lang.T("srv.status"),
                    kmh, x, y, heading, limit, srv.Count, d.Paused ? "  " + Lang.T("srv.paused") : ""));
            }
        }
    }
}

