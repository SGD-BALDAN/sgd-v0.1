using SgdBaldan.Models.Enums;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Services;

/// <summary>Identifica um laudo para o controller decidir o redirecionamento (sem expor a entidade).</summary>
public record LaudoRef(int IdLaudo, TipoLaudo Tipo);

/// <summary>Desfecho de criar/salvar: o que o controller precisa para avisar o usuário e redirecionar.</summary>
/// <param name="Enviado">O laudo foi enviado (botão "Concluir e enviar") e deve voltar para a lista.</param>
/// <param name="Mensagem">Mensagem de sucesso (nula quando o envio foi pedido e falhou).</param>
/// <param name="Avisos">Problemas que não impediram de salvar (arquivo recusado, envio negado...).</param>
public record SalvamentoLaudo(int IdLaudo, TipoLaudo Tipo, bool Enviado, string? Mensagem, IReadOnlyList<string> Avisos);

/// <summary>Resultado de criar/salvar. Na falha de validação traz o formulário pronto para ser exibido de novo.</summary>
public class ResultadoSalvarLaudo : Resultado<SalvamentoLaudo>
{
    public LaudoFormViewModel? Formulario { get; init; }
}

/// <summary>Conteúdo de um anexo aberto para download/visualização.</summary>
public record AnexoArquivo(Stream Conteudo, string TipoMime);
