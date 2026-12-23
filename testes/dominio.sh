#!/bin/bash
# Testa DNS, Kerberos, LDAPS e os limites da conta do painel. Rodar no ctl.
cd "$(dirname "$0")/../ansible" || exit 1
source ../testes/comum.sh
D=corp.minicorp.internal; B=DC=corp,DC=minicorp,DC=internal
dc() { ssh debian@10.0.60.10 "$@"; }
ldap() { # login, senha, comando...
  local u=$1 s=$2; shift 2
  LDAPTLS_CACERT=~/ca-minicorp/ca.crt "$1" -x -H ldaps://dc01.$D -D "$u@$D" -y <(printf %s "$s") "${@:2}"
}
grep -q "dc01.$D" /etc/hosts || echo "10.0.60.10 dc01.$D" >> /etc/hosts

passa "DNS: registro SRV do LDAP" dc "host -t SRV _ldap._tcp.$D | grep -q dc01"
passa "DNS: registro SRV do Kerberos" dc "host -t SRV _kerberos._udp.$D | grep -q dc01"
passa "DNS: resolve nomes externos" dc "host deb.debian.org"
passa "Kerberos: ana.souza recebe ticket" dc "echo '$SENHA_FUNC' | kinit ana.souza && klist -s; r=\$?; kdestroy; exit \$r"
passa "Banco do AD íntegro" dc "sudo samba-tool dbcheck --cross-ncs"
passa "Permissões do sysvol corretas" dc "sudo samba-tool ntacl sysvolcheck"
passa "GPO vinculada aos funcionários" dc "sudo samba-tool gpo getlink OU=MiniCorp,$B | grep -q Funcionarios"
passa "LDAPS: certificado válido" openssl s_client -connect 10.0.60.10:636 -verify_hostname dc01.$D -CAfile ~/ca-minicorp/ca.crt -verify_return_error
recusa "LDAP sem criptografia é recusado" "Strong.*required" ldapsearch -x -H ldap://dc01.$D -D "svc-painel@$D" -w "$SENHA_SVC" -b "$B" -s base

ldif() { printf '%s\n' "$@"; }
passa "Painel: altera cargo dentro da OU MiniCorp" ldap svc-painel "$SENHA_SVC" ldapmodify < <(ldif "dn: CN=ana.souza,OU=RH,OU=MiniCorp,$B" "changetype: modify" "replace: title" "title: Analista de RH")
recusa "Painel: não altera admin.painel" "Insufficient access" ldap svc-painel "$SENHA_SVC" ldapmodify < <(ldif "dn: CN=admin.painel,OU=Administracao,$B" "changetype: modify" "replace: title" "title: x")
recusa "Painel: não entra em Domain Admins" "Insufficient access" ldap svc-painel "$SENHA_SVC" ldapmodify < <(ldif "dn: CN=Domain Admins,CN=Users,$B" "changetype: modify" "add: member" "member: CN=svc-painel,OU=Administracao,$B")
recusa "Painel: não altera GG-Painel-Admins" "Insufficient access" ldap svc-painel "$SENHA_SVC" ldapmodify < <(ldif "dn: CN=GG-Painel-Admins,OU=Administracao,$B" "changetype: modify" "add: member" "member: CN=ana.souza,OU=RH,OU=MiniCorp,$B")
recusa "Painel: não grava SPN em usuário" "Insufficient access" ldap svc-painel "$SENHA_SVC" ldapmodify < <(ldif "dn: CN=ana.souza,OU=RH,OU=MiniCorp,$B" "changetype: modify" "add: servicePrincipalName" "servicePrincipalName: http/x")
resumo
