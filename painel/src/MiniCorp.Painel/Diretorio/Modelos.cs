using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace MiniCorp.Painel.Diretorio;

public record Funcionario(string Login, string Nome, string Setor, string Cargo, bool Ativo);

public record Operador(string Login, string Nome);

public class NovoFuncionario
{
    [Required(ErrorMessage = "Informe o nome."), StringLength(60, ErrorMessage = "Use até 60 caracteres.")]
    public string Nome { get; set; } = "";

    [Required(ErrorMessage = "Informe o sobrenome."), StringLength(60, ErrorMessage = "Use até 60 caracteres.")]
    public string Sobrenome { get; set; } = "";

    [Required(ErrorMessage = "Informe o login."),
     RegularExpression(Login.Formato, ErrorMessage = "Use de 3 a 20 letras minúsculas, números, ponto ou hífen, começando por letra.")]
    public string LoginDesejado { get; set; } = "";

    [Required(ErrorMessage = "Escolha o setor.")]
    public string Setor { get; set; } = "";

    [Required(ErrorMessage = "Informe o cargo."), StringLength(60, ErrorMessage = "Use até 60 caracteres.")]
    public string Cargo { get; set; } = "";
}

/// <summary>Erro que pode ser mostrado a quem está usando o painel.</summary>
public class DiretorioException(string mensagem, Exception? causa = null) : Exception(mensagem, causa);

public static partial class Login
{
    // O limite de 20 caracteres vem do sAMAccountName do Active Directory
    public const string Formato = @"^[a-z][a-z0-9.\-]{1,18}[a-z0-9]$";

    [GeneratedRegex(@"\A[a-z][a-z0-9.\-]{1,18}[a-z0-9]\z")]
    private static partial Regex Regra();

    public static bool Valido(string? login) => login is not null && Regra().IsMatch(login);
}

public static class SenhaTemporaria
{
    private const string Minusculas = "abcdefghijkmnpqrstuvwxyz";
    private const string Maiusculas = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Numeros = "23456789";

    /// <summary>Gera 14 caracteres sem símbolos ambíguos (0/O, 1/l) e com os três tipos exigidos pelo domínio.</summary>
    public static string Gerar()
    {
        var senha = RandomNumberGenerator.GetItems<char>(Minusculas + Maiusculas + Numeros, 11)
            .Append(RandomNumberGenerator.GetItems<char>(Minusculas, 1)[0])
            .Append(RandomNumberGenerator.GetItems<char>(Maiusculas, 1)[0])
            .Append(RandomNumberGenerator.GetItems<char>(Numeros, 1)[0])
            .ToArray();
        RandomNumberGenerator.Shuffle<char>(senha);
        return new string(senha);
    }
}
