using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SgdBaldan.Data;
using SgdBaldan.Infrastructure;
using SgdBaldan.Models.Enums;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Controllers;

/// <summary>Consulta os eventos já registrados em LaudoHistorico, sem alterar os registros.</summary>
[Authorize]
public class HistoricoController : Controller
{
    private readonly SgdDbContext _db;
    private readonly IUsuarioAtual _usuario;

    public HistoricoController(SgdDbContext db, IUsuarioAtual usuario)
    { _db = db; _usuario = usuario; }

    /// <summary>Programador (e Gerente, que só consulta) veem as ações de todos; Projetista e Operacional veem todas as movimentações dos laudos em que participam (que criaram ou assumiram), inclusive as feitas por outros usuários.</summary>
    private bool VeTodos => _usuario.Perfil is PerfilUsuario.Programador or PerfilUsuario.Gerente;

    [HttpGet("historico")]
    public async Task<IActionResult> Index(string? busca, TipoLaudo[]? tipo, StatusLaudo[]? status,
        PerfilUsuario[]? perfil, DateTime? de, DateTime? ate, CancellationToken cancellationToken)
    {
        var consulta = _db.LaudoHistorico.AsNoTracking()
            .Include(h => h.Usuario)
            .Include(h => h.Laudo).ThenInclude(l => l.Dispositivo)
            .AsQueryable();

        // Regra de acesso aplicada no servidor, antes de qualquer filtro da tela.
        var veTodos = VeTodos;
        if (!veTodos)
        {
            var meuId = _usuario.IdUsuario;
            consulta = consulta.Where(h =>
                h.IdUsuario == meuId ||
                h.Laudo.IdResponsavelProjeto == meuId ||
                h.Laudo.IdConferente == meuId);
        }

        var tipos = (tipo ?? Array.Empty<TipoLaudo>()).Where(t => Enum.IsDefined(t)).Distinct().ToList();
        var statuses = (status ?? Array.Empty<StatusLaudo>()).Where(s => Enum.IsDefined(s)).Distinct().ToList();
        var perfis = veTodos
            ? (perfil ?? Array.Empty<PerfilUsuario>()).Where(p => Enum.IsDefined(p)).Distinct().ToList()
            : new List<PerfilUsuario>();
        if (perfis.Count > 0) consulta = consulta.Where(h => perfis.Contains(h.Usuario.Perfil));
        if (tipos.Count > 0) consulta = consulta.Where(h => tipos.Contains(h.Laudo.Tipo));
        if (statuses.Count > 0) consulta = consulta.Where(h => statuses.Contains(h.Status));
        if (de.HasValue)
        {
            var inicio = de.Value.Date;
            consulta = consulta.Where(h => h.DataHora >= inicio);
        }
        if (ate.HasValue)
        {
            var fim = ate.Value.Date.AddDays(1);
            consulta = consulta.Where(h => h.DataHora < fim);
        }
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            consulta = consulta.Where(h =>
                h.Laudo.OrdemServico.Contains(termo) ||
                h.Laudo.Dispositivo.Codigo.Contains(termo) ||
                h.Usuario.Nome.Contains(termo) ||
                (h.Motivo != null && h.Motivo.Contains(termo)));
        }

        var registros = await consulta
            .OrderByDescending(h => h.DataHora)
            .ThenByDescending(h => h.IdHistorico)
            .Take(500)
            .Select(h => new HistoricoItemViewModel
            {
                IdHistorico = h.IdHistorico,
                IdLaudo = h.IdLaudo,
                OrdemServico = h.Laudo.OrdemServico,
                CodigoDispositivo = h.Laudo.Dispositivo.Codigo,
                Tipo = h.Laudo.Tipo,
                Status = h.Status,
                DataHora = h.DataHora,
                Usuario = h.Usuario.Nome,
                PerfilUsuario = h.Usuario.Perfil,
                Motivo = h.Motivo
            })
            .ToListAsync(cancellationToken);

        return View(new HistoricoIndexViewModel
        {
            Busca = busca,
            Tipos = tipos,
            Statuses = statuses,
            Perfis = perfis,
            VeTodos = veTodos,
            De = de?.ToString("yyyy-MM-dd"),
            Ate = ate?.ToString("yyyy-MM-dd"),
            Registros = registros,
            TotalExibido = registros.Count
        });
    }
}
