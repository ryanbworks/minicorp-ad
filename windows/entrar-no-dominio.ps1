# Coloca a máquina no domínio. A senha chega pela entrada padrão, para não ficar em arquivo nem em argumento.
$ErrorActionPreference = 'Stop'
$senha = ConvertTo-SecureString ([Console]::In.ReadLine()) -AsPlainText -Force
$credencial = New-Object PSCredential 'MINICORP\Administrator', $senha
if ((Get-CimInstance Win32_ComputerSystem).PartOfDomain) { 'Já está no domínio'; exit 0 }
Add-Computer -DomainName 'corp.minicorp.internal' -Credential $credencial
'Entrou no domínio'
Restart-Computer -Force
