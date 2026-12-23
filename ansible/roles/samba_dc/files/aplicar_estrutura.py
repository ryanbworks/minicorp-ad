#!/usr/bin/python3
"""Cria a estrutura da MiniCorp no AD. Recebe a configuração em JSON pela entrada padrão.

Pode ser executado várias vezes: só altera o que estiver diferente.
"""
import json
import sys

import ldb
from samba import dsdb
from samba.auth import system_session
from samba.dcerpc import misc
from samba.ndr import ndr_unpack
from samba.dcerpc import security
from samba.param import LoadParm
from samba.samdb import SamDB
from samba.sd_utils import SDUtils

CLASSE_USUARIO = "bf967aba-0de6-11d0-a285-00aa003049e2"
CLASSE_GRUPO = "bf967a9c-0de6-11d0-a285-00aa003049e2"
ATRIBUTO_MEMBER = "bf9679c0-0de6-11d0-a285-00aa003049e2"
DIREITO_RESETAR_SENHA = "00299570-246d-11d0-a768-00aa006e0529"

# Únicos atributos de usuário que o painel pode gravar
ATRIBUTOS_PAINEL = [
    "name", "cn", "sAMAccountName", "userPrincipalName", "displayName", "givenName", "sn",
    "title", "department", "description", "homeDirectory", "homeDrive",
    "userAccountControl", "pwdLastSet", "lockoutTime",
]

cfg = json.load(sys.stdin)
lp = LoadParm()
lp.load_default()
sam = SamDB(session_info=system_session(), lp=lp)
base = cfg["base_dn"]
raiz = f"OU=MiniCorp,{base}"


def mudou(texto):
    print("MUDOU", texto)


def existe(filtro):
    return len(sam.search(base, ldb.SCOPE_SUBTREE, filtro, attrs=["dn"])) > 0


def ou(dn):
    try:
        sam.search(dn, ldb.SCOPE_BASE, attrs=["dn"])
    except ldb.LdbError:
        sam.create_ou(dn)
        mudou(dn)


def grupo(nome, ou_rel, descricao):
    if not existe(f"(&(objectClass=group)(sAMAccountName={nome}))"):
        sam.newgroup(nome, groupou=ou_rel, description=descricao)
        mudou(nome)


def membro(nome_grupo, login):
    dn_grupo = sam.search(base, ldb.SCOPE_SUBTREE, f"(sAMAccountName={nome_grupo})", attrs=["dn"])[0].dn
    if not existe(f"(&(sAMAccountName={login})(memberOf={dn_grupo}))"):
        sam.add_remove_group_members(nome_grupo, [login], add_members_operation=True)
        mudou(f"{login} -> {nome_grupo}")


def usuario(login, senha, ou_rel, **extras):
    if existe(f"(sAMAccountName={login})"):
        return False
    sam.newuser(login, senha, userou=ou_rel, **extras)
    mudou(login)
    return True


def sem_expiracao(login):
    msg = sam.search(base, ldb.SCOPE_SUBTREE, f"(sAMAccountName={login})", attrs=["userAccountControl"])[0]
    if not int(msg["userAccountControl"][0]) & dsdb.UF_DONT_EXPIRE_PASSWD:
        sam.setexpiry(f"(sAMAccountName={login})", 0, no_expiry_req=True)
        mudou(f"{login} sem expiração")


def politica():
    minuto = 60 * 10_000_000
    desejada = {
        "minPwdLength": 10,
        "pwdHistoryLength": 5,
        "minPwdAge": 0,
        "maxPwdAge": -90 * 24 * 60 * minuto,
        "lockoutThreshold": 5,
        "lockoutDuration": -15 * minuto,
        "lockOutObservationWindow": -15 * minuto,
        "pwdProperties": dsdb.DOMAIN_PASSWORD_COMPLEX if hasattr(dsdb, "DOMAIN_PASSWORD_COMPLEX") else 1,
    }
    atual = sam.search(base, ldb.SCOPE_BASE, attrs=list(desejada))[0]
    msg = ldb.Message(ldb.Dn(sam, base))
    for nome, valor in desejada.items():
        if nome not in atual or int(atual[nome][0]) != valor:
            msg[nome] = ldb.MessageElement(str(valor), ldb.FLAG_MOD_REPLACE, nome)
    if len(msg) > 0:
        sam.modify(msg)
        mudou("política de senha")


def guid_atributo(nome):
    res = sam.search(sam.get_schema_basedn(), ldb.SCOPE_ONELEVEL,
                     f"(&(objectClass=attributeSchema)(lDAPDisplayName={nome}))", attrs=["schemaIDGUID"])
    return str(ndr_unpack(misc.GUID, res[0]["schemaIDGUID"][0]))


def delegar():
    """Dá ao svc-painel apenas o necessário, e apenas abaixo de OU=MiniCorp."""
    msg = sam.search(base, ldb.SCOPE_SUBTREE, "(sAMAccountName=svc-painel)", attrs=["objectSid"])[0]
    sid = str(ndr_unpack(security.dom_sid, msg["objectSid"][0]))
    aces = [
        # Criar usuários nas OUs e movê-los entre setores
        f"(OA;CI;CCDC;{CLASSE_USUARIO};;{sid})",
        f"(OA;CIIO;CR;{DIREITO_RESETAR_SENHA};{CLASSE_USUARIO};{sid})",
        f"(OA;CIIO;RPWP;{ATRIBUTO_MEMBER};{CLASSE_GRUPO};{sid})",
    ]
    aces += [f"(OA;CIIO;RPWP;{guid_atributo(a)};{CLASSE_USUARIO};{sid})" for a in ATRIBUTOS_PAINEL]
    sd = SDUtils(sam)
    atual = sd.get_sd_as_sddl(raiz).lower()
    faltando = [a for a in aces if f"{a.split(';')[3]};{a.split(';')[4]};{sid}".lower() not in atual]
    for ace in faltando:
        sd.dacl_add_ace(raiz, ace)
    if faltando:
        mudou("delegação do painel")


politica()
ou(raiz)
ou(f"OU=Grupos,{raiz}")
for setor in cfg["setores"]:
    ou(f"OU={setor},{raiz}")
    grupo(f"GG-{setor}", "OU=Grupos,OU=MiniCorp", f"Funcionários do setor {setor}")

# Fora da OU MiniCorp: o painel não tem permissão sobre estes objetos
ou(f"OU=Administracao,{base}")
grupo("GG-Painel-Admins", "OU=Administracao", "Pode acessar o painel")
usuario("svc-painel", cfg["senha_svc_painel"], "OU=Administracao",
        description="Conta de serviço do painel")
sem_expiracao("svc-painel")
usuario("admin.painel", cfg["senha_admin_painel"], "OU=Administracao",
        givenname="Administrador", surname="do Painel")
membro("GG-Painel-Admins", "admin.painel")

for f in cfg["funcionarios"]:
    usuario(f["login"], cfg["senha_funcionarios"], f"OU={f['setor']},OU=MiniCorp",
            givenname=f["nome"], surname=f["sobrenome"], jobtitle=f["cargo"], department=f["setor"],
            homedrive="U:", homedirectory="\\\\fs01\\usuarios")
    membro(f"GG-{f['setor']}", f["login"])

delegar()
