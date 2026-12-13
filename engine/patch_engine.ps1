# Four fixes to the official GoodbyeDPI 0.2.3rc3 x86_64 engine (each verified by its surrounding
# bytes, so nothing else is ever patched). engine/build.sh makes the same changes in the source.
#
# 1. Recognize every TLS ClientHello record version (16 03 00..03), not only 3.1 and 3.3.
#    Older game clients (EA's Blaze games, e.g. A Way Out) label records 3.0 or 3.2; the engine
#    skipped them, so the network saw the server name and cut them.
#    memcmp(packet, "\x16\x03\x01", 3) -> length 2.
#
# 2. Plain HTTP on extra ports. The HTTPS branch takes every packet on a port other than 80 and,
#    when it is not a ClientHello, does nothing, so the HTTP branch (-w) never ran there. EA's ping
#    check (port 3658) is plain HTTP and gets a "Web Page Blocked" page. Now a non-ClientHello
#    packet falls through to the HTTP branch, exactly as on port 80.
#    jne <end> after the ClientHello check -> jne <start of HTTP branch>.
#
# 3. Every port. The packet filter only took ports 80 and 443 plus at most ~40 extra ones (--port), but
#    the network reads the server name on all of them. The filter text now also takes any packet
#    that starts like a TLS ClientHello or a plain web request, whatever the port. Spaces are
#    squeezed out so it fits in the old text's place.
#
# 4. The second ClientHello. Some servers (Roblox, Xbox sign-in, Minecraft, everything on Azure Front Door)
#    answer a TLS 1.3 hello with "try again with another key". The second hello carries the name again but
#    starts with a ChangeCipherSpec record (14 03 03 00 01 01 16 03), so it went out unprotected.
#    The second memcmp ("\x16\x03\x03", already covered by fix 1) now looks for exactly those 8 bytes.
param([Parameter(Mandatory = $true)][string]$Exe)
$ErrorActionPreference = 'Stop'
$b = [IO.File]::ReadAllBytes($Exe)

function Set-Patch([int]$off, [byte[]]$orig, [byte[]]$new, [string]$what) {
    $cur = [byte[]]$script:b[$off..($off + $orig.Length - 1)]
    if (-not (Compare-Object $cur $new -SyncWindow 0)) { Write-Host "engine: $what already patched"; return }
    if (Compare-Object $cur $orig -SyncWindow 0) { throw "engine binary is not the expected GoodbyeDPI 0.2.3rc3 build ($what); not patching" }
    for ($i = 0; $i -lt $new.Length; $i++) { $script:b[$off + $i] = $new[$i] }
    Write-Host "engine: patched $what"
}

# mov r8d,3 ; lea rdx,[rip+0x5b86] ("\x16\x03\x01") ; mov rcx,r11
Set-Patch 0xd7eb ([byte[]](0x41,0xb8,0x03,0x00,0x00,0x00,0x48,0x8d,0x15,0x86,0x5b,0x00,0x00,0x4c,0x89,0xd9)) `
                 ([byte[]](0x41,0xb8,0x02,0x00,0x00,0x00,0x48,0x8d,0x15,0x86,0x5b,0x00,0x00,0x4c,0x89,0xd9)) "all TLS record versions"
# test eax,eax ; jne 0xde38 (end)  ->  jne 0xdc1f (HTTP branch: outbound, len > 16, -w / port 80, Host header)
Set-Patch 0xd831 ([byte[]](0x85,0xc0,0x0f,0x85,0xff,0xf9,0xff,0xff)) `
                 ([byte[]](0x85,0xc0,0x0f,0x85,0xe6,0xf7,0xff,0xff)) "plain HTTP on extra ports"
