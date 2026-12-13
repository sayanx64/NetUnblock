// Network test: ping, jitter and packet loss over UDP (what game matches use), download and upload speed,
// and how much the ping rises while the connection is busy.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;

namespace NetUnblock
{
    internal sealed class NetTest
    {
        const string SpeedHost = "speed.cloudflare.com";
        const long MaxDown = 60 * 1000 * 1000, MaxUp = 60 * 1000 * 1000;   // the most data a full test may use
        const int Seconds = 6, Streams = 4, Probes = 40;
        // Public servers that answer a tiny UDP question (STUN). Campus networks often drop normal pings.
        static readonly string[,] Servers = { { "stun.l.google.com", "19302" }, { "stun1.l.google.com", "3478" }, { "global.stun.twilio.com", "3478" }, { "stun.cloudflare.com", "3478" } };

        public sealed class Pings
        {
            public List<double> Ms = new List<double>();   // -1 = lost
            IEnumerable<double> Ok { get { return Ms.Where(x => x >= 0); } }
            public bool Any { get { return Ok.Any(); } }
            public double Median { get { var a = Ok.OrderBy(x => x).ToArray(); return a.Length == 0 ? -1 : a[a.Length / 2]; } }
            public double Max { get { return Any ? Ok.Max() : -1; } }
            public double Loss { get { return Ms.Count == 0 ? 0 : 100.0 * Ms.Count(x => x < 0) / Ms.Count; } }
            // average change from one reply to the next
            public double Jitter { get { var a = Ok.ToArray(); return a.Length < 2 ? 0 : Enumerable.Range(1, a.Length - 1).Average(i => Math.Abs(a[i] - a[i - 1])); } }
        }

        readonly Action<string> show;   // JSON for the page
        readonly Action<string> log;
        volatile bool stop;
        Pings idle; bool udp = true; double loaded = -1, down = -1, up = -1; string phase = "", verdict = ""; int level; bool full;

        public NetTest(Action<string> show, Action<string> log) { this.show = show; this.log = log; }
        public void Cancel() { stop = true; }

        static string N(double v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }

        void Push()
        {
            string bars = idle == null ? "" : string.Join(",", idle.Ms.ToArray().Select(N));
            bool any = idle != null && idle.Any;
            show("{\"phase\":\"" + phase + "\",\"full\":" + (full ? "true" : "false") + ",\"udp\":" + (udp ? "true" : "false") + ",\"bars\":[" + bars + "]" +
                 ",\"ping\":" + N(any ? idle.Median : -1) + ",\"jitter\":" + N(any ? idle.Jitter : -1) + ",\"loss\":" + N(idle == null || idle.Ms.Count == 0 ? -1 : idle.Loss) +
                 ",\"down\":" + N(down) + ",\"up\":" + N(up) + ",\"loaded\":" + N(loaded) + ",\"level\":" + level + ",\"verdict\":\"" + verdict + "\"}");
        }

        public void Run(bool withSpeed)
        {
            full = withSpeed;
            try
            {
                phase = "ping"; Push();
                var server = FindServer(() => stop);
                udp = server != null;
                idle = new Pings();
                if (udp) Ping(server, idle, () => idle.Ms.Count >= Probes, true);
                else TcpPing(idle);
                if (stop) return;
                if (withSpeed && idle.Any)
                {
                    phase = "down"; Push();
                    var busy = new Pings();
                    bool done = false;
                    Thread p = null;
                    if (udp) { p = new Thread(() => { try { Ping(server, busy, () => done, false); } catch { } }) { IsBackground = true }; p.Start(); }
                    down = Transfer(false);
                    done = true;
                    if (p != null) p.Join(3000);
                    if (down > 0 && busy.Ms.Count >= 10) loaded = busy.Median;
                    if (stop) return;
                    phase = "up"; Push();
                    up = Transfer(true);
                }
            }
            catch (Exception ex) { log("Network test: " + ex.Message); }
            finally
            {
                if (!stop)
                {
                    Judge();
                    phase = "done"; Push();
                    if (idle != null && idle.Any)
                        log("Network test: ping " + N(Math.Round(idle.Median)) + " ms, jitter " + N(idle.Jitter) + " ms, loss " + N(idle.Loss) + "%" + (udp ? "" : " (UDP blocked)") +
                            (down >= 0 ? ", download " + N(down) + " Mbps" : "") + (up >= 0 ? ", upload " + N(up) + " Mbps" : "") +
                            (loaded >= 0 ? ", ping while downloading " + N(Math.Round(loaded)) + " ms" : ""));
                    log("Network test: " + verdict);
                }
            }
        }

