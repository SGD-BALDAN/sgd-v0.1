using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SgdBaldan.Data;
using SgdBaldan.Infrastructure;
using SgdBaldan.Models;
using SgdBaldan.Models.Enums;
using SgdBaldan.Services;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Controllers;

/// <summary>
/// Laudos (liberação, preventiva e corretiva). Dividido em três arquivos:
///  • LaudosController.cs            → dependências, rotas por tipo e listagem;
///  • LaudosController.Formulario.cs → criar, abrir e salvar (as telas com o layout do SGD);
///  • LaudosController.Fluxo.cs      → enviar, assumir, aprovar, reprovar, reabrir, excluir, anexos e custos.
/// As regras de "quem pode o quê" ficam em Services/LaudoFluxo.cs.
/// </summary>
[Authorize]
[Route("laudos")]
public partial class LaudosController : Controller
{
    private readonly SgdDbContext _db;
    private readonly IUsuarioAtual _usuario;
    private readonly IAnexoService _anexos;
    private readonly IDispositivoService _dispositivos;
    private readonly LaudosOptions _opcoes;

    public LaudosController(SgdDbContext db, IUsuarioAtual usuario, IAnexoService anexos, IDispositivoService dispositivos, IOptions<LaudosOptions> opcoes)
    { _db = db; _usuario = usuario; _anexos = anexos; _dispositivos = dispositivos; _opcoes = opcoes.Value; }

    // ------------------------------------------------------------------ rotas antigas (compatibilidade)

    // /laudos e /laudos/novo?tipo=... redirecionam para a tela do tipo; sem tipo, volta ao Início.
    [HttpGet("")]
    public IActionResult Index(TipoLaudo? tipo = null) =>
        tipo.HasValue ? Redirect("~/laudos/" + tipo.Value.Slug()) : Redirect("~/inicio");

    [HttpGet("novo")]
    public IActionResult Novo(TipoLaudo? tipo = null, string? codigo = null)
    {
        if (!tipo.HasValue) return Redirect("~/inicio");
        var url = "~/laudos/" + tipo.Value.Slug() + "/novo";
        if (!string.IsNullOrWhiteSpace(codigo)) url += "?codigo=" + Uri.EscapeDataString(codigo);
        return Redirect(url);
    }

    // ------------------------------------------------------------------ listas por tipo

    [HttpGet("liberacao")] public Task<IActionResult> Liberacao() => ListarAsync(TipoLaudo.Liberacao);
    [HttpGet("preventiva")] public Task<IActionResult> Preventiva() => ListarAsync(TipoLaudo.Preventiva);
    [HttpGet("corretiva")] public Task<IActionResult> Corretiva() => ListarAsync(TipoLaudo.Corretiva);

