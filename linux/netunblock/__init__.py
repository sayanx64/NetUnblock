"""NetUnblock for Linux: a port of NetUnblock (https://github.com/violet-non-rendered-object/NetUnblock).

The upstream Windows app drives GoodbyeDPI on WinDivert; this port drives zapret's nfqws on NFQUEUE,
with the same five modes, fixes and network tools, and reuses the upstream themed window.
"""
UPSTREAM_VERSION = "1.6.0"           # the upstream release this port follows
VERSION = UPSTREAM_VERSION + "-linux1"
UPSTREAM_REPO = "violet-non-rendered-object/NetUnblock"
