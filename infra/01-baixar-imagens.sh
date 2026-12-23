#!/bin/bash
# Baixa a imagem cloud e o template do Debian 13, conferindo o checksum.
source "$(dirname "$0")/comum.sh"
URL=https://cloud.debian.org/images/cloud/trixie/latest

mkdir -p "$DIR_IMAGENS"
if [ ! -f "$IMG_DEBIAN" ]; then
  nome=$(basename "$IMG_DEBIAN")
  curl -fL --no-progress-meter -o "$IMG_DEBIAN.parcial" "$URL/$nome"
  esperado=$(curl -fsSL "$URL/SHA512SUMS" | awk -v n="$nome" '$2==n{print $1}')
  [ -n "$esperado" ] || { echo "Checksum não encontrado" >&2; exit 1; }
  echo "$esperado  $IMG_DEBIAN.parcial" | sha512sum -c -
  mv "$IMG_DEBIAN.parcial" "$IMG_DEBIAN"
fi

if ! pveam list "$STORAGE_TEMPLATES" | grep -q "$TPL_DEBIAN"; then
  pveam update
  pveam download "$STORAGE_TEMPLATES" "$TPL_DEBIAN"
fi
echo "Imagens prontas"
