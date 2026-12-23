using Microsoft.Data.Sqlite;

namespace MiniCorp.Painel.Dados;

public record Registro(DateTime Quando, string Operador, string Acao, string Alvo, string Ip);

public record Uso(string Login, long Usado, long Limite)
{
    public int Percentual => Limite <= 0 ? 0 : (int)Math.Clamp(Usado * 100 / Limite, 0, 100);
}

/// <summary>Guarda o histórico de ações e o espaço usado. As contas ficam somente no AD.</summary>
public sealed class Banco : IDisposable
{
    private readonly string _conexao;
    private readonly SqliteConnection _mantida;

    public Banco(string conexao)
    {
        _conexao = conexao;
        _mantida = Abrir(); // um banco em memória some quando a última conexão fecha
        Executar("""
            CREATE TABLE IF NOT EXISTS historico (
              id INTEGER PRIMARY KEY, quando INTEGER NOT NULL, operador TEXT NOT NULL,
              acao TEXT NOT NULL, alvo TEXT NOT NULL, ip TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS uso (
              login TEXT PRIMARY KEY, usado INTEGER NOT NULL, limite INTEGER NOT NULL);
            """);
    }

    public void Registrar(string operador, string acao, string alvo, string? ip) =>
        Executar("INSERT INTO historico (quando, operador, acao, alvo, ip) VALUES ($q, $o, $a, $l, $i)",
            ("$q", DateTimeOffset.UtcNow.ToUnixTimeSeconds()), ("$o", operador), ("$a", acao), ("$l", alvo), ("$i", ip ?? "-"));

    public IReadOnlyList<Registro> Historico(int limite = 200)
    {
        using var c = Abrir();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT quando, operador, acao, alvo, ip FROM historico ORDER BY id DESC LIMIT $n";
        cmd.Parameters.AddWithValue("$n", limite);
        using var r = cmd.ExecuteReader();
        var lista = new List<Registro>();
        while (r.Read())
        {
            lista.Add(new Registro(DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(0)).LocalDateTime,
                r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4)));
        }
        return lista;
    }

    public void SalvarUso(IEnumerable<Uso> itens)
    {
        using var c = Abrir();
        using var t = c.BeginTransaction();
        foreach (var i in itens)
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = t;
            cmd.CommandText = """
                INSERT INTO uso (login, usado, limite) VALUES ($l, $u, $m)
                ON CONFLICT (login) DO UPDATE SET usado = $u, limite = $m
                """;
            cmd.Parameters.AddWithValue("$l", i.Login);
            cmd.Parameters.AddWithValue("$u", i.Usado);
            cmd.Parameters.AddWithValue("$m", i.Limite);
            cmd.ExecuteNonQuery();
        }
        t.Commit();
    }

    public IReadOnlyDictionary<string, Uso> LerUso()
    {
        using var c = Abrir();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT login, usado, limite FROM uso";
        using var r = cmd.ExecuteReader();
        var mapa = new Dictionary<string, Uso>();
        while (r.Read()) mapa[r.GetString(0)] = new Uso(r.GetString(0), r.GetInt64(1), r.GetInt64(2));
        return mapa;
    }

    public void Dispose() => _mantida.Dispose();

    private SqliteConnection Abrir()
    {
        var c = new SqliteConnection(_conexao);
        c.Open();
        return c;
    }

    private void Executar(string sql, params (string Nome, object Valor)[] parametros)
    {
        using var c = Abrir();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (nome, valor) in parametros) cmd.Parameters.AddWithValue(nome, valor);
        cmd.ExecuteNonQuery();
    }
}
