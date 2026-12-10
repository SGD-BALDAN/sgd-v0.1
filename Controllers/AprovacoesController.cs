using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SgdBaldan.Data;
using SgdBaldan.Models.Enums;
using SgdBaldan.Infrastructure;
using SgdBaldan.Services;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Controllers;

[Authorize(Roles = Papeis.Programador)]
public class AprovacoesController : Controller
{
    private readonly IUsuarioService _usuarios;
    private readonly SgdDbContext _db;

    public AprovacoesController(IUsuarioService usuarios, SgdDbContext db)
    { _usuarios = usuarios; _db = db; }

    [HttpGet("aprovacoes")]
    public async Task<IActionResult> Index()
    {
        var modelo = new AprovacoesViewModel
        {
            Solicitacoes = await _usuarios.ListarPendentesAsync(),
            Usuarios = await _usuarios.ListarAsync(),
            LaudosPendentes = await _db.Laudos.AsNoTracking()
                .Include(l => l.Dispositivo).Include(l => l.ResponsavelProjeto).Include(l => l.Conferente)
                .Where(l => l.Status == StatusLaudo.AguardandoAprovacao)
                .OrderBy(l => l.DataEnvio).ToListAsync()
        };
        return View(modelo);
    }
<<<<<<< Updated upstream
=======

    [HttpPost("aprovacoes/{id:int}/aprovar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Aprovar(int id, int? versao) =>
        Concluir(await _aprovacoes.AprovarAsync(id, versao), id, sucessoVaiParaFila: true);

    [HttpPost("aprovacoes/{id:int}/reprovar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reprovar(int id, string? motivo, int? versao) =>
        Concluir(await _aprovacoes.ReprovarAsync(id, motivo, versao), id, sucessoVaiParaFila: true);

    [HttpPost("aprovacoes/{id:int}/custos"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarCustos(int id, decimal? custoMaterial, decimal? custoMaoObra, int? versao) =>
        Concluir(await _aprovacoes.RegistrarCustosAsync(id, custoMaterial, custoMaoObra, ModelState.IsValid, versao), id, sucessoVaiParaFila: false);

    /// <summary>Traduz o resultado: 404/403, mensagem de erro (de volta ao laudo) ou mensagem de sucesso.</summary>
    private IActionResult Concluir(Resultado resultado, int idLaudo, bool sucessoVaiParaFila)
    {
        switch (resultado.Motivo)
        {
            case MotivoFalha.NaoEncontrado: return NotFound();
            case MotivoFalha.Proibido: return Forbid();
        }

        var laudo = Redirect("~/laudos/" + idLaudo);
        if (!resultado.Sucesso) { TempData["Erro"] = resultado.Erro; return laudo; }

        TempData["Sucesso"] = resultado.Mensagem;
        return sucessoVaiParaFila ? Redirect("~/aprovacoes") : laudo;
    }
>>>>>>> Stashed changes
}
