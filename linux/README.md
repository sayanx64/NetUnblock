# NetUnblock for Linux

The Ubuntu version of NetUnblock, the one-click app for getting past **DPI website blocking** (networks that cut
Discord, Steam, Reddit, game launchers...). Like the Windows app it is **not a VPN**: traffic goes straight to the sites, at full speed and normal latency.

It keeps the original's themed window (all five animated themes) and its features: the on/off switch, the five
modes, *Find the best mode*, *Start with Ubuntu*, the *Discord fix*, the tray icon, *Test sites*, the network
tools (ping/jitter/loss/speed, ping by region, *Check my game*, live ping with an overlay), *Activity* with
*Copy report*, and the update check.

## Install

```
cd NetUnblock/linux
sudo ./install.sh
```

Then open **NetUnblock** from the app grid (or run `netunblock`). The first switch-on runs *Find the best mode*.

Uninstall: `sudo /opt/netunblock/uninstall.sh` (undoes every change listed below).

## How it works

| Windows original | This port |
|---|---|
| GoodbyeDPI engine on the WinDivert driver | zapret's `nfqws` on NFQUEUE (built from pinned source by `engine/build.sh`) |
| engine run by the app / a Windows service | `netunblock.service`, a small root service the window talks to over a Unix socket |
| WebView2 window | the same page (`ui/index.html`, built from upstream by `ui/build_ui.py`) in WebKitGTK |
| adapter DNS switched to 127.0.0.1 | systemd-resolved routes Discord names to the local redirect server |

The modes, translated flag by flag from GoodbyeDPI (see `netunblock/modes.py`):

| Mode | GoodbyeDPI | nfqws |
|---|---|---|
| 1 · Fragment | `-5 -e1 --native-frag --reverse-frag` | decoy with auto TTL (server hops − 4, as GoodbyeDPI's `1-4-10`), TLS split at 1 / HTTP at 2, reversed |
| 2 · SNI split | `-9 --frag-by-sni` | bad-seq/checksum decoys, split before the server name, QUIC blocked |
| 3 · Fake packets | `-9 --fake-gen=5 --fake-from-hex=160301` | as Mode 4 with GoodbyeDPI's 6 nameless decoys (`16 03 01` + 5 random blobs, new each start) |
| 4 · Basic | `-9` | bad-seq/checksum decoys, split at 2, reversed, QUIC blocked |
| 5 · Fixed TTL (default) | `-5 --set-ttl N -e1 ...` | as Mode 1 with decoy TTL N = the measured distance to the filter (4–12) |

The decoys are byte-for-byte GoodbyeDPI's: a TLS hello and an HTTP request for `www.w3.org`. (nfqws's own
default decoy names a random site, and filters that judge a connection by its first hello then block it.)

Like the patched original engine, every TCP port is covered: the first packets of each new outgoing connection
go to nfqws, which acts on TLS ClientHellos and HTTP requests whatever the port. Private and Tailscale/CGNAT
addresses are left alone.

## Differences from the Windows version

- **No Valorant fix.** Valorant and League of Legends don't run on Linux (Riot's Vanguard anti-cheat), so the
  switch is hidden and they are left out of *Check my game*.
- **Discord fix and encrypted DNS.** Only Discord names go to the local DNS server; every other lookup keeps
  using your DNS as configured (DNS-over-TLS keeps working). Only on networks that block Cloudflare's 162.159.x.x
  range do all lookups go through it (as in the original), and the Activity log says so.
- **Update button** tells you when there is a new release and opens its notes; it can't install it (update
  with `git pull && sudo ./install.sh`).
- **Ping overlay** is an X11 (XWayland) window: GNOME doesn't let Wayland windows stay on top. It shows over
  games running through XWayland, which is most Steam/Proton games, not over native-Wayland ones.
- **Start with Ubuntu**: the service starts the bypass at boot; a login entry opens the app in the tray.

## What it changes on your system

- `/opt/netunblock` (the app), `netunblock.service`, a desktop entry and icon, `/usr/local/bin/netunblock`.
- `/etc/netunblock/users`: the accounts allowed to control the service (the one that ran the installer).
- While it is **on**: an nftables table `inet netunblock`.
- With **Discord fix**: a marked block in `/etc/hosts`, and while the app runs,
  `/etc/systemd/resolved.conf.d/netunblock.conf`. *Exit* in the tray menu removes the DNS part.
- With **Start with Ubuntu**: `~/.config/autostart/netunblock.desktop`.

## Development

```
python3 -m pytest tests/          # unit + service protocol tests (no root needed)
engine/build.sh                   # rebuild nfqws
python3 ui/build_ui.py            # rebuild ui/index.html from ../src/ui/index.html (install.sh does this)
```

Releases are tagged `linux-vX.Y.Z` (bump `VERSION` in `netunblock/__init__.py`); the app's update check only
looks at those tags. Publish them without *Set as the latest release*, since the Windows app's update check
reads that one.

## Credits and licenses

- NetUnblock, MIT (`../LICENSE`): the window page, themes, icon, mode set, site/game lists and the logic this
  port follows. The Linux code is under the same license.
- zapret by bol-van, MIT (`engine/out/LICENSE-zapret.txt`): the `nfqws` engine.
- GoodbyeDPI by ValdikSS, Apache-2.0 (`data/LICENSE-GoodbyeDPI.txt`): the decoy packets in `netunblock/modes.py`
  are copied from its `src/fakepackets.c`, and the modes follow its options.
