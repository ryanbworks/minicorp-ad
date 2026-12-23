using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using MiniCorp.Painel.Dados;
using MiniCorp.Painel.Diretorio;

namespace MiniCorp.Painel.Tests;

public partial class PainelTests : IDisposable
{
    private const string Token = "token-de-teste";
    private readonly WebApplicationFactory<Program> _app = Criar(1000);

    private static WebApplicationFactory<Program> Criar(int tentativas) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b
            .UseSetting("Modo", "Demo")
            .UseSetting("TokenUso", Token)
            .UseSetting("Login:TentativasPorMinuto", tentativas.ToString()));

    public void Dispose() => _app.Dispose();

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex CampoCsrf();

    [GeneratedRegex("<code>([^<]+)</code>")]
    private static partial Regex CampoSenha();

    private static HttpClient Cliente(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    private static async Task<HttpResponseMessage> Enviar(HttpClient c, string pagina, string destino, params (string, string)[] campos)
    {
        var html = await c.GetStringAsync(pagina);
        var form = campos.ToDictionary(x => x.Item1, x => x.Item2);
        form["__RequestVerificationToken"] = CampoCsrf().Match(html).Groups[1].Value;
        return await c.PostAsync(destino, new FormUrlEncodedContent(form));
    }

    private static Task<HttpResponseMessage> Entrar(HttpClient c, string senha = DemoDirectoryService.SenhaDemo) =>
        Enviar(c, "/Entrar", "/Entrar", ("Usuario", "admin"), ("Senha", senha));

    private async Task<HttpClient> Logado()
    {
        var c = Cliente(_app);
        Assert.Equal(HttpStatusCode.Redirect, (await Entrar(c)).StatusCode);
        return c;
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Novo")]
    [InlineData("/Historico")]
    [InlineData("/funcionario/ana.souza")]
    public async Task Sem_login_vai_para_a_entrada(string pagina)
    {
        var r = await Cliente(_app).GetAsync(pagina);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Entrar", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Senha_errada_nao_entra()
    {
        var c = Cliente(_app);
        var r = await Entrar(c, "errada");
        Assert.Contains("incorretos", await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await c.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task Tentativas_de_login_sao_limitadas()
    {
        using var app = Criar(3);
        var c = Cliente(app);
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.OK, (await Entrar(c, "errada")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Entrar(c)).StatusCode);
    }

    [Fact]
    public async Task Formulario_sem_token_csrf_e_recusado()
    {
        var c = await Logado();
        var r = await c.PostAsync("/funcionario/ana.souza?handler=Desativar", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(_app.Services.GetRequiredService<IDirectoryService>().Obter("ana.souza")!.Ativo);
    }

    [Fact]
    public async Task Nao_redireciona_para_outro_site_depois_do_login()
    {
        var c = Cliente(_app);
        var r = await Enviar(c, "/Entrar", "/Entrar?voltar=https://exemplo.com", ("Usuario", "admin"), ("Senha", "demo"));
        Assert.Equal("/", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Ciclo_completo_de_um_funcionario()
    {
        var c = await Logado();
        var diretorio = _app.Services.GetRequiredService<IDirectoryService>();

        var r = await Enviar(c, "/Novo", "/Novo", ("Dados.Nome", "Elisa"), ("Dados.Sobrenome", "Ramos"),
            ("Dados.LoginDesejado", "elisa.ramos"), ("Dados.Setor", "RH"), ("Dados.Cargo", "Recrutadora"));
        var senha = CampoSenha().Match(await r.Content.ReadAsStringAsync()).Groups[1].Value;
        Assert.Equal(14, senha.Length);
        Assert.Contains("Elisa Ramos", await c.GetStringAsync("/"));

        const string pagina = "/funcionario/elisa.ramos";
        await Enviar(c, pagina, pagina + "?handler=Setor", ("setor", "TI"));
        await Enviar(c, pagina, pagina + "?handler=Desativar");
        Assert.Equal(new Funcionario("elisa.ramos", "Elisa Ramos", "TI", "Recrutadora", false), diretorio.Obter("elisa.ramos"));

        var historico = _app.Services.GetRequiredService<Banco>().Historico();
        Assert.Equal(["Desativou a conta", "Moveu para o setor TI", "Criou a conta no setor RH", "Entrou no painel"], historico.Select(h => h.Acao));
        Assert.DoesNotContain(historico, h => h.ToString().Contains(senha));
    }

    [Fact]
    public async Task Login_invalido_nao_cria_conta()
    {
        var c = await Logado();
        var r = await Enviar(c, "/Novo", "/Novo", ("Dados.Nome", "X"), ("Dados.Sobrenome", "Y"),
            ("Dados.LoginDesejado", "x,OU=TI"), ("Dados.Setor", "RH"), ("Dados.Cargo", "Z"));
        Assert.Contains("letras min", await r.Content.ReadAsStringAsync());
        Assert.Equal(4, _app.Services.GetRequiredService<IDirectoryService>().Listar().Count);
    }

    [Fact]
    public async Task Funcionario_inexistente_da_404() =>
        Assert.Equal(HttpStatusCode.NotFound, (await (await Logado()).GetAsync("/funcionario/ninguem")).StatusCode);

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("errado", HttpStatusCode.Unauthorized)]
    [InlineData(Token, HttpStatusCode.NoContent)]
    public async Task Envio_de_uso_exige_token(string? token, HttpStatusCode esperado)
    {
        var c = Cliente(_app);
        if (token is not null) c.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var r = await c.PostAsJsonAsync("/api/uso", new[] { new Uso("ana.souza", 10, 100) });
        Assert.Equal(esperado, r.StatusCode);
        if (r.IsSuccessStatusCode) Assert.Equal(10, _app.Services.GetRequiredService<Banco>().LerUso()["ana.souza"].Percentual);
    }
}
