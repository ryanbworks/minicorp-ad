#!/bin/bash
# Testa pastas pessoais, setores e cota pelo protocolo SMB. Rodar no ctl.
cd "$(dirname "$0")/../ansible" || exit 1
source ../testes/comum.sh
smb() { PASSWD="$SENHA_FUNC" smbclient "//10.0.60.11/$2" -U "MINICORP\\$1" -m SMB3 -c "$3" | tee /tmp/smb.$$; ! grep -q NT_STATUS /tmp/smb.$$; }
echo teste > /tmp/minicorp.txt

passa "Ana grava na pasta pessoal" smb ana.souza usuarios "put /tmp/minicorp.txt pessoal-ana.txt"
passa "Bruno grava na pasta pessoal" smb bruno.lima usuarios "put /tmp/minicorp.txt pessoal-bruno.txt"
recusa "Ana não vê o arquivo de Bruno" "OBJECT_NAME_NOT_FOUND" smb ana.souza usuarios "get pessoal-bruno.txt /dev/null"
recusa "Ana não sai da própria pasta" "NT_STATUS_(OBJECT|NO_SUCH|ACCESS_DENIED)" smb ana.souza usuarios "cd ../bruno.lima; ls pessoal-bruno.txt"
passa "Ana grava na pasta do RH" smb ana.souza setores "cd RH; put /tmp/minicorp.txt aviso-rh.txt"
recusa "Ana não abre a pasta do Financeiro" "NT_STATUS_ACCESS_DENIED" smb ana.souza setores "cd Financeiro; ls"
recusa "Bruno não lê arquivo do RH" "NT_STATUS_ACCESS_DENIED" smb bruno.lima setores "get RH/aviso-rh.txt /dev/null"
passa "Ana só enxerga o RH em setores" bash -c "PASSWD='$SENHA_FUNC' smbclient //10.0.60.11/setores -U 'MINICORP\\ana.souza' -c ls | grep -q RH && ! PASSWD='$SENHA_FUNC' smbclient //10.0.60.11/setores -U 'MINICORP\\ana.souza' -c ls | grep -qE 'Financeiro|TI '"
recusa "Acesso anônimo é recusado" "NT_STATUS_ACCESS_DENIED" smbclient //10.0.60.11/setores -N -c ls
cota() { ssh debian@10.0.60.11 "sudo runuser -u '$1' -- fallocate -l $2 /srv/usuarios/$1/cota.bin; r=\$?; sudo rm -f /srv/usuarios/$1/cota.bin; exit \$r"; }
passa "Ana grava 1 GB (dentro da cota)" cota ana.souza 1G
recusa "Ana não grava 3 GB (cota de 2 GB)" "quota exceeded|No space left" cota ana.souza 3G
rm -f /tmp/minicorp.txt /tmp/smb.$$
resumo
