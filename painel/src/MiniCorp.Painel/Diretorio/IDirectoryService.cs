namespace MiniCorp.Painel.Diretorio;

/// <summary>Operações do painel sobre os funcionários, sem depender de onde eles estão guardados.</summary>
public interface IDirectoryService
{
    IReadOnlyList<string> Setores { get; }

    /// <summary>Devolve null se a senha estiver errada ou se a pessoa não puder usar o painel.</summary>
    Operador? Autenticar(string login, string senha);

    IReadOnlyList<Funcionario> Listar();
    Funcionario? Obter(string login);
    void Criar(NovoFuncionario novo, string senha);
    void DefinirAtivo(string login, bool ativo);
    void RedefinirSenha(string login, string senha);
    void MudarSetor(string login, string setor);
}
