# Z-NetUnblock (formerly NetUnblock)

A one-click Windows app for getting past **DPI website blocking** on networks that block sites and apps like Discord, Steam and Reddit. It is not a VPN: your traffic does not go through any outside server, so you keep full speed and normal latency.

<p align="center">
  <a href="https://github.com/violet-non-rendered-object/NetUnblock/releases/latest/download/NetUnblock-Setup.exe"><img src="https://img.shields.io/badge/Download%20for%20Windows-NetUnblock--Setup.exe-2ea44f?style=for-the-badge&logo=windows&logoColor=white" alt="Download NetUnblock for Windows"></a>
  <br>
  <sub>Windows 10 / 11 (64-bit) &middot; <a href="https://github.com/violet-non-rendered-object/NetUnblock/releases">All releases</a></sub>
</p>

## Two builds in one app
- **Z build** (default): a new, stronger engine, six animated themes, the smart mode picker, and **Debug / Debug+**.
- **G build**: the classic NetUnblock engine and window.

Choose one in Setup. You can switch any time: in the Z build, **Menu > Build > Switch**; in the G build, the theme panel's **Z BUILD** link. The app restarts on the other engine and keeps your settings. Each build remembers its own mode.

**Coming from NetUnblock 1.x?** Click **Update** in NetUnblock. It installs Z-NetUnblock, carries over your mode, fixes and auto-start, and removes the old copy.

## How to use
1. Download **NetUnblock-Setup.exe** and run it (click **Yes** on the admin prompt). It installs Z-NetUnblock, adds Start menu and optional desktop shortcuts, and keeps your settings when updating.
2. Keep the default mode (**Mode 1 · Max** in the Z build, **Mode 5 · Fixed TTL** in the G build) and switch it **on** with the big switch of your theme.
3. Open a blocked site. If it still doesn't load, click the mode and pick another one, or use **Find the best mode**.
4. Turn on the extras you need:
   - **Run automatically when Windows starts**: keeps the bypass on after every restart.
   - **Discord fix**: Discord text, updates and voice. It also opens X, Medium, Vimeo and Quora on networks where they don't load. Fully quit Discord (tray icon > Quit Discord) and reopen it.
   - **Valorant fix**: Riot Client, Valorant patching and the friends list. Exit the Riot Client from its tray icon and reopen it.
5. Click the window's **X** to hide it in the tray (minimize keeps it on the taskbar); the bypass keeps running. Right-click the tray icon > **Exit** turns everything off. If the icon is under the **^** arrow, drag it onto the taskbar.

### Debug and Debug+ (Z build)
Click the gear icon in the title bar.
- **Debug** checks every part one by one and shows where a problem comes from: administrator rights, engine files, other bypass apps, the packet driver, the engine, the DNS fix, your Wi-Fi's DNS setting, outside DNS, the internet connection, blocked sites (reset by the filter or dropped), the connection rescue, and proxy or VPN.
- **Debug+** runs the same checks and fixes what it can. It stops conflicting apps and restarts the driver, engine or DNS fix. It also tunes the decoy distance and tries every mode until the test sites open.
- **Logs** collects the activity, service state, Windows service errors, network settings and the engine's own log in one text. **Save to Desktop** or **Copy** it, then attach it to an [issue](https://github.com/violet-non-rendered-object/NetUnblock/issues). Turn on **Engine log** first for the most detail.

### Themes
The window is an animated scene with its own switches. In the Z build, open **Menu > Theme** and pick one: **Neon Rain**, **Packet Run**, **Circuit Bloom**, **Orbit Relay**, **Magnet Type** (default) or **Abyss Cable**. Each theme has its own mouse cursor. In the G build, click **◐** in the title bar: **Ember Dusk**, **Title Screen**, **Lantern Night**, **Red Moon** or **Violet Peaks**. The same panel can turn animations off. When the window is minimized or in the tray the animation is paused completely and uses no CPU. (If the WebView2 component that ships with Windows is missing, NetUnblock opens a plain window instead.)

