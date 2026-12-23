# MiniCorp

[![CI](https://github.com/ryanbworks/minicorp-ad/actions/workflows/ci.yml/badge.svg)](https://github.com/ryanbworks/minicorp-ad/actions/workflows/ci.yml)

Laboratório de uma pequena empresa fictícia: domínio Active Directory com Samba, pasta pessoal com cota, pasta por setor e um painel web para cuidar das contas.

Ao criar um funcionário no painel, ele já consegue entrar no Windows com a conta do domínio e encontra a pasta pessoal em `U:` e a do setor em `S:`.

![Lista de funcionários no painel](imagens/painel-lista.jpg)

![Unidades U: e S: no Windows de uma funcionária do RH](imagens/windows-unidades.png)

> Projeto de estudo. A empresa e as pessoas são fictícias.

## O que tem aqui

- **Domínio:** Samba AD com DNS, Kerberos, LDAPS, política de senha, bloqueio por tentativas e GPO.
- **Arquivos:** pasta pessoal criada no primeiro acesso, com cota de 2 GB, e pastas de setor liberadas por grupo.
- **Painel:** ASP.NET Core para criar, desativar, trocar de setor e redefinir senha, com espaço usado e histórico de ações.
- **Automação:** scripts para o Proxmox e Ansible que recriam os servidores do zero.
- **Rede isolada:** VLAN própria, com acesso à internet e sem acesso ao resto da rede.

## Arquitetura

```mermaid
flowchart LR
  admin([Administrador]) -->|HTTPS| painel
  subgraph vlan["Proxmox · VLAN 60 isolada"]
    painel["painel<br/>ASP.NET Core (LXC)"]
    dc["dc01<br/>Samba AD, DNS, GPO (VM)"]
    fs["fs01<br/>Arquivos e cotas (VM)"]
    win["win01<br/>Windows 11 (VM)"]
  end
  painel -->|LDAPS| dc
  fs -->|membro do domínio| dc
  fs -->|espaço usado, HTTPS| painel
  win -->|login e GPO| dc
  win -->|U: e S:| fs
```

## Testar o painel sem ter um domínio

O modo demonstração usa dados em memória. Só precisa do [SDK do .NET 10](https://dotnet.microsoft.com/download):

```bash
cd painel/src/MiniCorp.Painel
dotnet run
```

Abra `http://localhost:5057` e entre com `admin` e senha `demo`.

## Montar o laboratório

É preciso um Proxmox VE 9 com cerca de 8 GB de RAM livres. A ordem é:

1. Criar a VLAN isolada a partir dos exemplos em `infra/rede`.
2. Copiar `infra/config.example.env` para `infra/config.env`, ajustar e rodar `infra/01-baixar-imagens.sh` e `infra/02-criar-servidores.sh` no Proxmox.
3. Gerar o painel com `painel/publicar.sh`.
4. Copiar `ansible/`, `testes/` e `publicar/` para `/root` do container `ctl` e, em `ansible/`, rodar `./gerar-segredos.sh` e `ansible-playbook site.yml`.
5. Criar a estação com `infra/03-criar-windows.sh` e colocá-la no domínio com `windows/entrar-no-dominio.ps1`.

## Segurança

- O painel usa uma conta de serviço com permissão **só na OU dos funcionários** e só nos atributos necessários. Ela não altera administradores nem o grupo que dá acesso ao painel.
- LDAP sem criptografia é recusado pelo servidor.
- Login com limite de tentativas, proteção CSRF, cookie restrito e política de conteúdo (CSP).
- A senha temporária aparece uma única vez, não vai para o log nem para o histórico, e precisa ser trocada no primeiro login.
- Os segredos são gerados na instalação, ficam em um cofre do Ansible e não entram no Git.

## Testes

```bash
dotnet test painel/MiniCorp.Painel.slnx   # painel, sem precisar do domínio
testes/dominio.sh                         # DNS, Kerberos, LDAPS, GPO e limites da conta do painel
testes/arquivos.sh                        # isolamento das pastas e cota
testes/painel.sh                          # painel contra o domínio real
```

Os três últimos rodam no container `ctl` do laboratório.

## Limitações

- Há um único controlador de domínio: se ele parar, novos logins param.
- O certificado vem de uma CA própria do lab, então o navegador avisa até ela ser instalada.
- Quem perde o acesso ao painel continua com a sessão aberta até ela expirar por 30 minutos sem uso.
- Desativar uma conta impede novos logins, mas não encerra uma sessão do Windows já aberta.

## Próximos passos

- [ ] Segundo controlador de domínio
- [ ] Monitoramento com Zabbix
- [ ] Teste periódico de restauração de backup
- [ ] Comparação com Windows Server

## Licença

[MIT](LICENSE)
