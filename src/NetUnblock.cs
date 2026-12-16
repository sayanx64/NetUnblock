// Z-NetUnblock - one-click DPI bypass for Windows.
// Build: build.cmd (uses the C# compiler that ships with Windows / .NET Framework 4.x)
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Z-NetUnblock")]
[assembly: System.Reflection.AssemblyProduct("Z-NetUnblock")]
[assembly: System.Reflection.AssemblyCompany("Z-NetUnblock")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) Z-NetUnblock contributors, MIT License")]
[assembly: System.Reflection.AssemblyDescription("One-click DPI bypass for Windows")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.0.0.0")]

namespace NetUnblock
{
    internal class Mode
    {
        public string Name;
        public string Args;
        public Mode(string name, string args) { Name = name; Args = args; }

        public override string ToString() { return Name; }
    }

    internal partial class MainForm : Form
    {
        const string ServiceName = "ZNetUnblock";
        const string HostsBegin = "# Z-NetUnblock-Discord BEGIN";
        const string HostsEnd = "# Z-NetUnblock-Discord END";
        const string DiscordIp = "104.16.0.1";
        static readonly string[] DiscordHosts = {
            "discord.com", "discordapp.com", "gateway.discord.gg", "discord.gg",
            "cdn.discordapp.com", "media.discordapp.net", "images-ext-1.discordapp.net",
            "images-ext-2.discordapp.net", "updates.discord.com", "dl.discordapp.net",
            "status.discord.com", "latency.discord.media"
        };

        // {B} is the engine folder. Decoys use ip_ttl=4: they expire before the server, after the filter has read them.
        const string Head = "--wf-tcp-out=1-65535 --wf-udp-out=443,3478-3481,19294-19344,50000-50100 --lua-init=@\"{B}lua\\zapret-lib.lua\" --lua-init=@\"{B}lua\\zapret-antidpi.lua\" --blob=tls_google:@\"{B}tls_clienthello_www_google_com.bin\" --blob=tls_google2:@\"{B}tls_clienthello_www_google_com_2.bin\" --blob=quic_google2:@\"{B}quic_initial_www_google_com_2.bin\" --blob=quic_google3:@\"{B}quic_initial_www_google_com_3.bin\" --blob=ACTIVE_DISCORD:@\"{B}ACTIVE_DISCORD_UDP.bin\" --name=quic --filter-udp=443 --payload=quic_initial --lua-desync=fake:blob=quic_google2:repeats=4:ip_ttl=4 --lua-desync=fake:blob=quic_google3:repeats=2:ip_ttl=4 --new --name=voice --filter-udp=3478-3481,19294-19344,50000-50100 --out-range=-n3 --payload=all --lua-desync=fake:blob=ACTIVE_DISCORD:repeats=6:ip_ttl=4:payload=all --new --name=tcp --filter-tcp=1-65535 ";
        public const string MaxDesync = "--lua-desync=fake:blob=tls_google:ip_ttl=4:repeats=2:tls_mod=rnd,dupsid:payload=tls_client_hello --lua-desync=fake:blob=tls_google2:ip_ttl=4:tcp_md5:repeats=2:payload=tls_client_hello --lua-desync=multidisorder:pos=1,midsld:payload=tls_client_hello,http_req";
        // Which engine this install uses: "z" (default) or "g" (classic). Read once at start; switching restarts the app.
        static readonly bool G = ReadBuild() == "g";
        static string ReadBuild()
        {
            try
            {
                string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.txt");
                if (File.Exists(f)) foreach (var l in File.ReadAllLines(f)) if (l.Trim().StartsWith("build=")) return l.Trim().Substring(6);
            }
            catch { }
            return "z";
        }
        static Mode[] Modes { get { return G ? GModes : ZModes; } }
        public const string GamePorts = " --max-payload 0 -w";
        static readonly Mode[] GModes = {
            new Mode("Mode 1 · Fragment", "-5 -e1 --native-frag --reverse-frag" + GamePorts),
            new Mode("Mode 2 · SNI split", "-9 --frag-by-sni" + GamePorts),
            new Mode("Mode 3 · Fake packets", "-9 --fake-gen=5 --fake-from-hex=160301" + GamePorts),
            new Mode("Mode 4 · Basic", "-9" + GamePorts),
            new Mode("Mode 5 · Fixed TTL (recommended)", "-5 --set-ttl 4 -e1 --native-frag --reverse-frag" + GamePorts),
        };
        static readonly Mode[] ZModes = {
            new Mode("Mode 1 · Max (recommended)", Head + MaxDesync),
            new Mode("Mode 2 · Light", Head + "--lua-desync=fake:blob=tls_google:ip_ttl=4:payload=tls_client_hello --lua-desync=multidisorder:pos=1:payload=tls_client_hello,http_req"),
            new Mode("Mode 3 · Max + SYN data", Head + "--payload=all --lua-desync=syndata:payload=empty --lua-desync=fake:blob=tls_google:ip_ttl=4:repeats=2:tls_mod=rnd,dupsid:payload=tls_client_hello --lua-desync=fake:blob=tls_google2:ip_ttl=4:tcp_md5:repeats=2:payload=tls_client_hello --lua-desync=multidisorder:pos=1,midsld:payload=tls_client_hello,http_req"),
            new Mode("Mode 4 · Hostname disguise", Head + "--lua-desync=hostfakesplit:host=www.google.com:midhost=midsld:disorder_after=-1:ip_ttl=4:tcp_md5:repeats=4:payload=tls_client_hello,http_req"),
            // Your own engine options, from custom.txt next to the app.
            new Mode("Mode 5 · Custom", "@custom"),
        };

        static int DefaultMode { get { return G ? 4 : 0; } }   // G: Mode 5, Z: Mode 1 (settings store the index)
        // Each build keeps its own mode and theme.
        static string ModeKey { get { return G ? "mode.g" : "mode"; } }
        static string ThemeKey { get { return G ? "theme.g" : "theme"; } }

        [DllImport("dnsapi.dll")] static extern uint DnsFlushResolverCache();
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string msg);
        [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilter(uint msg, uint flag);

        readonly string appDir = AppDomain.CurrentDomain.BaseDirectory;
        readonly string sysDir = Environment.SystemDirectory;
        string GdpiExe { get { return G ? Path.Combine(appDir, "bin", "g", "nu-engine.exe") : Path.Combine(appDir, "bin", "zu-engine.exe"); } }
        static string EngineName { get { return G ? "nu-engine" : "zu-engine"; } }
        string HostsPath { get { return Path.Combine(sysDir, @"drivers\etc\hosts"); } }
        string SettingsPath { get { return Path.Combine(appDir, "settings.txt"); } }

        Process proc;
        Label status, dot;
        Button toggle, testBtn;
        ComboBox modeBox;
        CheckBox autoBox, discordBox, riotBox;
        TextBox log;
        bool loading = true;
        bool exiting, trayTipShown;
        NotifyIcon tray;
        ToolStripMenuItem trayToggle;
        Icon iconOn, iconOff;

        // The window is the animated themed UI (ui\index.html in WebView2). If WebView2 is missing
        // or fails to start, the classic controls below are shown instead.
        bool webMode;
        WebUi web;
        Control[] classic;
        readonly System.Collections.Generic.List<string> logLines = new System.Collections.Generic.List<string>();
        string UiDir { get { return Path.Combine(appDir, "ui"); } }

        static readonly Color Bg = Color.FromArgb(24, 26, 31);
        static readonly Color Panel = Color.FromArgb(34, 37, 44);
        static readonly Color Fg = Color.FromArgb(230, 232, 236);
        static readonly Color Muted = Color.FromArgb(150, 156, 168);
        static readonly Color Green = Color.FromArgb(46, 204, 113);
        static readonly Color Red = Color.FromArgb(231, 76, 60);
        static readonly Color Accent = Color.FromArgb(88, 101, 242);

        public MainForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Z-NetUnblock";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(440, 512);
            BackColor = Bg; ForeColor = Fg;
            Font = new Font("Segoe UI", 10f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var title = new Label { Text = "Z-NetUnblock", Font = new Font("Segoe UI Semibold", 18f), AutoSize = true, Location = new Point(20, 14) };
            var sub = new Label { Text = "Open blocked games, apps and sites. No VPN, no lag.", ForeColor = Muted, AutoSize = true, Location = new Point(22, 50) };

            dot = new Label { Text = "●", Font = new Font("Segoe UI", 14f), AutoSize = true, Location = new Point(20, 84), ForeColor = Red };
            status = new Label { Text = "OFF", Font = new Font("Segoe UI Semibold", 12f), AutoSize = true, Location = new Point(44, 88) };

            toggle = new Button { Text = "START", Location = new Point(20, 122), Size = new Size(400, 56), FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 14f), Cursor = Cursors.Hand };
            toggle.FlatAppearance.BorderSize = 0;
            toggle.Click += delegate { if (IsRunning()) StopAll(); else StartManual(); };

            var modeLbl = new Label { Text = "Mode (Mode 1 · Max works for most things):", ForeColor = Muted, AutoSize = true, Location = new Point(20, 192) };
            modeBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(20, 214), Width = 400, BackColor = Panel, ForeColor = Fg, FlatStyle = FlatStyle.Flat };
            modeBox.Items.AddRange(Modes);
            modeBox.SelectedIndexChanged += delegate { OnModeChanged(); };

            autoBox = new CheckBox { Text = "Run automatically when Windows starts", AutoSize = true, Location = new Point(20, 252) };
            autoBox.CheckedChanged += delegate { if (!loading) SetAutostart(autoBox.Checked); };
            discordBox = new CheckBox { Text = "Discord fix (app, updates and voice calls)", AutoSize = true, Location = new Point(20, 280) };
            discordBox.CheckedChanged += delegate { if (!loading) SetDiscordFix(discordBox.Checked); };
            riotBox = new CheckBox { Text = "Valorant fix (Riot Client stuck updating / downloading)", AutoSize = true, Location = new Point(20, 306) };
            riotBox.CheckedChanged += delegate { if (!loading) SetRiotFix(riotBox.Checked); };

            testBtn = new Button { Text = "Test sites", Location = new Point(20, 338), Size = new Size(120, 32), FlatStyle = FlatStyle.Flat, BackColor = Panel, ForeColor = Fg, Cursor = Cursors.Hand };
            testBtn.FlatAppearance.BorderColor = Color.FromArgb(60, 64, 74);
            testBtn.Click += delegate { RunTests(); };
            var guideBtn = new Button { Text = "Read before use", Location = new Point(150, 338), Size = new Size(150, 32), FlatStyle = FlatStyle.Flat, BackColor = Panel, ForeColor = Fg, Cursor = Cursors.Hand };
            guideBtn.FlatAppearance.BorderColor = Color.FromArgb(60, 64, 74);
            guideBtn.Click += delegate { ShowGuide(); };

            log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(20, 378), Size = new Size(400, 76), BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 9f) };

            var donate = new Button { Text = "☕  Buy me a coffee", Location = new Point(20, 466), Size = new Size(190, 34), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 221, 0), ForeColor = Color.FromArgb(24, 26, 31), Font = new Font("Segoe UI Semibold", 10f), Cursor = Cursors.Hand };
            donate.FlatAppearance.BorderSize = 0;
            donate.Click += delegate { using (var d = new DonateForm()) d.ShowDialog(this); };
            var gh = new LinkLabel { Text = "GitHub", AutoSize = true, Location = new Point(370, 474), LinkColor = Muted, ActiveLinkColor = Fg };
            gh.LinkClicked += delegate { Util.OpenUrl(Donate.Get("github")); };

            classic = new Control[] { title, sub, dot, status, toggle, modeLbl, modeBox, autoBox, discordBox, riotBox, testBtn, guideBtn, log, donate, gh };
            try { webMode = File.Exists(G ? Path.Combine(UiDir, "index.html") : Path.Combine(UiDir, "z", "zt-1-neon-rain.html")) && WebUi.Available(UiDir); } catch { webMode = false; }
            if (webMode)
            {
                FormBorderStyle = FormBorderStyle.None;
                ClientSize = G ? new Size(370, 580) : new Size(380, 560);
                BackColor = Color.FromArgb(5, 3, 7);
                Load += delegate { StartWeb(); };
                Resize += delegate { WebActive(); };
                VisibleChanged += delegate { WebActive(); };
            }
            else Controls.AddRange(classic);
            ResumeLayout(false);
            PerformLayout();

            SetupTray();
            LoadState();
            FormClosing += OnClosing;
        }

        void Log(string s)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), s); return; }
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + s;
            log.AppendText(line + Environment.NewLine);
            logLines.Add(line);
            if (logLines.Count > 300) logLines.RemoveAt(0);
            if (web != null) web.Run("nuLog(" + Js(line) + ")");
        }

        // ---------- themed window (WebView2) ----------
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                if (webMode) { cp.Style |= 0x00020000 | 0x00080000; cp.ClassStyle |= 0x00020000; }   // minimize box + system menu (taskbar click), drop shadow
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (webMode) { int round = 2; try { DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { } }   // Windows 11 rounded corners
        }

        void StartWeb()
        {
            if (web != null) return;
            WebUi.Page = G ? "index.html" : ZThemePage(Setting(ThemeKey));
            web = new WebUi(this, UiDir, OnWebMessage, delegate (string err) { BeginInvoke(new Action<string>(UseClassic), err); });
        }

        void UseClassic(string err)
        {
            if (!webMode) return;
            webMode = false;
            try { if (web != null) web.Dispose(); } catch { }
            web = null;
            float f = DeviceDpi / 96f;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            BackColor = Bg;
            ClientSize = new Size((int)(440 * f), (int)(512 * f));
            foreach (var c in classic) c.Scale(new SizeF(f, f));
            Controls.AddRange(classic);
            Log("Themed window unavailable (" + err + "); using the classic window.");
        }

        // Minimized or in the tray: the page is hidden and suspended, so the animation uses no CPU.
        void WebActive()
        {
            if (web != null) web.SetActive(Visible && WindowState != FormWindowState.Minimized);
        }

        static string Js(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '\\' || c == '"') sb.Append('\\').Append(c);
                else if (c < 32 || c == '\u2028' || c == '\u2029') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        void PushState()
        {
            if (web == null) return;
            string theme = Setting(ThemeKey); if (theme == "") theme = G ? "ember" : "magnet";
            string json = "{\"on\":" + (IsRunning() ? "true" : "false") +
                ",\"mode\":" + (modeBox.SelectedIndex + 1) +
                ",\"auto\":" + (autoBox.Checked ? "true" : "false") +
                ",\"discord\":" + (discordBox.Checked ? "true" : "false") +
                ",\"riot\":" + (riotBox.Checked ? "true" : "false") +
                ",\"ver\":" + Js(Updater.Current.ToString()) +
                ",\"theme\":" + Js(theme) +
                ",\"anim\":" + (Setting("anim") == "0" ? "false" : "true") + ",\"build\":" + Js(G ? "g" : "z") + ",\"news\":" + (ShowNews ? "true" : "false") + "}";
            web.Run("nuState(" + json + ")");
        }

        void OnWebMessage(string m)
        {
            if (m == null) return;
            var a = m.Split(':');
            switch (a[0])
            {
                case "ready":
                    foreach (var l in logLines) web.Run("nuLog(" + Js(l) + ")");
                    web.Run("nuGames([" + string.Join(",", Games.Names.Select(Js)) + "])");
                    PushState(); PushUpdate(""); Page("nuDebugVerbose(" + (VerboseEngine ? "true" : "false") + ")"); break;
                case "toggle":
                    CancelAuto();
                    if (IsRunning()) StopAll();
                    else if (Setting(ModeKey) == "") RunAuto(true);   // first time on this PC: find the right mode for this network
                    else StartManual();
                    PushState(); break;
                case "opt":
                    if (a.Length == 3)
                    {
                        bool v = a[2] == "1";
                        if (a[1] == "auto") autoBox.Checked = v;
                        else if (a[1] == "discord") discordBox.Checked = v;
                        else if (a[1] == "riot") riotBox.Checked = v;
                    }
                    PushState(); break;
                case "mode":
                    CancelAuto();
                    int n;
                    if (a.Length == 2 && int.TryParse(a[1], out n) && n >= 1 && n <= Modes.Length) modeBox.SelectedIndex = n - 1;
                    PushState(); break;
                case "theme":
                    if (a.Length == 2)
                    {
                        settings[ThemeKey] = a[1]; SaveSettings();
                        if (!G) { string page = ZThemePage(a[1]); if (web != null && page != WebUi.Page) web.Go(page); }
                    }
                    break;
                case "debug": OnDebugMessage(a); break;
                case "news": settings["news"] = Updater.Current.ToString(); SaveSettings(); break;
                case "build": if (a.Length == 2 && (a[1] == "g" || a[1] == "z") && (a[1] == "g") != G) SwitchBuild(a[1]); break;
                case "anim":
                    if (a.Length == 2) { settings["anim"] = a[1] == "0" ? "0" : "1"; SaveSettings(); }
                    PushState(); break;
                case "test": RunTests(); break;
                case "net": if (a.Length == 2) RunNetTest(a[1]); break;
                case "auto": if (autoRun != 0) CancelAuto(); else RunAuto(false); break;
                case "regions": RunRegions(); break;
                case "game":
                    int gi;
                    if (a.Length == 2 && int.TryParse(a[1], out gi) && gi >= 0 && gi < Games.Names.Length) RunGame(gi);
                    break;
                case "live": liveShown = a.Length == 2 && a[1] == "1"; UpdateLive(); break;
                case "overlay": SetOverlay(a.Length == 2 && a[1] == "1"); break;
                case "update": RunUpdate(); break;
                case "report": CopyReport(); break;
                case "guide": ShowGuide(); break;
                case "support": using (var d = new DonateForm()) d.ShowDialog(this); break;
                case "drag": ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); break;
                case "min": WindowState = FormWindowState.Minimized; break;
                case "close": HideToTray(); break;
            }
        }

        // ---------- state ----------
        readonly System.Collections.Generic.Dictionary<string, string> settings = new System.Collections.Generic.Dictionary<string, string>();

        // "Update info" opens by itself once after an update (not on a fresh install).
        bool hadSettings;
        bool ShowNews { get { return hadSettings && Setting("news") != Updater.Current.ToString(); } }

        void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                hadSettings = true;
                foreach (var raw in File.ReadAllLines(SettingsPath))
                {
                    var line = raw.Trim();
                    int i = line.IndexOf('=');
                    if (i > 0) settings[line.Substring(0, i)] = line.Substring(i + 1);
                    else if (line.Length > 0) settings["mode"] = line;          // v1.0/1.1 format: just the mode number
                }
            }
            catch { }
        }

        void SaveSettings()
        {
            try { File.WriteAllLines(SettingsPath, settings.Select(kv => kv.Key + "=" + kv.Value).ToArray()); } catch { }
        }

        string Setting(string key) { string v; return settings.TryGetValue(key, out v) ? v : ""; }

        void LoadState()
        {
            LoadSettings();
            if (!hadSettings) { settings["news"] = Updater.Current.ToString(); SaveSettings(); }
            int idx;
            if (!int.TryParse(Setting(ModeKey), out idx) || idx < 0 || idx >= Modes.Length) idx = DefaultMode;
            modeBox.SelectedIndex = idx;
            autoBox.Checked = ServiceExists();
            bool fix = Setting("discordfix") == "1" || (Setting("discordfix") == "" && HostsHasBlock());
            discordBox.Checked = fix;
            riotBox.Checked = Setting("riotfix") == "1";
            loading = false;
            if (!File.Exists(GdpiExe)) Log("ERROR: " + GdpiExe.Substring(appDir.Length) + " not found next to the app.");
            else Log("Ready.");
            if (appDir.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0)
                Log("Tip: the app is inside OneDrive. For reliable auto-start, move the folder to e.g. C:\\Z-NetUnblock and open it from there.");
            bool admin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            if (!admin) Log("Not running as administrator: system changes are disabled.");
            else
            {
                // Setup asks for auto-start with --setup-autostart (it removes the old service first).
                if (Environment.GetCommandLineArgs().Any(a => a == "--setup-autostart") && !ServiceExists())
                {
                    loading = true; autoBox.Checked = true; loading = false;
                    SetAutostart(true);
                }
                TakeOverFromNetUnblock();
                RepairAutostart();
                if (Setting("switchon") == "1")
                {
                    settings.Remove("switchon"); SaveSettings();
                    if (!IsRunning()) StartManual();
                    Log("Now on the " + (G ? "G" : "Z") + " build.");
                }
                EnableDiscordDns();
                WatchNetwork();
            }
            try { File.Delete(Path.Combine(appDir, "Z-NetUnblock-Update.exe")); } catch { }
            WatchUpdates();
            RefreshUi();
        }

        // NetUnblock and Z-NetUnblock cannot run together (same DNS port). Turn NetUnblock off and stop it
        // starting by itself; its files stay, so it can be switched back on from its own window.
        void TakeOverFromNetUnblock()
        {
            bool any = false;
            try
            {
                if (ServiceController.GetServices().Any(x => x.ServiceName == "NetUnblock"))
                {
                    Sc("stop NetUnblock"); Sc("config NetUnblock start= demand"); any = true;
                }
                if (RunOut(Path.Combine(sysDir, "schtasks.exe"), "/Query /TN \"NetUnblock\"").Contains("NetUnblock"))
                { Run(Path.Combine(sysDir, "schtasks.exe"), "/Change /TN \"NetUnblock\" /DISABLE"); any = true; }
                foreach (var p in Process.GetProcessesByName("NetUnblock").Concat(Process.GetProcessesByName("nu-engine")))
                    try { p.Kill(); p.WaitForExit(3000); any = true; } catch { }
            }
            catch { }
            if (any) { Thread.Sleep(500); Log("NetUnblock was turned off: the two cannot run at the same time."); }
        }

        // The Z build's window: one page per theme in ui\z\.
        static readonly string[][] ZThemes = {
            new[] { "neon", "zt-1-neon-rain.html" }, new[] { "packet", "zt-2-packet-run.html" }, new[] { "bloom", "zt-3-circuit-bloom.html" },
            new[] { "orbit", "zt-4-orbit-relay.html" }, new[] { "magnet", "zt-5-magnet-type.html" }, new[] { "abyss", "zt-6-abyss-cable.html" } };
        static string ZThemePage(string id)
        {
            var t = ZThemes.FirstOrDefault(x => x[0] == id) ?? ZThemes[4];   // default: Magnet type
            return "z/" + t[1];
        }

        // Saves the other build, stops this engine and starts the app again; on start auto-start is rebuilt for the new engine.
        void SwitchBuild(string b)
        {
            Log("Switching to the " + b.ToUpper() + " build...");
            CancelAuto();
            bool wasOn = IsRunning();
            settings["build"] = b; settings["switchon"] = wasOn ? "1" : "0"; SaveSettings();
            StopAll();
            foreach (var p in Process.GetProcessesByName(EngineName)) try { p.Kill(); p.WaitForExit(2000); } catch { }
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--switched") { UseShellExecute = true }); } catch { }
            exiting = true;
            Application.Exit();
        }

        void OnModeChanged()
        {
            if (loading) return;
            settings[ModeKey] = modeBox.SelectedIndex.ToString();
            SaveSettings();
            Log("Mode: " + Current.Name);
            if (ServiceExists()) { SetAutostart(false); SetAutostart(true); }
            else if (proc != null && !proc.HasExited) { StopManual(); StartManual(); }
        }

        Mode Current { get { return (Mode)modeBox.SelectedItem; } }

        // Decoy packets must travel just far enough to reach the network's filter. How far that is depends
        // on the network (a phone hotspot adds a hop, mobile data more), so it is measured per network.
        string EngineArgs
        {
            get
            {
                string bin = Path.Combine(appDir, "bin") + "\\";
                if (G) return Current.Args.Replace("--set-ttl 4 ", "--set-ttl " + DecoyHops + " ");
                if (Current.Args == "@custom") return CustomArgs().Replace("{B}", bin) + VerboseArgs;
                return Current.Args.Replace("{B}", bin).Replace("ip_ttl=4", "ip_ttl=" + DecoyHops) + VerboseArgs;
            }
        }
        string CustomPath { get { return Path.Combine(appDir, "custom.txt"); } }
        // custom.txt: engine options, one or more per line; lines starting with # are notes.
        string CustomArgs()
        {
            if (!File.Exists(CustomPath))
                try
                {
                    File.WriteAllText(CustomPath,
                        "# Z-NetUnblock custom mode. Edit, save, then pick Mode 5 (or pick it again).\r\n" +
                        "# {B} means the engine folder. Lines starting with # are ignored.\r\n" +
                        "# Starts as a copy of Mode 1.\r\n" + Head.Replace(" --", "\r\n--") + "\r\n" + MaxDesync.Replace(" --", "\r\n--") + "\r\n");
                }
                catch { }
            try
            {
                var lines = File.ReadAllLines(CustomPath).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#"));
                string a = string.Join(" ", lines).Trim();
                if (a.Length > 0) return a;
            }
            catch { }
            return Head + MaxDesync;
        }
        int DecoyHops { get { int n; return int.TryParse(Setting("hops"), out n) && n >= 4 && n <= 12 ? n : 4; } }

        bool IsRunning()
        {
            return (proc != null && !proc.HasExited) || ServiceRunning();
        }

        // Retries connections the network drops, while NetUnblock is on (admin only).
        SynRace rescue;
        static readonly bool IsAdmin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        void UpdateRescue(bool on)
        {
            if (rescue == null) rescue = new SynRace(Log);
            if (on && !rescue.Running && IsAdmin) { if (rescue.Start(Path.Combine(appDir, "bin"))) Log("Connection rescue on."); }
            else if (!on && rescue.Running) rescue.Stop();
        }

        void RefreshUi()
        {
            bool on = IsRunning();
            try { UpdateRescue(on && !exiting); } catch (Exception ex) { Log("Connection rescue: " + ex.Message); }
            dot.ForeColor = on ? Green : Red;
            status.Text = on ? (ServiceRunning() ? "ON (background service)" : "ON") : "OFF";
            toggle.Text = on ? "STOP" : "START";
            toggle.BackColor = on ? Red : Accent;
            PushState();
            if (tray != null)
            {
                tray.Icon = on ? iconOn : iconOff;
                tray.Text = on ? "Z-NetUnblock - ON" : "Z-NetUnblock - OFF";
                trayToggle.Text = on ? "Stop" : "Start";
            }
        }

        // ---------- tray / background ----------
        void SetupTray()
        {
            Icon baseIcon = null;
            try { baseIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            if (baseIcon == null) baseIcon = SystemIcons.Application;
            iconOn = DotIcon(baseIcon, Green);
            iconOff = DotIcon(baseIcon, Red);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Open Z-NetUnblock", null, delegate { ShowFromTray(); });
            trayToggle = new ToolStripMenuItem("Start", null, delegate { if (IsRunning()) StopAll(); else StartManual(); });
            menu.Items.Add(trayToggle);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { ExitApp(); });
            menu.Items[0].Font = new Font(menu.Font, FontStyle.Bold);

            // We run as admin, so Windows drops Explorer's "TaskbarCreated" broadcast unless we allow it.
            // Without it the icon is lost when the app starts before the taskbar (login) or Explorer restarts.
            try { ChangeWindowMessageFilter(RegisterWindowMessage("TaskbarCreated"), 1 /* MSGFLT_ADD */); } catch { }

            tray = new NotifyIcon { Icon = iconOff, Text = "Z-NetUnblock", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };

            // At login the taskbar may not be ready yet: add the icon again a few times during the first minute.
            int ticks = 0;
            var retray = new System.Windows.Forms.Timer { Interval = 5000 };
            retray.Tick += delegate
            {
                ticks++;
                if (tray == null || exiting) { retray.Stop(); return; }
                if (ticks == 1 || ticks == 3 || ticks == 6 || ticks == 12) { tray.Visible = false; tray.Visible = true; }
                if (ticks >= 12) retray.Stop();
            };
            retray.Start();
        }

        static Icon DotIcon(Icon baseIcon, Color c)
        {
            var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.DrawIcon(new Icon(baseIcon, 32, 32), new Rectangle(0, 0, 32, 32));
                g.FillEllipse(Brushes.White, 17, 17, 15, 15);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, 19, 19, 11, 11);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        void ShowGuide()
        {
            using (var f = new Form { Text = "Read before use", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                       ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(520, 430), BackColor = Bg, ForeColor = Fg,
                       Font = new Font("Segoe UI", 9.5f), AutoScaleDimensions = new SizeF(96f, 96f), AutoScaleMode = AutoScaleMode.Dpi })
            {
                var t = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(16, 16), Size = new Size(488, 350),
                    BackColor = Panel, ForeColor = Fg, BorderStyle = BorderStyle.None, Text = Guide, TabStop = false };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(404, 380), Size = new Size(100, 34), FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White };
                ok.FlatAppearance.BorderSize = 0;
                f.Controls.AddRange(new Control[] { t, ok });
                f.AcceptButton = ok;
                f.ShowDialog(this);
            }
        }

        const string Guide =
            "READ THIS BEFORE USE\r\n\r\n" +
            "Which mode?\r\n" +
            "  - Mode 1 · Max (recommended): use it for everything - games, game launchers, Discord, Steam and websites.\r\n" +
            "  - Something still won't connect? Stop, pick Mode 2 · Light, start again. Still not? Try Mode 3 · Max + SYN data, then 4 · Hostname disguise.\r\n" +
            "  - Mode 5 · Custom runs your own engine options from custom.txt in the app folder.\r\n" +
            "  - \"Test sites\" quickly checks if the current mode works.\r\n" +
            "  - \"Find the best mode\" on the mode screen tests the modes and picks the one that works on your network.\r\n" +
            "  - The bars icon at the top tests your network, your ping to each region and your game.\r\n\r\n" +
            "Games\r\n" +
            "  - Works for game launchers, logins, updates and anti-cheat in most games.\r\n" +
            "  - Valorant: also tick \"Valorant fix\", then restart the Riot Client.\r\n" +
            "  - Ping or lag inside a match comes from your Wi-Fi or internet, not from Z-NetUnblock.\r\n\r\n" +
            "Discord\r\n" +
            "  - Tick \"Discord fix\", then fully quit Discord (tray icon > Quit Discord) and open it again.\r\n\r\n" +
            "Good to know\r\n" +
            "  - The X button hides Z-NetUnblock to the tray; it keeps working. Right-click the tray icon > Exit turns it off.\r\n" +
            "  - Don't Exit Z-NetUnblock during a game match, or the game will disconnect.\r\n" +
            "  - Tick \"Run automatically when Windows starts\" so it is always on.\r\n" +
            "  - To remove it: Settings > Apps > Z-NetUnblock > Uninstall.";

        void HideToTray()
        {
            if (web != null) web.SetActive(false);   // before Hide: a hidden parent does not pass this on to WebView2
            Hide();
            UpdateLive();
            if (!trayTipShown)
            {
                trayTipShown = true;
                tray.ShowBalloonTip(3000, "Z-NetUnblock is still running",
                    "It keeps working in the background. Click the tray icon to open it, or right-click > Exit to turn it off.", ToolTipIcon.Info);
            }
        }

        public void ShowFromTray()
        {
            if (!IsHandleCreated) return;
            if (InvokeRequired) { BeginInvoke(new Action(ShowFromTray)); return; }
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
            UpdateLive();
            RefreshUi();
        }

        void OnClosing(object sender, FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;   // X button: keep running in the tray
                HideToTray();
                return;
            }
            if (proc != null && !proc.HasExited) StopManual();
            // Put normal DNS back on Exit (not on Windows shutdown: the backup DNS covers that, and we re-apply at login).
            if (dns != null && e.CloseReason != CloseReason.WindowsShutDown) DisableDiscordDns();
            if (rescue != null) rescue.Stop();
            tray.Visible = false;
            tray.Dispose();
        }

        void ExitApp()
        {
            exiting = true;
            Close();
        }

        // ---------- manual run ----------
        void StartManual()
        {
            if (!File.Exists(GdpiExe)) { Log(GdpiExe.Substring(appDir.Length) + " missing."); return; }
            KillStray();
            var psi = new ProcessStartInfo(GdpiExe, EngineArgs)
            {
                WorkingDirectory = Path.GetDirectoryName(GdpiExe),
                CreateNoWindow = true, UseShellExecute = false
            };
            try
            {
                proc = Process.Start(psi);
                Thread.Sleep(800);
                if (proc.HasExited) Log("Bypass engine exited (code " + proc.ExitCode + "). Run as administrator?");
                else Log("Started: " + Current.Name);
            }
            catch (Exception ex) { Log("Start failed: " + ex.Message); }
            RefreshUi();
        }

        void StopManual()
        {
            try { if (proc != null && !proc.HasExited) { proc.Kill(); proc.WaitForExit(3000); } } catch { }
            proc = null;
        }

        void StopAll()
        {
            StopManual();
            if (ServiceRunning())
            {
                Sc("stop " + ServiceName);
                Log("Background service stopped (it will start again at next boot while auto-start is on).");
            }
            KillStray();
            Log("Stopped.");
            RefreshUi();
        }

        void KillStray()
        {
            foreach (var p in Process.GetProcessesByName("zu-engine").Concat(Process.GetProcessesByName("nu-engine")))
            {
                try { if (!ServiceRunning()) { p.Kill(); p.WaitForExit(2000); } } catch { }
            }
        }

        // ---------- service (autostart) ----------
        bool ServiceExists()
        {
            return ServiceController.GetServices().Any(s => s.ServiceName == ServiceName);
        }

        bool ServiceRunning()
        {
            try
            {
                using (var sc = new ServiceController(ServiceName))
                    return sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending;
            }
            catch { return false; }
        }

        void SetAutostart(bool on)
        {
            if (on)
            {
                StopManual(); KillStray();
                if (ServiceExists()) { Sc("stop " + ServiceName); Sc("delete " + ServiceName); Thread.Sleep(800); }
                string bin = "\\\"" + GdpiExe + "\\\" " + EngineArgs.Replace("\"", "\\\"");
                Sc("create " + ServiceName + " binPath= \"" + bin + "\" start= auto DisplayName= \"Z-NetUnblock\"");
                Sc("description " + ServiceName + " \"DPI bypass started by Z-NetUnblock\"");
                Sc("start " + ServiceName);
                // Also open the app (hidden in the tray) at login, for the Discord voice DNS.
                CreateLoginTask();
                Log("Auto-start ON (bypass runs at boot; app opens in the tray at login).");
            }
            else
            {
                Sc("stop " + ServiceName);
                Sc("delete " + ServiceName);
                Run(Path.Combine(sysDir, "schtasks.exe"), "/Delete /F /TN \"Z-NetUnblock\"");
                Log("Auto-start OFF.");
            }
            Thread.Sleep(500);
            RefreshUi();
        }

        void Sc(string args) { Run(Path.Combine(sysDir, "sc.exe"), args); }

        // schtasks /SC ONLOGON defaults to "don't start on battery, stop on battery, kill after 72 h",
        // so on a laptop the app never opened at login. Create the task from XML with sane settings.
        void CreateLoginTask()
        {
            string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">" +
                "<RegistrationInfo><Description>Opens Z-NetUnblock in the tray at login.</Description></RegistrationInfo>" +
                "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + System.Security.SecurityElement.Escape(user) + "</UserId></LogonTrigger></Triggers>" +
                "<Principals><Principal id=\"Author\"><UserId>" + System.Security.SecurityElement.Escape(user) + "</UserId>" +
                "<LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>" +
                "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>" +
                "<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
                "<StartWhenAvailable>true</StartWhenAvailable><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>" +
                "<Actions Context=\"Author\"><Exec><Command>" + System.Security.SecurityElement.Escape(Application.ExecutablePath) + "</Command>" +
                "<Arguments>--tray</Arguments></Exec></Actions></Task>";
            string tmp = Path.Combine(Path.GetTempPath(), "netunblock-task.xml");
            try
            {
                File.WriteAllText(tmp, xml, Encoding.Unicode);
                if (Run(Path.Combine(sysDir, "schtasks.exe"), "/Create /F /TN \"Z-NetUnblock\" /XML \"" + tmp + "\"") != 0)
                    Log("Could not create the login task.");
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        string RunOut(string exe, string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo(exe, args)
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                string o = p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                return p.ExitCode == 0 ? o : "";
            }
            catch { return ""; }
        }

        int Run(string exe, string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo(exe, args)
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                return p.ExitCode;
            }
            catch (Exception ex) { Log(Path.GetFileName(exe) + " failed: " + ex.Message); return -1; }
        }

        // If the app folder was moved, the service/login task still point to the old place: re-create them here.
        void RepairAutostart()
        {
            if (!ServiceExists()) return;
            string image = "";
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName))
                    image = (k == null ? "" : k.GetValue("ImagePath") as string) ?? "";
            }
            catch { }
            bool serviceOk = image.IndexOf(GdpiExe, StringComparison.OrdinalIgnoreCase) >= 0 && image.EndsWith(EngineArgs);
            string task = RunOut(Path.Combine(sysDir, "schtasks.exe"), "/Query /XML /TN \"Z-NetUnblock\"");
            bool taskOk = task.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0 &&
                          task.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            if (serviceOk && taskOk) return;
            if (serviceOk) { Log("Fixing the login task (it did not run on battery or pointed to another folder)."); CreateLoginTask(); return; }
            Log("Auto-start pointed to an old folder; fixing it for this folder.");
            SetAutostart(true);   // stops/deletes the old service, creates service + login task for this folder
        }

        // ---------- start hidden in the tray (--tray) ----------
        public bool StartHidden;
        protected override void SetVisibleCore(bool value)
        {
            if (StartHidden)
            {
                StartHidden = false;
                if (!IsHandleCreated) CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        // ---------- Discord hosts fix ----------
        bool HostsHasBlock()
        {
            try { return File.ReadAllText(HostsPath).Contains(HostsBegin); } catch { return false; }
        }

        void SetDiscordFix(bool on)
        {
            try
            {
                string text = File.Exists(HostsPath) ? File.ReadAllText(HostsPath) : "";
                text = RemoveBlock(text);
                if (on)
                {
                    var sb = new StringBuilder(text.TrimEnd('\r', '\n'));
                    sb.Append("\r\n\r\n").Append(HostsBegin).Append("\r\n");
                    foreach (var h in DiscordHosts) sb.Append(DiscordIp).Append(' ').Append(h).Append("\r\n");
                    sb.Append(HostsEnd).Append("\r\n");
                    text = sb.ToString();
                }
                File.SetAttributes(HostsPath, FileAttributes.Normal);
                File.WriteAllText(HostsPath, text, new UTF8Encoding(false));
            }
            catch (Exception ex) { Log("Hosts edit failed: " + ex.Message); }

            settings["discordfix"] = on ? "1" : "0";
            SaveSettings();
            UpdateRedirect();
            Log(on ? "Discord fix ON (text, updates and voice). Restart Discord: tray icon > Quit Discord, then reopen."
                   : "Discord fix OFF.");
        }

        void SetRiotFix(bool on)
        {
            settings["riotfix"] = on ? "1" : "0";
            SaveSettings();
            UpdateRedirect();
            Log(on ? "Valorant fix ON. Restart the Riot Client (tray icon > Exit), then open Valorant."
                   : "Valorant fix OFF.");
        }

        string[] RedirectSuffixes()
        {
            var list = new System.Collections.Generic.List<string>();
            if (discordBox.Checked) list.AddRange(DiscordDns.DiscordSuffixes);
            if (riotBox.Checked) list.AddRange(DiscordDns.RiotSuffixes);
            return list.ToArray();
        }

        // The local DNS server always runs: it also rescues lookups that the network drops.
        // The two fixes only decide which names it points elsewhere.
        void UpdateRedirect()
        {
            EnableDiscordDns();
        }

        // ---------- Discord voice: local DNS + adapter DNS switch ----------
        DiscordDns dns;

        static NetworkInterface[] ActiveAdapters()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(n =>
                n.OperationalStatus == OperationalStatus.Up &&
                n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                n.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
                n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork)).ToArray();
        }

        static string[] Ipv4Dns(NetworkInterface n)
        {
            return n.GetIPProperties().DnsAddresses
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                .Select(a => a.ToString()).ToArray();
        }

        // DNS servers this network handed out. Windows keeps them here even while the adapter points at us.
        static string[] DhcpDns(NetworkInterface n)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + n.Id))
                {
                    var v = k == null ? null : k.GetValue("DhcpNameServer") as string;
                    if (v != null) return v.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
                }
            }
            catch { }
            return new string[0];
        }

        // ---------- network changes (Wi-Fi switched, USB hotspot plugged in or out) ----------
        System.Windows.Forms.Timer netTimer;
        string netNow = "";
        int probeId;

        static string NetSignature()
        {
            return string.Join("|", ActiveAdapters().Select(n => n.Id + "=" +
                string.Join(",", n.GetIPProperties().UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => a.Address.ToString())) + ">" +
                string.Join(",", n.GetIPProperties().GatewayAddresses.Select(g => g.Address.ToString())) + ">" + string.Join(",", DhcpDns(n))).OrderBy(s => s));
        }

        void WatchNetwork()
        {
            try { netNow = NetSignature(); } catch { }
            netTimer = new System.Windows.Forms.Timer { Interval = 2000 };
            netTimer.Tick += delegate { netTimer.Stop(); NetworkChanged(); };
            NetworkChange.NetworkAddressChanged += delegate
            {
                // Several events arrive for one change: wait until it is quiet for 2 s.
                try { if (!exiting && IsHandleCreated) BeginInvoke(new Action(delegate { netTimer.Stop(); netTimer.Start(); })); } catch { }
            };
            TuneDecoys();
        }

        void NetworkChanged()
        {
            if (exiting) return;
            string now;
            try { now = NetSignature(); } catch { netTimer.Start(); return; }
            if (now == netNow) return;
            netNow = now;
            if (now == "") return;   // offline: nothing to set up until the next network appears
            Log("Network changed; setting up the new connection.");
            EnableDiscordDns();
            TuneDecoys();
        }

        void TuneDecoys()
        {
            int id = ++probeId;
            var t = new Thread(() =>
            {
                int hops = FilterProbe.Distance();
                if (hops <= 0 || exiting) return;   // no filter seen on this network: keep what works
                try { BeginInvoke(new Action(delegate { if (id == probeId) ApplyHops(hops); })); } catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void ApplyHops(int hops)
        {
            int want = Math.Max(4, Math.Min(12, hops));
            if (want == DecoyHops) return;
            string old = EngineArgs;
            settings["hops"] = want.ToString();
            SaveSettings();
            if (EngineArgs == old) return;        // Custom mode does not use it
            Log("Adjusted the decoy distance for this network.");
            if (ServiceExists())
            {
                bool was = ServiceRunning();
                if (was) { Sc("stop " + ServiceName); Thread.Sleep(500); }
                Sc("config " + ServiceName + " binPath= \"\\\"" + GdpiExe + "\\\" " + EngineArgs.Replace("\"", "\\\"") + "\"");
                if (was) Sc("start " + ServiceName);
            }
            if (proc != null && !proc.HasExited) { StopManual(); StartManual(); }
            RefreshUi();
        }

        static string StaticDns(NetworkInterface n)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + n.Id))
                {
                    var v = k == null ? null : k.GetValue("NameServer") as string;
                    return v == null ? "" : v.Replace(' ', ',').Trim(',');
                }
            }
            catch { return ""; }
        }

        void EnableDiscordDns()
        {
            // Start the server before pointing Windows at it; if it can't start, leave Windows' DNS as it was.
            if (dns == null || !dns.Running)
            {
                dns = new DiscordDns(DiscordIp, new[] { "8.8.8.8", "1.1.1.1" }, Log);
                dns.SetSuffixes(RedirectSuffixes());
                if (!dns.Start()) { dns = null; DisableDiscordDns(); return; }
            }
            var adapters = ActiveAdapters();
            var upstream = new System.Collections.Generic.List<string>();
            foreach (var n in adapters)
            {
                // The adapter may still carry the previous network's server as our backup: prefer what this network gave.
                string saved = Setting("dnsbak." + n.Id);
                var current = saved.StartsWith("static:") ? saved.Substring(7).Split(',') : DhcpDns(n);
                if (current.Length == 0 || (saved == "" && StaticDns(n).Length > 0)) current = Ipv4Dns(n);
                foreach (var d in current) if (!upstream.Contains(d)) upstream.Add(d);
                string key = "dnsbak." + n.Id;
                bool alreadyOurs = n.GetIPProperties().DnsAddresses.Any(a => IPAddress.IsLoopback(a));
                if (Setting(key) == "")
                {
                    // Already pointing at 127.0.0.1 with no saved backup (e.g. set by hand): assume router/DHCP DNS.
                    string st = StaticDns(n);
                    settings[key] = (!alreadyOurs && st.Length > 0) ? "static:" + st : "dhcp";
                }
                string backup = current.Length > 0 ? current[0] : "8.8.8.8";
                // Mobile hotspots also hand out IPv6 DNS servers, which Windows would ask instead of us.
                bool v6 = n.GetIPProperties().DnsAddresses.Any(a => a.AddressFamily == AddressFamily.InterNetworkV6 &&
                          !IPAddress.IsLoopback(a) && !a.ToString().StartsWith("fec0"));
                if (StaticDns(n) != "127.0.0.1," + backup || v6)
                    Ps("Set-DnsClientServerAddress -InterfaceIndex " + n.GetIPProperties().GetIPv4Properties().Index +
                       " -ServerAddresses 127.0.0.1," + backup + (v6 ? ",::1" : ""));
            }
            SaveSettings();
            if (!upstream.Contains("8.8.8.8")) upstream.Add("8.8.8.8");
            if (!upstream.Contains("1.1.1.1")) upstream.Add("1.1.1.1");

            dns.SetUpstreams(upstream.ToArray());
            dns.SetSuffixes(RedirectSuffixes());
            dns.ForgetAddresses();
            Log("Local DNS running (" + adapters.Length + " network adapter(s) switched).");
            dns.Changed = () => DnsFlushResolverCache();
            dns.CheckRange();
            DnsFlushResolverCache();
        }

        void DisableDiscordDns()
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                string key = "dnsbak." + n.Id;
                string bak = Setting(key);
                if (bak == "") continue;
                int idx;
                try { idx = n.GetIPProperties().GetIPv4Properties().Index; } catch { continue; }
                if (bak.StartsWith("static:"))
                    Ps("Set-DnsClientServerAddress -InterfaceIndex " + idx + " -ServerAddresses " + bak.Substring(7));
                else
                    Ps("Set-DnsClientServerAddress -InterfaceIndex " + idx + " -ResetServerAddresses");
                settings.Remove(key);
            }
            // Adapters that are unplugged right now (USB hotspot): put their DNS back in the registry,
            // or they would come back pointing at us.
            foreach (var key in settings.Keys.Where(k => k.StartsWith("dnsbak.")).ToArray())
            {
                try
                {
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + key.Substring(7), true))
                        if (k != null) k.SetValue("NameServer", settings[key].StartsWith("static:") ? settings[key].Substring(7) : "");
                    using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\" + key.Substring(7), true))
                        if (k != null && (k.GetValue("NameServer") as string) == "::1") k.SetValue("NameServer", "");
                }
                catch { }
                settings.Remove(key);
            }
            SaveSettings();
            if (dns != null) { dns.Stop(); dns = null; }
            DnsFlushResolverCache();
            Log("Network DNS restored to normal.");
        }

        void Ps(string command)
        {
            try
            {
                var exe = Path.Combine(sysDir, @"WindowsPowerShell\v1.0\powershell.exe");
                var p = Process.Start(new ProcessStartInfo(exe, "-NoProfile -NonInteractive -Command \"" + command + "\"")
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true });
                string err = p.StandardError.ReadToEnd();
                p.WaitForExit(15000);
                if (err.Trim().Length > 0) Log("DNS change error: " + err.Trim().Split('\n')[0]);
            }
            catch (Exception ex) { Log("PowerShell failed: " + ex.Message); }
        }

        static string RemoveBlock(string text)
        {
            int a = text.IndexOf(HostsBegin, StringComparison.Ordinal);
            if (a < 0) return text;
            int b = text.IndexOf(HostsEnd, a, StringComparison.Ordinal);
            b = b < 0 ? text.Length : b + HostsEnd.Length;
            return (text.Substring(0, a).TrimEnd('\r', '\n') + "\r\n" + text.Substring(b).TrimStart('\r', '\n'));
        }

        // ---------- tests ----------
        void Ui(Action a) { try { if (!exiting) BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Page(string js) { if (web != null) web.Run(js); }
        static string Num(double v) { return v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); }

        // ---------- Auto mode ----------
        // Tries the modes in this order on sites networks often block, and stops at the first that opens them all (one may be down on its own).
        static readonly int[] AutoOrder = { 0, 1, 2, 3 };
        static readonly string[] AutoSites = { "store.steampowered.com", "sg-hyp-api.hoyoverse.com", "auth.riotgames.com", "accounts.ea.com", "store.epicgames.com",
                                               "www.roblox.com", "steamcommunity.com", "www.twitch.tv", "account.battle.net", "public-ubiservices.ubi.com" };
        int autoRun, autoCount;   // autoRun: number of the run in progress, 0 = none

        void PushAuto(bool running, string text) { Page("nuAuto({\"running\":" + (running ? "true" : "false") + ",\"text\":" + Js(text) + "})"); }

        void CancelAuto()
        {
            if (autoRun == 0) return;
            autoRun = 0;
            Log("Auto mode: stopped.");
            PushAuto(false, "Stopped");
        }

        static string ShortName(int mode) { return Modes[mode].Name.Replace(" (recommended)", ""); }

        // UI thread: switch to a mode and make sure the engine runs with it
        void UseMode(int mode)
        {
            if (modeBox.SelectedIndex != mode) modeBox.SelectedIndex = mode;   // restarts a running engine
            else if (Setting(ModeKey) == "") { settings[ModeKey] = mode.ToString(); SaveSettings(); }
            if (!IsRunning()) StartManual();
            PushState();
        }

        void RunAuto(bool first)
        {
            int run = autoRun = ++autoCount, before = modeBox.SelectedIndex;
            Log("Auto mode: testing the modes...");
            if (first) Page("nuAutoOpen()");
            PushAuto(true, "Checking your connection...");
            new Thread(() =>
            {
                Action<Action> ui = a => { try { Invoke(new Action(() => { if (autoRun == run) a(); })); } catch (InvalidOperationException) { } };
                string end = null;
                int best = -1, score = 0;
                if (SiteCheck.Test("www.google.com", 443, true) == SiteCheck.NoAnswer) end = "No internet connection";
                else
                    foreach (int m in AutoOrder)
                    {
                        if (autoRun != run) return;
                        int mode = m;
                        ui(() => { PushAuto(true, "Testing " + ShortName(mode) + "..."); UseMode(mode); });
                        Thread.Sleep(1500);   // let the engine settle
                        int ok = 0;
                        var ts = AutoSites.Select(h => new Thread(() => { if (SiteCheck.Test(h, 443, true) == SiteCheck.Ok) Interlocked.Increment(ref ok); }) { IsBackground = true }).ToArray();
                        foreach (var t in ts) t.Start();
                        foreach (var t in ts) t.Join();
                        if (autoRun != run) return;
                        Log("Auto mode: " + ShortName(m) + " opened " + ok + " of " + AutoSites.Length + " test sites.");
                        if (ok > score) { score = ok; best = m; }
                        if (ok >= AutoSites.Length - 1) break;
                    }
                ui(() =>
                {
                    if (best >= 0) { UseMode(best); end = "Picked " + ShortName(best) + " · opened " + score + " of " + AutoSites.Length + " test sites"; }
                    else if (end == null) { UseMode(before); end = "No mode got through on this network"; }
                    autoRun = 0;
                    Log("Auto mode: " + end + ".");
                    PushAuto(false, end);
                });
            }) { IsBackground = true, Name = "Auto" }.Start();
        }

        // ---------- check my game ----------
        int gameRun;

        void RunGame(int game)
        {
            int run = ++gameRun;
            var parts = Games.Parts(game);
            Action<bool> push = done =>
            {
                string rows = string.Join(",", parts.Select(p => "{\"name\":" + Js(p.Name) + ",\"r\":" + Js(p.Result) + "}"));
                Page("nuGame({\"i\":" + game + ",\"done\":" + (done ? "true" : "false") + ",\"on\":" + (IsRunning() ? "true" : "false") + ",\"rows\":[" + rows + "]})");
            };
            push(false);
            new Thread(() =>
            {
                Games.Check(parts, () => Ui(() => { if (run == gameRun) push(false); }));
                Ui(() =>
                {
                    if (run != gameRun) return;
                    push(true);
                    Log("Game check: " + Games.Names[game] + ": " + string.Join(", ", parts.Select(p => p.Name + " " + (p.Result == SiteCheck.Ok ? "OK" : p.Result == SiteCheck.Blocked ? "BLOCKED" : "no answer"))));
                });
            }) { IsBackground = true }.Start();
        }

        // ---------- ping by region ----------
        int regionRun;

        void RunRegions()
        {
            int run = ++regionRun;
            new Thread(() => Regions.Measure((names, ms) =>
            {
                string rows = string.Join(",", names.Select((n, i) => "[" + Js(n) + "," + Num(ms[i]) + "]"));
                Ui(() => { if (run == regionRun) Page("nuRegions([" + rows + "])"); });
            }, () => run != regionRun || exiting)) { IsBackground = true }.Start();
        }

        // ---------- live ping ----------
        LivePing live;
        PingOverlay overlay;
        bool liveShown;   // the Live page is open

        // Runs while the page or the overlay shows it, and not longer.
        void UpdateLive()
        {
            bool want = (liveShown && Visible) || overlay != null;
            if (want && live == null) live = new LivePing(p => Ui(() => { if (p == live) PushLive(); }));
            else if (!want && live != null)
            {
                if (live.Average >= 0) Log("Live ping: average " + Math.Round(live.Average) + " ms, " + live.Spikes + " lag spikes, loss " + Num(live.Loss) + "%.");
                live.Stop(); live = null;
            }
        }

        void PushLive()
        {
            if (overlay != null) overlay.Show(live);
            if (liveShown)
                Page("nuLive({\"v\":[" + string.Join(",", live.Last.Select(Num)) + "],\"avg\":" + Num(live.Average) + ",\"loss\":" + Num(live.Loss) +
                     ",\"spikes\":" + live.Spikes + ",\"usual\":" + Num(LivePing.Usual(live.Last)) + ",\"noserver\":" + (live.NoServer ? "true" : "false") + "})");
        }

        void SetOverlay(bool on)
        {
            if (on && overlay == null) { overlay = new PingOverlay(); overlay.Show(); }
            else if (!on && overlay != null) { overlay.Close(); overlay = null; }
            UpdateLive();
            Page("nuOverlay(" + (overlay != null ? "true" : "false") + ")");
        }

        // ---------- updates ----------
        Version newest;
        bool updating;

        void PushUpdate(string text)
        {
            Page("nuUpdate({\"ver\":" + Js(newest == null ? "" : newest.ToString()) + ",\"busy\":" + (updating ? "true" : "false") + ",\"text\":" + Js(text) + "})");
        }

        // Asks GitHub for the newest version number shortly after the start, then once a day.
        void WatchUpdates()
        {
            new Thread(() =>
            {
                Thread.Sleep(15000);
                while (!exiting)
                {
                    bool asked = false;
                    try { var v = Updater.Latest(); asked = true; Ui(() => FoundVersion(v)); } catch { }
                    Thread.Sleep(asked ? 24 * 3600 * 1000 : 10 * 60 * 1000);
                }
            }) { IsBackground = true, Name = "Updates" }.Start();
        }

        void FoundVersion(Version v)
        {
            if (v == null || v <= Updater.Current || v.Equals(newest)) return;
            newest = v;
            Log("Version " + v + " is available.");
            PushUpdate("");
        }

        // The button: looks for a new version, or downloads and installs the one that was found.
        void RunUpdate()
        {
            if (updating) return;
            updating = true;
            var v = newest;
            PushUpdate(v == null ? "Looking for updates..." : "Downloading...");
            new Thread(() =>
            {
                // The app's own folder: in Program Files only administrators can change the file before it runs.
                string text = "", file = Path.Combine(appDir, "Z-NetUnblock-Update.exe");
                try
                {
                    if (v == null)
                    {
                        var found = Updater.Latest();
                        Ui(() => FoundVersion(found));
                        if (found == null || found <= Updater.Current) text = "You have the newest version";
                    }
                    else
                    {
                        Updater.Download(v, file, p => Ui(() => { if (updating) PushUpdate("Downloading " + p + "%"); }));
                        Ui(() => { PushUpdate("Installing, Z-NetUnblock restarts by itself..."); Log("Installing version " + v + "."); });
                        Process.Start(new ProcessStartInfo(file, "/quiet") { UseShellExecute = false });
                        Thread.Sleep(60000);   // the setup closes this app; still here means it did not work
                        text = "The update did not install";
                    }
                }
                catch (Exception ex)
                {
                    try { File.Delete(file); } catch { }
                    text = "Update failed: " + ex.Message;
                }
                Ui(() => { updating = false; if (text != "") Log(text + "."); PushUpdate(text); });
            }) { IsBackground = true, Name = "Update" }.Start();
        }

        // ---------- report ----------
        // What is needed to help someone, without anything personal: no user name, addresses or network names.
        string Report()
        {
            var sb = new StringBuilder();
            string win = "";
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    win = "build " + k.GetValue("CurrentBuildNumber") + " (" + k.GetValue("DisplayVersion") + ")";
            }
            catch { }
            sb.AppendLine("Z-NetUnblock " + Updater.Current + " report");
            sb.AppendLine("Windows: " + win);
            sb.AppendLine("On: " + (IsRunning() ? "yes" : "no") + (ServiceRunning() ? " (starts with Windows)" : ""));
            sb.AppendLine("Mode: " + ShortName(modeBox.SelectedIndex) + ", decoy distance " + DecoyHops);
            sb.AppendLine("Discord fix: " + (discordBox.Checked ? "on" : "off") + ", Valorant fix: " + (riotBox.Checked ? "on" : "off"));
            try { sb.AppendLine("Connection: " + string.Join(", ", ActiveAdapters().Select(n => n.NetworkInterfaceType + " (" + n.Description + ")"))); } catch { }
            sb.AppendLine().AppendLine("Activity:");
            foreach (var l in logLines.Skip(Math.Max(0, logLines.Count - 60))) sb.AppendLine(l);
            string text = sb.ToString().Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%");
            return System.Text.RegularExpressions.Regex.Replace(text, @"\b(?!127\.0\.0\.1\b)(\d{1,3}\.){3}\d{1,3}\b", "x.x.x.x");
        }

        void CopyReport()
        {
            bool ok = true;
            try { Clipboard.SetDataObject(Report(), true, 5, 100); } catch { ok = false; }
            Page("nuReport(" + (ok ? "true" : "false") + ")");
        }

        NetTest netTest;

        // "full" = ping + speed, "ping" = ping only, "stop" = the sheet was closed
        void RunNetTest(string what)
        {
            if (netTest != null) { netTest.Cancel(); netTest = null; }
            if (what == "stop") return;
            NetTest mine = null;
            mine = new NetTest(
                json => { try { BeginInvoke(new Action(() => { if (netTest == mine && web != null) web.Run("nuNet(" + json + ")"); })); } catch (InvalidOperationException) { } },
                s => { try { Log(s); } catch (InvalidOperationException) { } });
            netTest = mine;
            new Thread(() => mine.Run(what == "full")) { IsBackground = true }.Start();
        }

        void RunTests()
        {
            testBtn.Enabled = false;
            Log("Testing...");
            var t = new Thread(() =>
            {
                string[] urls = { "https://www.roblox.com/", "https://accounts.ea.com/", "https://store.steampowered.com/", "https://discord.com/", "https://sg-hyp-api.hoyoverse.com/", "https://www.google.com/" };
                int okCount = 0;
                foreach (var u in urls)
                {
                    var sw = Stopwatch.StartNew();
                    string res;
                    try
                    {
                        var req = (HttpWebRequest)WebRequest.Create(u);
                        req.Timeout = 8000; req.UserAgent = "Mozilla/5.0 Z-NetUnblock";
                        req.AllowAutoRedirect = false;
                        using (var r = (HttpWebResponse)req.GetResponse()) res = "OK (" + (int)r.StatusCode + ")";
                    }
                    catch (WebException ex)
                    {
                        var r = ex.Response as HttpWebResponse;
                        res = r != null ? "OK (" + (int)r.StatusCode + ")" : "BLOCKED (" + ex.Status + ")";
                    }
                    Log(string.Format("{0,-28} {1}  {2} ms", new Uri(u).Host, res, sw.ElapsedMilliseconds));
                    if (res.StartsWith("OK")) okCount++;
                }
                PushStats(okCount, urls.Length);
                BeginInvoke(new Action(() => testBtn.Enabled = true));
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    // Tiny local DNS server: Discord names -> unblocked Cloudflare IP, everything else forwarded unchanged.
    // Needed for voice: Discord's voice engine resolves random servers (c-xxxx-xxxx.discord.media) through Windows DNS.
    internal class DiscordDns
    {
        public static readonly string[] DiscordSuffixes = { "discord.com", "discord.gg", "discord.media", "discordapp.com",
                                                            "discordapp.net", "discord.dev", "discord.new", "discord.co" };
        // Riot's patch/download CDN flips between Cloudflare and CloudFront; the CloudFront route is blocked.
        public static readonly string[] RiotSuffixes = { "riotcdn.net" };
        string[] Suffixes = DiscordSuffixes;
        public void SetSuffixes(string[] s) { Suffixes = s; }
        readonly byte[] cfIp;
        volatile IPEndPoint[] upstreams;
        readonly Action<string> log;
        Socket sock, sock6;
        volatile bool running;
        public int Port = 53;

        public DiscordDns(string ip, string[] upstreamIps, Action<string> logger)
        {
            cfIp = IPAddress.Parse(ip).GetAddressBytes();
            SetUpstreams(upstreamIps);
            log = logger;
        }

        public void SetUpstreams(string[] ips)
        {
            IPAddress a;
            upstreams = ips.Where(u => IPAddress.TryParse(u, out a)).Select(u => new IPEndPoint(IPAddress.Parse(u), 53)).ToArray();
        }

        public bool Running { get { return running; } }

        public bool Start()
        {
            try
            {
                sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                sock.IOControl(-1744830452, new byte[] { 0 }, null);   // SIO_UDP_CONNRESET off
                sock.Bind(new IPEndPoint(IPAddress.Loopback, Port));
            }
            catch (Exception ex)
            {
                log("Discord DNS could not start: " + ex.Message + " (is another DNS tool using port 53?)");
                try { sock.Close(); } catch { }
                return false;
            }
            running = true;
            var t = new Thread(() => Loop(sock)) { IsBackground = true, Name = "DiscordDns" };
            t.Start();
            try
            {
                sock6 = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp);
                sock6.IOControl(-1744830452, new byte[] { 0 }, null);
                sock6.Bind(new IPEndPoint(IPAddress.IPv6Loopback, Port));
                new Thread(() => Loop(sock6)) { IsBackground = true, Name = "DiscordDns6" }.Start();
            }
            catch { }   // no IPv6 on this PC
            return true;
        }

        public void Stop()
        {
            running = false;
            try { sock.Close(); } catch { }
            try { if (sock6 != null) sock6.Close(); } catch { }
        }

        void Loop(Socket sock)
        {
            var buf = new byte[4096];
            while (running)
            {
                EndPoint from = new IPEndPoint(sock.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
                int n;
                try { n = sock.ReceiveFrom(buf, ref from); }
                catch { if (running) continue; else break; }
                var pkt = new byte[n];
                Array.Copy(buf, pkt, n);
                var client = from;
                new Thread(() => Handle(sock, pkt, client)) { IsBackground = true }.Start();
            }
        }

        void Handle(Socket sock, byte[] pkt, EndPoint client)
        {
            var upstreams = this.upstreams;
            try
            {
                int qend; ushort qtype;
                string name = ParseName(pkt, out qtype, out qend);
                if (name != null && IsDiscord(name))
                {
                    sock.SendTo(BuildAnswer(pkt, qend, qtype), client);
                    return;
                }
            }
            catch { }
            string key = null;
            try { int qe; ushort qt; string nm = ParseName(pkt, out qt, out qe); if (nm != null) key = nm + "/" + qt; } catch { }
            try
            {
                byte[] resp = key == null ? null : FromCache(key, false);
                if (resp == null)
                {
                    resp = Ask(pkt, upstreams);
                    if (resp != null && key != null) Store(key, resp);
                    // Nothing answered: an old answer is far better than a failed login.
                    else if (resp == null && key != null) resp = FromCache(key, true);
                }
                if (resp == null) return;
                resp[0] = pkt[0]; resp[1] = pkt[1];
                string qname = key == null ? null : key.Substring(0, key.LastIndexOf('/'));
                try { ReplaceBlocked(resp, qname); } catch { }
                sock.SendTo(resp, client);
            }
            catch { }
        }

        // Some networks answer DNS over UDP only for names they have seen recently and silently drop the rest,
        // so a game's first lookups fail ("failed to connect", "error connecting to the platform") and only a
        // retry seconds later works. Ask every server over UDP at once and repeat quickly; if none has answered
        // after a moment, ask Cloudflare and Google over TCP as well, which these networks leave alone.
        static readonly IPEndPoint[] TcpServers = { new IPEndPoint(IPAddress.Parse("1.1.1.1"), 53), new IPEndPoint(IPAddress.Parse("8.8.8.8"), 53),
                                                     new IPEndPoint(IPAddress.Parse("1.0.0.1"), 53) };

        byte[] Ask(byte[] pkt, IPEndPoint[] upstreams)
        {
            byte[] result = null;
            var done = new ManualResetEvent(false);
            Action<byte[]> offer = r => { if (Interlocked.CompareExchange(ref result, r, null) == null) done.Set(); };
            bool tcpStarted = false;
            byte[] fallback = null;
            var start = DateTime.UtcNow;
            int[] resendAt = { 0, 400, 1000, 2000 };
            int next = 0;
            try
            {
                using (var u = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    u.IOControl(-1744830452, new byte[] { 0 }, null);   // ignore ICMP "unreachable" from dead servers
                    u.Bind(new IPEndPoint(IPAddress.Any, 0));
                    var rbuf = new byte[4096];
                    while (true)
                    {
                        int ms = (int)(DateTime.UtcNow - start).TotalMilliseconds;
                        if (result != null || ms > 4000) break;
                        if (next < resendAt.Length && ms >= resendAt[next])
                        {
                            foreach (var up in upstreams) { try { u.SendTo(pkt, up); } catch { } }
                            next++;
                        }
                        if (!tcpStarted && ms >= 300)
                        {
                            tcpStarted = true;
                            foreach (var ts in TcpServers)
                            {
                                var server = ts;
                                new Thread(() => { var r = AskTcp(pkt, server); if (r != null) offer(r); }) { IsBackground = true }.Start();
                            }
                        }
                        if (!u.Poll(50000, SelectMode.SelectRead)) continue;
                        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        int m;
                        try { m = u.ReceiveFrom(rbuf, ref from); } catch { continue; }
                        // must be a reply to this query (same transaction id) from one of our servers
                        if (m < 12 || rbuf[0] != pkt[0] || rbuf[1] != pkt[1]) continue;
                        var rip = ((IPEndPoint)from).Address;
                        if (!upstreams.Any(x => x.Address.Equals(rip))) continue;
                        var resp = new byte[m];
                        Array.Copy(rbuf, resp, m);
                        // A "server failure" or a cut-short answer: keep waiting for a full one (TCP brings it),
                        // but pass it on at the end rather than leave the program waiting for nothing.
                        if ((resp[3] & 15) == 2 || (resp[2] & 2) != 0) { fallback = resp; continue; }
                        offer(resp);
                    }
                }
            }
            catch { }
            // the TCP answers may still be on their way
            if (result == null && tcpStarted) done.WaitOne(Math.Max(0, 4500 - (int)(DateTime.UtcNow - start).TotalMilliseconds));
            return result ?? fallback;
        }

        static byte[] AskTcp(byte[] pkt, IPEndPoint server)
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    var ar = s.BeginConnect(server, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(2000) || !s.Connected) return null;
                    s.EndConnect(ar);
                    s.ReceiveTimeout = 3000; s.SendTimeout = 2000; s.NoDelay = true;
                    var q = new byte[pkt.Length + 2];
                    q[0] = (byte)(pkt.Length >> 8); q[1] = (byte)pkt.Length;
                    Array.Copy(pkt, 0, q, 2, pkt.Length);
                    s.Send(q);
                    var len = ReadExact(s, 2);
                    if (len == null) return null;
                    var resp = ReadExact(s, (len[0] << 8) | len[1]);
                    if (resp == null || resp.Length < 12 || resp[0] != pkt[0] || resp[1] != pkt[1] || (resp[3] & 15) == 2) return null;
                    return resp;
                }
            }
            catch { return null; }
        }

        static byte[] ReadExact(Socket s, int n)
        {
            var b = new byte[n];
            int got = 0;
            while (got < n) { int r = s.Receive(b, got, n - got, SocketFlags.None); if (r <= 0) return null; got += r; }
            return b;
        }

        // Answers we passed on, kept until their lifetime runs out, and for a day after that as a last resort.
        class CacheEntry { public byte[] Data; public DateTime Saved, Fresh; public System.Collections.Generic.List<int> Ttls; }
        readonly System.Collections.Generic.Dictionary<string, CacheEntry> cache = new System.Collections.Generic.Dictionary<string, CacheEntry>();

        void Store(string key, byte[] resp)
        {
            int rcode = resp[3] & 15;
            if (rcode != 0 && rcode != 3) return;            // keep real answers and "no such name" only
            if ((resp[2] & 2) != 0) return;                  // cut short: let Windows ask again over TCP
            var ttls = TtlOffsets(resp);
            if (ttls == null) return;
            int ttl = 300;
            foreach (int o in ttls) ttl = Math.Min(ttl, (int)ReadU32(resp, o));
            if (ttls.Count == 0 || rcode == 3) ttl = Math.Min(ttl, 60);
            if (ttl <= 0) ttl = 1;
            var now = DateTime.UtcNow;
            lock (cache)
            {
                if (cache.Count > 4000) cache.Clear();
                cache[key] = new CacheEntry { Data = (byte[])resp.Clone(), Saved = now, Fresh = now.AddSeconds(ttl), Ttls = ttls };
            }
        }

        byte[] FromCache(string key, bool stale)
        {
            CacheEntry e;
            lock (cache) if (!cache.TryGetValue(key, out e)) return null;
            var now = DateTime.UtcNow;
            if (!stale && now >= e.Fresh) return null;
            if (stale && (now - e.Saved).TotalHours > 24) return null;
            var r = (byte[])e.Data.Clone();
            int passed = (int)(now - e.Saved).TotalSeconds;
            foreach (int o in e.Ttls)
            {
                // count the lifetimes down; an old answer goes out with a short one so it is asked again soon
                long t = stale ? 10 : Math.Max(1, ReadU32(r, o) - passed);
                r[o] = (byte)(t >> 24); r[o + 1] = (byte)(t >> 16); r[o + 2] = (byte)(t >> 8); r[o + 3] = (byte)t;
            }
            return r;
        }

        static long ReadU32(byte[] p, int o) { return ((long)p[o] << 24) | ((long)p[o + 1] << 16) | ((long)p[o + 2] << 8) | p[o + 3]; }

        // Where the lifetime (TTL) of each record sits in a DNS answer; null if the answer can't be read.
        static System.Collections.Generic.List<int> TtlOffsets(byte[] p)
        {
            if (p.Length < 12) return null;
            int qd = (p[4] << 8) | p[5], rr = ((p[6] << 8) | p[7]) + ((p[8] << 8) | p[9]) + ((p[10] << 8) | p[11]);
            int off = 12;
            var list = new System.Collections.Generic.List<int>();
            for (int i = 0; i < qd; i++) { off = SkipNameSafe(p, off); if (off < 0 || off + 4 > p.Length) return null; off += 4; }
            for (int i = 0; i < rr; i++)
            {
                off = SkipNameSafe(p, off);
                if (off < 0 || off + 10 > p.Length) return null;
                int type = (p[off] << 8) | p[off + 1];
                if (type != 41) list.Add(off + 4);           // the OPT record has no lifetime
                int rdlen = (p[off + 8] << 8) | p[off + 9];
                off += 10 + rdlen;
                if (off > p.Length) return null;
            }
            return list;
        }

        static int SkipNameSafe(byte[] p, int off)
        {
            while (off < p.Length)
            {
                int l = p[off];
                if (l == 0) return off + 1;
                if ((l & 0xC0) == 0xC0) return off + 2 <= p.Length ? off + 2 : -1;
                if (l > 63) return -1;
                off += 1 + l;
            }
            return -1;
        }

        // Some networks drop a whole block of Cloudflare addresses (162.159.x.x): Discord, X, Medium, Vimeo, Quora...
        // Every Cloudflare address serves every Cloudflare site, so swap those for one that works here.
        volatile bool rangeBlocked;

        // A full secure handshake, not just a connection: some networks let the connection start and then cut it.
        static bool Reachable(string ip)
        {
            using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                try
                {
                    var ar = s.BeginConnect(IPAddress.Parse(ip), 443, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(3000) || !s.Connected) return false;
                    s.EndConnect(ar);
                    s.ReceiveTimeout = 4000; s.SendTimeout = 4000;
                    using (var ns = new NetworkStream(s, false))
                    using (var tls = new System.Net.Security.SslStream(ns, false, delegate { return true; }))
                    {
                        var hs = tls.BeginAuthenticateAsClient("www.cloudflare.com", null, System.Security.Authentication.SslProtocols.Tls12, false, null, null);
                        if (!hs.AsyncWaitHandle.WaitOne(5000)) return false;
                        tls.EndAuthenticateAsClient(hs);
                        return tls.IsAuthenticated;
                    }
                }
                catch { return false; }
        }

        // Runs on every new network; nothing is swapped where the addresses work.
        public void CheckRange()
        {
            new Thread(() =>
            {
                bool blocked = !Reachable("162.159.140.229") && !Reachable("162.159.152.4") && Reachable(new IPAddress(cfIp).ToString());
                if (blocked && !rangeBlocked) log("This network blocks part of Cloudflare; sites there (X, Medium, Vimeo...) now use a working address.");
                bool changed = blocked != rangeBlocked;
                rangeBlocked = blocked;
                if (changed && Changed != null) Changed();
            }) { IsBackground = true }.Start();
        }
        public Action Changed;

        static int SkipName(byte[] p, int o)
        {
            while (p[o] != 0) { if ((p[o] & 0xC0) == 0xC0) return o + 2; o += p[o] + 1; }
            return o + 1;
        }

        void Swap(byte[] p, int o, string name)
        {
            if (rangeBlocked && p[o] == 162 && p[o + 1] == 159) { Array.Copy(cfIp, 0, p, o, 4); return; }
            uint ip = (uint)(p[o] << 24 | p[o + 1] << 16 | p[o + 2] << 8 | p[o + 3]);
            uint good;
            lock (cut) if (name == null || !cut.Contains(ip) || !alt.TryGetValue(name, out good)) return;
            p[o] = (byte)(good >> 24); p[o + 1] = (byte)(good >> 16); p[o + 2] = (byte)(good >> 8); p[o + 3] = (byte)good;
        }

        // ---- Addresses the network cuts off ----
        // Some networks reset every secure connection to one particular server address, whatever site is asked
        // for, while the same site's other addresses work. Addresses that sites answer with are checked in the
        // background (a handshake that names no blocked site); when one turns out to be cut, the same site is
        // looked up as if from other places in the world, and a working address is handed out from then on.
        readonly System.Collections.Generic.HashSet<uint> cut = new System.Collections.Generic.HashSet<uint>();
        readonly System.Collections.Generic.HashSet<uint> probed = new System.Collections.Generic.HashSet<uint>();
        readonly System.Collections.Generic.Dictionary<string, uint> alt = new System.Collections.Generic.Dictionary<string, uint>();
        readonly System.Collections.Generic.HashSet<string> seeking = new System.Collections.Generic.HashSet<string>();
        readonly System.Collections.Generic.Dictionary<string, DateTime> sought = new System.Collections.Generic.Dictionary<string, DateTime>();
        int probing;

        // A new network blocks different things: start over.
        public void ForgetAddresses()
        {
            lock (cut) { cut.Clear(); probed.Clear(); alt.Clear(); sought.Clear(); }
        }

        static bool Public(uint ip)
        {
            uint a = ip >> 24, b = (ip >> 16) & 255;
            return !(a == 10 || a == 127 || a == 0 || a >= 224 || (a == 172 && b >= 16 && b < 32) || (a == 192 && b == 168) ||
                     (a == 169 && b == 254) || (a == 100 && b >= 64 && b < 128) || (a == 162 && b == 159));
        }

        void Inspect(string name, System.Collections.Generic.List<uint> ips)
        {
            foreach (uint ip in ips)
            {
                if (!Public(ip)) continue;
                bool known;
                lock (cut)
                {
                    known = cut.Contains(ip);
                    DateTime last;
                    bool recent = sought.TryGetValue(name, out last) && (DateTime.UtcNow - last).TotalMinutes < 20;
                    if (known && !recent && seeking.Add(name)) { string n = name; uint i = ip; ThreadPool.QueueUserWorkItem(delegate { Seek(n, i); }); }
                    if (known || probed.Contains(ip) || probing >= 4 || probed.Count > 3000) continue;
                    probed.Add(ip); probing++;
                }
                string nm = name; uint addr = ip;
                new Thread(() =>
                {
                    try
                    {
                        // cut = resets a neutral handshake twice, while the connection itself opens
                        if (Handshake(addr, "www.example.com") == "reset" && Handshake(addr, nm) == "reset" && Handshake(addr, "www.example.com") == "reset")
                        {
                            lock (cut) cut.Add(addr);
                            log("Address " + Ip4(addr) + " is cut off on this network; looking for another one for " + nm + ".");
                            lock (cut) { if (!seeking.Add(nm)) return; }
                            Seek(nm, addr);
                        }
                    }
                    catch { }
                    finally { lock (cut) probing--; }
                }) { IsBackground = true }.Start();
            }
        }

        static string Ip4(uint ip) { return (ip >> 24) + "." + ((ip >> 16) & 255) + "." + ((ip >> 8) & 255) + "." + (ip & 255); }

        // "ok", "reset", or "none" (no connection / other failure)
        static string Handshake(uint ip, string sni)
        {
            using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                try
                {
                    var ar = s.BeginConnect(IPAddress.Parse(Ip4(ip)), 443, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(3000) || !s.Connected) return "none";
                    s.EndConnect(ar);
                    s.ReceiveTimeout = 4000; s.SendTimeout = 4000;
                    using (var ns = new NetworkStream(s, false))
                    using (var tls = new System.Net.Security.SslStream(ns, false, delegate { return true; }))
                    {
                        var hs = tls.BeginAuthenticateAsClient(sni, null, System.Security.Authentication.SslProtocols.Tls12, false, null, null);
                        if (!hs.AsyncWaitHandle.WaitOne(5000)) return "none";
                        try { tls.EndAuthenticateAsClient(hs); return "ok"; }
                        catch (Exception ex)
                        {
                            for (var e = ex; e != null; e = e.InnerException)
                            {
                                var se = e as SocketException;
                                if (se != null && se.SocketErrorCode == SocketError.ConnectionReset) return "reset";
                            }
                            return "none";   // a refused handshake still means the address can be reached
                        }
                    }
                }
                catch { return "none"; }
        }

        // Ask Google's DNS for the site as seen from other networks, and keep the first address that works.
        static readonly string[] Elsewhere = { "8.8.8.0", "1.1.1.0", "49.36.0.0", "52.74.0.0", "13.112.0.0", "3.0.0.0", "185.60.0.0", "101.0.0.0", "203.0.113.0", "103.21.244.0" };

        void Seek(string name, uint bad)
        {
            try
            {
                var tried = new System.Collections.Generic.HashSet<uint>();
                foreach (var where in Elsewhere)
                {
                    foreach (uint ip in LookupFrom(name, where))
                    {
                        lock (cut) if (cut.Contains(ip)) continue;
                        if (!Public(ip) || !tried.Add(ip) || tried.Count > 12) continue;
                        if (Handshake(ip, name) == "ok")
                        {
                            lock (cut) alt[name] = ip;
                            log("Using " + Ip4(ip) + " for " + name + " instead.");
                            if (Changed != null) Changed();
                            return;
                        }
                    }
                }
            }
            catch { }
            finally { lock (cut) { seeking.Remove(name); sought[name] = DateTime.UtcNow; } }
        }

        // An A lookup over TCP to 8.8.8.8 that says which network it is for (EDNS client subnet, /24).
        static System.Collections.Generic.List<uint> LookupFrom(string name, string subnet)
        {
            var res = new System.Collections.Generic.List<uint>();
            var ms = new MemoryStream();
            var rnd = new Random();
            ms.Write(new byte[] { (byte)rnd.Next(256), (byte)rnd.Next(256), 1, 0, 0, 1, 0, 0, 0, 0, 0, 1 }, 0, 12);
            foreach (var label in name.Split('.')) { var b = Encoding.ASCII.GetBytes(label); ms.WriteByte((byte)b.Length); ms.Write(b, 0, b.Length); }
            ms.Write(new byte[] { 0, 0, 1, 0, 1 }, 0, 5);
            var net = IPAddress.Parse(subnet).GetAddressBytes();
            ms.Write(new byte[] { 0, 0, 41, 16, 0, 0, 0, 0, 0, 0, 11, 0, 8, 0, 7, 0, 1, 24, 0, net[0], net[1], net[2] }, 0, 22);
            var q = ms.ToArray();
            var resp = AskTcp(q, new IPEndPoint(IPAddress.Parse("8.8.8.8"), 53));
            if (resp == null) return res;
            var offs = TtlOffsets(resp);
            if (offs == null) return res;
            int an = (resp[6] << 8) | resp[7];
            for (int i = 0; i < offs.Count && i < an; i++)
            {
                // a record is: name, type, class, lifetime, data length, data
                int rdlen = (resp[offs[i] + 4] << 8) | resp[offs[i] + 5];
                int typ = (resp[offs[i] - 4] << 8) | resp[offs[i] - 3];
                if (typ == 1 && rdlen == 4) { int d = offs[i] + 6; res.Add((uint)(resp[d] << 24 | resp[d + 1] << 16 | resp[d + 2] << 8 | resp[d + 3])); }
            }
            return res;
        }

        void ReplaceBlocked(byte[] p, string name)
        {
            var seen = new System.Collections.Generic.List<uint>();
            int o = 12;
            for (int q = (p[4] << 8) | p[5]; q > 0; q--) o = SkipName(p, o) + 4;
            for (int n = (p[6] << 8) | p[7]; n > 0; n--)
            {
                o = SkipName(p, o);
                int type = (p[o] << 8) | p[o + 1], len = (p[o + 8] << 8) | p[o + 9], end = o + 10 + len;
                o += 10;
                if (type == 1 && len == 4) { seen.Add((uint)(p[o] << 24 | p[o + 1] << 16 | p[o + 2] << 8 | p[o + 3])); Swap(p, o, name); }
                else if (type == 65)   // HTTPS record: browsers also read addresses from its "ipv4hint" (key 4)
                    for (int k = SkipName(p, o + 2); k + 4 <= end; )
                    {
                        int key = (p[k] << 8) | p[k + 1], l = (p[k + 2] << 8) | p[k + 3];
                        k += 4;
                        if (key == 4) for (int i = k; i + 4 <= k + l && i + 4 <= end; i += 4) Swap(p, i, name);
                        k += l;
                    }
                o = end;
            }
            if (name != null && seen.Count > 0) Inspect(name, seen);
        }

        bool IsDiscord(string name)
        {
            foreach (var s in Suffixes) if (name == s || name.EndsWith("." + s)) return true;
            return false;
        }

        static string ParseName(byte[] p, out ushort qtype, out int qend)
        {
            qtype = 0; qend = 0;
            if (p.Length < 17) return null;
            var sb = new StringBuilder();
            int off = 12;
            while (off < p.Length && p[off] != 0)
            {
                int len = p[off];
                if (len > 63 || off + 1 + len > p.Length) return null;
                if (sb.Length > 0) sb.Append('.');
                sb.Append(Encoding.ASCII.GetString(p, off + 1, len));
                off += 1 + len;
            }
            off++;
            if (off + 4 > p.Length) return null;
            qtype = (ushort)((p[off] << 8) | p[off + 1]);
            qend = off + 4;
            return sb.ToString().ToLowerInvariant();
        }

        byte[] BuildAnswer(byte[] q, int qend, ushort qtype)
        {
            var ms = new MemoryStream();
            ms.Write(q, 0, 2);                                   // transaction id
            ms.Write(new byte[] { 0x81, 0x80 }, 0, 2);           // response, NOERROR
            bool a = qtype == 1;
            ms.Write(new byte[] { 0, 1, 0, (byte)(a ? 1 : 0), 0, 0, 0, 0 }, 0, 8);
            ms.Write(q, 12, qend - 12);                          // question
            if (a)
            {
                ms.Write(new byte[] { 0xC0, 0x0C, 0, 1, 0, 1, 0, 0, 0, 60, 0, 4 }, 0, 12);
                ms.Write(cfIp, 0, 4);
            }
            return ms.ToArray();                                 // AAAA/others: empty answer -> IPv4 is used
        }
    }

    // Measures how many hops away the network's filter is. It sends small web requests that name a blocked
    // site, each with a longer lifetime (TTL). The first one that gets an answer (a block page or a reset)
    // shows the distance. The same with a harmless name shows where the real server is, for comparison.
    // The OPTIONS method is used because the engine does not touch it.
    internal static class FilterProbe
    {
        const int MaxHops = 12;
        static readonly string[] Names = { "store.steampowered.com", "gosredirector.ea.com", "sg-hyp-api.hoyoverse.com", "discord.com" };

        public static int Distance()
        {
            for (int round = 0; round < 3; round++)
            {
                int server = First("example.com");
                foreach (var name in Names)
                {
                    int filter = First(name);
                    if (filter > 0 && server > 0 && filter < server) return filter;
                }
                if (server > 0) return 0;   // the connection works and nothing on the way answers: no filter found
                Thread.Sleep(5000);         // a fresh connection may need a moment
            }
            return 0;
        }

        // Smallest TTL that gets an answer. The next one must agree, so one stray reset cannot mislead.
        static int First(string name)
        {
            var hit = new bool[MaxHops + 2];
            var ts = Enumerable.Range(1, MaxHops + 1).Select(h => new Thread(() => { hit[h] = Answered(name, h) || Answered(name, h); }) { IsBackground = true }).ToArray();
            foreach (var t in ts) t.Start();
            foreach (var t in ts) t.Join(12000);
            for (int h = 1; h <= MaxHops; h++) if (hit[h] && hit[h + 1]) return h;
            return 0;
        }

        static bool Answered(string name, int ttl)
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    var ar = s.BeginConnect(IPAddress.Parse("104.16.0.1"), 2053, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(3000)) return false;
                    s.EndConnect(ar);
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.IpTimeToLive, ttl);
                    s.ReceiveTimeout = 1200;
                    s.Send(Encoding.ASCII.GetBytes("OPTIONS / HTTP/1.1\r\nHost: " + name + "\r\n\r\n"));
                    try { return s.Receive(new byte[16]) > 0; }
                    catch (SocketException e) { return e.SocketErrorCode == SocketError.ConnectionReset || e.SocketErrorCode == SocketError.ConnectionAborted; }
                }
            }
            catch { return false; }
        }
    }

    // Hosts ui\index.html. Only this class touches WebView2, so the app still starts without it.
    internal class WebUi : IDisposable
    {
        readonly Microsoft.Web.WebView2.WinForms.WebView2 view;
        readonly string dir;
        readonly Action<string> onMessage;
        readonly Action<string> onFail;
        readonly System.Windows.Forms.Timer health = new System.Windows.Forms.Timer { Interval = 4000 };
        bool ready, active = true;
        int checks, reloads;

        public static bool Available(string uiDir)
        {
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(uiDir);
            return !string.IsNullOrEmpty(Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString());
        }

        public WebUi(Form form, string uiDir, Action<string> message, Action<string> fail)
        {
            dir = uiDir; onMessage = message; onFail = fail;
            view = new Microsoft.Web.WebView2.WinForms.WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(5, 3, 7) };
            form.Controls.Add(view);
            health.Tick += delegate { CheckHealth(); };
            Init();
        }

        async void Init()
        {
            try
            {
                string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Z-NetUnblock", "WebView2");
                var env = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, data);
                await view.EnsureCoreWebView2Async(env);
                var c = view.CoreWebView2;
                var st = c.Settings;
                st.AreDefaultContextMenusEnabled = false;
                st.AreDevToolsEnabled = false;
                st.IsZoomControlEnabled = false;
                st.IsStatusBarEnabled = false;
                st.AreBrowserAcceleratorKeysEnabled = false;
                st.IsSwipeNavigationEnabled = false;
                c.SetVirtualHostNameToFolderMapping("netunblock.app", dir, Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
                c.WebMessageReceived += (s, e) => { string m = null; try { m = e.TryGetWebMessageAsString(); } catch { } if (m != null) onMessage(m); };
                c.NewWindowRequested += (s, e) => { e.Handled = true; };
                // The page's own process can crash or hang (sleep, graphics driver reset): load the page again.
                c.ProcessFailed += (s, e) =>
                {
                    if (e.ProcessFailedKind == Microsoft.Web.WebView2.Core.CoreWebView2ProcessFailedKind.BrowserProcessExited) onFail("browser process exited");
                    else if (e.ProcessFailedKind == Microsoft.Web.WebView2.Core.CoreWebView2ProcessFailedKind.RenderProcessExited ||
                             e.ProcessFailedKind == Microsoft.Web.WebView2.Core.CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) view.BeginInvoke(new Action(Reload));
                };
                c.NavigationCompleted += (s, e) => { if (!e.IsSuccess) view.BeginInvoke(new Action(Reload)); else Watch(); };
                c.Navigate("https://netunblock.app/" + Page);
                ready = true;
            }
            catch (Exception ex) { onFail(ex.Message); }
        }

        public static string Page = "index.html";
        public void Go(string page)
        {
            Page = page;
            try { if (view != null && view.CoreWebView2 != null) view.CoreWebView2.Navigate("https://netunblock.app/" + Page); } catch { }
        }

        public void Run(string js)
        {
            if (!ready) return;
            try { view.CoreWebView2.ExecuteScriptAsync(js); } catch { }
        }

        public void SetActive(bool on)
        {
            if (!ready || on == active) return;
            active = on;
            try
            {
                var c = view.CoreWebView2;
                // Resume even when not marked suspended: a suspend asked for a moment ago may still be on its way.
                if (on) { view.Visible = true; try { c.Resume(); } catch { } Watch(); }
                else { health.Stop(); view.Visible = false; Suspend(); }
            }
            catch { }
        }

        async void Suspend()
        {
            try
            {
                await view.CoreWebView2.TrySuspendAsync();
                if (active && view.CoreWebView2.IsSuspended) view.CoreWebView2.Resume();   // shown again meanwhile
            }
            catch { }
        }

        // After the page loads or the window is shown, check a few times that the animation really runs.
        void Watch() { checks = 0; health.Stop(); health.Start(); }

        async void CheckHealth()
        {
            if (!ready || !active || ++checks > 3) { health.Stop(); return; }
            string r = null;
            try
            {
                var ask = view.CoreWebView2.ExecuteScriptAsync("window.nuHealth?nuHealth():'missing'");
                if (await System.Threading.Tasks.Task.WhenAny(ask, System.Threading.Tasks.Task.Delay(3000)) == ask) r = ask.Result;
            }
            catch { }
            if (!active) return;
            if (r == "\"ok\"") { reloads = 0; return; }
            // A slow PC may still be painting the first scene: only reload for that on the last check.
            if (r == "\"scene\"" && checks < 3) return;
            Reload();
        }

        void Reload()
        {
            if (!ready || reloads >= 3) return;
            reloads++;
            try { view.CoreWebView2.Navigate("https://netunblock.app/" + Page + "?r=" + reloads); } catch { }
        }

        public void Dispose()
        {
            health.Stop();
            try { if (view.Parent != null) view.Parent.Controls.Remove(view); view.Dispose(); } catch { }
        }
    }

    internal static class Util
    {
        public static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show("Could not open browser: " + ex.Message); }
        }
    }

    // Reads donation settings embedded from src/donate.txt
    internal static class Donate
    {
        static System.Collections.Generic.Dictionary<string, string> cfg;
        public static string Get(string key)
        {
            if (cfg == null)
            {
                cfg = new System.Collections.Generic.Dictionary<string, string>();
                var s = typeof(Donate).Assembly.GetManifestResourceStream("donate.txt");
                if (s != null)
                    using (var r = new StreamReader(s))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            line = line.Trim();
                            int i = line.IndexOf('=');
                            if (line.Length == 0 || line[0] == '#' || i < 0) continue;
                            cfg[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                        }
                    }
            }
            string v;
            return cfg.TryGetValue(key, out v) ? v : "";
        }
    }

    internal class DonateForm : Form
    {
        public DonateForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Support Z-NetUnblock";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(360, 520);
            BackColor = Color.FromArgb(24, 26, 31); ForeColor = Color.FromArgb(230, 232, 236);
            Font = new Font("Segoe UI", 10f);
            var muted = Color.FromArgb(150, 156, 168);

            var h1 = new Label { Text = "Thanks for supporting! ❤", Font = new Font("Segoe UI Semibold", 14f), AutoSize = true, Location = new Point(20, 14) };
            var india = new Label { Text = "India: pay with UPI", Font = new Font("Segoe UI Semibold", 11f), AutoSize = true, Location = new Point(20, 54) };
            var hint = new Label { Text = "Scan with GPay, PhonePe, Paytm or any UPI app", ForeColor = muted, AutoSize = true, Location = new Point(20, 78) };

            var qr = new PictureBox { Location = new Point(70, 104), Size = new Size(220, 220), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
            var s = typeof(DonateForm).Assembly.GetManifestResourceStream("upi_qr.png");
            if (s != null) qr.Image = Image.FromStream(s);

            string upi = Donate.Get("upi_id");
            var upiBox = new TextBox { Text = upi, ReadOnly = true, Location = new Point(20, 338), Width = 230, BackColor = Color.FromArgb(34, 37, 44), ForeColor = Color.FromArgb(230, 232, 236), BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 10f) };
            var copy = new Button { Text = "Copy", Location = new Point(258, 336), Size = new Size(82, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(34, 37, 44), Cursor = Cursors.Hand };
            copy.Click += delegate { try { Clipboard.SetText(upi); copy.Text = "Copied!"; } catch { } };

            var intl = new Label { Text = "Outside India", Font = new Font("Segoe UI Semibold", 11f), AutoSize = true, Location = new Point(20, 386) };
            var intlBtn = new Button { Text = "☕  Support on Ko-fi (card / PayPal)", Location = new Point(20, 414), Size = new Size(320, 40), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(255, 221, 0), ForeColor = Color.FromArgb(24, 26, 31), Font = new Font("Segoe UI Semibold", 10f), Cursor = Cursors.Hand };
            intlBtn.FlatAppearance.BorderSize = 0;
            intlBtn.Click += delegate { Util.OpenUrl(Donate.Get("international")); };

            var close = new Button { Text = "Close", Location = new Point(240, 470), Size = new Size(100, 32), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(34, 37, 44), DialogResult = DialogResult.OK, Cursor = Cursors.Hand };
            CancelButton = close;
            Shown += delegate { ActiveControl = close; upiBox.SelectionLength = 0; };

            Controls.AddRange(new Control[] { h1, india, hint, qr, upiBox, copy, intl, intlBtn, close });
            ResumeLayout(false);
            PerformLayout();
        }
    }

    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)SiteCheck.Tls;
            // The WebView2 libraries live in ui\ next to the page.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui", new System.Reflection.AssemblyName(e.Name).Name + ".dll");
                return File.Exists(f) ? System.Reflection.Assembly.LoadFrom(f) : null;
            };
            bool created;
            var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "ZNetUnblock_Show", out created);
            {
                // Already running (maybe hidden in the tray): ask that copy to show its window.
                // Just switched builds: the old copy is still closing, so wait for it instead of showing it.
                bool switched = Environment.GetCommandLineArgs().Any(a => a == "--switched");
                for (int i = 0; !created && switched && i < 60; i++)
                {
                    showSignal.Dispose(); Thread.Sleep(250);
                    showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "ZNetUnblock_Show", out created);
                }
                if (!created) { showSignal.Set(); return; }
                Application.EnableVisualStyles();
                var form = new MainForm();
                form.StartHidden = Environment.GetCommandLineArgs().Any(a => a == "--tray");
                var t = new Thread(() => { while (showSignal.WaitOne()) form.ShowFromTray(); });
                t.IsBackground = true;
                t.Start();
                Application.Run(form);
            }
        }
    }
}
