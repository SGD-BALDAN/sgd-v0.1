using SgdBaldan.Data;
using SgdBaldan.Models;

namespace SgdBaldan.Services;

/// <summary>Registro de histórico compartilhado por LaudoService e AprovacaoService.</summary>
internal static class HistoricoExtensions
{
    /// <summary>Cria o registro com o status ATUAL do laudo. Para laudo novo, adicione em laudo.Historico antes de salvar.</summary>
    public static LaudoHistorico NovoHistorico(this Laudo laudo, int idUsuario, string? motivo) =>
        new() { IdLaudo = laudo.IdLaudo, IdUsuario = idUsuario, Status = laudo.Status, DataHora = DateTime.Now, Motivo = motivo };

    /// <summary>Adiciona o histórico e salva (junto com qualquer alteração pendente no laudo).</summary>
    public static async Task RegistrarHistoricoAsync(this SgdDbContext db, Laudo laudo, int idUsuario, string? motivo)
    {
        db.LaudoHistorico.Add(laudo.NovoHistorico(idUsuario, motivo));
        await db.SaveChangesAsync();
    }
}
