using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MiniCorp.Painel.Dados;
using MiniCorp.Painel.Diretorio;

namespace MiniCorp.Painel.Pages;

[EnableRateLimiting("login")]
public class EntrarModel(IDirectoryService diretorio, Banco banco) : PaginaBase(banco)
{
    [BindProperty, Required(ErrorMessage = "Informe o usuário."), StringLength(64)]
    public string Usuario { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Informe a senha."), StringLength(256)]
    public string Senha { get; set; } = "";

    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? RedirectToPage("/Index") : Page();

    public async Task<IActionResult> OnPostAsync(string? voltar)
    {
        if (!ModelState.IsValid) return Page();

        Operador? operador;
        try
        {
            operador = diretorio.Autenticar(Usuario.Trim().ToLowerInvariant(), Senha);
        }
        catch (DiretorioException e)
        {
            ModelState.AddModelError("", e.Message);
            return Page();
        }

        if (operador is null)
        {
            // Mesma mensagem para senha errada e falta de permissão, para não revelar quais contas existem
            ModelState.AddModelError("", "Usuário ou senha incorretos, ou sem acesso ao painel.");
            return Page();
        }

        var identidade = new ClaimsIdentity([new Claim(ClaimTypes.Name, operador.Login)], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identidade));
        Banco.Registrar(operador.Login, "Entrou no painel", "-", HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString());
        return Url.IsLocalUrl(voltar) ? LocalRedirect(voltar) : RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostSairAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Entrar");
    }
}