# filter text (replaced in place, rest zero-filled)
$old = '(tcp and !impostor and !loopback #MAXPAYLOADSIZE# and ((inbound and ((((ipv6 or (ip.Id >= 0x0 and ip.Id <= 0xF) #IPID#) and tcp.SrcPort == 80 and tcp.Ack) or ((tcp.SrcPort == 80 or tcp.SrcPort == 443) and tcp.Ack and tcp.Syn)) and (((ip.SrcAddr < 127.0.0.1 or ip.SrcAddr > 127.255.255.255) and (ip.SrcAddr < 10.0.0.0 or ip.SrcAddr > 10.255.255.255) and (ip.SrcAddr < 192.168.0.0 or ip.SrcAddr > 192.168.255.255) and (ip.SrcAddr < 172.16.0.0 or ip.SrcAddr > 172.31.255.255) and (ip.SrcAddr < 169.254.0.0 or ip.SrcAddr > 169.254.255.255)) or ((ipv6.SrcAddr > ::1) and (ipv6.SrcAddr < 2001::0 or ipv6.SrcAddr > 2001:1::0) and (ipv6.SrcAddr < fc00::0 or ipv6.SrcAddr > fe00::0) and (ipv6.SrcAddr < fe80::0 or ipv6.SrcAddr > fec0::0) and (ipv6.SrcAddr < ff00::0 or ipv6.SrcAddr > ffff::0))))) or (outbound and (tcp.DstPort == 80 or tcp.DstPort == 443) and tcp.Ack and (((ip.DstAddr < 127.0.0.1 or ip.DstAddr > 127.255.255.255) and (ip.DstAddr < 10.0.0.0 or ip.DstAddr > 10.255.255.255) and (ip.DstAddr < 192.168.0.0 or ip.DstAddr > 192.168.255.255) and (ip.DstAddr < 172.16.0.0 or ip.DstAddr > 172.31.255.255) and (ip.DstAddr < 169.254.0.0 or ip.DstAddr > 169.254.255.255)) or ((ipv6.DstAddr > ::1) and (ipv6.DstAddr < 2001::0 or ipv6.DstAddr > 2001:1::0) and (ipv6.DstAddr < fc00::0 or ipv6.DstAddr > fe00::0) and (ipv6.DstAddr < fe80::0 or ipv6.DstAddr > fec0::0) and (ipv6.DstAddr < ff00::0 or ipv6.DstAddr > ffff::0))))))'
$new = '(tcp&&!impostor&&!loopback  #MAXPAYLOADSIZE#&&((inbound&&((((ipv6||(ip.Id>=0x0&&ip.Id<=0xF)  #IPID#)&&tcp.SrcPort==80&&tcp.Ack)||(tcp.Ack&&tcp.Syn))&&(((ip.SrcAddr<127.0.0.1||ip.SrcAddr>127.255.255.255)&&(ip.SrcAddr<10.0.0.0||ip.SrcAddr>10.255.255.255)&&(ip.SrcAddr<192.168.0.0||ip.SrcAddr>192.168.255.255)&&(ip.SrcAddr<172.16.0.0||ip.SrcAddr>172.31.255.255)&&(ip.SrcAddr<169.254.0.0||ip.SrcAddr>169.254.255.255))||((ipv6.SrcAddr>::1)&&(ipv6.SrcAddr<2001::0||ipv6.SrcAddr>2001:1::0)&&(ipv6.SrcAddr<fc00::0||ipv6.SrcAddr>fe00::0)&&(ipv6.SrcAddr<fe80::0||ipv6.SrcAddr>fec0::0)&&(ipv6.SrcAddr<ff00::0||ipv6.SrcAddr>ffff::0)))))||(outbound&&(tcp.DstPort==80||tcp.DstPort==443||(tcp.Payload[0]==0x16&&tcp.Payload[1]==3&&tcp.Payload[5]==1)||(tcp.Payload32[0]==0x14030300&&tcp.Payload[6]==22)||tcp.Payload32[0]==0x47455420||tcp.Payload32[0]==0x504F5354||tcp.Payload32[0]==0x48454144||tcp.Payload32[0]==0x50555420)&&tcp.Ack&&(((ip.DstAddr<127.0.0.1||ip.DstAddr>127.255.255.255)&&(ip.DstAddr<10.0.0.0||ip.DstAddr>10.255.255.255)&&(ip.DstAddr<192.168.0.0||ip.DstAddr>192.168.255.255)&&(ip.DstAddr<172.16.0.0||ip.DstAddr>172.31.255.255)&&(ip.DstAddr<169.254.0.0||ip.DstAddr>169.254.255.255))||((ipv6.DstAddr>::1)&&(ipv6.DstAddr<2001::0||ipv6.DstAddr>2001:1::0)&&(ipv6.DstAddr<fc00::0||ipv6.DstAddr>fe00::0)&&(ipv6.DstAddr<fe80::0||ipv6.DstAddr>fec0::0)&&(ipv6.DstAddr<ff00::0||ipv6.DstAddr>ffff::0))))))'
$text = [Text.Encoding]::ASCII.GetBytes($new.PadRight($old.Length, [char]0))
# the 8 bytes fix 4 compares with sit in the unused end of the filter text
$second = [byte[]](0x14,0x03,0x03,0x00,0x01,0x01,0x16,0x03)
[Array]::Copy($second, 0, $text, $text.Length - 8, 8)
Set-Patch 0xf5f0 ([Text.Encoding]::ASCII.GetBytes($old)) $text "every port"
# mov r8d,3 ; lea rdx,[rip+0x5b5e] ("\x16\x03\x03")  ->  mov r8d,8 ; lea rdx,[the 8 bytes above]
Set-Patch 0xd817 ([byte[]](0x41,0xb8,0x03,0x00,0x00,0x00,0x48,0x8d,0x15,0x5e,0x5b,0x00,0x00)) `
                 ([byte[]](0x41,0xb8,0x08,0x00,0x00,0x00,0x48,0x8d,0x15) + [BitConverter]::GetBytes([int](0x1400119f0 + $old.Length - 8 - 0x14000e424))) "second ClientHello"
[IO.File]::WriteAllBytes($Exe, $b)
