using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SgdBaldan.Infrastructure;
using SgdBaldan.Data;
using Microsoft.EntityFrameworkCore;
using SgdBaldan.Models.Enums;
using SgdBaldan.Services;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Controllers;

/// <summary>
/// Laudos (liberação, preventiva e corretiva). Este controller só traduz HTTP: recebe o formulário, chama o
/// <see cref="ILaudoService"/> e transforma o resultado em view, redirecionamento, TempData ou 403/404.
/// As regras de "quem pode o quê" ficam em Services/LaudoFluxo.cs; a gravação, em Services/LaudoService.cs;
/// aprovar, reprovar e custos, no AprovacoesController.
/// </summary>
[Authorize]
[Route("laudos")]
public class LaudosController : Controller
{
    // Desenho + fotos podem somar bastante; cada arquivo continua limitado a 50 MB no AnexoService.
    private const long LimiteUpload = 200L * 1024 * 1024;

    private readonly ILaudoService _laudos;
    private readonly SgdDbContext _db;
    private readonly IUsuarioAtual _usuario;

    public LaudosController(ILaudoService laudos, SgdDbContext db, IUsuarioAtual usuario)
    {
        _laudos = laudos;
        _db = db;
        _usuario = usuario;
    }

    // Carrega automaticamente os itens marcados para replicação
    // para o tipo de laudo atual, quando o dispositivo é informado.
    [HttpGet("replicacao-automatica/{codigo}/{tipoDestino}")]
    public async Task<IActionResult> ObterReplicacaoAutomatica(
        string codigo,
        TipoLaudo tipoDestino)
    {
        if (!Enum.IsDefined(typeof(TipoLaudo), tipoDestino))
            return BadRequest(new { mensagem = "Tipo de laudo inválido." });

        var codigoNormalizado = (codigo ?? string.Empty)
            .Trim()
            .ToUpperInvariant();

        if (codigoNormalizado.Length == 0)
            return BadRequest(new { mensagem = "Informe o número do dispositivo." });

        var laudos = await _db.Laudos
            .AsNoTracking()
            .Include(x => x.Medidas)
            .Include(x => x.Checklist)
            .Include(x => x.Dispositivo)
            .Where(x => x.Dispositivo.Codigo.ToUpper() == codigoNormalizado
                        && x.Tipo != tipoDestino)
            .OrderByDescending(x => x.DataAtualizacao)
            .ToListAsync(HttpContext.RequestAborted);

        // Somente laudos que o usuário pode consultar.
        laudos = laudos
            .Where(x => LaudoFluxo.PodeVer(
                x, _usuario.Perfil, _usuario.IdUsuario))
            .ToList();

        // Considera o laudo mais recente de cada tipo.
        var origens = laudos
            .GroupBy(x => x.Tipo)
            .Select(g => g.First())
            .ToList();

        var medidas = new List<object>();
        var checklist = new List<object>();
        var chavesMedidas = new HashSet<string>();
        var chavesChecklist = new HashSet<string>();

        foreach (var origem in origens)
        {
            // MEDIDAS
            foreach (var medida in origem.Medidas.OrderBy(x => x.Numero))
            {
                bool replicar = tipoDestino switch
                {
                    TipoLaudo.Liberacao => medida.ReplicarParaLiberacao,
                    TipoLaudo.Preventiva => medida.ReplicarParaPreventiva,
                    TipoLaudo.Corretiva => medida.ReplicarParaCorretiva,
                    _ => false
                };

                if (!replicar)
                    continue;

                if (!chavesMedidas.Add(LaudoReplicacao.Chave(
                        medida.Descricao?.ToString(), medida.Especificacao, medida.MetodoInstrumento?.ToString())))
                    continue;

                medidas.Add(new
                {
                    descricao = medida.Descricao?.ToString(),
                    especificacao = medida.Especificacao,
                    metodo = medida.MetodoInstrumento?.ToString()
                });
            }

            // CHECKLIST
            foreach (var item in origem.Checklist.OrderBy(x => x.Numero))
            {
                bool replicar = tipoDestino switch
                {
                    TipoLaudo.Liberacao => item.ReplicarParaLiberacao,
                    TipoLaudo.Preventiva => item.ReplicarParaPreventiva,
                    TipoLaudo.Corretiva => item.ReplicarParaCorretiva,
                    _ => false
                };

                if (!replicar)
                    continue;

                if (!chavesChecklist.Add(LaudoReplicacao.Chave(item.Descricao)))
                    continue;

                checklist.Add(new
                {
                    descricao = item.Descricao
                });
            }
        }

        return Json(new
        {
            medidas,
            checklist,
            // true = o dispositivo já tem checklist em outro laudo: a lista padrão não deve ser mantida na tela.
            temOrigemChecklist = origens.Any(o => o.Checklist.Count > 0)
        });
    }

