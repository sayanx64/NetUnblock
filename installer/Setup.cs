// NetUnblock Setup: installs, updates and uninstalls NetUnblock.
// The app files are embedded as payload.zip. The same exe is copied to the install folder as
// Uninstall.exe and registered in Settings > Apps, so NetUnblock uninstalls like any other program.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Z-NetUnblock Setup")]
[assembly: AssemblyProduct("Z-NetUnblock")]
[assembly: AssemblyCompany("Z-NetUnblock")]
[assembly: AssemblyDescription("Z-NetUnblock Setup")]
[assembly: AssemblyCopyright("Copyright (c) 2026 violet-non-rendered-object. MIT License.")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

namespace NetUnblockSetup
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            bool quiet = args.Any(a => a.Equals("/quiet", StringComparison.OrdinalIgnoreCase) || a.Equals("/S"));
            // /build=g or /build=z picks the engine build for quiet installs.
            var bArg = args.FirstOrDefault(a => a.StartsWith("/build=", StringComparison.OrdinalIgnoreCase));
            if (bArg != null) Installer.Build = bArg.Substring(7).ToLower() == "g" ? "g" : "z";

            if (args.Contains("--uninstall"))
            {
                // Uninstall.exe lives in the folder it deletes: run the real work from a temp copy.
                if (!args.Contains("--from-temp"))
                {
                    string self = Application.ExecutablePath;
                    string tmp = Path.Combine(Path.GetTempPath(), "Z-NetUnblock-Uninstall-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
                    File.Copy(self, tmp, true);
                    var child = Process.Start(new ProcessStartInfo(tmp, "--uninstall --from-temp --dir \"" + Path.GetDirectoryName(self) + "\"" + (quiet ? " /quiet" : ""))
                    { UseShellExecute = false });
                    // Let the copy put its dialog in front; otherwise it opens behind other windows
                    // and the uninstall looks like it did nothing.
                    try { Core.AllowSetForegroundWindow(child.Id); } catch { }
                    return 0;
                }
                int i = Array.IndexOf(args, "--dir");
                string dir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Core.InstalledDir();
                int r = Uninstaller.Run(dir, quiet);
                Core.DeleteSelfLater();
                return r;
            }

            if (quiet)
            {
                string dir = Core.InstalledDir() ?? Core.DefaultDir;
                // Started by the old NetUnblock's Update button: take over its auto-start and show the new window.
                bool fromOld = OldNetUnblock.Present();
                var res = Installer.Install(dir, true, Core.ServiceExists() || OldNetUnblock.HadAutostart(), s => { });
                Installer.LaunchApp(dir, fromOld, res.Autostart);
                return res.Error == null ? 0 : 1;
            }
            Application.Run(new SetupForm());
            return 0;
        }
    }

    // ------------------------------------------------------------------ shared helpers
    static class Core
    {
        public const string Version = "2.0.0";
        public const string ServiceName = "ZNetUnblock";
        public const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Z-NetUnblock";
        public const string HostsBegin = "# Z-NetUnblock-Discord BEGIN";
        public const string HostsEnd = "# Z-NetUnblock-Discord END";
        public static readonly string Sys = Environment.SystemDirectory;
        public static readonly string DefaultDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Z-NetUnblock");
        public static string StartMenuLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Z-NetUnblock.lnk"); } }
        public static string DesktopLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Z-NetUnblock.lnk"); } }

        [DllImport("dnsapi.dll")] static extern uint DnsFlushResolverCache();

        public static string InstalledDir()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(UninstallKey))
                {
                    var d = k == null ? null : k.GetValue("InstallLocation") as string;
                    return string.IsNullOrEmpty(d) ? null : d;
                }
            }
            catch { return null; }
        }

        public static string InstalledVersion()
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(UninstallKey)) return k == null ? null : k.GetValue("DisplayVersion") as string; }
            catch { return null; }
        }

        public static int Run(string exe, string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo(exe, args)
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
                p.WaitForExit(20000);
                return p.ExitCode;
            }
            catch { return -1; }
        }

        public static string RunOut(string exe, string args)
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo(exe, args)
                { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                string o = p.StandardOutput.ReadToEnd(); p.StandardError.ReadToEnd();
                p.WaitForExit(20000);
                return p.ExitCode == 0 ? o : "";
            }
            catch { return ""; }
        }

        public static void Ps(string command)
        {
            Run(Path.Combine(Sys, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -Command \"" + command + "\"");
        }

        public static bool ServiceExists()
        {
            try { return ServiceController.GetServices().Any(s => s.ServiceName == ServiceName); } catch { return false; }
        }

        // Folders of any NetUnblock copy that auto-start points to (old portable installs included).
        public static List<string> KnownDirs()
        {
            var list = new List<string>();
            Action<string> add = d => { if (!string.IsNullOrEmpty(d) && Directory.Exists(d) && !list.Any(x => x.Equals(d, StringComparison.OrdinalIgnoreCase))) list.Add(d); };
            add(InstalledDir());
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + ServiceName))
                {
                    string img = k == null ? "" : (k.GetValue("ImagePath") as string ?? "");
                    int a = img.IndexOf('"'), b = a >= 0 ? img.IndexOf('"', a + 1) : -1;
                    string exe = b > a ? img.Substring(a + 1, b - a - 1) : img.Split(' ')[0];
                    if (exe.EndsWith("zu-engine.exe", StringComparison.OrdinalIgnoreCase))
                        add(Path.GetDirectoryName(Path.GetDirectoryName(exe)));
                    else if (exe.EndsWith(@"\g\nu-engine.exe", StringComparison.OrdinalIgnoreCase))
                        add(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(exe))));
                }
            }
            catch { }
            string xml = RunOut(Path.Combine(Sys, "schtasks.exe"), "/Query /XML /TN \"Z-NetUnblock\"");
            int c = xml.IndexOf("<Command>"), e = xml.IndexOf("</Command>");
            if (c >= 0 && e > c)
            {
                string exe = xml.Substring(c + 9, e - c - 9).Trim().Trim('"').Replace("&amp;", "&");
                try { add(Path.GetDirectoryName(exe)); } catch { }
            }
            return list;
        }

        public static void KillAll()
        {
            foreach (var name in new[] { "Z-NetUnblock", "zu-engine", "nu-engine" })
                foreach (var p in Process.GetProcessesByName(name))
                    try { p.Kill(); p.WaitForExit(5000); } catch { }
        }

        public static void RemoveAutostart()
        {
            try
            {
                using (var sc = new ServiceController(ServiceName))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped) { sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)); }
                }
            }
            catch { }
            Run(Path.Combine(Sys, "sc.exe"), "delete " + ServiceName);
            Run(Path.Combine(Sys, "schtasks.exe"), "/Delete /F /TN \"Z-NetUnblock\"");
            foreach (var p in Process.GetProcessesByName("zu-engine").Concat(Process.GetProcessesByName("nu-engine"))) try { p.Kill(); } catch { }
        }

        static Dictionary<string, string> ReadSettings(string file)
        {
            var d = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(file)) return d;
                foreach (var line in File.ReadAllLines(file))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i)] = line.Substring(i + 1);
                }
            }
            catch { }
            return d;
        }

        // The app points the network adapters' DNS at its own DNS helper (127.0.0.1) while the
        // Discord / Valorant fix is on. When the app is closed by force, put the saved DNS back.
        public static void RestoreDns(IEnumerable<string> settingsFiles)
        {
            var backup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in settingsFiles)
                foreach (var kv in ReadSettings(f))
                    if (kv.Key.StartsWith("dnsbak.") && !backup.ContainsKey(kv.Key.Substring(7))) backup[kv.Key.Substring(7)] = kv.Value;

            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                bool loop;
                int idx;
                try
                {
                    var ip = n.GetIPProperties();
                    loop = ip.DnsAddresses.Any(a => System.Net.IPAddress.IsLoopback(a));
                    idx = ip.GetIPv4Properties().Index;
                }
                catch { continue; }
                string bak;
                backup.TryGetValue(n.Id, out bak);
                if (!loop && bak == null) continue;
                if (bak != null && bak.StartsWith("static:"))
                    Ps("Set-DnsClientServerAddress -InterfaceIndex " + idx + " -ServerAddresses " + bak.Substring(7));
                else
                    Ps("Set-DnsClientServerAddress -InterfaceIndex " + idx + " -ResetServerAddresses");
            }
            // Adapters that are unplugged now (USB hotspot) only exist in the registry: clean them there.
            foreach (var fam in new[] { "Tcpip", "Tcpip6" })
                try
                {
                    using (var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + fam + @"\Parameters\Interfaces", true))
                        foreach (var id in root.GetSubKeyNames())
                            using (var k = root.OpenSubKey(id, true))
                            {
                                var v = k == null ? null : k.GetValue("NameServer") as string;
                                if (v == null || !(fam == "Tcpip" ? v.StartsWith("127.0.0.1") : v == "::1")) continue;
                                string bak;
                                bool st = fam == "Tcpip" && backup.TryGetValue(id, out bak) && bak.StartsWith("static:");
                                k.SetValue("NameServer", st ? backup[id].Substring(7) : "");
                            }
                }
                catch { }
            foreach (var f in settingsFiles) StripDnsBackup(f);
            try { DnsFlushResolverCache(); } catch { }
        }

        public static void StripDnsBackup(string file)
        {
            try
            {
                if (!File.Exists(file)) return;
                File.WriteAllLines(file, File.ReadAllLines(file).Where(l => !l.StartsWith("dnsbak.")).ToArray());
            }
            catch { }
        }

        public static void RemoveHostsBlock() { RemoveHostsBlock(HostsBegin, HostsEnd); }
        public static void RemoveHostsBlock(string HostsBegin, string HostsEnd)
        {
            string hosts = Path.Combine(Sys, @"drivers\etc\hosts");
            try
            {
                var lines = File.ReadAllLines(hosts);
                var keep = new List<string>();
                bool inside = false;
                foreach (var l in lines)
                {
                    if (l.Trim() == HostsBegin) { inside = true; continue; }
                    if (l.Trim() == HostsEnd) { inside = false; continue; }
                    if (!inside) keep.Add(l);
                }
                if (keep.Count != lines.Length) File.WriteAllLines(hosts, keep.ToArray());
            }
            catch { }
        }

        public static void CreateShortcut(string lnk, string target, string args, string desc)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                var st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(target) });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                Marshal.FinalReleaseComObject(sc);
                Marshal.FinalReleaseComObject(shell);
            }
            catch { }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern bool MoveFileEx(string from, string to, int flags);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);

        // Message box that always opens in front of other windows.
        public static DialogResult Ask(string text, string title, MessageBoxButtons b, MessageBoxIcon i)
        {
            using (var owner = new Form { TopMost = true, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None,
                                          StartPosition = FormStartPosition.Manual, Location = new Point(-32000, -32000), Size = new Size(1, 1) })
            {
                owner.Show(); owner.Activate();
                return MessageBox.Show(owner, text, title, b, i);
            }
        }
        public const int MOVEFILE_REPLACE_EXISTING = 1, MOVEFILE_DELAY_UNTIL_REBOOT = 4;

        public static void DeleteSelfLater()
        {
            string self = Application.ExecutablePath;
            try
            {
                Process.Start(new ProcessStartInfo(Path.Combine(Sys, "cmd.exe"),
                    "/c ping -n 3 127.0.0.1 >nul & del /f /q \"" + self + "\"")
                { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            }
            catch { MoveFileEx(self, null, MOVEFILE_DELAY_UNTIL_REBOOT); }
        }

        public const string Guide =
            "READ THIS BEFORE USE\r\n\r\n" +
            "Which mode?\r\n" +
            "  - Mode 1 (Recommended): use it for everything - games, game launchers, Discord, Steam and websites.\r\n" +
            "  - Something still won't connect? Click STOP, pick Mode 2, click START. Still not? Try Mode 3, then 4.\r\n" +
            "  - \"Test sites\" quickly checks if the current mode works.\r\n\r\n" +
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
    }

    // ------------------------------------------------------------------ install
    class InstallResult { public string Error; public bool Reboot; public bool Autostart; }

    static class Installer
    {
        public static string Build;
        public static InstallResult Install(string dir, bool desktop, bool autostart, Action<string> step)
        {
            var res = new InstallResult { Autostart = autostart };
            try
            {
                step("Closing Z-NetUnblock...");
                string[] fromOld = null;
                if (OldNetUnblock.Present()) { step("Moving from NetUnblock..."); fromOld = OldNetUnblock.Remove(); }
                var oldDirs = Core.KnownDirs();
                if (!oldDirs.Any(d => d.Equals(dir, StringComparison.OrdinalIgnoreCase)) && Directory.Exists(dir)) oldDirs.Insert(0, dir);
                Core.KillAll();
                Core.RestoreDns(oldDirs.Select(d => Path.Combine(d, "settings.txt")).ToList());
                Core.RemoveAutostart();

                step("Copying files...");
                Directory.CreateDirectory(dir);
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    string root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
                    foreach (var e in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(e.Name)) continue;
                        string dest = Path.GetFullPath(Path.Combine(dir, e.FullName));
                        if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        if (!WriteEntry(e, dest)) res.Reboot = true;
                    }
                }

                // Keep the user's settings (mode, Discord / Valorant fix) from an older copy.
                string settings = Path.Combine(dir, "settings.txt");
                if (!File.Exists(settings) && fromOld != null) { try { File.WriteAllLines(settings, fromOld); } catch { } }
                if (!File.Exists(settings))
                {
                    var old = Core.KnownDirs().Concat(oldDirs).Select(d => Path.Combine(d, "settings.txt")).FirstOrDefault(File.Exists);
                    if (old != null) { try { File.Copy(old, settings); Core.StripDnsBackup(settings); } catch { } }
                }
                // Engine build chosen in Setup ("z" or "g"); null keeps what an older copy used.
                if (Build != null)
                    try
                    {
                        var lines = File.Exists(settings) ? File.ReadAllLines(settings).Where(l => !l.Trim().StartsWith("build=")).ToList() : new System.Collections.Generic.List<string>();
                        lines.Add("build=" + Build);
                        File.WriteAllLines(settings, lines.ToArray());
                    }
                    catch { }

                step("Registering...");
                string exe = Path.Combine(dir, "Z-NetUnblock.exe");
                string uninst = Path.Combine(dir, "Uninstall.exe");
                if (!Application.ExecutablePath.Equals(uninst, StringComparison.OrdinalIgnoreCase))
                    File.Copy(Application.ExecutablePath, uninst, true);

                Core.CreateShortcut(Core.StartMenuLnk, exe, "", "Z-NetUnblock");
                if (desktop) Core.CreateShortcut(Core.DesktopLnk, exe, "", "Z-NetUnblock");
                else try { File.Delete(Core.DesktopLnk); } catch { }

                using (var k = Registry.LocalMachine.CreateSubKey(Core.UninstallKey))
                {
                    k.SetValue("DisplayName", "Z-NetUnblock");
                    k.SetValue("DisplayVersion", Core.Version);
                    k.SetValue("Publisher", "Z-NetUnblock");
                    k.SetValue("DisplayIcon", exe + ",0");
                    k.SetValue("InstallLocation", dir);
                    k.SetValue("UninstallString", "\"" + uninst + "\" --uninstall");
                    k.SetValue("QuietUninstallString", "\"" + uninst + "\" --uninstall /quiet");
                    k.SetValue("URLInfoAbout", "https://github.com/violet-non-rendered-object/NetUnblock");
                    k.SetValue("HelpLink", "https://github.com/violet-non-rendered-object/NetUnblock#how-to-use");
                    k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    long kb = 0;
                    try { kb = new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024; } catch { }
                    k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
                }
                step("Done.");
            }
            catch (Exception ex) { res.Error = ex.Message; }
            return res;
        }

        // Returns false when the file was in use and will be replaced at the next restart.
        static bool WriteEntry(ZipArchiveEntry e, string dest)
        {
            try
            {
                using (var i = e.Open()) using (var o = File.Create(dest)) i.CopyTo(o);
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            // Locked (the network driver stays loaded until restart). Same file? Nothing to do.
            byte[] data;
            using (var i = e.Open()) using (var m = new MemoryStream()) { i.CopyTo(m); data = m.ToArray(); }
            try { if (File.ReadAllBytes(dest).SequenceEqual(data)) return true; } catch { }
            string tmp = dest + ".new";
            File.WriteAllBytes(tmp, data);
            Core.MoveFileEx(tmp, dest, Core.MOVEFILE_REPLACE_EXISTING | Core.MOVEFILE_DELAY_UNTIL_REBOOT);
            return false;
        }

        public static void LaunchApp(string dir, bool show, bool autostart)
        {
            if (!show && !autostart) return;
            string args = (show ? "" : "--tray ") + (autostart ? "--setup-autostart" : "");
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "Z-NetUnblock.exe"), args.Trim()) { WorkingDirectory = dir, UseShellExecute = false }); }
            catch { }
        }
    }

    // ------------------------------------------------------------------ uninstall
    static class Uninstaller
    {
        public static int Run(string dir, bool quiet)
        {
            if (!quiet && Core.Ask(
                    "Remove Z-NetUnblock from this PC?\n\nThis turns it off and undoes everything it changed (auto-start, network DNS, Discord fix).",
                    "Uninstall Z-NetUnblock", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return 1;

            var dirs = Core.KnownDirs();
            if (!string.IsNullOrEmpty(dir) && !dirs.Any(d => d.Equals(dir, StringComparison.OrdinalIgnoreCase))) dirs.Insert(0, dir);
            Core.KillAll();
            Core.RestoreDns(dirs.Select(d => Path.Combine(d, "settings.txt")).ToList());
            Core.RemoveHostsBlock();
            Core.RemoveAutostart();
            Core.Run(Path.Combine(Core.Sys, "sc.exe"), "stop WinDivert");

            try { File.Delete(Core.StartMenuLnk); } catch { }
            try { File.Delete(Core.DesktopLnk); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(Core.UninstallKey, false); } catch { }

            bool later = false;
            if (!string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "Z-NetUnblock.exe")))
                later = !DeleteAppFiles(dir);

            if (!quiet)
                Core.Ask(later ? "Z-NetUnblock has been removed. A few files will be deleted after you restart the PC."
                                      : "Z-NetUnblock has been removed.",
                    "Uninstall Z-NetUnblock", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        // Deletes only NetUnblock's own files, never anything else the user put in the folder.
        static bool DeleteAppFiles(string dir)
        {
            bool ok = true;
            var files = new List<string>();
            foreach (var n in new[] { "Z-NetUnblock.exe", "Uninstall.exe", "settings.txt", "custom.txt" }) files.Add(Path.Combine(dir, n));
            foreach (var sub in new[] { "bin", "licenses", "ui", "logs" })
            {
                string d = Path.Combine(dir, sub);
                if (Directory.Exists(d)) files.AddRange(Directory.GetFiles(d, "*", SearchOption.AllDirectories));
            }
            foreach (var f in files)
            {
                if (!File.Exists(f)) continue;
                bool gone = false;
                for (int i = 0; i < 10 && !gone; i++)
                {
                    try { File.Delete(f); gone = true; } catch { Thread.Sleep(300); }
                }
                if (!gone) { Core.MoveFileEx(f, null, Core.MOVEFILE_DELAY_UNTIL_REBOOT); ok = false; }
            }
            foreach (var d in new[] { @"bin\lua", @"bin\g", "bin", @"licenses\g", "licenses", @"ui\z", "ui", "logs" }.Select(x => Path.Combine(dir, x)).Concat(new[] { dir }))
            {
                try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); }
                catch { }
                if (Directory.Exists(d) && !ok) Core.MoveFileEx(d, null, Core.MOVEFILE_DELAY_UNTIL_REBOOT);
            }
            return ok;
        }
    }

    // ------------------------------------------------------------------ moving from NetUnblock
    // NetUnblock (1.x) becomes this app: its Update button downloads this setup and runs it with /quiet.
    // The old copy is removed completely; its settings move over (its mode and theme belong to the G build).
    static class OldNetUnblock
    {
        const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NetUnblock";
        const string Service = "NetUnblock";

        static bool ServiceThere()
        {
            try { return ServiceController.GetServices().Any(x => x.ServiceName == Service); } catch { return false; }
        }

        public static string Dir()
        {
            var tries = new List<string>();
            try { using (var k = Registry.LocalMachine.OpenSubKey(Key)) if (k != null) tries.Add(k.GetValue("InstallLocation") as string); } catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Service))
                {
                    string img = k == null ? "" : (k.GetValue("ImagePath") as string ?? "");
                    int a = img.IndexOf('"'), b = a >= 0 ? img.IndexOf('"', a + 1) : -1;
                    string exe = b > a ? img.Substring(a + 1, b - a - 1) : img.Split(' ')[0];
                    if (exe.EndsWith("nu-engine.exe", StringComparison.OrdinalIgnoreCase)) tries.Add(Path.GetDirectoryName(Path.GetDirectoryName(exe)));
                }
            }
            catch { }
            tries.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NetUnblock"));
            foreach (var d in tries)
                try { if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "NetUnblock.exe"))) return d.TrimEnd('\\'); } catch { }
            return null;
        }

        public static bool Present() { return Dir() != null || ServiceThere(); }
        public static bool HadAutostart() { return ServiceThere(); }

        // Returns the old settings, converted, or null.
        public static string[] Remove()
        {
            string dir = Dir();
            foreach (var n in new[] { "NetUnblock", "nu-engine" })
                foreach (var p in Process.GetProcessesByName(n)) try { p.Kill(); p.WaitForExit(5000); } catch { }
            try
            {
                using (var sc = new ServiceController(Service))
                    if (sc.Status != ServiceControllerStatus.Stopped) { sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)); }
            }
            catch { }
            Core.Run(Path.Combine(Core.Sys, "sc.exe"), "delete " + Service);
            Core.Run(Path.Combine(Core.Sys, "schtasks.exe"), "/Delete /F /TN \"NetUnblock\"");
            foreach (var p in Process.GetProcessesByName("nu-engine")) try { p.Kill(); } catch { }
            Core.RemoveHostsBlock("# NetUnblock-Discord BEGIN", "# NetUnblock-Discord END");
            foreach (var lnk in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.DesktopDirectory })
                try { File.Delete(Path.Combine(Environment.GetFolderPath(lnk), "NetUnblock.lnk")); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(Key, false); } catch { }
            if (dir == null) return null;

            string file = Path.Combine(dir, "settings.txt");
            Core.RestoreDns(new[] { file });   // puts the network's own DNS back
            var conv = new List<string>();
            try
            {
                if (File.Exists(file))
                    foreach (var raw in File.ReadAllLines(file))
                    {
                        string l = raw.Trim();
                        int i = l.IndexOf('=');
                        if (l.Length == 0 || l.StartsWith("dnsbak.") || l.StartsWith("news=")) continue;
                        if (i < 0) { conv.Add("mode.g=" + l); continue; }   // v1.0/1.1: just the mode number
                        string k = l.Substring(0, i), v = l.Substring(i + 1);
                        if (k == "mode" || k == "theme") k += ".g";
                        conv.Add(k + "=" + v);
                    }
            }
            catch { }

            // Only the old app's own files, never anything else in that folder.
            foreach (var n in new[] { "NetUnblock.exe", "Uninstall.exe", "settings.txt", "NetUnblock-Update.exe" })
                DeleteOrLater(Path.Combine(dir, n));
            foreach (var sub in new[] { "bin", "licenses", "ui" })
            {
                string d = Path.Combine(dir, sub);
                try { if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) DeleteOrLater(f); } catch { }
            }
            foreach (var d in new[] { @"bin\lua", "bin", "licenses", "ui", "" }.Select(x => Path.Combine(dir, x)))
            {
                try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
                if (Directory.Exists(d)) Core.MoveFileEx(d, null, Core.MOVEFILE_DELAY_UNTIL_REBOOT);
            }
            return conv.Count > 0 ? conv.ToArray() : null;
        }

        static void DeleteOrLater(string f)
        {
            if (!File.Exists(f)) return;
            try { File.Delete(f); } catch { Core.MoveFileEx(f, null, Core.MOVEFILE_DELAY_UNTIL_REBOOT); }
        }
    }

    // ------------------------------------------------------------------ wizard
    class SetupForm : Form
    {
        static readonly Color Bg = Color.FromArgb(24, 26, 31);
        static readonly Color Panel2 = Color.FromArgb(34, 37, 44);
        static readonly Color Fg = Color.FromArgb(230, 232, 236);
        static readonly Color Muted = Color.FromArgb(150, 156, 168);
        static readonly Color Accent = Color.FromArgb(88, 101, 242);

        Panel welcome, progress, finish;
        TextBox dirBox;
        CheckBox desktopBox, autoBox, openBox;
        RadioButton zBox, gBox;
        Label stepLbl, finishLbl;
        ProgressBar bar;
        Button installBtn, cancelBtn, finishBtn;
        InstallResult result;

        public SetupForm()
        {
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Z-NetUnblock Setup";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 470);
            BackColor = Bg; ForeColor = Fg;
            Font = new Font("Segoe UI", 10f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            PictureBox logo = new PictureBox { Location = new Point(24, 20), Size = new Size(48, 48), SizeMode = PictureBoxSizeMode.Zoom };
            try { logo.Image = new Icon(Icon, 48, 48).ToBitmap(); } catch { }
            var title = new Label { Text = "Z-NetUnblock " + Core.Version, Font = new Font("Segoe UI Semibold", 18f), AutoSize = true, Location = new Point(84, 18) };
            var sub = new Label { Text = "Open blocked games, apps and sites. No VPN, no lag.", ForeColor = Muted, AutoSize = true, Location = new Point(86, 52) };
            Controls.AddRange(new Control[] { logo, title, sub });

            BuildWelcome();
            BuildProgress();
            BuildFinish();
            Show(welcome);
            Shown += delegate { installBtn.Focus(); dirBox.SelectionLength = 0; };
        }

        Panel NewPage()
        {
            var p = new Panel { Location = new Point(0, 90), Size = new Size(560, 380), Visible = false };
            Controls.Add(p);
            return p;
        }

        Button NewButton(string text, bool primary, Point at, int w)
        {
            var b = new Button { Text = text, Location = at, Size = new Size(w, 38), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = primary ? Accent : Panel2, ForeColor = primary ? Color.White : Fg,
                Font = primary ? new Font("Segoe UI Semibold", 11f) : new Font("Segoe UI", 10f) };
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(60, 64, 74);
            return b;
        }

        void Show(Panel p)
        {
            foreach (var x in new[] { welcome, progress, finish }) x.Visible = x == p;
        }

        void BuildWelcome()
        {
            welcome = NewPage();
            string installed = Core.InstalledVersion();
            string existing = Core.InstalledDir();
            var intro = new Label { AutoSize = false, Location = new Point(24, 8), Size = new Size(512, 48), ForeColor = Fg,
                Text = installed != null
                    ? "Z-NetUnblock " + installed + " is installed. Setup will update it to " + Core.Version + ". Your settings are kept."
                    : "Setup will install Z-NetUnblock on this PC. If an older copy is running, it will be closed and its settings kept." };
            var dirLbl = new Label { Text = "Install to:", ForeColor = Muted, AutoSize = true, Location = new Point(24, 66) };
            dirBox = new TextBox { Text = existing ?? Core.DefaultDir, Location = new Point(24, 90), Width = 410, BackColor = Panel2, ForeColor = Fg, BorderStyle = BorderStyle.FixedSingle };
            var browse = NewButton("Browse...", false, new Point(444, 86), 92);
            browse.Height = 32;
            browse.Click += delegate
            {
                using (var f = new FolderBrowserDialog { Description = "Choose a folder. Z-NetUnblock will be installed in a Z-NetUnblock folder inside it." })
                    if (f.ShowDialog(this) == DialogResult.OK) dirBox.Text = Path.Combine(f.SelectedPath, "Z-NetUnblock");
            };
            desktopBox = new CheckBox { Text = "Create a desktop shortcut", Checked = true, AutoSize = true, Location = new Point(24, 136) };
            autoBox = new CheckBox { Text = "Start Z-NetUnblock automatically when Windows starts", Checked = true, AutoSize = true, Location = new Point(24, 164) };
            var buildLbl = new Label { Text = "Engine:", ForeColor = Muted, AutoSize = true, Location = new Point(24, 198) };
            zBox = new RadioButton { Text = "Z build (new look, strongest)", Checked = true, AutoSize = true, Location = new Point(84, 196) };
            gBox = new RadioButton { Text = "G build (classic window)", AutoSize = true, Location = new Point(316, 196) };
            var lic = new LinkLabel { Text = "By installing you agree to the MIT License.", AutoSize = true, Location = new Point(24, 236), LinkColor = Muted, ActiveLinkColor = Fg, LinkArea = new LinkArea(31, 11), ForeColor = Muted };
            lic.LinkClicked += delegate { MessageBox.Show(this, License(), "License", MessageBoxButtons.OK); };

            installBtn = NewButton(installed != null ? "Update" : "Install", true, new Point(316, 318), 120);
            cancelBtn = NewButton("Cancel", false, new Point(446, 318), 90);
            installBtn.Click += delegate { StartInstall(); };
            cancelBtn.Click += delegate { Close(); };
            welcome.Controls.AddRange(new Control[] { intro, dirLbl, dirBox, browse, desktopBox, autoBox, buildLbl, zBox, gBox, lic, installBtn, cancelBtn });
            AcceptButton = installBtn;
        }

        static string License()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
                using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
                {
                    var e = zip.GetEntry("licenses/LICENSE-Z-NetUnblock.txt") ?? zip.Entries.FirstOrDefault(x => x.Name == "LICENSE-Z-NetUnblock.txt");
                    if (e != null) using (var r = new StreamReader(e.Open())) return r.ReadToEnd();
                }
            }
            catch { }
            return "MIT License";
        }

        void BuildProgress()
        {
            progress = NewPage();
            stepLbl = new Label { Text = "Installing...", AutoSize = true, Location = new Point(24, 60), Font = new Font("Segoe UI Semibold", 11f) };
            bar = new ProgressBar { Location = new Point(24, 92), Size = new Size(512, 14), Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30 };
            progress.Controls.AddRange(new Control[] { stepLbl, bar });
        }

        void BuildFinish()
        {
            finish = NewPage();
            finishLbl = new Label { AutoSize = false, Location = new Point(24, 4), Size = new Size(512, 24), Font = new Font("Segoe UI Semibold", 11f), Text = "Z-NetUnblock is installed." };
            var guide = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(24, 34), Size = new Size(512, 268),
                BackColor = Panel2, ForeColor = Fg, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5f), Text = Core.Guide, TabStop = false };
            openBox = new CheckBox { Text = "Open Z-NetUnblock now", Checked = true, AutoSize = true, Location = new Point(24, 326) };
            finishBtn = NewButton("Finish", true, new Point(416, 318), 120);
            finishBtn.Click += delegate
            {
                if (result != null && result.Error == null) Installer.LaunchApp(dirBox.Text, openBox.Checked, result.Autostart);
                Close();
            };
            finish.Controls.AddRange(new Control[] { finishLbl, guide, openBox, finishBtn });
        }

        void StartInstall()
        {
            string dir;
            try { dir = Path.GetFullPath(dirBox.Text.Trim()); }
            catch { MessageBox.Show(this, "That folder path isn't valid.", "Z-NetUnblock Setup"); return; }
            if (Path.GetPathRoot(dir).TrimEnd('\\').Length >= dir.TrimEnd('\\').Length)
            { MessageBox.Show(this, "Choose a folder, not a whole drive.", "Z-NetUnblock Setup"); return; }
            dirBox.Text = dir;
            bool desktop = desktopBox.Checked, auto = autoBox.Checked;
            Installer.Build = gBox.Checked ? "g" : "z";
            Show(progress);
            ControlBox = false;
            var t = new Thread(() =>
            {
                var r = Installer.Install(dir, desktop, auto, s => BeginInvoke(new Action(() => stepLbl.Text = s)));
                BeginInvoke(new Action(() => Done(r)));
            });
            t.IsBackground = true;
            t.Start();
        }

        void Done(InstallResult r)
        {
            result = r;
            ControlBox = true;
            if (r.Error != null)
            {
                finishLbl.Text = "Setup could not finish: " + r.Error;
                finishLbl.ForeColor = Color.FromArgb(231, 76, 60);
                openBox.Checked = false; openBox.Visible = false;
            }
            else if (r.Reboot)
                finishLbl.Text = "Installed. Restart your PC to finish updating.";
            Show(finish);
            AcceptButton = finishBtn;
            finishBtn.Focus();
        }
    }
}
