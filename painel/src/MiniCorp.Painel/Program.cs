using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using MiniCorp.Painel.Dados;
using MiniCorp.Painel.Diretorio;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;
var demo = cfg["Modo"] switch
{
    "Demo" => true,
    "Ldap" => false,
    var outro => throw new InvalidOperationException($"Modo desconhecido: '{outro}'. Use Demo ou Ldap."),
};

if (demo)
{
    builder.Services.AddSingleton<IDirectoryService, DemoDirectoryService>();
    builder.Services.AddSingleton(_ =>
    {
        var banco = new Banco($"Data Source=demo-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        const long gb = 1L << 30;
        banco.SalvarUso([new("ana.souza", gb / 2, 2 * gb), new("bruno.lima", gb * 19 / 10, 2 * gb), new("carla.dias", gb / 9, 2 * gb)]);
        return banco;
    });
}
else
{
    var pasta = cfg["PastaDados"] ?? throw new InvalidOperationException("Configure PastaDados.");
    builder.Services.Configure<LdapOpcoes>(cfg.GetSection("Ldap"));
    builder.Services.AddSingleton<IDirectoryService, LdapDirectoryService>();
    builder.Services.AddSingleton(_ => new Banco($"Data Source={Path.Combine(pasta, "painel.db")}"));
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(pasta, "chaves")));
}

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/");
    o.Conventions.AllowAnonymousToPage("/Entrar");
    o.Conventions.AllowAnonymousToPage("/Erro");
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath = "/Entrar";
    o.ReturnUrlParameter = "voltar";
    o.Cookie.Name = "minicorp";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = demo ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
});
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await ctx.HttpContext.Response.WriteAsync("Muitas tentativas. Espere um minuto e tente de novo.", ct);
    };
    o.AddPolicy("login", http => HttpMethods.IsPost(http.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "-", _ => new()
        {
            PermitLimit = cfg.GetValue("Login:TentativasPorMinuto", 5),
            Window = TimeSpan.FromMinutes(1),
        })
        : RateLimitPartition.GetNoLimiter("leitura"));
});

var app = builder.Build();
app.Services.GetRequiredService<Banco>(); // falha já na partida se o banco não abrir

app.UseExceptionHandler("/Erro");
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h.ContentSecurityPolicy = "default-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    h.XContentTypeOptions = "nosniff";
    h["Referrer-Policy"] = "no-referrer";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

app.MapGet("/saude", () => "ok").AllowAnonymous();

// O servidor de arquivos envia aqui o espaço usado por pessoa
app.MapPost("/api/uso", (HttpRequest req, List<Uso> itens, Banco banco) =>
{
    var token = cfg["TokenUso"];
    var esperado = Encoding.UTF8.GetBytes($"Bearer {token}");
    var recebido = Encoding.UTF8.GetBytes(req.Headers.Authorization.ToString());
    if (string.IsNullOrEmpty(token) || !CryptographicOperations.FixedTimeEquals(esperado, recebido))
        return Results.Unauthorized();
    if (itens.Any(i => i is null || !Login.Valido(i.Login) || i.Usado < 0 || i.Limite < 0))
        return Results.BadRequest();
    banco.SalvarUso(itens);
    return Results.NoContent();
}).AllowAnonymous();

app.Run();

public partial class Program;
