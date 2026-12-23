using Microsoft.AspNetCore.Mvc;
using MiniCorp.Painel.Dados;
using MiniCorp.Painel.Diretorio;

namespace MiniCorp.Painel.Pages;

public class IndexModel(IDirectoryService diretorio, Banco banco) : PaginaBase(banco)
{
    [BindProperty(SupportsGet = true)] public string? Busca { get; set; }
    [BindProperty(SupportsGet = true)] public string? Setor { get; set; }

    public IReadOnlyList<string> Setores => diretorio.Setores;
    public IReadOnlyList<Funcionario> Pessoas { get; private set; } = [];
    public IReadOnlyDictionary<string, Uso> Uso { get; private set; } = new Dictionary<string, Uso>();
    public int Total { get; private set; }
    public int Ativos { get; private set; }
    public string? Erro { get; private set; }

    public void OnGet()
    {
        try
        {
            var todos = diretorio.Listar();
            Total = todos.Count;
            Ativos = todos.Count(f => f.Ativo);
            Pessoas = [.. todos.Where(f =>
                (string.IsNullOrEmpty(Setor) || f.Setor == Setor) &&
                (string.IsNullOrWhiteSpace(Busca) ||
                 f.Nome.Contains(Busca.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 f.Login.Contains(Busca.Trim(), StringComparison.OrdinalIgnoreCase)))];
            Uso = Banco.LerUso();
        }
        catch (DiretorioException e)
        {
            Erro = e.Message;
        }
    }
}
