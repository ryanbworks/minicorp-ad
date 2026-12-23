# Coloca a máquina no domínio. A senha chega pela entrada padrão, para não ficar em arquivo nem em argumento.
$ErrorActionPreference = 'Stop'
$senha = ConvertTo-SecureString ([Console]::In.ReadLine()) -AsPlainText -Force
$credencial = New-Object PSCredential 'MINICORP\Administrator', $senha
if ((Get-CimInstance Win32_ComputerSystem).PartOfDomain) { 'Já está no domínio'; exit 0 }

# Encerra o login automático usado na instalação e apaga a senha local que ele deixa no registro
$winlogon = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon'
Set-ItemProperty $winlogon AutoAdminLogon '0'
Remove-ItemProperty $winlogon -Name DefaultPassword, AutoLogonCount -ErrorAction SilentlyContinue
Remove-Item C:\Windows\Panther\unattend.xml, C:\Windows\Panther\Unattend\unattend.xml -ErrorAction SilentlyContinue
# Sempre pedir usuário e senha, sem mostrar a última conta usada
Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System' dontdisplaylastusername 1 -Type DWord
Add-Computer -DomainName 'corp.minicorp.internal' -Credential $credencial
'Entrou no domínio'
Restart-Computer -Force
