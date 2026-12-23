#!/usr/bin/python3
"""Lê o espaço usado por pessoa (cota do XFS) e envia ao painel por HTTPS."""
import json
import os
import pwd
import subprocess
import urllib.request

saida = subprocess.run(
    ["xfs_quota", "-x", "-c", "report -u -n -N -b", "/srv/usuarios"],
    check=True, capture_output=True, text=True).stdout

itens = []
for linha in saida.splitlines():
    campos = linha.split()
    if len(campos) < 4 or not campos[0].startswith("#"):
        continue
    uid = int(campos[0][1:])
    if uid < 10000:  # contas locais do servidor
        continue
    try:
        login = pwd.getpwuid(uid).pw_name
    except KeyError:  # conta removida do domínio
        continue
    itens.append({"login": login, "usado": int(campos[1]) * 1024, "limite": int(campos[3]) * 1024})

pedido = urllib.request.Request(
    os.environ["URL_PAINEL"], data=json.dumps(itens).encode(), method="POST",
    headers={"Content-Type": "application/json", "Authorization": f"Bearer {os.environ['TOKEN_USO']}"})
with urllib.request.urlopen(pedido, timeout=15) as resposta:
    print(f"{len(itens)} contas enviadas, HTTP {resposta.status}")
