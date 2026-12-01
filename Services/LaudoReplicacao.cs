namespace SgdBaldan.Services;

/// <summary>Chave de comparação para não replicar o mesmo item duas vezes (ignora maiúsculas, espaços e vírgula/ponto).</summary>
public static class LaudoReplicacao
{
    public static string Chave(params string?[] partes) =>
        string.Join("|", partes.Select(p => string.Join(' ',
            (p ?? string.Empty).Trim().ToUpperInvariant().Replace(',', '.')
                .Split(' ', StringSplitOptions.RemoveEmptyEntries))));
}
