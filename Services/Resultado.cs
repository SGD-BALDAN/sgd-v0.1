namespace SgdBaldan.Services;

<<<<<<< Updated upstream
=======
/// <summary>Por que uma operação falhou. O controller usa isso para escolher entre 404, 403 ou mostrar a mensagem.</summary>
public enum MotivoFalha
{
    Nenhum,
    /// <summary>Regra de negócio ou validação: há uma mensagem para o usuário.</summary>
    Regra,
    NaoEncontrado,
    Proibido,
    /// <summary>O laudo foi alterado por outra pessoa (ou está reservado para edição): a gravação foi recusada e há uma mensagem para o usuário.</summary>
    Conflito
}

/// <summary>Erro de validação. Campo vazio = erro geral do formulário (mesma convenção do ModelState).</summary>
public record ErroCampo(string Campo, string Mensagem)
{
    public static ErroCampo Geral(string mensagem) => new("", mensagem);
}

>>>>>>> Stashed changes
/// <summary>Resultado de uma operação de negócio (sucesso ou mensagem de erro para o usuário).</summary>
public class Resultado
{
    public bool Sucesso { get; init; }
    /// <summary>Mensagem para o usuário. Várias mensagens são separadas por quebra de linha.</summary>
    public string? Erro { get; init; }

    public static Resultado Ok() => new() { Sucesso = true };
    public static Resultado Falha(string erro) => new() { Sucesso = false, Erro = erro };
}

public class Resultado<T> : Resultado
{
    public T? Valor { get; init; }

    public static Resultado<T> Ok(T valor) => new() { Sucesso = true, Valor = valor };
    public static new Resultado<T> Falha(string erro) => new() { Sucesso = false, Erro = erro };
}
