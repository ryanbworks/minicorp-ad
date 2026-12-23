# shellcheck shell=bash disable=SC2034
# Funções dos testes. Os segredos vêm do cofre do Ansible e não são impressos.
segredo() { ansible-vault view group_vars/all/vault.yml | sed -n "s/^vault_$1: \"\(.*\)\"/\1/p"; }
export LC_ALL=C.UTF-8
SENHA_FUNC=$(segredo senha_funcionarios); SENHA_SVC=$(segredo senha_svc_painel)
OK=0; ERRO=0
registrar() { # resultado, nome, saída
  if [ "$1" = 0 ]; then OK=$((OK+1)); echo "ok     $2"; return; fi
  ERRO=$((ERRO+1)); echo "ERRO   $2"; echo "$3" | tail -3 | sed 's/^/         /'
}
# passa "nome" comando...
passa() { local n=$1 s r; shift; s=$("$@" 2>&1); r=$?; registrar $r "$n" "$s"; }
# recusa "nome" "erro esperado" comando...   (falhar por outro motivo conta como erro)
recusa() {
  local n=$1 esperado=$2 s; shift 2
  if s=$("$@" 2>&1); then registrar 1 "$n" "não foi recusado"
  elif grep -qiE "$esperado" <<<"$s"; then registrar 0 "$n"
  else registrar 1 "$n" "$s"; fi
}
resumo() { echo "== $OK ok, $ERRO com erro"; [ "$ERRO" = 0 ]; }
