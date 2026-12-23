using Microsoft.AspNetCore.Mvc;
using MiniCorp.Painel.Dados;
using MiniCorp.Painel.Diretorio;

namespace MiniCorp.Painel.Pages;

public class FuncionarioModel(IDirectoryService diretorio, Banco banco) : PaginaBase(banco)
{
    [BindProperty(SupportsGet = true)] public string Login { get; set; } = "";

    public Funcionario Pessoa { get; private set; } = null!;
    public IReadOnlyList<string> Setores => diretorio.Setores;
    public Uso Uso => Banco.LerUso().GetValueOrDefault(Login) ?? new Uso(Login, 0, 0);
    public string? Erro { get; private set; }
    public string? Aviso { get; private set; }
    public string? SenhaGerada { get; private set; }

    public IActionResult OnGet() => Mostrar();

    public IActionResult OnPostSetor(string setor) => Fazer(
        () => diretorio.MudarSetor(Login, setor), $"Moveu para o setor {setor}", "Setor alterado. Vale a partir do próximo login.");

    public IActionResult OnPostAtivar() => Fazer(
        () => diretorio.DefinirAtivo(Login, true), "Ativou a conta", "Conta ativada.");

    public IActionResult OnPostDesativar() => Fazer(
        () => diretorio.DefinirAtivo(Login, false), "Desativou a conta", "Conta desativada.");

    public IActionResult OnPostSenha()
    {
        var senha = SenhaTemporaria.Gerar();
        var resultado = Fazer(() => diretorio.RedefinirSenha(Login, senha), "Redefiniu a senha", null);
        if (Erro is null) SenhaGerada = senha;
        return resultado;
    }

    private IActionResult Fazer(Action acao, string registro, string? aviso)
    {
        try
        {
            acao();
            Registrar(registro, Login);
            Aviso = aviso;
        }
        catch (DiretorioException e)
        {
            Erro = e.Message;
        }
        return Mostrar();
    }

    private IActionResult Mostrar()
    {
        if (diretorio.Obter(Login) is not { } pessoa) return NotFound();
        Pessoa = pessoa;
        return Page();
    }
}
