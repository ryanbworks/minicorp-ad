using System.DirectoryServices.Protocols;
using System.Net;
using System.Text;
using Microsoft.Extensions.Options;

namespace MiniCorp.Painel.Diretorio;

/// <summary>Fala com o Active Directory (Samba) por LDAPS usando uma conta com permissão só na OU MiniCorp.</summary>
public class LdapDirectoryService(IOptions<LdapOpcoes> opcoes, ILogger<LdapDirectoryService> log) : IDirectoryService
{
    private const int ContaNormal = 0x200;
    private const int ContaDesativada = 0x2;

    private static readonly string[] Atributos = ["sAMAccountName", "displayName", "title", "userAccountControl"];

    private readonly LdapOpcoes _cfg = opcoes.Value;

    private string OuEmpresa => $"OU=MiniCorp,{_cfg.BaseDn}";

    public IReadOnlyList<string> Setores => _cfg.Setores;

    public Operador? Autenticar(string login, string senha)
    {
        // Senha vazia em LDAP vira acesso anônimo e "funcionaria"
        if (!Login.Valido(login) || string.IsNullOrEmpty(senha)) return null;

        try
        {
            using var _ = Conectar(login, senha);
        }
        catch (LdapException e) when (e.ErrorCode == (int)LdapErro.CredencialInvalida)
        {
            return null;
        }
        catch (LdapException e)
        {
            throw Indisponivel(e);
        }

        // 1.2.840.113556.1.4.1941 também considera grupos dentro de grupos
        var filtro = $"(&(objectClass=user)(sAMAccountName={LdapTexto.EscaparFiltro(login)})" +
                     $"(memberOf:1.2.840.113556.1.4.1941:={LdapTexto.EscaparFiltro(_cfg.GrupoAdmins)}))";
        return Executar(c =>
        {
            var achados = Buscar(c, _cfg.BaseDn, filtro);
            return achados.Count == 0 ? null : new Operador(login, Texto(achados[0], "displayName") ?? login);
        });
    }

    public IReadOnlyList<Funcionario> Listar() => Executar(c =>
        Buscar(c, OuEmpresa, "(&(objectCategory=person)(objectClass=user))")
            .Select(Converter)
            .OrderBy(f => f.Nome, StringComparer.OrdinalIgnoreCase)
            .ToList());

    public Funcionario? Obter(string login) =>
        Login.Valido(login) ? Executar(c => Procurar(c, login) is { } e ? Converter(e) : null) : null;

    public void Criar(NovoFuncionario novo, string senha) => Executar(c =>
    {
        var login = novo.LoginDesejado;
        if (!Login.Valido(login)) throw new DiretorioException("Login inválido.");
        ExigirSetor(novo.Setor);
        if (Buscar(c, _cfg.BaseDn, $"(sAMAccountName={LdapTexto.EscaparFiltro(login)})").Count > 0)
            throw new DiretorioException("Já existe uma conta com esse login.");

        var dn = $"CN={login},OU={novo.Setor},{OuEmpresa}";
        c.SendRequest(new AddRequest(dn,
            new DirectoryAttribute("objectClass", "user"),
            new DirectoryAttribute("sAMAccountName", login),
            new DirectoryAttribute("userPrincipalName", $"{login}@{_cfg.Dominio}"),
            new DirectoryAttribute("givenName", novo.Nome),
            new DirectoryAttribute("sn", novo.Sobrenome),
            new DirectoryAttribute("displayName", $"{novo.Nome} {novo.Sobrenome}"),
            new DirectoryAttribute("title", novo.Cargo),
            new DirectoryAttribute("department", novo.Setor),
            new DirectoryAttribute("homeDirectory", _cfg.PastaPessoal),
            new DirectoryAttribute("homeDrive", _cfg.UnidadePessoal),
            new DirectoryAttribute("userAccountControl", (ContaNormal | ContaDesativada).ToString())));
        try
        {
            GravarSenha(c, dn, senha);
            AlterarGrupo(c, dn, novo.Setor, DirectoryAttributeOperation.Add);
            // Só ativa a conta quando ela já tem senha e setor
            Substituir(c, dn, "userAccountControl", ContaNormal.ToString());
        }
        catch
        {
            Desfazer(c, dn);
            throw;
        }
        return true;
    });

    public void DefinirAtivo(string login, bool ativo) => ComFuncionario(login, (c, e) =>
    {
        var atual = int.Parse(Texto(e, "userAccountControl")!);
        var novo = ativo ? atual & ~ContaDesativada : atual | ContaDesativada;
        Substituir(c, e.DistinguishedName, "userAccountControl", novo.ToString());
    });

    public void RedefinirSenha(string login, string senha) => ComFuncionario(login, (c, e) =>
    {
        GravarSenha(c, e.DistinguishedName, senha);
        Substituir(c, e.DistinguishedName, "lockoutTime", "0");
    });

