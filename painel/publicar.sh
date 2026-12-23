#!/bin/bash
# Gera a versão para Linux em ../publicar, usada pelo Ansible. Não exige .NET no servidor.
set -euo pipefail
cd "$(dirname "$0")"
rm -rf ../publicar
dotnet publish src/MiniCorp.Painel -c Release -r linux-x64 --self-contained -o ../publicar --nologo
