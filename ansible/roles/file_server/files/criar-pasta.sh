#!/bin/bash
# Chamado pelo Samba ao abrir \\fs01\usuarios: cria a pasta da pessoa no primeiro acesso.
set -euo pipefail
login=$1
[[ "$login" =~ ^[a-z0-9][a-z0-9._-]{0,63}$ ]] || exit 1
uid=$(id -u "$login")
[ "$uid" -ge 10000 ] || exit 1
pasta="/srv/usuarios/$login"
[ -d "$pasta" ] || install -d -m 0700 -o "$login" -g "$(id -g "$login")" "$pasta"
