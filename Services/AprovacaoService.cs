using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SgdBaldan.Data;
using SgdBaldan.Infrastructure;
using SgdBaldan.Models;
using SgdBaldan.Models.Enums;

namespace SgdBaldan.Services;

/// <summary>Decisão da gestão (Programador) sobre os laudos enviados: aprovar, reprovar e registrar custos.</summary>
public interface IAprovacaoService
{
    /// <summary>Laudos aguardando decisão, do mais antigo para o mais novo.</summary>
    Task<List<Laudo>> ListarPendentesAsync();

    Task<Resultado<LaudoRef>> AprovarAsync(int idLaudo);

    /// <summary>O motivo é obrigatório e fica no histórico (é o que o criador vê ao reabrir o laudo).</summary>
    Task<Resultado<LaudoRef>> ReprovarAsync(int idLaudo, string? motivo);

    /// <param name="entradaValida">Se o binding dos valores digitados passou (ModelState.IsValid no controller).</param>
    Task<Resultado<LaudoRef>> RegistrarCustosAsync(int idLaudo, decimal? custoMaterial, decimal? custoMaoObra, bool entradaValida);
}

public class AprovacaoService : IAprovacaoService
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private const decimal CustoMaximo = 99999999.99m;

    private readonly SgdDbContext _db;
    private readonly IUsuarioAtual _usuario;

    public AprovacaoService(SgdDbContext db, IUsuarioAtual usuario)
    { _db = db; _usuario = usuario; }

    public async Task<List<Laudo>> ListarPendentesAsync() =>
        await _db.Laudos.AsNoTracking()
            .Include(l => l.Dispositivo).Include(l => l.ResponsavelProjeto).Include(l => l.Conferente)
            .Where(l => l.Status == StatusLaudo.AguardandoAprovacao)
            .OrderBy(l => l.DataEnvio).ToListAsync();

    public async Task<Resultado<LaudoRef>> AprovarAsync(int idLaudo)
    {
        if (!LaudoFluxo.EhDecisor(_usuario.Perfil)) return Resultado<LaudoRef>.Proibido();
        var laudo = await _db.Laudos.Include(l => l.Dispositivo).FirstOrDefaultAsync(l => l.IdLaudo == idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        if (!LaudoFluxo.PodeDecidir(laudo, _usuario.Perfil))
            return Resultado<LaudoRef>.Falha("Laudo não está aguardando aprovação.", referencia);

        laudo.Status = StatusLaudo.Aprovado;
        laudo.DataAtualizacao = DateTime.Now;
        if (laudo.Dispositivo.Status == StatusDispositivo.Pendente) laudo.Dispositivo.Ativar();
        await _db.RegistrarHistoricoAsync(laudo, _usuario.IdUsuario, "Laudo aprovado.");
        return Resultado<LaudoRef>.Ok(referencia, "Laudo aprovado.");
    }

    public async Task<Resultado<LaudoRef>> ReprovarAsync(int idLaudo, string? motivo)
    {
        if (!LaudoFluxo.EhDecisor(_usuario.Perfil)) return Resultado<LaudoRef>.Proibido();
        var laudo = await _db.Laudos.FirstOrDefaultAsync(l => l.IdLaudo == idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        if (!LaudoFluxo.PodeDecidir(laudo, _usuario.Perfil))
            return Resultado<LaudoRef>.Falha("Laudo não está aguardando aprovação.", referencia);
        if (string.IsNullOrWhiteSpace(motivo))
            return Resultado<LaudoRef>.Falha("Informe o motivo da reprovação.", referencia);

        laudo.Status = StatusLaudo.Reprovado;
        laudo.DataAtualizacao = DateTime.Now;
        await _db.RegistrarHistoricoAsync(laudo, _usuario.IdUsuario, motivo.Trim());
        return Resultado<LaudoRef>.Ok(referencia, "Laudo reprovado e devolvido para refazer.");
    }

    // Custos: registrados na aprovação e atualizáveis depois dela.
    public async Task<Resultado<LaudoRef>> RegistrarCustosAsync(int idLaudo, decimal? custoMaterial, decimal? custoMaoObra, bool entradaValida)
    {
        if (!LaudoFluxo.EhDecisor(_usuario.Perfil)) return Resultado<LaudoRef>.Proibido();
        var laudo = await _db.Laudos.FirstOrDefaultAsync(l => l.IdLaudo == idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        if (!LaudoFluxo.PodeRegistrarCustos(laudo, _usuario.Perfil))
            return Resultado<LaudoRef>.Falha("Os custos só podem ser registrados durante a aprovação ou após a aprovação.", referencia);

        if (!entradaValida || !CustoValido(custoMaterial) || !CustoValido(custoMaoObra))
            return Resultado<LaudoRef>.Falha("Os custos devem ser valores entre R$ 0,00 e R$ 99.999.999,99 (use vírgula nos centavos).", referencia);

        laudo.CustoMaterial = custoMaterial;
        laudo.CustoMaoObra = custoMaoObra;
        laudo.DataAtualizacao = DateTime.Now;
        await _db.RegistrarHistoricoAsync(laudo, _usuario.IdUsuario,
            $"Custos atualizados — material: {custoMaterial?.ToString("F2", PtBr) ?? "não informado"}; mão de obra: {custoMaoObra?.ToString("F2", PtBr) ?? "não informado"}.");
        return Resultado<LaudoRef>.Ok(referencia, "Custos registrados.");
    }

    /// <summary>Vazio é permitido (custo não informado); informado, tem de caber em decimal(10,2) e não ser negativo.</summary>
    private static bool CustoValido(decimal? valor) => !valor.HasValue || (valor.Value >= 0 && valor.Value <= CustoMaximo);
}
