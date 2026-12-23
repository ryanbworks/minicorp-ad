using System.Collections.Concurrent;

namespace MiniCorp.Painel.Diretorio;

/// <summary>Diretório em memória, para conhecer o painel sem ter um domínio.</summary>
public class DemoDirectoryService : IDirectoryService
{
    public const string LoginDemo = "admin";
    public const string SenhaDemo = "demo";

    private readonly ConcurrentDictionary<string, Funcionario> _pessoas = new(
        new Funcionario[]
        {
            new("ana.souza", "Ana Souza", "RH", "Analista de RH", true),
            new("bruno.lima", "Bruno Lima", "Financeiro", "Analista financeiro", true),
            new("carla.dias", "Carla Dias", "TI", "Analista de suporte", true),
            new("diego.alves", "Diego Alves", "Financeiro", "Assistente fiscal", false),
        }.ToDictionary(f => f.Login));

    public IReadOnlyList<string> Setores { get; } = ["Financeiro", "RH", "TI"];

    public Operador? Autenticar(string login, string senha) =>
        login == LoginDemo && senha == SenhaDemo ? new Operador(LoginDemo, "Administrador") : null;

    public IReadOnlyList<Funcionario> Listar() => [.. _pessoas.Values.OrderBy(f => f.Nome, StringComparer.OrdinalIgnoreCase)];

    public Funcionario? Obter(string login) => _pessoas.GetValueOrDefault(login);

    public void Criar(NovoFuncionario novo, string senha)
    {
        ExigirSetor(novo.Setor);
        var pessoa = new Funcionario(novo.LoginDesejado, $"{novo.Nome} {novo.Sobrenome}", novo.Setor, novo.Cargo, true);
        if (!_pessoas.TryAdd(pessoa.Login, pessoa))
            throw new DiretorioException("Já existe uma conta com esse login.");
    }

    public void DefinirAtivo(string login, bool ativo) => Alterar(login, f => f with { Ativo = ativo });

    public void RedefinirSenha(string login, string senha) => Alterar(login, f => f);

    public void MudarSetor(string login, string setor)
    {
        ExigirSetor(setor);
        Alterar(login, f => f with { Setor = setor });
    }

    private void Alterar(string login, Func<Funcionario, Funcionario> mudanca)
    {
        if (!_pessoas.TryGetValue(login, out var atual))
            throw new DiretorioException("Funcionário não encontrado.");
        _pessoas[login] = mudanca(atual);
    }

    private void ExigirSetor(string setor)
    {
        if (!Setores.Contains(setor)) throw new DiretorioException("Setor inválido.");
    }
}
