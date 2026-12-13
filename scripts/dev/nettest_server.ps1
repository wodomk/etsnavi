# Serwer testowy dla nettest.exe: nasluchuje na 5555 i odpowiada "PONG".
$l = [System.Net.Sockets.TcpListener]::new([System.Net.IPAddress]::Any, 5555)
$l.Start()
$deadline = (Get-Date).AddSeconds(1800)
while ((Get-Date) -lt $deadline) {
    if (-not $l.Pending()) { Start-Sleep -Milliseconds 100; continue }
    $c = $l.AcceptTcpClient()
    $s = $c.GetStream()
    $buf = New-Object byte[] 256
    $n = $s.Read($buf, 0, 256)
    "{0:HH:mm:ss} od {1}: {2}" -f (Get-Date), $c.Client.RemoteEndPoint, [Text.Encoding]::ASCII.GetString($buf, 0, $n).Trim()
    $r = [Text.Encoding]::ASCII.GetBytes("PONG from PC`n")
    $s.Write($r, 0, $r.Length)
    $c.Close()
}
$l.Stop()

