# Roda uma vez, no primeiro login: instala os drivers e configura a rede do lab.
$ErrorActionPreference = 'Stop'
Start-Transcript C:\Windows\Temp\minicorp.log
$ip = Get-Content "$PSScriptRoot\ip.txt"

$virtio = 'D', 'E', 'F', 'G' | Where-Object { Test-Path "${_}:\virtio-win-guest-tools.exe" } | Select-Object -First 1
Start-Process "${virtio}:\virtio-win-guest-tools.exe" -ArgumentList '/install', '/quiet', '/norestart' -Wait

for ($i = 0; $i -lt 30 -and -not ($placa = Get-NetAdapter -Physical | Where-Object Status -eq Up); $i++) { Start-Sleep 2 }
New-NetIPAddress -InterfaceIndex $placa.ifIndex -IPAddress $ip -PrefixLength 24 -DefaultGateway '10.0.60.1'
Set-DnsClientServerAddress -InterfaceIndex $placa.ifIndex -ServerAddresses '10.0.60.10'
Stop-Transcript
logoff