    /// <summary>Cada perfil enxerga só o que faz parte do seu fluxo.</summary>
    private async Task<IActionResult> ListarAsync(TipoLaudo tipo)
    {
        var id = _usuario.IdUsuario;
        var perfil = _usuario.Perfil;

        IQueryable<Laudo> consulta = _db.Laudos.AsNoTracking()
            .Include(x => x.Dispositivo).ThenInclude(x => x.Produto)
            .Where(x => x.Tipo == tipo);

<<<<<<< Updated upstream
        consulta = perfil switch
=======
    // ------------------------------------------------------------------ abrir / salvar

    // /laudos/{id} e /laudos/editar/{id} (usada pela tela de Dispositivos) abrem o mesmo formulário.
    [HttpGet("{id:int}")]
    [HttpGet("editar/{id:int}")]
    public async Task<IActionResult> Editar(int id)
    {
        var r = await _laudos.AbrirAsync(id);
        if (NegarAcesso(r) is { } negado) return negado;
        return View(NomeDaView(r.Valor!.Tipo, lista: false), r.Valor);
    }

    [HttpPost("{id:int}/salvar"), ValidateAntiForgeryToken, RequestSizeLimit(LimiteUpload)]
    public async Task<IActionResult> Salvar(int id, LaudoFormViewModel vm)
    {
        // O número do dispositivo nunca muda depois do laudo criado, e a ordem de serviço só é enviada por quem edita
        // a estrutura: o LaudoService valida a ordem de serviço quando ela é exigida.
        ModelState.Remove(nameof(vm.Codigo));
        ModelState.Remove(nameof(vm.OrdemServico));
        var r = await _laudos.SalvarAsync(id, vm, ModelState.IsValid, HttpContext.RequestAborted);

        // Laudo alterado por outra pessoa (ou reservado por quem está editando): não há o que reexibir, volta ao laudo atual.
        if (r.Motivo == MotivoFalha.Conflito) { TempData["Erro"] = r.Erro; return Redirect(UrlLaudo(id)); }
        return ResponderSalvamento(r);
    }

    /// <summary>Falha de validação: volta ao formulário. Sucesso: avisa e vai para a lista (se enviou) ou para o laudo.</summary>
    private IActionResult ResponderSalvamento(ResultadoSalvarLaudo r)
    {
        if (NegarAcesso(r) is { } negado) return negado;

        if (!r.Sucesso)
>>>>>>> Stashed changes
        {
            // Projetista: os laudos que ele criou.
            PerfilUsuario.Projetista => consulta.Where(x => x.IdResponsavelProjeto == id),
            // Operacional: os que assumiu/criou (legado) e a fila de projetos esperando um operador.
            PerfilUsuario.Operacional => consulta.Where(x => x.IdConferente == id || x.IdResponsavelProjeto == id
                || (x.Modo == ModoLaudo.Projeto && x.Status == StatusLaudo.AguardandoOperador && x.IdConferente == null)),
            // Programador: só recebe o laudo depois que o operador envia (fila de aprovação e decididos).
            PerfilUsuario.Programador => consulta.Where(x => x.Status == StatusLaudo.AguardandoAprovacao
                || x.Status == StatusLaudo.Aprovado || x.Status == StatusLaudo.Reprovado),
            // Gerente: lê todos.
            _ => consulta
        };

<<<<<<< Updated upstream
        var itens = await consulta.OrderByDescending(x => x.DataAtualizacao).ToListAsync();
        var modelo = new LaudosListaViewModel
=======
        var salvamento = r.Valor!;
        if (salvamento.Mensagem != null) TempData["Sucesso"] = salvamento.Mensagem;
        if (salvamento.Avisos.Count > 0) TempData["Erro"] = string.Join("\n", salvamento.Avisos);
        return Redirect(salvamento.Enviado ? UrlLista(salvamento.Tipo) : UrlLaudo(salvamento.IdLaudo));
    }

    // ------------------------------------------------------------------ passagem entre as pessoas
    // projetista → fila dos operadores → operador → gestão. As telas chamam estas ações pelos botões da barra inferior.

    [HttpPost("{id:int}/enviar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Enviar(int id)
    {
        var r = await _laudos.EnviarAsync(id);
        return Concluir(r, sucesso: r.Valor is null ? UrlLaudo(id) : UrlLista(r.Valor.Tipo), falha: UrlLaudo(id));
    }

    [HttpPost("{id:int}/assumir"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Assumir(int id)
    {
        var r = await _laudos.AssumirAsync(id);
        return Concluir(r, sucesso: UrlLaudo(id), falha: r.Valor is null ? UrlLaudo(id) : UrlLista(r.Valor.Tipo));
    }

    [HttpPost("{id:int}/reabrir")]
    [HttpPost("{id:int}/reenviar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reabrir(int id) =>
        Concluir(await _laudos.ReabrirAsync(id), sucesso: UrlLaudo(id), falha: UrlLaudo(id));

    [HttpPost("{id:int}/excluir"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Excluir(int id)
    {
        var r = await _laudos.ExcluirAsync(id);
        return Concluir(r, sucesso: r.Valor is null ? UrlLaudo(id) : UrlLista(r.Valor.Tipo), falha: UrlLaudo(id));
    }

    // ------------------------------------------------------------------ edição do autor depois do envio (reserva)

    // "Editar laudo": o autor reserva o laudo; enquanto a reserva vale, o próximo da etapa só consulta.
    [HttpPost("{id:int}/editar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> IniciarEdicao(int id) =>
        Concluir(await _laudos.IniciarEdicaoAsync(id), sucesso: UrlLaudo(id), falha: UrlLaudo(id));

    [HttpPost("{id:int}/cancelar-edicao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelarEdicao(int id) =>
        Concluir(await _laudos.EncerrarEdicaoAsync(id), sucesso: UrlLaudo(id), falha: UrlLaudo(id));

    // Chamada pelo navegador (sendBeacon) quando o autor fecha ou sai da tela de edição: libera a reserva sem esperar o prazo.
    [HttpPost("{id:int}/liberar-edicao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> LiberarEdicao(int id)
    {
        await _laudos.EncerrarEdicaoAsync(id);
        return NoContent();
    }

    // Chamada pela tela a cada minuto enquanto o autor está usando: mantém a reserva.
    [HttpPost("{id:int}/renovar-edicao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> RenovarEdicao(int id, int versao)
    {
        var r = await _laudos.RenovarEdicaoAsync(id, versao);
        if (r.Sucesso) return Ok(new { renovada = true });
        return Conflict(new { mensagem = r.Erro ?? "Não foi possível manter a reserva de edição." });
    }

    // Reutiliza só dados técnicos (sem medições/resultados) e cria um novo laudo independente.
    [HttpPost("{id:int}/reaproveitar"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reaproveitar(int id)
    {
        var r = await _laudos.ReaproveitarAsync(id);
        return Concluir(r, sucesso: r.Valor is null ? UrlLaudo(id) : UrlLaudo(r.Valor.IdLaudo), falha: UrlLaudo(id));
    }

    // ------------------------------------------------------------------ anexos

    // Upload avulso (o formulário principal já envia os arquivos ao salvar). Mantido para compatibilidade.
    [HttpPost("{id:int}/anexos"), ValidateAntiForgeryToken, RequestSizeLimit(55 * 1024 * 1024)]
    public async Task<IActionResult> EnviarAnexo(int id, IFormFile? arquivo, CategoriaAnexo categoria) =>
        Concluir(await _laudos.EnviarAnexoAsync(id, categoria, arquivo, HttpContext.RequestAborted),
            sucesso: UrlLaudo(id), falha: UrlLaudo(id));

    // Sem nome de arquivo na resposta, imagens e PDFs abrem direto no navegador (e servem de <img> na tela).
    [HttpGet("anexos/{idAnexo:int}/download")]
    public async Task<IActionResult> DownloadAnexo(int idAnexo)
    {
        var r = await _laudos.AbrirAnexoAsync(idAnexo, HttpContext.RequestAborted);
        if (NegarAcesso(r) is { } negado) return negado;
        return File(r.Valor!.Conteudo, r.Valor.TipoMime);
    }

    // ------------------------------------------------------------------ apoio

    /// <summary>404 ou 403 quando o resultado é de acesso; null quando a falha (se houver) é de regra.</summary>
    private IActionResult? NegarAcesso(Resultado r)
    {
        if (r.Motivo == MotivoFalha.NaoEncontrado) return r.Erro is null ? NotFound() : NotFound(r.Erro);
        if (r.Motivo == MotivoFalha.Proibido) return Forbid();
        return null;
    }

    /// <summary>Sucesso: mensagem verde e vai para <paramref name="sucesso"/>. Falha de regra: mensagem vermelha e vai para <paramref name="falha"/>.</summary>
    private IActionResult Concluir(Resultado r, string sucesso, string falha)
    {
        if (NegarAcesso(r) is { } negado) return negado;
        if (!r.Sucesso) { TempData["Erro"] = r.Erro; return Redirect(falha); }
        if (r.Mensagem != null) TempData["Sucesso"] = r.Mensagem;
        return Redirect(sucesso);
    }

    /// <summary>Passa os erros de validação do serviço para o ModelState (sem repetir o que o binding já apontou).</summary>
    private void AdicionarErros(Resultado r)
    {
        foreach (var erro in r.Erros)
>>>>>>> Stashed changes
        {
            Tipo = tipo,
            Laudos = itens,
            EmAndamento = itens.Count(x => x.Status is StatusLaudo.EmAndamento or StatusLaudo.AguardandoOperador),
            AguardandoAprovacao = itens.Count(x => x.Status == StatusLaudo.AguardandoAprovacao),
            Reprovados = itens.Count(x => x.Status == StatusLaudo.Reprovado),
            Aprovados = itens.Count(x => x.Status == StatusLaudo.Aprovado),
            LimiteFila = _opcoes.LimiteFila,
            Fila = LaudoFluxo.PodeCriar(perfil) ? await ContarFilaAsync(tipo, id) : 0,
            PodeCriar = LaudoFluxo.PodeCriar(perfil),
            EhOperador = perfil == PerfilUsuario.Operacional
        };
        return View(NomeDaView(tipo, lista: true), modelo);
    }

    /// <summary>Laudos do usuário deste tipo que ainda ocupam a fila (não conta aprovados nem os que estão com a gestão).</summary>
    private async Task<int> ContarFilaAsync(TipoLaudo tipo, int idUsuario)
    {
        var laudos = await _db.Laudos.AsNoTracking()
            .Where(x => x.Tipo == tipo && (x.IdResponsavelProjeto == idUsuario || x.IdConferente == idUsuario))
            .Select(x => x.Status).ToListAsync();
        return laudos.Count(LaudoFluxo.OcupaFila);
    }

    /// <summary>Views mantidas com o layout original: Liberacao/Preventiva/Corretiva (lista) e *Novo (formulário).</summary>
    private static string NomeDaView(TipoLaudo tipo, bool lista) => (tipo, lista) switch
    {
        (TipoLaudo.Liberacao, true) => "Liberacao",
        (TipoLaudo.Preventiva, true) => "Preventiva",
        (TipoLaudo.Corretiva, true) => "Corretiva",
        (TipoLaudo.Liberacao, false) => "LiberacaoNovo",
        (TipoLaudo.Preventiva, false) => "PreventivaNovo",
        _ => "CorretivaNovo"
    };
}