    // ------------------------------------------------------------------ rotas antigas (compatibilidade)

    // /laudos e /laudos/novo?tipo=... redirecionam para a tela do tipo; sem tipo, volta ao Início.
    [HttpGet("")]
    public IActionResult Index(TipoLaudo? tipo = null) =>
        tipo.HasValue ? Redirect(UrlLista(tipo.Value)) : Redirect("~/inicio");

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

    private async Task<IActionResult> ListarAsync(TipoLaudo tipo) =>
        View(NomeDaView(tipo, lista: true), await _laudos.ListarAsync(tipo, HttpContext.RequestAborted));

    // ------------------------------------------------------------------ novo laudo

    [HttpGet("liberacao/novo")] public Task<IActionResult> LiberacaoNovo(string? codigo = null) => NovoAsync(TipoLaudo.Liberacao, codigo);
    [HttpGet("preventiva/novo")] public Task<IActionResult> PreventivaNovo(string? codigo = null) => NovoAsync(TipoLaudo.Preventiva, codigo);
    [HttpGet("corretiva/novo")] public Task<IActionResult> CorretivaNovo(string? codigo = null) => NovoAsync(TipoLaudo.Corretiva, codigo);

    [HttpPost("liberacao/novo"), ValidateAntiForgeryToken, RequestSizeLimit(LimiteUpload)]
    public Task<IActionResult> LiberacaoCriar(LaudoFormViewModel vm) => CriarAsync(TipoLaudo.Liberacao, vm);
    [HttpPost("preventiva/novo"), ValidateAntiForgeryToken, RequestSizeLimit(LimiteUpload)]
    public Task<IActionResult> PreventivaCriar(LaudoFormViewModel vm) => CriarAsync(TipoLaudo.Preventiva, vm);
    [HttpPost("corretiva/novo"), ValidateAntiForgeryToken, RequestSizeLimit(LimiteUpload)]
    public Task<IActionResult> CorretivaCriar(LaudoFormViewModel vm) => CriarAsync(TipoLaudo.Corretiva, vm);

    private async Task<IActionResult> NovoAsync(TipoLaudo tipo, string? codigo)
    {
        var r = await _laudos.PrepararNovoAsync(tipo, codigo);
        if (NegarAcesso(r) is { } negado) return negado;
        return View(NomeDaView(tipo, lista: false), r.Valor);
    }

    private async Task<IActionResult> CriarAsync(TipoLaudo tipo, LaudoFormViewModel vm) =>
        ResponderSalvamento(await _laudos.CriarAsync(tipo, vm, ModelState.IsValid, HttpContext.RequestAborted));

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
        {
            AdicionarErros(r);
            return View(NomeDaView(r.Formulario!.Tipo, lista: false), r.Formulario);
        }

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

    // Chamada pela tela aberta de quem NÃO está editando: se outra pessoa reservou o laudo, a tela trava na hora.
    [HttpGet("{id:int}/situacao-edicao")]
    public async Task<IActionResult> SituacaoEdicao(int id)
    {
        var r = await _laudos.ConsultarEdicaoAsync(id);
        if (!r.Sucesso) return StatusCode(r.Motivo == MotivoFalha.NaoEncontrado ? 404 : 403);
        Response.Headers.CacheControl = "no-store";
        return Ok(new { bloqueado = r.Valor!.Bloqueado, por = r.Valor.Por, versao = r.Valor.Versao });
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
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(r.Valor!.Conteudo, r.Valor.TipoMime, enableRangeProcessing: true);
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
        {
            var jaExiste = ModelState.TryGetValue(erro.Campo, out var entrada)
                && entrada.Errors.Any(e => e.ErrorMessage == erro.Mensagem);
            if (!jaExiste) ModelState.AddModelError(erro.Campo, erro.Mensagem);
        }
    }

    private static string UrlLaudo(int id) => "~/laudos/" + id;
    private static string UrlLista(TipoLaudo tipo) => "~/laudos/" + tipo.Slug();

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