### Which mode? (Z build)
| Mode | Use it when |
|---|---|
| Mode 1 · Max | **Default.** Strongest all-round; start here. |
| Mode 2 · Light | Fewer decoys, lightest on the CPU. |
| Mode 3 · Max + SYN data | An extra trick for stricter filters. |
| Mode 4 · Hostname disguise | Hides the site name between fake ones. |
| Mode 5 · Custom | Your own engine options from `custom.txt` in the app folder. |

### Which mode? (G build)
| Mode | Use it when |
|---|---|
| Mode 1 · Fragment | Try this first if Mode 5 doesn't open a site. |
| Mode 2 · SNI split | Mode 1 doesn't open a site. |
| Mode 3 · Fake packets | Modes 1 and 2 fail. |
| Mode 4 · Basic | Lightest; for networks with simple blocking. |
| Mode 5 · Fixed TTL | **Default. Use it for most games and apps**: game launchers, logins, updates, anti-cheat and stores. Tested working for Valorant, HoYoverse games, Steam, Discord and Reddit. |

### Valorant
1. Turn on **Valorant fix**, keep **Mode 5** and switch NetUnblock on.
2. Exit the Riot Client from its tray icon, then open Valorant again.
3. Don't **Exit** NetUnblock during a match. It switches DNS back and the game disconnects.

NetUnblock only affects logins, updates, chat and Vanguard. In-match traffic doesn't pass through it, so high ping or jitter in a match (in any game) comes from the network itself (weak Wi-Fi, a busy shared network). A cable, 5 GHz Wi-Fi or Valorant's *Network Buffering: Moderate* setting helps there.

### Games (any game, not just Valorant)
Mode 5 is the general setting for games. Keep **Mode 5** on, switch NetUnblock on, then open the game's launcher. It gets the launcher, login, downloads, updates and anti-cheat through.
- **HoYoverse games** (Genshin Impact, Honkai: Star Rail, Zenless Zone Zero): works on Mode 5 with no extra checkbox.
- **Valorant**: also tick **Valorant fix** (see above).
- **A game that still won't log in or update on Mode 5**: pick Mode 1, then Modes 2 to 4. Use **Test sites** to check each one.
- **Not sure which mode?** Click the mode name, then **Find the best mode**. NetUnblock tests the modes and picks the one that works on your network.
- **Is it my game?** Click the bars icon in the title bar, then **Games**, and pick yours to see whether its login, store and servers get through.
- **Lag?** The same window tests your ping, jitter, packet loss and speed, shows your ping to different regions, and can keep a small live ping graph over your game (borderless or windowed mode).
- **Need help?** Open **Activity** from the theme button and click **Copy report**, then paste it in an [issue](https://github.com/violet-non-rendered-object/NetUnblock/issues). It leaves out your name and IP addresses.
- Ping and lag inside a match aren't affected by any Mode; that traffic doesn't pass through NetUnblock.

### Troubleshooting
- **"Windows protected your PC"**: the app isn't code-signed. Click *More info > Run anyway*. If Smart App Control blocks it, it has to be turned off in Windows Security > App & browser control.
- **Nothing opens at all**: try each Mode; some networks only allow one of them.

## What it changes on your PC
- Installs a Windows service named **ZNetUnblock** (only when *Run automatically* is ticked) and a sign-in task that opens the app in the tray.
- Loads the WinDivert network driver while the bypass is on.
- With **Discord fix** or **Valorant fix** ticked, sets your network adapter's DNS to a small DNS server built into the app (127.0.0.1). **Exit** puts your normal DNS back.

## Uninstall
**Settings > Apps > Z-NetUnblock > Uninstall**. It turns Z-NetUnblock off and undoes everything it changed.

## Privacy policy
This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. The one exception: once a day it asks GitHub for the newest version number, so it can offer an update. Updates are only downloaded when you click the button.

## Support the project
India (UPI): `illusiont@ptyes` &middot; Outside India: [Ko-fi](https://ko-fi.com/nonrender77)

## License
Z-NetUnblock is MIT licensed. It includes open-source components under their own licenses; see the `licenses` folder in the download.
