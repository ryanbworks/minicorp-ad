#!/bin/bash
# Funções usadas pelos demais scripts. Rodar no host Proxmox, como root.
# shellcheck disable=SC2034  # as variáveis são usadas por quem carrega este arquivo
set -euo pipefail
AQUI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
[ -f "$AQUI/config.env" ] || { echo "Crie infra/config.env a partir de config.example.env" >&2; exit 1; }
# shellcheck source=/dev/null
source "$AQUI/config.env"

IMG_DEBIAN="$DIR_IMAGENS/debian-13-genericcloud-amd64.qcow2"
TPL_DEBIAN="debian-13-standard_13.6-1_amd64.tar.zst"
CHAVE_LAB=/root/.ssh/minicorp_lab

existe() { qm status "$1" >/dev/null 2>&1 || pct status "$1" >/dev/null 2>&1; }

exigir_ram() { # MB
  local livre
  livre=$(awk '/MemAvailable/{print int($2/1024)}' /proc/meminfo)
  if [ "$livre" -lt "$1" ]; then
    echo "RAM insuficiente: $livre MB disponíveis, $1 MB necessários" >&2
    exit 1
  fi
}
