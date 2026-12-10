using Microsoft.Extensions.Options;

namespace SgdBaldan.Infrastructure;

/// <summary>Opções de armazenamento (seção "Armazenamento" do appsettings).</summary>
public class ArmazenamentoOptions
{
    public const string Secao = "Armazenamento";

    /// <summary>
    /// Pasta onde os anexos são gravados. Caminho relativo é resolvido a partir da raiz da aplicação.
    /// Em produção, prefira um caminho absoluto (variável de ambiente Armazenamento__Pasta).
    /// </summary>
    public string? Pasta { get; set; }
}

/// <summary>Grava, lê e apaga arquivos em disco. O banco guarda apenas o caminho relativo devolvido por <see cref="SalvarAsync"/>.</summary>
public interface IArmazenamentoArquivos
{
    /// <summary>Grava o conteúdo com nome gerado (GUID) e devolve o caminho relativo (usa "/" como separador).</summary>
    Task<string> SalvarAsync(Stream conteudo, string extensao, CancellationToken cancellationToken = default);

    /// <summary>Abre o arquivo para leitura. Devolve null se ele não existir.</summary>
    Task<Stream?> AbrirAsync(string caminho, CancellationToken cancellationToken = default);

    /// <summary>Apaga o arquivo (não faz nada se ele não existir).</summary>
    Task ExcluirAsync(string caminho, CancellationToken cancellationToken = default);
}

public class ArmazenamentoArquivos : IArmazenamentoArquivos
{
    private static readonly StringComparison Comparacao =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _pastaBase;
    private readonly string? _pastaLegada;   // onde versões anteriores gravavam (dentro do projeto): só leitura

    public ArmazenamentoArquivos(IOptions<ArmazenamentoOptions> opcoes, IWebHostEnvironment ambiente)
    {
        var configurada = opcoes.Value.Pasta?.Trim();
        var legada = Path.GetFullPath(Path.Combine(ambiente.ContentRootPath, "App_Data", "anexos"));

        // Gravar dentro da pasta do projeto faz o Visual Studio (observador de arquivos / Hot Reload) reagir a cada
        // upload e parar ou reiniciar a aplicação. Sem caminho absoluto configurado, usa uma pasta do usuário, fora do projeto.
        if (string.IsNullOrWhiteSpace(configurada) || !Path.IsPathRooted(configurada))
        {
            var dados = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(dados)) dados = Path.GetTempPath();
            _pastaBase = Path.GetFullPath(Path.Combine(dados, "SgdBaldan", "anexos"));
            _pastaLegada = legada;
        }
        else
        {
            _pastaBase = Path.GetFullPath(configurada);
        }

        // Arquivos de laudo nunca podem ficar acessíveis como arquivo estático.
        if (!string.IsNullOrEmpty(ambiente.WebRootPath))
        {
            var webRoot = Path.GetFullPath(ambiente.WebRootPath).TrimEnd(Path.DirectorySeparatorChar);
            if (_pastaBase.Equals(webRoot, Comparacao) ||
                _pastaBase.StartsWith(webRoot + Path.DirectorySeparatorChar, Comparacao))
            {
                throw new InvalidOperationException(
                    "A pasta de armazenamento de anexos não pode ficar dentro do wwwroot. Ajuste 'Armazenamento:Pasta'.");
            }
        }
    }

    public async Task<string> SalvarAsync(Stream conteudo, string extensao, CancellationToken cancellationToken = default)
    {
        extensao = (extensao ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
        if (extensao.Length is < 1 or > 5 || !extensao.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9'))
            throw new ArgumentException("Extensão inválida.", nameof(extensao));

        var agora = DateTime.Now;
        var relativo = $"{agora:yyyy}/{agora:MM}/{Guid.NewGuid():N}.{extensao}";
        var completo = Resolver(relativo);

        Directory.CreateDirectory(Path.GetDirectoryName(completo)!);
        try
        {
            await using var destino = new FileStream(completo, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, FileOptions.Asynchronous);
            await conteudo.CopyToAsync(destino, cancellationToken);
        }
        catch
        {
            // Não deixa arquivo parcial no disco.
            if (File.Exists(completo)) File.Delete(completo);
            throw;
        }
        return relativo;
    }

    public Task<Stream?> AbrirAsync(string caminho, CancellationToken cancellationToken = default)
    {
        var completo = Resolver(caminho);
        if (!File.Exists(completo) && _pastaLegada != null)
        {
            var antigo = Resolver(caminho, _pastaLegada);   // anexos gravados por versões anteriores
            if (File.Exists(antigo)) completo = antigo;
        }
        if (!File.Exists(completo)) return Task.FromResult<Stream?>(null);

        Stream fluxo = new FileStream(completo, FileMode.Open, FileAccess.Read,
            FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult<Stream?>(fluxo);
    }

    public Task ExcluirAsync(string caminho, CancellationToken cancellationToken = default)
    {
        var completo = Resolver(caminho);
        if (File.Exists(completo)) File.Delete(completo);
        return Task.CompletedTask;
    }

    /// <summary>Converte o caminho relativo em absoluto e garante que ele continua dentro da pasta base.</summary>
    private string Resolver(string caminho, string? pastaBase = null)
    {
        if (string.IsNullOrWhiteSpace(caminho))
            throw new ArgumentException("Caminho do arquivo não informado.", nameof(caminho));

        var baseDir = pastaBase ?? _pastaBase;
        var completo = Path.GetFullPath(
            Path.Combine(baseDir, caminho.Replace('/', Path.DirectorySeparatorChar)));

        if (!completo.StartsWith(baseDir + Path.DirectorySeparatorChar, Comparacao))
            throw new InvalidOperationException("Caminho de arquivo inválido.");

        return completo;
    }
}
