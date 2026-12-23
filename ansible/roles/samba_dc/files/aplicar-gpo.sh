#!/bin/bash
# Cria ou atualiza a GPO dos funcionários: unidade S:, bloqueio de tela e papel de parede.
# Uso: SENHA=... aplicar-gpo.sh <dominio> <base_dn> <pasta com os arquivos>
set -euo pipefail
dominio=$1 base=$2 origem=$3
nome="MiniCorp - Funcionarios"
cred=(-U "Administrator%$SENHA")

guid() { samba-tool gpo listall 2>/dev/null | awk -v n="$nome" '/^GPO/{g=$3} /^display name/{sub(/^[^:]*: /,""); if ($0==n) print g}'; }
[ -n "$(guid)" ] || samba-tool gpo create "$nome" "${cred[@]}" >/dev/null
id=$(guid)

export PASSWD="$SENHA"
smb() { smbclient "//localhost/$1" -U Administrator -c "$2" >/dev/null; }
smb netlogon "put $origem/papel-de-parede.jpg papel-de-parede.jpg"
raiz="$dominio/Policies/$id/User"
smb sysvol "mkdir $raiz/Preferences; mkdir $raiz/Preferences/Drives" || true
smb sysvol "put $origem/gpo-unidades.xml $raiz/Preferences/Drives/Drives.xml"

# Grava as chaves de registro e aumenta a versão da GPO, para os clientes reaplicarem
samba-tool gpo load "$id" --content="$origem/gpo-registro.json" --replace "${cred[@]}" >/dev/null

# Extensões que o Windows deve processar: preferências, registro e unidades de rede
ldbmodify -H /var/lib/samba/private/sam.ldb >/dev/null <<FIM
dn: CN=$id,CN=Policies,CN=System,$base
changetype: modify
replace: gPCUserExtensionNames
gPCUserExtensionNames: [{00000000-0000-0000-0000-000000000000}{2EA1A81B-48E5-45E9-8BB7-A6E3AC170006}][{35378EAC-683F-11D2-A89A-00C04FBBCFA2}{D02B1F73-3407-48AE-BA88-E8213C6761F1}][{5794DAFD-BE60-433F-88A2-1A31939AC01F}{2EA1A81B-48E5-45E9-8BB7-A6E3AC170006}]
FIM

samba-tool gpo getlink "OU=MiniCorp,$base" "${cred[@]}" 2>/dev/null | grep -qi "$id" ||
  samba-tool gpo setlink "OU=MiniCorp,$base" "$id" "${cred[@]}" >/dev/null
# Alinha as permissões dos arquivos com as da GPO no diretório
samba-tool ntacl sysvolreset
echo "GPO $id aplicada"
