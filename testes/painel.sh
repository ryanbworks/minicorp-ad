#!/bin/bash
# Testa o painel instalado contra o domínio real. Cria e remove a conta teste.painel. Rodar no ctl.
cd "$(dirname "$0")/../ansible" || exit 1
source ../testes/comum.sh
D=corp.minicorp.internal; U=https://painel.$D; L=teste.painel
SENHA_ADMIN=$(segredo senha_admin_painel)
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
dc() { ssh -n debian@10.0.60.10 "$@"; }
grep -q "painel.$D" /etc/hosts || echo "10.0.60.12 painel.$D" >> /etc/hosts
web() { curl -sS --cacert ~/ca-minicorp/ca.crt -b "$T/c" -c "$T/c" "$@"; }
enviar() { # página, destino, campos...
  local t; t=$(web "$U$1" | grep -oP 'name="__RequestVerificationToken"[^>]*value="\K[^"]+' | head -1)
  local destino=$2; shift 2; local c=(); for x in "$@"; do c+=(--data-urlencode "$x"); done
  web -o "$T/r.html" -w '%{http_code}' --data-urlencode "__RequestVerificationToken=$t" "${c[@]}" "$U$destino"
}
entrar() { rm -f "$T/c"; [ "$(enviar /Entrar /Entrar "Usuario=$1" "Senha=$2")" = 302 ]; }
nao_entra() { ! entrar "$@" && grep -q incorretos "$T/r.html"; }
acao() { [ "$(enviar "/funcionario/$L" "/funcionario/$L?handler=$1" "${@:2}")" = 200 ] && grep -qE 'class="certo"|<code>' "$T/r.html"; }
atributo() { dc "sudo samba-tool user show $L" | grep -qE "$1"; }
grupo() { dc "sudo samba-tool group listmembers GG-$1" | grep -qx "$L"; }
kerberos() { dc "echo '$1' | kinit $L 2>&1; kdestroy -q 2>/dev/null"; }

dc "sudo samba-tool user delete $L" >/dev/null 2>&1
passa "Funcionária sem o grupo não entra" nao_entra ana.souza "$SENHA_FUNC"
passa "Senha errada não entra" nao_entra admin.painel errada
passa "Administrador entra" entrar admin.painel "$SENHA_ADMIN"
passa "Lista vem do domínio" bash -c "grep -q 'Ana Souza' <<<\"\$1\"" _ "$(web $U/)"
passa "Lista mostra o espaço usado" bash -c "grep -q 'de 2 GB' <<<\"\$1\"" _ "$(web $U/)"

enviar /Novo /Novo Dados.Nome=Teste Dados.Sobrenome=Painel Dados.LoginDesejado=$L Dados.Setor=RH "Dados.Cargo=Teste ção" >/dev/null
S1=$(grep -oP '<code>\K[^<]+' "$T/r.html")
passa "Cria a conta e mostra a senha" test -n "$S1"
passa "Conta ativa, com pasta U: e na OU do setor" bash -c 'u=$(ssh -n debian@10.0.60.10 "sudo samba-tool user show teste.painel"); grep -q "userAccountControl: 512" <<<"$u" && grep -q "homeDrive: U:" <<<"$u" && grep -qF "homeDirectory: \\\\fs01\\usuarios" <<<"$u" && grep -q "OU=RH" <<<"$u"'
passa "Entra no grupo do setor" grupo RH
passa "Troca de senha é exigida no primeiro login" bash -c "grep -qi 'expired\|must change\|new password' <<<\"\$1\"" _ "$(kerberos "$S1")"
passa "Recusa login repetido" bash -c "grep -q 'existe uma conta' <<<\"\$1\"" _ "$(enviar /Novo /Novo Dados.Nome=T Dados.Sobrenome=P Dados.LoginDesejado=$L Dados.Setor=RH Dados.Cargo=x >/dev/null; sed 's/&#xE1;/á/g' "$T/r.html")"

passa "Troca de setor" acao Setor setor=TI
passa "Ganha o grupo novo" grupo TI
passa "Perde o grupo antigo" bash -c '! ssh -n debian@10.0.60.10 "sudo samba-tool group listmembers GG-RH" | grep -qx teste.painel'
passa "Redefine a senha" acao Senha
passa "Senha nova é diferente" test "$(grep -oP '<code>\K[^<]+' "$T/r.html")" != "$S1"
passa "Desativa a conta" acao Desativar
passa "Conta desativada não recebe ticket" bash -c "grep -qi 'revoked\|disabled\|locked' <<<\"\$1\"" _ "$(kerberos "$S1")"
passa "Ativa a conta" acao Ativar
passa "Volta a ficar ativa" atributo 'userAccountControl: 512'
passa "Histórico registra as ações" bash -c "grep -q 'Moveu para o setor TI' <<<\"\$1\"" _ "$(web $U/Historico)"
passa "Senhas não aparecem no log do serviço" bash -c "! ssh -n root@10.0.60.12 journalctl -u minicorp-painel --no-pager | grep -qF '$S1'"
dc "sudo samba-tool user delete $L" >/dev/null 2>&1
# Remove do grupo o vínculo antigo da conta de teste apagada
dc "sudo samba-tool dbcheck CN=GG-RH,OU=Grupos,OU=MiniCorp,DC=corp,DC=minicorp,DC=internal --fix --yes" >/dev/null 2>&1
resumo