        void Judge()
        {
            if (idle == null || !idle.Any) { level = 2; verdict = "No connection. Check your Wi-Fi or cable."; }
            else if (!udp) { level = 2; verdict = "This network blocks UDP. Logins can work, but most online matches will not."; }
            else if (idle.Loss >= 3) { level = 2; verdict = "Packets are getting lost. Expect rubber-banding and disconnects. Move closer to the router or use a cable."; }
            else if (idle.Jitter > 20) { level = 1; verdict = "Your ping is jumping around. Expect lag spikes."; }
            else if (idle.Median > 120) { level = 1; verdict = "Stable, but the ping is high for fast games."; }
            else if (loaded >= 0 && loaded - idle.Median > 60) { level = 1; verdict = "Good for games, but ping rises while something downloads. Pause downloads when you play."; }
            else if (down >= 0 && down < 3) { level = 1; verdict = "Good for matches, but downloads and streaming will be slow."; }
            else { level = 0; verdict = "Good for online games."; }
        }

        // ---------- UDP ping ----------
        internal static byte[] Question(int seq)
        {
            var b = new byte[20];
            b[1] = 1; b[4] = 0x21; b[5] = 0x12; b[6] = 0xA4; b[7] = 0x42;
            Guid.NewGuid().ToByteArray().Take(10).ToArray().CopyTo(b, 8);
            b[18] = (byte)(seq >> 8); b[19] = (byte)seq;
            return b;
        }

        internal static IPEndPoint FindServer(Func<bool> stop)
        {
            for (int i = 0; i < Servers.GetLength(0) && !stop(); i++)
            {
                try
                {
                    var ip = Dns.GetHostAddresses(Servers[i, 0]).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                    if (ip == null) continue;
                    var ep = new IPEndPoint(ip, int.Parse(Servers[i, 1]));
                    using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                    {
                        s.ReceiveTimeout = 700;
                        s.Connect(ep);
                        for (int n = 0; n < 3; n++)
                            try { s.Send(Question(n)); if (s.Receive(new byte[512]) >= 20) return ep; } catch (SocketException) { }
                    }
                }
                catch { }
            }
            return null;
        }

        // One question every 100 ms; replies are matched by number, so a late one is not mistaken for the next.
        void Ping(IPEndPoint server, Pings to, Func<bool> finished, bool live)
        {
            using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                s.Connect(server);
                var sent = new Dictionary<int, double>();
                var got = new Dictionary<int, double>();
                var clock = Stopwatch.StartNew();
                var buf = new byte[512];
                int seq = 0;
                double next = 0, end = -1;
                while (!stop)
                {
                    double now = clock.Elapsed.TotalMilliseconds;
                    if (end < 0 && now >= next)
                    {
                        sent[seq] = now;
                        try { s.Send(Question(seq)); } catch (SocketException) { }
                        seq++; next = now + 100;
                        // anything older than a second counts as lost
                        lock (to.Ms) { to.Ms = Enumerable.Range(0, seq).Where(i => got.ContainsKey(i) || now - sent[i] > 1000).Select(i => got.ContainsKey(i) ? got[i] : -1).ToList(); }
                        if (live) Push();
                        if (finished()) end = now;
                    }
                    if (end >= 0 && now - end > 1000) break;
                    try
                    {
                        if (!s.Poll(5000, SelectMode.SelectRead)) continue;
                        int n = s.Receive(buf);
                        double at = clock.Elapsed.TotalMilliseconds;
                        if (n < 20) continue;
                        int id = (buf[18] << 8) | buf[19];
                        if (sent.ContainsKey(id) && !got.ContainsKey(id) && at - sent[id] <= 1000) got[id] = at - sent[id];
                    }
                    catch (SocketException) { }
                }
                to.Ms = Enumerable.Range(0, seq).Select(i => got.ContainsKey(i) ? got[i] : -1).ToList();
            }
        }

