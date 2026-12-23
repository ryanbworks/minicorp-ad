using MiniCorp.Painel.Diretorio;

namespace MiniCorp.Painel.Tests;

public class DiretorioTests
{
    [Theory]
    [InlineData("ana.souza", "ana.souza")]
    [InlineData("*", @"\2a")]
    [InlineData("x)(objectClass=*", @"x\29\28objectClass=\2a")]
    [InlineData(@"a\b", @"a\5cb")]
    public void Filtro_ldap_e_escapado(string entrada, string esperado) =>
        Assert.Equal(esperado, LdapTexto.EscaparFiltro(entrada));

    [Theory]
    [InlineData("ana.souza", true)]
    [InlineData("Ana", false)]
    [InlineData("a", false)]
    [InlineData("ana,ou=ti", false)]
    [InlineData("ana*", false)]
    [InlineData("ana.souza\n", false)]
    [InlineData("login.com.mais.de.vinte.letras", false)]
    [InlineData(null, false)]
    public void Login_segue_o_formato(string? login, bool valido) => Assert.Equal(valido, Login.Valido(login));

    [Fact]
    public void Setor_vem_da_ou() =>
        Assert.Equal("RH", LdapTexto.SetorDoDn("CN=ana.souza,OU=RH,OU=MiniCorp,DC=corp"));

    [Fact]
    public void Senha_temporaria_atende_a_politica_do_dominio()
    {
        var senhas = Enumerable.Range(0, 500).Select(_ => SenhaTemporaria.Gerar()).ToList();
        Assert.All(senhas, s =>
        {
            Assert.Equal(14, s.Length);
            Assert.Contains(s, char.IsUpper);
            Assert.Contains(s, char.IsLower);
            Assert.Contains(s, char.IsDigit);
        });
        Assert.Equal(senhas.Count, senhas.Distinct().Count());
    }

    [Fact]
    public void Nao_cria_login_repetido()
    {
        var d = new DemoDirectoryService();
        var novo = new NovoFuncionario { Nome = "Ana", Sobrenome = "Souza", LoginDesejado = "ana.souza", Setor = "RH", Cargo = "x" };
        Assert.Throws<DiretorioException>(() => d.Criar(novo, "x"));
    }
}
