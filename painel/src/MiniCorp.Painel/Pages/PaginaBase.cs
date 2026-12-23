using Microsoft.AspNetCore.Mvc.RazorPages;
using MiniCorp.Painel.Dados;

namespace MiniCorp.Painel.Pages;

public abstract class PaginaBase(Banco banco) : PageModel
{
    protected Banco Banco { get; } = banco;

    /// <summary>Nunca passar senhas aqui.</summary>
    protected void Registrar(string acao, string alvo) =>
        Banco.Registrar(User.Identity?.Name ?? "-", acao, alvo, HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString());
}
