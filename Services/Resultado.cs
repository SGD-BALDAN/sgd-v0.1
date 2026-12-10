namespace SgdBaldan.Services;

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

/// <summary>Resultado de uma operação de negócio (sucesso ou mensagem de erro para o usuário).</summary>
public class Resultado
{
    public bool Sucesso { get; init; }
    /// <summary>Mensagem de erro para o usuário. Várias mensagens são separadas por quebra de linha.</summary>
    public string? Erro { get; init; }
    /// <summary>Mensagem de sucesso para o usuário (opcional).</summary>
    public string? Mensagem { get; init; }
    public MotivoFalha Motivo { get; init; }
    /// <summary>Erros por campo, quando a falha é de validação de formulário.</summary>
    public IReadOnlyList<ErroCampo> Erros { get; init; } = Array.Empty<ErroCampo>();

    public static Resultado Ok() => new() { Sucesso = true };
    public static Resultado Falha(string erro) => new() { Sucesso = false, Erro = erro, Motivo = MotivoFalha.Regra };
    public static Resultado NaoEncontrado(string? mensagem = null) => new() { Sucesso = false, Erro = mensagem, Motivo = MotivoFalha.NaoEncontrado };
    public static Resultado Proibido() => new() { Sucesso = false, Motivo = MotivoFalha.Proibido };
    public static Resultado Invalido(IReadOnlyList<ErroCampo> erros) => new()
    {
        Sucesso = false, Motivo = MotivoFalha.Regra, Erros = erros,
        Erro = string.Join("\n", erros.Select(e => e.Mensagem))
    };
}

public class Resultado<T> : Resultado
{
    public T? Valor { get; init; }

    public static Resultado<T> Ok(T valor, string? mensagem = null) => new() { Sucesso = true, Valor = valor, Mensagem = mensagem };
    public static new Resultado<T> Falha(string erro) => new() { Sucesso = false, Erro = erro, Motivo = MotivoFalha.Regra };
    /// <summary>Falha de regra que ainda devolve um valor de contexto (ex.: a referência do laudo, para o controller saber para onde voltar).</summary>
    public static Resultado<T> Falha(string erro, T valor) => new() { Sucesso = false, Erro = erro, Valor = valor, Motivo = MotivoFalha.Regra };
    public static new Resultado<T> NaoEncontrado(string? mensagem = null) => new() { Sucesso = false, Erro = mensagem, Motivo = MotivoFalha.NaoEncontrado };
    public static new Resultado<T> Proibido() => new() { Sucesso = false, Motivo = MotivoFalha.Proibido };
    public static new Resultado<T> Invalido(IReadOnlyList<ErroCampo> erros) => new()
    {
        Sucesso = false, Motivo = MotivoFalha.Regra, Erros = erros,
        Erro = string.Join("\n", erros.Select(e => e.Mensagem))
    };
}
