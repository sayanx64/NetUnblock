// Tools behind the window: the site check used by Auto mode and Check my game, ping by region,
// live ping with the small overlay, and the updater.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace NetUnblock
{
    // Opens a real connection the way a game does. The network reads the server name in the TLS hello,
    // so "blocked" means the connection opened and was then cut or answered by somebody else.
    internal static class SiteCheck
    {
        public const string Ok = "ok", Blocked = "blocked", NoAnswer = "noanswer";

        // TLS 1.2, plus 1.3 where Windows has it (Windows 11): a few servers no longer answer 1.2.
        public static readonly int Tls = 3072 | (WindowsBuild() >= 22000 ? 12288 : 0);

        static int WindowsBuild()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    return int.Parse((string)k.GetValue("CurrentBuildNumber"));
            }
            catch { return 0; }
        }

        static TcpClient Connect(string host, int port, int ms)
        {
            IPAddress[] ips;
            try { ips = Dns.GetHostAddresses(host).Where(a => a.AddressFamily == AddressFamily.InterNetwork).Take(3).ToArray(); } catch { return null; }
            foreach (var ip in ips)
            {
                var c = new TcpClient();
                try
                {
                    var ar = c.BeginConnect(ip, port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(ms) && c.Connected) return c;
                }
                catch { }
                c.Close();
            }
            return null;
        }

        static string Once(string host, int port, bool tls)
        {
            var c = Connect(host, port, 3000);
            if (c == null) return NoAnswer;
            using (c)
            {
                if (!tls) return Ok;
                c.ReceiveTimeout = c.SendTimeout = 5000;
                try
                {
                    using (var s = new SslStream(c.GetStream(), false)) s.AuthenticateAsClient(host, null, (SslProtocols)Tls, false);
                    return Ok;
                }
                catch { return Blocked; }
            }
        }

        // A single failure can be plain bad Wi-Fi, so it only counts when the second try fails too.
        public static string Test(string host, int port, bool tls)
        {
            string r = Once(host, port, tls);
            return r == Ok ? r : Once(host, port, tls);
        }
    }

    internal static class Games
    {
        // name | part=host[:port][!] ... ("!" = the server does not speak TLS, so only the connection is checked)
        static readonly string[] Table = {
            "Valorant|Login=auth.riotgames.com|Game server=pd.ap.a.pvp.net|Matchmaking=glz-ap-1.ap.a.pvp.net|Chat and friends=jp1.chat.si.riotgames.com:5223|Updates=valorant.secure.dyn.riotcdn.net",
            "League of Legends|Login=auth.riotgames.com|Chat and friends=jp1.chat.si.riotgames.com:5223|Updates=lol.secure.dyn.riotcdn.net|Website=www.leagueoflegends.com",
            "Steam (CS2, Dota 2)|Login=login.steampowered.com|Store=store.steampowered.com|Community=steamcommunity.com|Game services=api.steampowered.com",
            "EA (FC, Battlefield, Apex, A Way Out)|Login=accounts.ea.com|Account=signin.ea.com|Store=www.ea.com|Game server=winter15.gosredirector.ea.com:42230!|Game services=gateway.ea.com",
            "Ubisoft|Login=public-ubiservices.ubi.com|Connect=connect.ubisoft.com|Store=store.ubisoft.com|Account=account.ubisoft.com",
            "Fortnite|Login=account-public-service-prod.ol.epicgames.com|Store=store.epicgames.com|Game server=fortnite-public-service-prod11.ol.epicgames.com|Chat and friends=xmpp-service-prod.ol.epicgames.com",
            "Rocket League|Login=account-public-service-prod.ol.epicgames.com|Store=store.epicgames.com|Website=www.rocketleague.com|Anti-cheat=modules-cdn.eac-prod.on.epicgames.com",
            "Genshin Impact|Login=hk4e-sdk-os.hoyoverse.com|Game server=osasiadispatch.yuanshen.com|Updates=autopatchhk.yuanshen.com|Launcher=sg-hyp-api.hoyoverse.com",
            "Honkai: Star Rail|Login=account.hoyoverse.com|Game server=globaldp-prod-os01.starrails.com|Launcher=sg-hyp-api.hoyoverse.com|Website=hsr.hoyoverse.com",
            "Wuthering Waves|Launcher=prod-alicdn-gamestarter.kurogame.com|Website=wutheringwaves.kurogames.com",
            "Roblox|Login=auth.roblox.com|Website=www.roblox.com|Joining a game=gamejoin.roblox.com|Updates=setup.rbxcdn.com",
            "Minecraft Java|Login=login.live.com|Game services=api.minecraftservices.com|Joining a server=sessionserver.mojang.com|Updates=piston-data.mojang.com|Hypixel=mc.hypixel.net:25565!",
            "Xbox and Forza|Login=login.live.com|Xbox sign-in=user.auth.xboxlive.com|Multiplayer=sessiondirectory.xboxlive.com|Game services=title.mgt.xboxlive.com",
            "Call of Duty|Login=s.activision.com|Account=profile.callofduty.com|Game server=prod.umbrella.demonware.net|Matchmaking=prod.uno.demonware.net",
            "Overwatch 2 and Battle.net|Login=account.battle.net|Game server=kr.actual.battle.net:1119|Store=shop.battle.net|Website=overwatch.blizzard.com",
            "GTA Online and Red Dead|Login=signin.rockstargames.com|Game server=prod.ros.rockstargames.com|Social Club=socialclub.rockstargames.com",
            "PUBG|Login=accounts.krafton.com|Game server=prod-live-front.playbattlegrounds.com|Website=www.pubg.com|Anti-cheat=www.battleye.com",
            "Free Fire|Login=100067.connect.garena.com|Game server=loginbp.ggblueshark.com|Account=sso.garena.com",
            "Clash of Clans|Login=id.supercell.com|Game server=game.clashofclans.com:9339!|Store=store.supercell.com",
            "Clash Royale|Login=id.supercell.com|Game server=game.clashroyaleapp.com:9339!|Store=store.supercell.com",
            "Brawl Stars|Login=id.supercell.com|Game server=game.brawlstarsgame.com:9339!|Store=store.supercell.com",
            "Mobile Legends|Account=mtacc.mobilelegends.com|Game server=login.ml.youngjoygame.com:30021!|Website=m.mobilelegends.com",
            "Phasmophobia|Steam=store.steampowered.com|Server list=ns.photonengine.io|Game server=ns.photonengine.io:19093",
            "Elden Ring and Nightreign|Steam=store.steampowered.com|Game server=cl-steam.fromsoftware-game.net|Website=en.bandainamcoent.eu",
            "Dead by Daylight|Game server=steam.live.bhvrdbd.com|Website=www.deadbydaylight.com|Anti-cheat=modules-cdn.eac-prod.on.epicgames.com",
            "Warframe|Login=api.warframe.com|Updates=content.warframe.com|Game server=origin.warframe.com",
            "War Thunder|Login=login.gaijin.net|Account=auth.gaijinent.com|Store=store.gaijin.net",
            "Final Fantasy XIV|Login=frontier.ffxiv.com|Account=secure.square-enix.com|Game server=neolobby01.ffxiv.com:54994!",
            "ARC Raiders and The Finals|Login=id.embark.games|Website=www.arcraiders.com|Anti-cheat=modules-cdn.eac-prod.on.epicgames.com",
            "Escape from Tarkov|Launcher=launcher.escapefromtarkov.com|Game server=prod.escapefromtarkov.com|Website=www.escapefromtarkov.com",
            "Discord|App=discord.com|Chat=gateway.discord.gg|Pictures=cdn.discordapp.com",
        };

        public sealed class Part { public string Name, Host, Result = ""; public int Port; public bool Tls; }

        public static string[] Names { get { return Table.Select(t => t.Split('|')[0]).ToArray(); } }

        public static List<Part> Parts(int game)
        {
            return Table[game].Split('|').Skip(1).Select(p =>
            {
                int eq = p.IndexOf('=');
                string h = p.Substring(eq + 1);
                var hp = h.TrimEnd('!').Split(':');
                return new Part { Name = p.Substring(0, eq), Host = hp[0], Port = hp.Length > 1 ? int.Parse(hp[1]) : 443, Tls = !h.EndsWith("!") };
            }).ToList();
        }

        // Tests every part at once and reports after each one.
        public static void Check(List<Part> parts, Action progress)
        {
            var ts = parts.Select(p => new Thread(() =>
            {
                string r = SiteCheck.Test(p.Host, p.Port, p.Tls);
                lock (parts) { p.Result = r; progress(); }
            }) { IsBackground = true }).ToArray();
            foreach (var t in ts) t.Start();
            foreach (var t in ts) t.Join();
        }
    }

    // Time to open a connection to a data center in each region. Games rent servers in the same cities.
    internal static class Regions
    {
        static readonly string[,] Table = {
            { "Mumbai", "ap-south-1" }, { "Singapore", "ap-southeast-1" }, { "Hong Kong", "ap-east-1" }, { "Tokyo", "ap-northeast-1" }, { "Seoul", "ap-northeast-2" },
            { "Dubai", "me-central-1" }, { "Sydney", "ap-southeast-2" }, { "Paris", "eu-west-3" }, { "London", "eu-west-2" }, { "Frankfurt", "eu-central-1" },
            { "Cape Town", "af-south-1" }, { "US East", "us-east-1" }, { "US West", "us-west-2" }, { "São Paulo", "sa-east-1" } };

        // ms per region: -1 = no answer, -2 = not measured yet
        public static void Measure(Action<string[], double[]> show, Func<bool> stop)
        {
            int n = Table.GetLength(0);
            var names = Enumerable.Range(0, n).Select(i => Table[i, 0]).ToArray();
            var ms = Enumerable.Repeat(-2.0, n).ToArray();
            show(names, ms);
            int next = -1;
            var ts = Enumerable.Range(0, 4).Select(w => new Thread(() =>
            {
                int i;
                while ((i = Interlocked.Increment(ref next)) < n && !stop())
                {
                    ms[i] = One("dynamodb." + Table[i, 1] + ".amazonaws.com");
                    lock (ms) show(names, ms);
                }
            }) { IsBackground = true }).ToArray();
            foreach (var t in ts) t.Start();
            foreach (var t in ts) t.Join();
        }

        static double One(string host)
        {
            IPAddress ip;
            try { ip = Dns.GetHostAddresses(host).First(a => a.AddressFamily == AddressFamily.InterNetwork); } catch { return -1; }
            var got = new List<double>();
            for (int i = 0; i < 5; i++)
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                    try
                    {
                        var w = Stopwatch.StartNew();
                        var ar = s.BeginConnect(ip, 443, null, null);
                        if (ar.AsyncWaitHandle.WaitOne(1500)) { s.EndConnect(ar); got.Add(w.Elapsed.TotalMilliseconds); }
                        else if (got.Count == 0 && i == 1) return -1;
                    }
                    catch { }
            got.Sort();
            return got.Count == 0 ? -1 : got[got.Count / 2];
        }
    }

    // One small UDP question twice a second, for as long as it is on.
    internal sealed class LivePing
    {
        const int Keep = 120, Every = 500;   // the last minute
        readonly Action<LivePing> changed;
        volatile bool stop;
        readonly List<double> last = new List<double>();   // -1 = lost
        int total, lost, spikes; double sum;

        public LivePing(Action<LivePing> changed)
        {
            this.changed = changed;
            new Thread(Run) { IsBackground = true, Name = "LivePing" }.Start();
        }

        public void Stop() { stop = true; }
        public double[] Last { get { lock (last) return last.ToArray(); } }
        public double Now { get { lock (last) return last.Count == 0 ? -1 : last[last.Count - 1]; } }
        public double Average { get { return total - lost > 0 ? sum / (total - lost) : -1; } }
        public double Loss { get { return total > 0 ? 100.0 * lost / total : 0; } }
        public int Spikes { get { return spikes; } }
        public bool NoServer;

        // A spike is a reply far slower than usual, so a steady 150 ms is not a row of spikes.
        public static bool IsSpike(double ms, double usual) { return ms > usual + 40 && ms > usual * 1.5; }
        public static double Usual(double[] v) { var a = v.Where(x => x >= 0).OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[a.Length / 2]; }

        void Add(double ms)
        {
            lock (last)
            {
                total++;
                if (ms < 0) lost++;
                else { if (last.Count >= 5 && IsSpike(ms, Usual(last.ToArray()))) spikes++; sum += ms; }
                last.Add(ms);
                if (last.Count > Keep) last.RemoveAt(0);
            }
            if (!stop) changed(this);
        }

        void Run()
        {
            while (!stop)
            {
                IPEndPoint server = null;
                try { server = NetTest.FindServer(() => stop); } catch { }
                NoServer = server == null;
                if (server == null) { if (!stop) changed(this); for (int i = 0; i < 20 && !stop; i++) Thread.Sleep(100); continue; }
                try { Session(server); } catch (SocketException) { } catch (ObjectDisposedException) { }
            }
        }

        // Ends after 5 losses in a row: the network may have changed, so a fresh server and socket are needed.
        void Session(IPEndPoint server)
        {
            using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                s.Connect(server);
                var buf = new byte[512];
                int seq = 0, bad = 0;
                while (!stop && bad < 5)
                {
                    var w = Stopwatch.StartNew();
                    double ms = -1;
                    seq = (seq + 1) & 0xFFFF;
                    try
                    {
                        s.Send(NetTest.Question(seq));
                        while (ms < 0 && w.ElapsedMilliseconds < 1000)
                            if (s.Poll(5000, SelectMode.SelectRead))
                            {
                                int n = s.Receive(buf);
                                if (n >= 20 && ((buf[18] << 8) | buf[19]) == seq) ms = w.Elapsed.TotalMilliseconds;
                            }
                    }
                    catch (SocketException) { Thread.Sleep(200); }
                    bad = ms < 0 ? bad + 1 : 0;
                    if (stop) return;
                    Add(ms);
                    int left = Every - (int)w.ElapsedMilliseconds;
                    if (left > 0) Thread.Sleep(left);
                }
            }
        }
    }

    // Small always-on-top graph in the corner. Clicks pass through it and it never takes the focus.
    // It is an ordinary window (nothing is injected into the game), so it does not show over exclusive full screen.
    internal sealed class PingOverlay : Form
    {
        LivePing data;

        public PingOverlay()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; DoubleBuffered = true;
            BackColor = Color.FromArgb(14, 12, 18); Opacity = 0.82;
            Size = new Size(210, 58);
            var a = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(a.Right - Width - 14, a.Top + 14);
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x20 | 0x80 | 0x80000 | 0x8000000; return cp; }   // transparent to clicks, tool window, layered, no activate
        }

        public void Show(LivePing p) { data = p; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var v = data == null ? new double[0] : data.Last;
            double now = v.Length == 0 ? -1 : v[v.Length - 1], usual = LivePing.Usual(v);
            var c = now < 0 || now > 150 ? Color.FromArgb(255, 110, 110) : now > 90 || LivePing.IsSpike(now, usual) ? Color.FromArgb(255, 205, 110) : Color.FromArgb(120, 225, 150);
            using (var big = new Font("Segoe UI Semibold", 17f)) using (var small = new Font("Segoe UI", 7.5f))
            using (var b = new SolidBrush(c)) using (var dim = new SolidBrush(Color.FromArgb(190, 190, 200)))
            {
                g.DrawString(now < 0 ? (v.Length == 0 ? "..." : "lost") : Math.Round(now).ToString(), big, b, 6, 4);
                g.DrawString("ms  loss " + (data == null ? 0 : Math.Round(data.Loss)) + "%", small, dim, 8, 38);
            }
            const int x0 = 80, w = 122, top = 8, h = 42, n = 60;
            var part = v.Skip(Math.Max(0, v.Length - n)).ToArray();
            double max = Math.Max(100, part.Length == 0 ? 0 : part.Max());
            float step = (float)w / n;
            for (int i = 0; i < part.Length; i++)
            {
                bool bad = part[i] < 0 || LivePing.IsSpike(part[i], usual);
                float bh = part[i] < 0 ? h : Math.Max(2, (float)(part[i] / max * h));
                using (var b = new SolidBrush(bad ? Color.FromArgb(255, 110, 110) : Color.FromArgb(150, 170, 255)))
                    g.FillRectangle(b, x0 + w - (part.Length - i) * step, top + h - bh, step - 0.5f, bh);
            }
        }
    }

    internal static class Updater
    {
        const string Repo = "https://github.com/violet-non-rendered-object/NetUnblock/releases/";

        public static Version Current
        {
            get { var v = new Version(FileVersionInfo.GetVersionInfo(Application.ExecutablePath).FileVersion); return new Version(v.Major, v.Minor, v.Build); }
        }

        static HttpWebRequest Ask(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "Z-NetUnblock"; r.ReadWriteTimeout = 20000;
            r.Timeout = 60000;   // Windows spends 21 s on a dead address before it tries the next one
            return r;
        }

        // "releases/latest" redirects to the newest version's page. (The API allows only 60 questions an hour
        // for a whole campus; this has no such limit.)
        public static Version Latest()
        {
            var r = Ask(Repo + "latest");
            r.Method = "HEAD"; r.AllowAutoRedirect = false;
            using (var resp = (HttpWebResponse)r.GetResponse())
            {
                var m = Regex.Match(resp.Headers["Location"] ?? "", @"/releases/tag/v(\d+\.\d+\.\d+)$");
                return m.Success ? new Version(m.Groups[1].Value) : null;
            }
        }

        // Downloads the setup to "to" and checks that it is complete and really is that version of NetUnblock.
        public static void Download(Version v, string to, Action<int> percent)
        {
            string digest = "";
            try
            {
                using (var resp = Ask("https://api.github.com/repos/violet-non-rendered-object/NetUnblock/releases/tags/v" + v).GetResponse())
                using (var rd = new StreamReader(resp.GetResponseStream()))
                    digest = Regex.Match(rd.ReadToEnd(), "\"digest\"\\s*:\\s*\"sha256:([0-9a-f]{64})\"").Groups[1].Value;
            }
            catch (WebException) { }   // the question limit was reached: the other checks still apply

            string url = Repo + "download/v" + v + "/NetUnblock-Setup.exe";
            WebResponse answer;
            try { answer = Ask(url).GetResponse(); }
            catch (WebException ex) { if (ex.Status != WebExceptionStatus.Timeout && ex.Status != WebExceptionStatus.ConnectFailure) throw; answer = Ask(url).GetResponse(); }
            using (var resp = answer)
            using (var s = resp.GetResponseStream())
            using (var f = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                if (resp.ResponseUri.Scheme != "https") throw new IOException("the download was not secure");
                long size = resp.ContentLength, got = 0;
                if (size <= 0 || size > 100 * 1000 * 1000) throw new IOException("unexpected file size");
                var buf = new byte[65536]; int n, shown = -1;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    f.Write(buf, 0, n); got += n;
                    int p = (int)(got * 100 / size);
                    if (p != shown) percent(shown = p);
                }
                if (got != size) throw new IOException("the download was cut off");
            }
            if (digest != "")
                using (var sha = SHA256.Create()) using (var f = File.OpenRead(to))
                    if (BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant() != digest) throw new IOException("the file does not match the one on GitHub");
            var info = FileVersionInfo.GetVersionInfo(to);
            if (info.FileVersion == null || !info.FileVersion.StartsWith(v + ".")) throw new IOException("the file is not version " + v);
        }
    }
}
