#!/bin/bash
# Cria uma estação Windows com instalação automática.
# Uso: 03-criar-windows.sh <id> <nome> <final do ip> <storage> <iso do windows>
# Ao rodar, você aceita os termos de licença da Microsoft (AcceptEula no autounattend).
source "$(dirname "$0")/comum.sh"
id=$1 nome=$2 ip=$3 storage=$4 iso=$5
win="$AQUI/../windows"
existe "$id" && { echo "$id já existe"; exit 0; }
exigir_ram 4608
[ -f "$DIR_IMAGENS/$iso" ] && [ -f "$DIR_IMAGENS/virtio-win.iso" ] || { echo "Faltam ISOs em $DIR_IMAGENS" >&2; exit 1; }

# Senha local aleatória, guardada só no Proxmox
umask 077
arquivo_senha="/root/.minicorp-$nome"
[ -f "$arquivo_senha" ] || printf 'Mc1-%s' "$(openssl rand -hex 10)" > "$arquivo_senha"

tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
sed -e "s/@NOME@/${nome^^}/; s/@SENHA@/$(cat "$arquivo_senha")/g" "$win/autounattend.modelo.xml" > "$tmp/autounattend.xml"
cp "$win/configurar.ps1" "$tmp/"
echo "$REDE.$ip" > "$tmp/ip.txt"
genisoimage -quiet -J -r -V RESPOSTAS -o "$DIR_IMAGENS/respostas-$nome.iso" "$tmp"

qm create "$id" --name "$nome" --memory 4096 --cores 4 --cpu host --ostype win11 \
  --machine q35 --bios ovmf --scsihw virtio-scsi-single --agent enabled=1 --onboot 0 --tags minicorp \
  --efidisk0 "$storage:1,efitype=4m,pre-enrolled-keys=1" --tpmstate0 "$storage:1,version=v2.0" \
  --scsi0 "$storage:64,discard=on,iothread=1,ssd=1" \
  --net0 "virtio,bridge=$BRIDGE,tag=$VLAN" \
  --sata0 "$STORAGE_HD:iso/$iso,media=cdrom" \
  --sata1 "$STORAGE_HD:iso/virtio-win.iso,media=cdrom" \
  --sata2 "$STORAGE_HD:iso/respostas-$nome.iso,media=cdrom" \
  --boot 'order=sata0;scsi0'
qm start "$id"
# Responde ao "Press any key to boot from CD"
for _ in $(seq 12); do sleep 1; qm sendkey "$id" ret || true; done
# Nos próximos reinícios, iniciar pelo disco
qm set "$id" --boot 'order=scsi0;sata0' >/dev/null
echo "Instalação do $nome iniciada"