    public void MudarSetor(string login, string setor)
    {
        ExigirSetor(setor);
        ComFuncionario(login, (c, e) =>
        {
            var anterior = LdapTexto.SetorDoDn(e.DistinguishedName);
            if (anterior == setor) return;

            // Tira o acesso antigo primeiro: se algo falhar, a pessoa fica com acesso a menos, nunca a mais
            AlterarGrupo(c, e.DistinguishedName, anterior, DirectoryAttributeOperation.Delete);
            c.SendRequest(new ModifyDNRequest(e.DistinguishedName, $"OU={setor},{OuEmpresa}", $"CN={login}"));
            var dn = $"CN={login},OU={setor},{OuEmpresa}";
            Substituir(c, dn, "department", setor);
            AlterarGrupo(c, dn, setor, DirectoryAttributeOperation.Add);
        });
    }

    private LdapConnection Conectar(string login, string senha)
    {
        var conexao = new LdapConnection(
            new LdapDirectoryIdentifier(_cfg.Servidor, 636),
            new NetworkCredential($"{login}@{_cfg.Dominio}", senha),
            AuthType.Basic)
        {
            Timeout = TimeSpan.FromSeconds(10),
        };
        try
        {
            conexao.SessionOptions.ProtocolVersion = 3;
            conexao.SessionOptions.SecureSocketLayer = true;
            conexao.SessionOptions.ReferralChasing = ReferralChasingOptions.None;
            conexao.Bind();
            return conexao;
        }
        catch
        {
            conexao.Dispose();
            throw;
        }
    }

    private T Executar<T>(Func<LdapConnection, T> acao)
    {
        try
        {
            using var conexao = Conectar(_cfg.Usuario, _cfg.Senha);
            return acao(conexao);
        }
        catch (LdapException e)
        {
            throw Indisponivel(e);
        }
        catch (DirectoryOperationException e)
        {
            log.LogError(e, "O domínio recusou a operação: {Resultado}", e.Response?.ResultCode);
            throw new DiretorioException("O domínio recusou a operação. Veja o log do servidor.", e);
        }
    }

    private void ComFuncionario(string login, Action<LdapConnection, SearchResultEntry> acao) => Executar(c =>
    {
        var entrada = Login.Valido(login) ? Procurar(c, login) : null;
        acao(c, entrada ?? throw new DiretorioException("Funcionário não encontrado."));
        return true;
    });

    private SearchResultEntry? Procurar(LdapConnection c, string login) =>
        Buscar(c, OuEmpresa, $"(&(objectClass=user)(sAMAccountName={LdapTexto.EscaparFiltro(login)}))").FirstOrDefault();

    private static List<SearchResultEntry> Buscar(LdapConnection c, string baseDn, string filtro)
    {
        var resposta = (SearchResponse)c.SendRequest(new SearchRequest(baseDn, filtro, SearchScope.Subtree, Atributos));
        return [.. resposta.Entries.Cast<SearchResultEntry>()];
    }

    private static void GravarSenha(LdapConnection c, string dn, string senha)
    {
        // O AD exige a senha entre aspas e em UTF-16
        Substituir(c, dn, "unicodePwd", Encoding.Unicode.GetBytes($"\"{senha}\""));
        // Obriga a troca no próximo login
        Substituir(c, dn, "pwdLastSet", "0");
    }

    private static void Substituir(LdapConnection c, string dn, string atributo, object valor) =>
        c.SendRequest(new ModifyRequest(dn, DirectoryAttributeOperation.Replace, atributo, valor));

    private void AlterarGrupo(LdapConnection c, string dn, string setor, DirectoryAttributeOperation operacao)
    {
        try
        {
            c.SendRequest(new ModifyRequest($"CN=GG-{setor},OU=Grupos,{OuEmpresa}", operacao, "member", dn));
        }
        catch (DirectoryOperationException e) when (
            operacao == DirectoryAttributeOperation.Delete &&
            e.Response?.ResultCode is ResultCode.NoSuchAttribute or ResultCode.UnwillingToPerform)
        {
            log.LogWarning("{Dn} não estava no grupo do setor {Setor}", dn, setor);
        }
    }

    private void Desfazer(LdapConnection c, string dn)
    {
        try
        {
            c.SendRequest(new DeleteRequest(dn));
        }
        catch (Exception e)
        {
            log.LogError(e, "Conta incompleta ficou desativada em {Dn}", dn);
        }
    }

    private void ExigirSetor(string setor)
    {
        if (!Setores.Contains(setor)) throw new DiretorioException("Setor inválido.");
    }

    private DiretorioException Indisponivel(LdapException e)
    {
        log.LogError(e, "Falha ao falar com o domínio (código {Codigo})", e.ErrorCode);
        return new DiretorioException("Não foi possível falar com o domínio. Tente de novo em instantes.", e);
    }

    private static Funcionario Converter(SearchResultEntry e)
    {
        var login = Texto(e, "sAMAccountName")!;
        return new Funcionario(
            login,
            Texto(e, "displayName") ?? login,
            LdapTexto.SetorDoDn(e.DistinguishedName),
            Texto(e, "title") ?? "",
            (int.Parse(Texto(e, "userAccountControl") ?? "0") & ContaDesativada) == 0);
    }

    private static string? Texto(SearchResultEntry e, string atributo) =>
        e.Attributes[atributo] is { Count: > 0 } valores ? (string)valores.GetValues(typeof(string))[0] : null;

    private enum LdapErro { CredencialInvalida = 49 }
}
