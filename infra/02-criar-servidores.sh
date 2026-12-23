#!/bin/bash
# Cria dc01, fs01, painel e ctl. Máquinas que já existem são puladas.
source "$(dirname "$0")/comum.sh"

[ -f "$CHAVE_LAB" ] || ssh-keygen -q -t ed25519 -N '' -C minicorp-lab -f "$CHAVE_LAB"
CHAVES=$(mktemp)
trap 'rm -f "$CHAVES"' EXIT
cat "$CHAVE_LAB.pub" > "$CHAVES"
[ -f "${CHAVE_ADMIN:-}" ] && grep -E '^(ssh-|ecdsa-)' "$CHAVE_ADMIN" >> "$CHAVES"

criar_vm() { # id nome ip storage
  local id=$1 nome=$2 ip=$3 storage=$4
  existe "$id" && { echo "$id já existe, pulando"; return; }
  exigir_ram 1536
  qm create "$id" --name "$nome" --memory 1024 --cores 2 --cpu host --ostype l26 \
    --machine q35 --scsihw virtio-scsi-single --agent enabled=1 --onboot 0 \
    --serial0 socket --vga serial0 --tags minicorp \
    --net0 "virtio,bridge=$BRIDGE,tag=$VLAN"
  qm set "$id" --scsi0 "$storage:0,import-from=$IMG_DEBIAN,discard=on,iothread=1,ssd=1"
  qm disk resize "$id" scsi0 10G
  qm set "$id" --ide2 "$storage:cloudinit" --boot order=scsi0 \
    --ciuser debian --sshkeys "$CHAVES" --ciupgrade 0 \
    --ipconfig0 "ip=$REDE.$ip/24,gw=$GATEWAY" --nameserver 1.1.1.1 --searchdomain "$DOMINIO"
}

criar_ct() { # id nome ip ram disco dns
  local id=$1 nome=$2 ip=$3 ram=$4 disco=$5 dns=$6
  existe "$id" && { echo "$id já existe, pulando"; return; }
  exigir_ram $((ram + 512))
  pct create "$id" "$STORAGE_TEMPLATES:vztmpl/$TPL_DEBIAN" --hostname "$nome" \
    --memory "$ram" --swap 512 --cores 2 --unprivileged 1 --features nesting=1 --onboot 0 \
    --rootfs "$STORAGE_HD:$disco" --ssh-public-keys "$CHAVES" --tags minicorp \
    --net0 "name=eth0,bridge=$BRIDGE,tag=$VLAN,ip=$REDE.$ip/24,gw=$GATEWAY" \
    --nameserver "$dns" --searchdomain "$DOMINIO"
}

criar_vm 160 dc01 10 "$STORAGE_SSD"
criar_vm 161 fs01 11 "$STORAGE_HD"
qm config 161 | grep -q '^scsi1:' || qm set 161 --scsi1 "$STORAGE_HD:50,format=qcow2,discard=on,iothread=1"
criar_ct 162 painel 12 1024 8 "$REDE.10"
criar_ct 165 ctl 13 512 4 1.1.1.1

for id in 160 161; do qm status $id | grep -q running || qm start $id; done
for id in 162 165; do pct status $id | grep -q running || pct start $id; done

# O ctl executa o Ansible e usa a chave do lab para acessar os demais
pct exec 165 -- mkdir -p -m 700 /root/.ssh
pct push 165 "$CHAVE_LAB" /root/.ssh/id_ed25519 --perms 600
echo "Servidores criados"
