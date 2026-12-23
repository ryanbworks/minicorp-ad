#!/bin/bash
# Gera senhas aleatórias e grava o cofre criptografado. Não sobrescreve.
set -euo pipefail
cd "$(dirname "$0")"
umask 077
destino=group_vars/all/vault.yml
[ -e "$destino" ] && { echo "$destino já existe"; exit 0; }
[ -f ~/.vault-pass ] || openssl rand -base64 32 > ~/.vault-pass
senha() { printf 'Mc1-%s' "$(openssl rand -hex 10)"; }
ansible-vault encrypt --output "$destino" <<FIM
vault_senha_administrator: "$(senha)"
vault_senha_svc_painel: "$(senha)"
vault_senha_admin_painel: "$(senha)"
vault_senha_funcionarios: "$(senha)"
vault_token_uso: "$(openssl rand -hex 32)"
FIM
