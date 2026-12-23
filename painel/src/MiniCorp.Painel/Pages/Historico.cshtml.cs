using MiniCorp.Painel.Dados;

namespace MiniCorp.Painel.Pages;

public class HistoricoModel(Banco banco) : PaginaBase(banco)
{
    public IReadOnlyList<Registro> Registros { get; private set; } = [];

    public void OnGet() => Registros = Banco.Historico();
}
