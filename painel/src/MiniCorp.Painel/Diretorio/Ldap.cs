using System.Text;

namespace MiniCorp.Painel.Diretorio;

public class LdapOpcoes
{
    public string Servidor { get; set; } = "";
    public string Dominio { get; set; } = "";
    public string BaseDn { get; set; } = "";
    public string Usuario { get; set; } = "";
    public string Senha { get; set; } = "";
    public string GrupoAdmins { get; set; } = "";
    public string PastaPessoal { get; set; } = "";
    public string UnidadePessoal { get; set; } = "U:";
    public string[] Setores { get; set; } = [];
}

public static class LdapTexto
{
    /// <summary>Escapa um valor usado em filtro de busca (RFC 4515), evitando injeção de LDAP.</summary>
    public static string EscaparFiltro(string valor)
    {
        var saida = new StringBuilder(valor.Length);
        foreach (var c in valor)
        {
            saida.Append(c switch
            {
                '\\' => @"\5c",
                '*' => @"\2a",
                '(' => @"\28",
                ')' => @"\29",
                '\0' => @"\00",
                _ => c.ToString(),
            });
        }
        return saida.ToString();
    }

    /// <summary>"CN=ana.souza,OU=RH,OU=MiniCorp,..." devolve "RH". O CN é o login, que não tem vírgulas.</summary>
    public static string SetorDoDn(string dn)
    {
        var partes = dn.Split(',');
        return partes.Length > 1 && partes[1].StartsWith("OU=", StringComparison.OrdinalIgnoreCase) ? partes[1][3..] : "";
    }
}
