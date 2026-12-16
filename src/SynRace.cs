using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace NetUnblock
{
    // Some networks silently drop a share of new connections: every packet of the unlucky connection is lost,
    // retries included, while a new connection to the same server has a fair chance. Games then sit on
    // "connecting..." until their own timeout. When a connection gets no answer for a moment, this opens the
    // same connection again from a few other local ports, and the first one to get through is handed to the
    // program as if its own attempt had been answered (its port numbers are swapped on the way in and out).
    internal sealed class SynRace
    {
        // ---- WinDivert 2.x (bin\WinDivert.dll, the driver the engine already uses) ----
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
        [DllImport("WinDivert.dll", CharSet = CharSet.Ansi)] static extern IntPtr WinDivertOpen(string filter, int layer, short priority, ulong flags);
        [DllImport("WinDivert.dll")] static extern bool WinDivertRecv(IntPtr h, byte[] pkt, uint len, out uint got, byte[] addr);
        [DllImport("WinDivert.dll")] static extern bool WinDivertSend(IntPtr h, byte[] pkt, uint len, out uint sent, byte[] addr);
        [DllImport("WinDivert.dll")] static extern bool WinDivertHelperCalcChecksums(byte[] pkt, uint len, byte[] addr, ulong flags);
        [DllImport("WinDivert.dll")] static extern bool WinDivertShutdown(IntPtr h, int how);
        [DllImport("WinDivert.dll")] static extern bool WinDivertClose(IntPtr h);
        static readonly IntPtr Invalid = new IntPtr(-1);
        const int AddrLen = 80;

        // The rewriter must see a connection's packets before the racer, so the racer's own packets skip it.
        const short PrioRewrite = 1001, PrioRace = 1000;
        const int AltFirst = 37000, AltLast = 37999;          // local ports the extra attempts come from
        const int Copies = 4, MaxFlows = 40;
        static readonly int[] RoundsMs = { 400, 1400, 3000 };   // a round of attempts after each of these waits

        class Attempt
        {
            public uint Ip; public int Port, Local;              // remote address, remote port, the program's local port
            public byte[] Syn, Addr; public DateTime Start; public int Round;
            public List<int> Alts = new List<int>();
            public bool Done;
        }
        class Flow { public byte[] Syn, Addr; public uint Ip; public int Port, Local, Alt; public DateTime Last; public bool Closing; public DateTime ClosedAt; }

        readonly object gate = new object();
        readonly Dictionary<string, Attempt> pending = new Dictionary<string, Attempt>();   // ip:port:local
        readonly Dictionary<int, Attempt> byAlt = new Dictionary<int, Attempt>();           // alt port -> attempt
        readonly Dictionary<int, Flow> byAltFlow = new Dictionary<int, Flow>();             // alt port -> won flow
        readonly Dictionary<string, Flow> byLocal = new Dictionary<string, Flow>();         // ip:port:local -> won flow
        readonly Dictionary<int, DateTime> resting = new Dictionary<int, DateTime>();       // alt ports cooling down
        int nextAlt = AltFirst;

        IntPtr race = Invalid, rewrite = Invalid;
        volatile bool running;
        volatile int gen;
        readonly Action<string> log;
        public int Raced, Rescued;   // connections retried, and how many the extra ports saved

        public SynRace(Action<string> logger) { log = logger; }
        public bool Running { get { return running; } }

        public bool Start(string binDir)
        {
            if (running) return true;
            try { LoadLibrary(Path.Combine(binDir, "WinDivert.dll")); } catch { }
            try
            {
                race = WinDivertOpen(
                    "ip and tcp and !loopback and (" +
                    "(outbound and tcp.Syn and !tcp.Ack and (tcp.SrcPort < " + AltFirst + " or tcp.SrcPort > " + AltLast + ")) or " +
                    "(inbound and tcp.Syn and tcp.Ack) or (inbound and tcp.Rst) or " +
                    "(inbound and tcp.DstPort >= " + AltFirst + " and tcp.DstPort <= " + AltLast + "))",
                    0, PrioRace, 0);
            }
            catch (Exception ex) { log("Connection rescue could not start: " + ex.Message); return false; }
            if (race == Invalid || race == IntPtr.Zero) { log("Connection rescue could not start (error " + Marshal.GetLastWin32Error() + ")."); race = Invalid; return false; }
            running = true;
            int my = ++gen;
            IntPtr h0 = race;
            new Thread(() => Loop(h0, my)) { IsBackground = true, Name = "SynRace" }.Start();
            new Thread(() => Timer(my)) { IsBackground = true, Name = "SynRaceTimer" }.Start();
            return true;
        }

        public void Stop()
        {
            if (!running) return;
            running = false;
            IntPtr r, w;
            lock (gate) { r = race; w = rewrite; race = rewrite = Invalid; pending.Clear(); byAlt.Clear(); byAltFlow.Clear(); byLocal.Clear(); }
            if (r != Invalid) WinDivertClose(r);
            if (w != Invalid) WinDivertShutdown(w, 3);   // its loop closes it
        }

        static string Key(uint ip, int port, int local) { return ip + ":" + port + ":" + local; }

        static bool Private(uint ip)   // ip in network order as read from the packet, high byte first
        {
            uint a = ip >> 24, b = (ip >> 16) & 255;
            return a == 10 || a == 127 || a == 0 || a >= 224 || (a == 172 && b >= 16 && b < 32) || (a == 192 && b == 168) || (a == 169 && b == 254) || (a == 100 && b >= 64 && b < 128);
        }

        static uint SynSeq(byte[] syn) { return U32(syn, (syn[0] & 15) * 4 + 4); }
        static uint U32(byte[] p, int o) { return (uint)(p[o] << 24 | p[o + 1] << 16 | p[o + 2] << 8 | p[o + 3]); }
        static int U16(byte[] p, int o) { return p[o] << 8 | p[o + 1]; }
        static void W16(byte[] p, int o, int v) { p[o] = (byte)(v >> 8); p[o + 1] = (byte)v; }
        static void W32(byte[] p, int o, uint v) { p[o] = (byte)(v >> 24); p[o + 1] = (byte)(v >> 16); p[o + 2] = (byte)(v >> 8); p[o + 3] = (byte)v; }

        void Send(IntPtr h, byte[] p, int len, byte[] addr)
        {
            uint n;
            WinDivertHelperCalcChecksums(p, (uint)len, addr, 0);
            WinDivertSend(h, p, (uint)len, out n, addr);
        }

        bool Live(int my) { return running && gen == my; }

        void Loop(IntPtr h, int my)
        {
            var buf = new byte[65535];
            var addr = new byte[AddrLen];
            while (Live(my))
            {
                uint got;
                if (!WinDivertRecv(h, buf, (uint)buf.Length, out got, addr))
                {
                    if (!Live(my) || race != h) break;   // closed: this loop's handle is gone
                    continue;
                }
                int len = (int)got;
                try { if (!Handle(h, buf, len, addr)) continue; } catch { }
                uint n;
                WinDivertSend(h, buf, (uint)len, out n, addr);   // pass it on unchanged
            }
        }

        // Returns true when the packet should simply be passed on.
        bool Handle(IntPtr h, byte[] p, int len, byte[] addr)
        {
            if (len < 20 || (p[0] >> 4) != 4) return true;
            int ihl = (p[0] & 15) * 4, t = ihl;
            if (len < t + 20) return true;
            uint src = U32(p, 12), dst = U32(p, 16);
            int sport = U16(p, t), dport = U16(p, t + 2);
            byte flags = p[t + 13];
            bool syn = (flags & 2) != 0, ack = (flags & 16) != 0, rst = (flags & 4) != 0, fin = (flags & 1) != 0;
            bool inbound = (addr[10] & 2) == 0;   // Outbound is bit 17 of the flags word that starts at byte 8

            if (!inbound)
            {
                // A program's new connection: remember it, so it can be raced if nothing answers.
                if (!syn || ack || Private(dst)) return true;
                string k = Key(dst, dport, sport);
                lock (gate)
                {
                    if (byLocal.ContainsKey(k)) return false;   // already answered through another port: drop its resends
                    Attempt old;
                    if (pending.TryGetValue(k, out old) && SynSeq(old.Syn) != U32(p, t + 4)) pending.Remove(k);
                    if (!pending.ContainsKey(k) && pending.Count < 200)
                    {
                        var syncopy = new byte[len]; Array.Copy(p, syncopy, len);
                        pending[k] = new Attempt { Ip = dst, Port = dport, Local = sport, Syn = syncopy, Addr = (byte[])addr.Clone(), Start = DateTime.UtcNow };
                    }
                }
                return true;
            }

            // Inbound from here on: src = the server.
            if (dport >= AltFirst && dport <= AltLast)
            {
                lock (gate)
                {
                    Flow f;
                    if (byAltFlow.TryGetValue(dport, out f) && f.Ip == src && f.Port == sport)
                    {
                        W16(p, t + 2, f.Local);
                        f.Last = DateTime.UtcNow;
                        if (rst || fin) { f.Closing = true; f.ClosedAt = DateTime.UtcNow; }
                        Send(h, p, len, addr);
                        return false;
                    }
                    Attempt a;
                    if (byAlt.TryGetValue(dport, out a) && a.Ip == src && a.Port == sport)
                    {
                        if (rst)
                        {
                            // refused: this port is free again soon
                            byAlt.Remove(dport); resting[dport] = DateTime.UtcNow.AddSeconds(-180);
                            return false;
                        }
                        if (!(syn && ack)) return false;
                        uint acked = U32(p, t + 8);
                        if (a.Done || acked != SynSeq(a.Syn) + 1) { Reset(h, a.Syn, a.Addr, a.Port, dport, acked); return false; }
                        // This extra attempt got through first: it becomes the program's connection.
                        var flow = new Flow { Syn = a.Syn, Addr = a.Addr, Ip = a.Ip, Port = a.Port, Local = a.Local, Alt = dport, Last = DateTime.UtcNow };
                        string lk = Key(a.Ip, a.Port, a.Local);
                        byAltFlow[dport] = flow;
                        byLocal[lk] = flow;
                        // outgoing packets must be swapped before the program answers
                        if (!ReopenRewrite())
                        {
                            byAltFlow.Remove(dport); byLocal.Remove(lk);
                            Reset(h, a.Syn, a.Addr, a.Port, dport, acked);
                            return false;
                        }
                        a.Done = true;
                        pending.Remove(lk);
                        Rescued++;
                        W16(p, t + 2, a.Local);
                        Send(h, p, len, addr);
                        return false;
                    }
                }
                return true;   // not ours (some other program on these ports)
            }

            if (rst)
            {
                // the server refused the program's attempt: nothing to rescue
                lock (gate) pending.Remove(Key(src, sport, dport));
                return true;
            }
            if (syn && ack)
            {
                lock (gate)
                {
                    string k = Key(src, sport, dport);
                    Attempt a;
                    if (pending.TryGetValue(k, out a))
                    {
                        a.Done = true;           // answered normally; any extra attempts are closed as they answer
                        pending.Remove(k);
                    }
                    else
                    {
                        Flow f;
                        if (byLocal.TryGetValue(k, out f))
                        {
                            // The program's own attempt came through after another port already won: close it on the server.
                            Reset(h, f.Syn, f.Addr, f.Port, f.Local, U32(p, t + 8));
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        // Close an attempt nobody needs: a reset from local port `local`, numbered as the server expects.
        void Reset(IntPtr h, byte[] syn, byte[] addr, int port, int local, uint seq)
        {
            var r = new byte[40];
            r[0] = 0x45; W16(r, 2, 40); r[6] = 0x40; r[8] = 64; r[9] = 6;
            Array.Copy(syn, 12, r, 12, 8);                   // same addresses as the original attempt
            W16(r, 20, local); W16(r, 22, port);
            W32(r, 24, seq);
            r[32] = 0x50; r[33] = 0x04;                      // header length 20, RST
            Send(h, r, 40, (byte[])addr.Clone());
        }

        void Timer(int my)
        {
            while (Live(my))
            {
                Thread.Sleep(50);
                var now = DateTime.UtcNow;
                var launch = new List<KeyValuePair<Attempt, List<int>>>();
                bool changed = false;
                IntPtr h;
                lock (gate)
                {
                    h = race;
                    foreach (var k in pending.Keys.ToList())
                    {
                        var a = pending[k];
                        double ms = (now - a.Start).TotalMilliseconds;
                        if (ms > 12000 || a.Done) { pending.Remove(k); continue; }
                        if (a.Round >= RoundsMs.Length || ms < RoundsMs[a.Round]) continue;
                        if (byLocal.Count >= MaxFlows) continue;
                        a.Round++;
                        var ports = new List<int>();
                        for (int i = 0; i < Copies; i++) { int alt = TakeAlt(now); if (alt < 0) break; ports.Add(alt); byAlt[alt] = a; a.Alts.Add(alt); }
                        if (ports.Count > 0) { launch.Add(new KeyValuePair<Attempt, List<int>>(a, ports)); if (a.Round == 1) Raced++; }
                    }
                    // retire attempts and finished connections
                    foreach (var alt in byAlt.Keys.ToList())
                    {
                        var a = byAlt[alt];
                        if ((now - a.Start).TotalSeconds > 15 && !byAltFlow.ContainsKey(alt)) { byAlt.Remove(alt); resting[alt] = now.AddSeconds(-180); }
                    }
                    foreach (var alt in byAltFlow.Keys.ToList())
                    {
                        var f = byAltFlow[alt];
                        if ((f.Closing && (now - f.ClosedAt).TotalSeconds > 60) || (now - f.Last).TotalHours > 2)
                        {
                            byAltFlow.Remove(alt); byLocal.Remove(Key(f.Ip, f.Port, f.Local)); byAlt.Remove(alt);
                            resting[alt] = now; changed = true;
                        }
                    }
                    if (changed) ReopenRewrite();
                }
                if (h == Invalid) continue;
                foreach (var l in launch)
                    foreach (int alt in l.Value)
                    {
                        var s = (byte[])l.Key.Syn.Clone();
                        int t = (s[0] & 15) * 4;
                        W16(s, t, alt);
                        try { Send(h, s, s.Length, (byte[])l.Key.Addr.Clone()); } catch { }
                    }
            }
        }

        int TakeAlt(DateTime now)
        {
            for (int i = 0; i <= AltLast - AltFirst; i++)
            {
                int alt = nextAlt;
                nextAlt = nextAlt >= AltLast ? AltFirst : nextAlt + 1;
                if (byAlt.ContainsKey(alt) || byAltFlow.ContainsKey(alt)) continue;
                DateTime r;
                if (resting.TryGetValue(alt, out r) && (now - r).TotalSeconds < 240) continue;   // the server may still remember it
                resting.Remove(alt);
                return alt;
            }
            return -1;
        }

        // The rewriter catches only the program's packets of connections that were won on another port.
        // Called under the lock. The new handle opens before the old one closes, so nothing slips through.
        bool ReopenRewrite()
        {
            IntPtr old = rewrite;
            if (byAltFlow.Count == 0) { rewrite = Invalid; if (old != Invalid) CloseLater(old); return true; }
            var parts = byAltFlow.Values.Select(f => "(ip.DstAddr == " + Ip(f.Ip) + " and tcp.DstPort == " + f.Port + " and tcp.SrcPort == " + f.Local + ")");
            string filter = "outbound and ip and tcp and (" + string.Join(" or ", parts) + ")";
            IntPtr nh = WinDivertOpen(filter, 0, PrioRewrite, 0);
            if (nh == Invalid || nh == IntPtr.Zero) { log("Connection rescue: could not update its filter."); return false; }
            rewrite = nh;
            new Thread(() => RewriteLoop(nh)) { IsBackground = true, Name = "SynRaceRewrite" }.Start();
            if (old != Invalid) CloseLater(old);
            return true;
        }

        static string Ip(uint ip) { return (ip >> 24) + "." + ((ip >> 16) & 255) + "." + ((ip >> 8) & 255) + "." + (ip & 255); }

        // Stop new packets, let the queued ones through, then close.
        void CloseLater(IntPtr h)
        {
            WinDivertShutdown(h, 1);   // WINDIVERT_SHUTDOWN_RECV: its loop drains the queue and ends
        }

        void RewriteLoop(IntPtr h)
        {
            var buf = new byte[65535];
            var addr = new byte[AddrLen];
            while (true)
            {
                uint got;
                if (!WinDivertRecv(h, buf, (uint)buf.Length, out got, addr)) break;
                int len = (int)got;
                bool pass = true;
                try
                {
                    int t = (buf[0] & 15) * 4;
                    uint dst = U32(buf, 16);
                    int sport = U16(buf, t), dport = U16(buf, t + 2);
                    byte flags = buf[t + 13];
                    Flow f;
                    lock (gate) byLocal.TryGetValue(Key(dst, dport, sport), out f);
                    if (f != null)
                    {
                        if ((flags & 2) != 0 && (flags & 16) == 0) pass = false;   // the program resending its first packet: already answered
                        else
                        {
                            W16(buf, t, f.Alt);
                            f.Last = DateTime.UtcNow;
                            if ((flags & 5) != 0) { f.Closing = true; f.ClosedAt = DateTime.UtcNow; }
                            WinDivertHelperCalcChecksums(buf, got, addr, 0);
                        }
                    }
                }
                catch { }
                uint n;
                if (pass) WinDivertSend(h, buf, got, out n, addr);
            }
            WinDivertClose(h);
        }
    }
}
