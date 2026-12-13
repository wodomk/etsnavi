using System;
using System.Windows.Forms;

namespace EtsNavi
{
    static class Program
    {
        // etsnavi.exe [host] [port]   domyslnie ppp_peer 47001 (PC widziany przez ActiveSync)
        static void Main(string[] args)
        {
            // agent ceagent (zamiennik RAPI): uruchom, jesli lezy obok; sam pilnuje, zeby dzialal tylko raz
            try
            {
                string dir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().GetName().CodeBase);
                string agent = System.IO.Path.Combine(dir, "ceagent.exe");
                if (System.IO.File.Exists(agent)) System.Diagnostics.Process.Start(agent, "");
            }
            catch (Exception) { }

            string host = args.Length > 0 ? args[0] : "ppp_peer";
            int port = args.Length > 1 ? int.Parse(args[1]) : 47001;
            Application.Run(new MainForm(host, port));
        }
    }
}