        // UDP is blocked: time plain connections instead.
        void TcpPing(Pings to)
        {
            IPAddress ip;
            try { ip = Dns.GetHostAddresses("www.google.com").First(a => a.AddressFamily == AddressFamily.InterNetwork); } catch { return; }
            for (int i = 0; i < 15 && !stop; i++)
            {
                double ms = -1;
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                    try
                    {
                        var w = Stopwatch.StartNew();
                        var ar = s.BeginConnect(ip, 443, null, null);
                        if (ar.AsyncWaitHandle.WaitOne(1500)) { s.EndConnect(ar); ms = w.Elapsed.TotalMilliseconds; }
                    }
                    catch { }
                to.Ms = to.Ms.Concat(new[] { ms }).ToList();
                Push();
                Thread.Sleep(100);
            }
        }

        // ---------- speed ----------
        // Some networks block part of a server's addresses: skip a dead one after 2 s instead of Windows' 21 s.
        static TcpClient Connect(string host)
        {
            foreach (var ip in Dns.GetHostAddresses(host).Where(a => a.AddressFamily == AddressFamily.InterNetwork))
            {
                var c = new TcpClient { ReceiveTimeout = 8000, SendTimeout = 8000 };
                var ar = c.BeginConnect(ip, 443, null, null);
                if (ar.AsyncWaitHandle.WaitOne(2000) && c.Connected) return c;
                c.Close();
            }
            throw new IOException("no connection");
        }

        // Several connections at once for a few seconds. The first second (ramp-up) is not counted.
        double Transfer(bool upload)
        {
            long total = 0, limit = upload ? MaxUp : MaxDown;
            bool over = false;
            var open = new List<TcpClient>();
            var ts = Enumerable.Range(0, Streams).Select(i => new Thread(() =>
            {
                var buf = new byte[32768];
                if (upload) new Random(i).NextBytes(buf);
                int fails = 0;
                while (!over && !stop && fails < 3)
                    try
                    {
                        const int size = 10 * 1000 * 1000;   // the server refuses more in one go
                        using (var c = Connect(SpeedHost))
                        using (var s = new SslStream(c.GetStream()))
                        {
                            lock (open) open.Add(c);
                            if (over) return;
                            s.AuthenticateAsClient(SpeedHost, null, (SslProtocols)3072, false);   // TLS 1.2
                            var head = Encoding.ASCII.GetBytes((upload ? "POST /__up" : "GET /__down?bytes=" + size) + " HTTP/1.1\r\nHost: " + SpeedHost +
                                "\r\nUser-Agent: Mozilla/5.0\r\nConnection: close\r\n" + (upload ? "Content-Type: application/octet-stream\r\nContent-Length: " + size + "\r\n" : "") + "\r\n");
                            s.Write(head, 0, head.Length);
                            if (upload)
                                for (int left = size; left > 0 && !over && !stop; ) { int n = Math.Min(buf.Length, left); s.Write(buf, 0, n); left -= n; Interlocked.Add(ref total, n); }
                            else
                            {
                                int n = s.Read(buf, 0, buf.Length);
                                if (!Encoding.ASCII.GetString(buf, 0, n).StartsWith("HTTP/1.1 200")) { fails++; Thread.Sleep(300); continue; }
                                while (!over && !stop && (n = s.Read(buf, 0, buf.Length)) > 0) Interlocked.Add(ref total, n);
                            }
                        }
                    }
                    catch { fails++; }
            }) { IsBackground = true }).ToArray();
            foreach (var t in ts) t.Start();

            for (int w = 0; w < 80 && !stop && Interlocked.Read(ref total) == 0 && ts.Any(t => t.IsAlive); w++) Thread.Sleep(100);
            var clock = Stopwatch.StartNew();
            long at1 = -1; double t1 = 0, mbps = -1;
            while (!stop && clock.Elapsed.TotalSeconds < Seconds + 1 && Interlocked.Read(ref total) < limit && ts.Any(t => t.IsAlive))
            {
                Thread.Sleep(200);
                double now = clock.Elapsed.TotalSeconds; long sum = Interlocked.Read(ref total);
                if (at1 < 0) { if (now >= 1) { at1 = sum; t1 = now; } else if (sum > 0) mbps = sum * 8 / 1e6 / now; }
                else if (now - t1 >= 0.4) mbps = (sum - at1) * 8 / 1e6 / (now - t1);
                if (upload) up = mbps; else down = mbps;
                Push();
            }
            over = true;
            lock (open) foreach (var c in open) try { c.Close(); } catch { }
            return Interlocked.Read(ref total) == 0 ? -1 : mbps;
        }
    }
}
