// Debug: checks every part of the bypass one by one and shows where a problem comes from.
// Debug+ runs the same checks and fixes what it can. Logs collects everything useful in one text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace NetUnblock
{
    internal partial class MainForm
    {
        class DStep { public string Id, Name, St = "wait", Detail = "", Fix = ""; }

        int debugRun;
        static readonly string[] BlockedProbe = { "discord.com", "auth.riotgames.com", "store.steampowered.com", "accounts.ea.com", "www.roblox.com", "sg-hyp-api.hoyoverse.com" };

        string LogDir { get { return Path.Combine(appDir, "logs"); } }
        string EngineLog { get { return Path.Combine(LogDir, "engine.log"); } }
        bool VerboseEngine { get { return Setting("enginelog") == "1"; } }
        // Added to the engine options while the engine log is on.
        string VerboseArgs { get { return VerboseEngine && !G ? " --debug=@\"" + EngineLog + "\"" : ""; } }

        void OnDebugMessage(string[] a)
        {
            if (a.Length < 2) return;
            switch (a[1])
            {
                case "run": RunDebug(false); break;
                case "fix": RunDebug(true); break;
                case "logs": new Thread(() => { string t = CollectLogs(); Ui(() => Page("nuDebugLogs(" + Js(t) + ")")); }) { IsBackground = true }.Start(); break;
                case "copy": new Thread(() => { string t = CollectLogs(); Ui(() => { try { Clipboard.SetText(t); } catch { } }); }) { IsBackground = true }.Start(); break;
                case "save":
                    new Thread(() =>
                    {
                        string path = null;
                        try
                        {
                            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Z-NetUnblock-logs-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".txt");
                            File.WriteAllText(path, CollectLogs(), Encoding.UTF8);
                        }
                        catch { path = null; }
                        Ui(() => Page("nuDebugSaved(" + Js(path ?? "") + ")"));
                    }) { IsBackground = true }.Start();
                    break;
                case "verbose":
                    bool on = a.Length > 2 && a[2] == "1";
                    settings["enginelog"] = on ? "1" : "0"; SaveSettings();
                    if (on) { try { Directory.CreateDirectory(LogDir); File.WriteAllText(EngineLog, ""); } catch { } }
                    Log("Engine log " + (on ? "on: " + EngineLog : "off") + ".");
                    RestartEngine();
                    Page("nuDebugVerbose(" + (on ? "true" : "false") + ")");
                    break;
            }
        }

        // Applies new engine options: the service is recreated, a manual engine restarted.
        void RestartEngine()
        {
            if (ServiceExists()) { SetAutostart(false); SetAutostart(true); }
            else if (proc != null && !proc.HasExited) { StopManual(); StartManual(); }
        }

        void PushDebug(List<DStep> steps, bool running, bool fixing, string summary)
        {
            var sb = new StringBuilder("{\"running\":" + (running ? "true" : "false") + ",\"fixing\":" + (fixing ? "true" : "false") + ",\"summary\":" + Js(summary) + ",\"steps\":[");
            sb.Append(string.Join(",", steps.Select(s => "{\"id\":" + Js(s.Id) + ",\"name\":" + Js(s.Name) + ",\"st\":" + Js(s.St) + ",\"detail\":" + Js(s.Detail) + ",\"fix\":" + Js(s.Fix) + "}")));
            sb.Append("]}");
            string json = sb.ToString();
            Ui(() => Page("nuDebug(" + json + ")"));
        }

        void RunDebug(bool fix)
        {
            int run = ++debugRun;
            var steps = new List<DStep>();
            Action<string, string> add = (id, name) => steps.Add(new DStep { Id = id, Name = name });
            add("admin", "Administrator rights"); add("files", "Engine files"); add("conflict", "Other bypass apps");
            add("driver", "Packet driver"); add("engine", "Bypass engine running"); add("dns", "Local DNS fix");
            add("adapter", "Wi-Fi DNS setting"); add("upstream", "Outside DNS servers"); add("internet", "Internet connection");
            add("blocked", "Blocked sites get through"); add("rescue", "Connection rescue"); add("proxy", "Proxy or VPN");
            Log(fix ? "Debug+: checking and fixing..." : "Debug: checking...");
            new Thread(() =>
            {
                int fixedN = 0;
                foreach (var s in steps)
                {
                    if (run != debugRun) return;
                    s.St = "run";
                    PushDebug(steps, true, fix, "Checking " + s.Name.ToLower() + "...");
                    try { Check(s, fix, ref fixedN); }
                    catch (Exception ex) { s.St = "warn"; s.Detail = "Could not check: " + ex.Message; }
                    Log("Debug: " + s.Name + " - " + s.St + (s.Detail != "" ? " (" + s.Detail + ")" : ""));
                }
                int fails = steps.Count(x => x.St == "fail"), warns = steps.Count(x => x.St == "warn");
                string sum = fails == 0 && warns == 0 ? (fixedN > 0 ? "Fixed " + fixedN + " problem" + (fixedN > 1 ? "s" : "") + ". Everything works now." : "Everything works.")
                           : (fixedN > 0 ? "Fixed " + fixedN + ". " : "") + (fails > 0 ? fails + " problem" + (fails > 1 ? "s" : "") + " left" : "") + (fails > 0 && warns > 0 ? ", " : "") + (warns > 0 ? warns + " warning" + (warns > 1 ? "s" : "") : "") +
                             (fix ? ". See the steps for what to do." : ". Press Debug+ to fix what can be fixed.");
                Log("Debug: " + sum);
                PushDebug(steps, false, fix, sum);
            }) { IsBackground = true, Name = "Debug" }.Start();
        }

        T OnUi<T>(Func<T> f) { T r = default(T); try { Invoke(new Action(() => r = f())); } catch { } return r; }
        void OnUiDo(Action f) { try { Invoke(f); } catch { } }

        void Check(DStep s, bool fix, ref int fixedN)
        {
            string bin = Path.Combine(appDir, "bin");
            switch (s.Id)
            {
                case "admin":
                    if (IsAdmin) { s.St = "ok"; s.Detail = "running as administrator"; }
                    else { s.St = "fail"; s.Detail = "not running as administrator"; s.Fix = "Close the app and open it again (it asks for administrator rights)."; }
                    break;

                case "files":
                    var need = G ? new[] { @"g\nu-engine.exe", @"g\WinDivert.dll", @"g\WinDivert64.sys" } : new[] { "zu-engine.exe", "WinDivert.dll", "WinDivert64.sys", "cygwin1.dll", @"lua\zapret-lib.lua", @"lua\zapret-antidpi.lua",
                                       "tls_clienthello_www_google_com.bin", "quic_initial_www_google_com_2.bin", "ACTIVE_DISCORD_UDP.bin" };
                    var missing = need.Where(f => !File.Exists(Path.Combine(bin, f))).ToArray();
                    if (missing.Length == 0) { s.St = "ok"; s.Detail = "all " + need.Length + " files present"; }
                    else { s.St = "fail"; s.Detail = "missing: " + string.Join(", ", missing.Select(Path.GetFileName)); s.Fix = "Your antivirus may have removed them. Reinstall the app, then allow its folder in the antivirus."; }
                    break;

                case "conflict":
                    var names = new[] { "nu-engine", "zu-engine", "goodbyedpi", "winws", "winws2", "NetUnblock" }.Where(n => n != EngineName).ToArray();
                    var found = names.SelectMany(n => Process.GetProcessesByName(n)).ToList();
                    bool nuSvc = false;
                    try { using (var sc = new ServiceController("NetUnblock")) nuSvc = sc.Status == ServiceControllerStatus.Running; } catch { }
                    if (found.Count == 0 && !nuSvc) { s.St = "ok"; s.Detail = "none running"; break; }
                    s.Detail = "running: " + string.Join(", ", found.Select(p => p.ProcessName).Distinct()) + (nuSvc ? " (NetUnblock service)" : "");
                    if (fix)
                    {
                        OnUiDo(TakeOverFromNetUnblock);
                        foreach (var p in names.SelectMany(n => Process.GetProcessesByName(n))) try { p.Kill(); p.WaitForExit(3000); } catch { }
                        s.St = "fixed"; s.Detail = "stopped " + s.Detail.Substring(9); fixedN++;
                    }
                    else { s.St = "fail"; s.Fix = "Two bypass tools fight over the same packets. Debug+ stops the others."; }
                    break;

                case "driver":
                    string drv = RunOut(Path.Combine(sysDir, "sc.exe"), "query WinDivert");
                    bool drvRun = drv.Contains("RUNNING"), drvStuck = drv.Contains("STOP_PENDING");
                    bool engineOn = OnUi(() => IsRunning());
                    if (drvRun || (!engineOn && !drvStuck)) { s.St = "ok"; s.Detail = drvRun ? "loaded" : "not loaded (the bypass is off)"; }
                    else if (drvStuck || engineOn)
                    {
                        s.Detail = drvStuck ? "stuck while stopping" : "not loaded although the engine runs";
                        if (fix)
                        {
                            OnUiDo(StopAll);
                            Run(Path.Combine(sysDir, "sc.exe"), "stop WinDivert"); Thread.Sleep(1500);
                            OnUiDo(() => { if (ServiceExists()) Sc("start " + ServiceName); else StartManual(); PushState(); });
                            Thread.Sleep(2500);
                            drvRun = RunOut(Path.Combine(sysDir, "sc.exe"), "query WinDivert").Contains("RUNNING");
                            s.St = drvRun ? "fixed" : "fail"; s.Detail = drvRun ? "reloaded" : s.Detail; if (drvRun) fixedN++;
                            if (!drvRun) s.Fix = "Restart the PC. If it still fails, Windows Memory integrity or an antivirus may block the driver.";
                        }
                        else { s.St = "fail"; s.Fix = "Debug+ reloads the driver."; }
                    }
                    break;

                case "engine":
                    if (OnUi(() => IsRunning())) { s.St = "ok"; s.Detail = OnUi(() => Current.Name); break; }
                    string err = EngineTrial();
                    s.Detail = "not running" + (err != "" ? ": " + err : "");
                    bool custom = OnUi(() => Current.Args == "@custom");
                    if (fix)
                    {
                        if (custom && err != "") { OnUiDo(() => UseMode(0)); s.Detail += " (custom options rejected, switched to Mode 1)"; }
                        else OnUiDo(() => { if (ServiceExists()) Sc("start " + ServiceName); else StartManual(); PushState(); });
                        Thread.Sleep(2500);
                        bool ok = OnUi(() => IsRunning());
                        s.St = ok ? "fixed" : "fail"; if (ok) { fixedN++; s.Detail = "started: " + OnUi(() => Current.Name); }
                        else s.Fix = EngineAdvice(err);
                    }
                    else { s.St = "fail"; s.Fix = custom && err != "" ? "Mode 5 options in custom.txt are wrong. Debug+ switches to Mode 1." : EngineAdvice(err); }
                    break;

                case "dns":
                    bool dnsOk = DnsWorks(new IPEndPoint(IPAddress.Loopback, 53));
                    if (dnsOk) { s.St = "ok"; s.Detail = "answering on 127.0.0.1"; break; }
                    s.Detail = "no answer on 127.0.0.1:53";
                    if (fix && IsAdmin) { OnUiDo(EnableDiscordDns); Thread.Sleep(800); dnsOk = DnsWorks(new IPEndPoint(IPAddress.Loopback, 53)); s.St = dnsOk ? "fixed" : "fail"; if (dnsOk) { fixedN++; s.Detail = "restarted"; } else s.Fix = "Another program may use port 53. Restart the PC."; }
                    else { s.St = "fail"; s.Fix = "Debug+ restarts the DNS fix."; }
                    break;

                case "adapter":
                    var ad = ActiveAdapters();
                    if (ad.Length == 0) { s.St = "warn"; s.Detail = "no active network adapter"; break; }
                    var notOurs = ad.Where(n => !n.GetIPProperties().DnsAddresses.Any(x => IPAddress.IsLoopback(x))).Select(n => n.Name).ToArray();
                    if (notOurs.Length == 0) { s.St = "ok"; s.Detail = string.Join(", ", ad.Select(n => n.Name)) + " use the DNS fix"; break; }
                    s.Detail = string.Join(", ", notOurs) + " not using the DNS fix";
                    if (fix && IsAdmin) { OnUiDo(EnableDiscordDns); Thread.Sleep(1500); bool ok = !ActiveAdapters().Any(n => !n.GetIPProperties().DnsAddresses.Any(x => IPAddress.IsLoopback(x))); s.St = ok ? "fixed" : "warn"; if (ok) { fixedN++; s.Detail = "pointed at the DNS fix"; } }
                    else { s.St = "warn"; s.Fix = "Debug+ points the adapter at the DNS fix (needed when the network's DNS server is dead)."; }
                    break;

                case "upstream":
                    var ups = new[] { "8.8.8.8", "1.1.1.1" };
                    var udpOk = ups.Where(u => DnsWorks(new IPEndPoint(IPAddress.Parse(u), 53))).ToArray();
                    if (udpOk.Length > 0) { s.St = "ok"; s.Detail = "answer: " + string.Join(", ", udpOk); }
                    else { s.St = "warn"; s.Detail = "outside DNS blocked over UDP; the DNS fix falls back to TCP"; }
                    break;

                case "internet":
                    if (TcpOk("1.1.1.1", 443, 3000) || TcpOk("8.8.8.8", 443, 3000)) { s.St = "ok"; s.Detail = "connected"; }
                    else { s.St = "fail"; s.Detail = "no connection to the internet"; s.Fix = "Check Wi-Fi or the network login page. Nothing the app can fix."; }
                    break;

                case "blocked":
                    var res = Probe();
                    int okN = res.Count(r => r.Value == SiteCheck.Ok);
                    string bad = string.Join(", ", res.Where(r => r.Value != SiteCheck.Ok).Select(r => r.Key + " " + (r.Value == SiteCheck.Blocked ? "reset" : "no answer")));
                    if (okN == res.Count) { s.St = "ok"; s.Detail = "all " + res.Count + " test sites open"; break; }
                    bool on = OnUi(() => IsRunning());
                    s.Detail = okN + " of " + res.Count + " open; " + bad;
                    bool resets = res.Any(r => r.Value == SiteCheck.Blocked);
                    if (!on) { s.St = "fail"; s.Fix = "The bypass is off. Switch it on."; if (fix) { OnUiDo(() => { StartManual(); PushState(); }); Thread.Sleep(2500); res = Probe(); okN = res.Count(r => r.Value == SiteCheck.Ok); if (okN == res.Count) { s.St = "fixed"; s.Detail = "switched on: all open"; fixedN++; } } break; }
                    if (!fix) { s.St = "fail"; s.Fix = resets ? "The filter still reads the site name. Debug+ retunes the decoy distance and tries every mode." : "Servers did not answer (dropped, not reset). Debug+ checks the connection rescue and tries every mode."; break; }
                    string how = Retune(ref okN, res.Count);
                    s.St = okN == res.Count ? "fixed" : okN > 0 ? "warn" : "fail"; s.Detail = how;
                    if (s.St == "fixed") fixedN++; else s.Fix = "Some sites stay blocked on this network. Try Mode 5 · Custom or the G build from the menu.";
                    break;

                case "rescue":
                    if (!OnUi(() => IsRunning())) { s.St = "ok"; s.Detail = "off while the bypass is off"; break; }
                    bool rOn = rescue != null && rescue.Running;
                    if (rOn) { s.St = "ok"; s.Detail = "retrying dropped connections"; break; }
                    if (fix && IsAdmin) { OnUiDo(() => UpdateRescue(true)); rOn = rescue != null && rescue.Running; s.St = rOn ? "fixed" : "warn"; if (rOn) { fixedN++; s.Detail = "started"; } }
                    else { s.St = "warn"; s.Detail = "not running"; s.Fix = "Debug+ starts it (needs administrator rights)."; }
                    break;

                case "proxy":
                    var notes = new List<string>();
                    try
                    {
                        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                            if (k != null && Convert.ToInt32(k.GetValue("ProxyEnable", 0)) == 1) notes.Add("system proxy " + k.GetValue("ProxyServer"));
                    }
                    catch { }
                    foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up))
                    {
                        string d = (n.Description + " " + n.Name).ToLower();
                        if (n.NetworkInterfaceType == NetworkInterfaceType.Ppp || new[] { "vpn", "tap-", "wireguard", "wintun", "openvpn", "warp", "tailscale", "zerotier" }.Any(d.Contains)) notes.Add("VPN adapter " + n.Name);
                    }
                    if (notes.Count == 0) { s.St = "ok"; s.Detail = "none"; }
                    else { s.St = "warn"; s.Detail = string.Join("; ", notes); s.Fix = "A proxy or VPN can bypass or break the app. Turn it off if sites fail."; }
                    break;
            }
        }

        // Tries the decoy distance first (the usual cause), then every mode. Ends on the best one.
        string Retune(ref int okN, int total)
        {
            int startMode = OnUi(() => modeBox.SelectedIndex), bestMode = startMode, bestHops = DecoyHops, best = okN;
            if (OnUi(() => Current.Args != "@custom") && (!G || OnUi(() => Current.Args.Contains("--set-ttl"))))
                foreach (int h in new[] { 5, 6, 7, 8, 4 })
                {
                    if (h == DecoyHops) continue;
                    OnUiDo(() => ApplyHops(h)); Thread.Sleep(1800);
                    int n = Probe().Count(r => r.Value == SiteCheck.Ok);
                    Log("Debug+: decoy distance " + h + " opened " + n + " of " + total + ".");
                    if (n > best) { best = n; bestHops = h; }
                    if (best == total) break;
                }
            if (bestHops != DecoyHops) OnUiDo(() => ApplyHops(bestHops));
            if (best < total)
                foreach (int m in AutoOrder)
                {
                    if (m == startMode) continue;
                    OnUiDo(() => UseMode(m)); Thread.Sleep(1800);
                    int n = Probe().Count(r => r.Value == SiteCheck.Ok);
                    Log("Debug+: " + ShortName(m) + " opened " + n + " of " + total + ".");
                    if (n > best) { best = n; bestMode = m; }
                    if (best == total) break;
                }
            if (OnUi(() => modeBox.SelectedIndex) != bestMode) OnUiDo(() => UseMode(bestMode));
            okN = best;
            return "now " + best + " of " + total + " open · " + OnUi(() => ShortName(bestMode)) + ", decoy distance " + DecoyHops;
        }

        Dictionary<string, string> Probe()
        {
            var r = new Dictionary<string, string>(); var lk = new object();
            var ts = BlockedProbe.Select(h => new Thread(() => { string v = SiteCheck.Test(h, 443, true); lock (lk) r[h] = v; }) { IsBackground = true }).ToArray();
            foreach (var t in ts) t.Start(); foreach (var t in ts) t.Join();
            return r;
        }

        // Runs the engine by hand for a few seconds to catch why it refuses to start.
        string EngineTrial()
        {
            if (!File.Exists(GdpiExe) || !IsAdmin) return "";
            string args = OnUi(() => EngineArgs);
            try
            {
                var psi = new ProcessStartInfo(GdpiExe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(GdpiExe) };
                using (var p = Process.Start(psi))
                {
                    var outText = new StringBuilder(); object lk = new object();
                    p.OutputDataReceived += (o, e) => { if (e.Data != null) lock (lk) outText.AppendLine(e.Data); };
                    p.ErrorDataReceived += (o, e) => { if (e.Data != null) lock (lk) outText.AppendLine(e.Data); };
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    bool exited = p.WaitForExit(4000);
                    if (!exited) { try { p.Kill(); } catch { } return ""; }   // it runs fine by hand: the service is the problem
                    string t; lock (lk) t = outText.ToString();
                    var line = t.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.Length > 0 && (x.ToLower().Contains("error") || x.ToLower().Contains("invalid") || x.ToLower().Contains("unknown") || x.ToLower().Contains("fail"))) ?? t.Trim().Split('\n').LastOrDefault() ?? "";
                    return (line.Length > 160 ? line.Substring(0, 160) : line) + " (exit " + p.ExitCode + ")";
                }
            }
            catch (Exception ex) { return ex.Message; }
        }

        static string EngineAdvice(string err)
        {
            string e = (err ?? "").ToLower();
            if (e.Contains("577") || e.Contains("1275")) return "Windows blocked the packet driver. Turn off Memory integrity (Core isolation) or allow the driver in your antivirus, then restart.";
            if (e.Contains("error 5") || e.Contains("access")) return "Access denied. Run the app as administrator.";
            if (e.Contains("error 2") || e.Contains("cannot find") || e.Contains("not found")) return "Engine files are missing. Reinstall the app.";
            return "Debug+ restarts the engine. If it keeps stopping, save the logs (Logs) and send them.";
        }

        static bool TcpOk(string ip, int port, int ms)
        {
            using (var c = new TcpClient())
                try { var ar = c.BeginConnect(ip, port, null, null); return ar.AsyncWaitHandle.WaitOne(ms) && c.Connected; } catch { return false; }
        }

        // A DNS question for www.google.com (A record); true if an answer comes back.
        static bool DnsWorks(IPEndPoint server)
        {
            var q = new List<byte> { 0x4e, 0x55, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (var part in "www.google.com".Split('.')) { q.Add((byte)part.Length); q.AddRange(Encoding.ASCII.GetBytes(part)); }
            q.AddRange(new byte[] { 0, 0, 1, 0, 1 });
            try
            {
                using (var u = new UdpClient())
                {
                    u.Client.ReceiveTimeout = 2000;
                    u.Send(q.ToArray(), q.Count, server);
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    var r = u.Receive(ref from);
                    return r.Length > 12 && r[0] == 0x4e && r[1] == 0x55 && (r[3] & 0x0f) == 0;
                }
            }
            catch { return false; }
        }

        string CollectLogs()
        {
            var sb = new StringBuilder();
            sb.AppendLine("== Z-NetUnblock " + Updater.Current + " logs, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ==");
            sb.AppendLine("Windows " + Environment.OSVersion.Version + ", admin " + IsAdmin);
            sb.AppendLine("Mode: " + OnUi(() => Current.Name) + ", decoy distance " + DecoyHops + ", running " + OnUi(() => IsRunning()) + ", rescue " + (rescue != null && rescue.Running));
            sb.AppendLine().AppendLine("== activity ==");
            lock (logLines) foreach (var l in logLines) sb.AppendLine(l);
            sb.AppendLine().AppendLine("== services ==");
            sb.AppendLine(Squeeze(RunOut(Path.Combine(sysDir, "sc.exe"), "query " + ServiceName)));
            sb.AppendLine(Squeeze(RunOut(Path.Combine(sysDir, "sc.exe"), "query WinDivert")));
            sb.AppendLine(Squeeze(RunOut(Path.Combine(sysDir, "sc.exe"), "query NetUnblock")));
            sb.AppendLine().AppendLine("== service errors (Windows event log) ==");
            sb.AppendLine(RunOut(Path.Combine(sysDir, "wevtutil.exe"), "qe System /q:\"*[System[Provider[@Name='Service Control Manager'] and (Level=1 or Level=2)]]\" /c:15 /rd:true /f:text")
                .Split(new[] { "Event[" }, StringSplitOptions.None).Where(e => e.Contains(ServiceName) || e.Contains("WinDivert")).Aggregate("", (x, y) => x + "Event[" + y.Trim() + "\n"));
            sb.AppendLine().AppendLine("== network ==");
            foreach (var n in ActiveAdapters())
            {
                var ip = n.GetIPProperties();
                sb.AppendLine(n.Name + " (" + n.Description + "): DNS " + string.Join(", ", ip.DnsAddresses.Select(a => a.ToString())) + "; gateway " + string.Join(", ", ip.GatewayAddresses.Select(g => g.Address.ToString())));
            }
            sb.AppendLine().AppendLine("== engine ==");
            if (VerboseEngine && File.Exists(EngineLog))
            {
                try
                {
                    var fi = new FileInfo(EngineLog);
                    using (var fs = new FileStream(EngineLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        long start = Math.Max(0, fs.Length - 60000); fs.Seek(start, SeekOrigin.Begin);
                        sb.AppendLine("(last " + (fs.Length - start) / 1024 + " KB of " + fi.Length / 1024 + " KB)");
                        sb.AppendLine(new StreamReader(fs).ReadToEnd());
                    }
                    if (fi.Length > 20 * 1024 * 1024) File.WriteAllText(EngineLog, "");   // keep the file small
                }
                catch (Exception ex) { sb.AppendLine("could not read: " + ex.Message); }
            }
            else
            {
                string err = OnUi(() => IsRunning()) ? "" : EngineTrial();
                sb.AppendLine(err != "" ? "start attempt: " + err : "Engine log is off. Turn it on in Debug > Logs for the engine's own messages.");
            }
            return sb.ToString();
        }

        static string Squeeze(string s) { return string.Join("\n", s.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Trim().Length > 0)); }

        // Shown in the themes as Sites / Games / Ping after a test.
        static readonly string[] GameProbe = { "store.steampowered.com", "auth.riotgames.com", "accounts.ea.com", "store.epicgames.com", "account.battle.net",
                                               "www.roblox.com", "sg-hyp-api.hoyoverse.com", "public-ubiservices.ubi.com", "login.live.com", "www.minecraft.net" };
        void PushStats(int sitesOk, int sitesTotal)
        {
            new Thread(() =>
            {
                int ok = 0; var ts = GameProbe.Select(h => new Thread(() => { if (SiteCheck.Test(h, 443, true) == SiteCheck.Ok) Interlocked.Increment(ref ok); }) { IsBackground = true }).ToArray();
                foreach (var t in ts) t.Start(); foreach (var t in ts) t.Join();
                long ping = -1;
                try { using (var p = new Ping()) { var r = p.Send("1.1.1.1", 2000); if (r.Status == IPStatus.Success) ping = r.RoundtripTime; } } catch { }
                string json = "{\"sites\":[" + sitesOk + "," + sitesTotal + "],\"games\":[" + ok + "," + GameProbe.Length + "],\"ping\":" + (ping < 0 ? "null" : ping.ToString()) + "}";
                Ui(() => Page("nuStats(" + json + ")"));
            }) { IsBackground = true }.Start();
        }
    }
}
