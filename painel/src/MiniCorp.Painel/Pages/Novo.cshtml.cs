using Microsoft.AspNetCore.Mvc;
using MiniCorp.Painel.Dados;
using MiniCorp.Painel.Diretorio;

namespace MiniCorp.Painel.Pages;

public class NovoModel(IDirectoryService diretorio, Banco banco) : PaginaBase(banco)
{
    [BindProperty] public NovoFuncionario Dados { get; set; } = new();

    public IReadOnlyList<string> Setores => diretorio.Setores;
    public string? SenhaGerada { get; private set; }

    public void OnGet() { }

    public void OnPost()
    {
        if (!ModelState.IsValid) return;
        var senha = SenhaTemporaria.Gerar();
        try
        {
            diretorio.Criar(Dados, senha);
        }
        catch (DiretorioException e)
        {
            ModelState.AddModelError("", e.Message);
            return;
        }
        Registrar($"Criou a conta no setor {Dados.Setor}", Dados.LoginDesejado);
        SenhaGerada = senha;
    }
}
