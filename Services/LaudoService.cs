using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SgdBaldan.Data;
using SgdBaldan.Infrastructure;
using SgdBaldan.Models;
using SgdBaldan.Models.Enums;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Services;

/// <summary>
/// Casos de uso do laudo: listar, criar, abrir, salvar, enviar, assumir, reabrir, excluir, reaproveitar e anexos.
/// O controller só traduz HTTP (binding, TempData, redirect); toda decisão de "quem pode o quê" vem de LaudoFluxo
/// e toda gravação acontece aqui. Aprovar/reprovar/custos ficam em AprovacaoService.
/// </summary>
public interface ILaudoService
{
    /// <summary>Lista do tipo, já filtrada pelo perfil do usuário logado, com os contadores da tela.</summary>
    Task<LaudosListaViewModel> ListarAsync(TipoLaudo tipo, CancellationToken cancellationToken = default);

    /// <summary>Formulário de laudo novo. Proibido para perfis que não criam laudo.</summary>
    Task<Resultado<LaudoFormViewModel>> PrepararNovoAsync(TipoLaudo tipo, string? codigo);

    /// <summary>Abre o laudo no formulário (mesmo que só para leitura).</summary>
    Task<Resultado<LaudoFormViewModel>> AbrirAsync(int idLaudo);

    /// <param name="entradaValida">Se a validação de binding do formulário passou (ModelState.IsValid no controller).</param>
    Task<ResultadoSalvarLaudo> CriarAsync(TipoLaudo tipo, LaudoFormViewModel vm, bool entradaValida, CancellationToken cancellationToken = default);

    /// <param name="entradaValida">Se a validação de binding do formulário passou (ModelState.IsValid no controller).</param>
    Task<ResultadoSalvarLaudo> SalvarAsync(int idLaudo, LaudoFormViewModel vm, bool entradaValida, CancellationToken cancellationToken = default);

    Task<Resultado<LaudoRef>> EnviarAsync(int idLaudo);
    Task<Resultado<LaudoRef>> AssumirAsync(int idLaudo);
    Task<Resultado<LaudoRef>> ReabrirAsync(int idLaudo);
    Task<Resultado<LaudoRef>> ExcluirAsync(int idLaudo);

    /// <summary>Cria um novo laudo com a estrutura (sem medições) de outro. O valor devolvido é o NOVO laudo.</summary>
    Task<Resultado<LaudoRef>> ReaproveitarAsync(int idLaudo);

    Task<Resultado<LaudoRef>> EnviarAnexoAsync(int idLaudo, CategoriaAnexo categoria, IFormFile? arquivo, CancellationToken cancellationToken = default);
    Task<Resultado<AnexoArquivo>> AbrirAnexoAsync(int idAnexo, CancellationToken cancellationToken = default);
}

public class LaudoService : ILaudoService
{
    private readonly SgdDbContext _db;
    private readonly IUsuarioAtual _usuario;
    private readonly IAnexoService _anexos;
    private readonly IDispositivoService _dispositivos;
    private readonly LaudosOptions _opcoes;
    private readonly ILogger<LaudoService> _logger;

    public LaudoService(SgdDbContext db, IUsuarioAtual usuario, IAnexoService anexos, IDispositivoService dispositivos,
        IOptions<LaudosOptions> opcoes, ILogger<LaudoService> logger)
    {
        _db = db; _usuario = usuario; _anexos = anexos; _dispositivos = dispositivos; _opcoes = opcoes.Value; _logger = logger;
    }

    private PerfilUsuario Perfil => _usuario.Perfil;
    private int IdUsuario => _usuario.IdUsuario;

    // ------------------------------------------------------------------ listagem

    public async Task<LaudosListaViewModel> ListarAsync(TipoLaudo tipo, CancellationToken cancellationToken = default)
    {
        var id = IdUsuario;
        var perfil = Perfil;

        var consulta = FiltrarPorPerfil(
            _db.Laudos.AsNoTracking()
                .Include(x => x.Dispositivo).ThenInclude(x => x.Produto)
                .Include(x => x.Dispositivo).ThenInclude(x => x.Categoria)
                .Where(x => x.Tipo == tipo),
            perfil, id);

        var itens = await consulta.OrderByDescending(x => x.DataAtualizacao).ToListAsync(cancellationToken);
        return new LaudosListaViewModel
        {
            Tipo = tipo,
            Laudos = itens,
            EmAndamento = itens.Count(x => x.Status is StatusLaudo.EmAndamento or StatusLaudo.AguardandoOperador),
            AguardandoAprovacao = itens.Count(x => x.Status == StatusLaudo.AguardandoAprovacao),
            Reprovados = itens.Count(x => x.Status == StatusLaudo.Reprovado),
            Aprovados = itens.Count(x => x.Status == StatusLaudo.Aprovado),
            LimiteFila = _opcoes.LimiteFila,
            Fila = LaudoFluxo.PodeCriar(perfil, tipo) ? await ContarFilaAsync(tipo, id) : 0,
            PodeCriar = LaudoFluxo.PodeCriar(perfil, tipo),
            EhOperador = perfil == PerfilUsuario.Operacional
        };
    }

    /// <summary>Cada perfil enxerga só o que faz parte do seu fluxo.</summary>
    private static IQueryable<Laudo> FiltrarPorPerfil(IQueryable<Laudo> consulta, PerfilUsuario perfil, int id) => perfil switch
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

    /// <summary>Laudos do usuário deste tipo que ainda ocupam a fila (não conta aprovados nem os que estão com a gestão).</summary>
    private async Task<int> ContarFilaAsync(TipoLaudo tipo, int idUsuario)
    {
        var status = await _db.Laudos.AsNoTracking()
            .Where(x => x.Tipo == tipo && (x.IdResponsavelProjeto == idUsuario || x.IdConferente == idUsuario))
            .Select(x => x.Status).ToListAsync();
        return status.Count(LaudoFluxo.OcupaFila);
    }


    /// <summary>Itens padrão do checklist, iguais para Liberação, Preventiva e Corretiva.</summary>
    private static readonly string[] ItensChecklistPadrao =
    {
        "Conferir esquadro de todos os subconjuntos",
        "Aperto de todos os parafusos",
        "Lubrificação de todos os componentes",
        "Presença do olhal terra da solda (se aplicável)",
        "Presença de todos os pinos guias",
        "Presença de pontos de içamento e sua integridade preservada (se aplicável)",
        "Todos os tubos tampados",
        "Presença de chapa de identificação",
        "Presença de todos os apertos manuais com integridade preservada (Se aplicável)",
        "Limpeza e conservação do gabarito",
        "Suporte guia da empilhadeira (se aplicável)",
        "Integridade do gabarito"
    };

    private static List<ChecklistForm> ChecklistPadrao() =>
        ItensChecklistPadrao
            .Select((descricao, i) => new ChecklistForm { Numero = i + 1, Descricao = descricao, Resultado = ResultadoChecklist.Aguardando })
            .ToList();

    /// <summary>
    /// Desenho técnico é do DISPOSITIVO: vale o mais recente enviado em qualquer laudo dele (Liberação, Preventiva ou Corretiva).
    /// Assim, o desenho anexado em um laudo aparece nos outros, e vice-versa, sem copiar arquivo.
    /// </summary>
    private async Task<Anexo?> ObterDesenhoDoDispositivoAsync(int idDispositivo) =>
        await _db.Anexos.AsNoTracking()
            .Where(a => a.Categoria == CategoriaAnexo.DesenhoTecnico && a.Laudo.IdDispositivo == idDispositivo)
            .OrderByDescending(a => a.DataEnvio).ThenByDescending(a => a.IdAnexo)
            .FirstOrDefaultAsync();

    private async Task<Anexo?> ObterDesenhoPorCodigoAsync(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return null;
        var dispositivo = await _dispositivos.ObterPorCodigoAsync(_dispositivos.NormalizarCodigo(codigo));
        return dispositivo == null ? null : await ObterDesenhoDoDispositivoAsync(dispositivo.IdDispositivo);
    }

    // ------------------------------------------------------------------ abrir

    public async Task<Resultado<LaudoFormViewModel>> PrepararNovoAsync(TipoLaudo tipo, string? codigo)
    {
        // Verifica se o perfil pode criar este tipo específico de laudo.
        if (!LaudoFluxo.PodeCriar(Perfil, tipo))
            return Resultado<LaudoFormViewModel>.Proibido();

        var modo = LaudoFluxo.ModoDoPerfil(Perfil);
        if (modo == null) return Resultado<LaudoFormViewModel>.Proibido();

        var vm = new LaudoFormViewModel
        {
            Codigo = string.IsNullOrWhiteSpace(codigo)
        ? null
        : _dispositivos.NormalizarCodigo(codigo),

            Checklist = ChecklistPadrao()
        };

        await PrepararFormularioNovoAsync(vm, tipo, modo.Value);

        // Vindo da tela de Dispositivos com o número já escolhido: se ele existe, pré-seleciona produto e categoria.
        if (vm.Codigo != null)
        {
            var existente = await _dispositivos.ObterPorCodigoAsync(vm.Codigo);

            if (existente != null)
            {
                vm.IdProduto = existente.IdProduto;
                vm.IdCategoria = existente.IdCategoria;

                // Busca os laudos anteriores do mesmo dispositivo.
                var laudosOrigem = await _db.Laudos
                    .AsNoTracking()
                    .Include(x => x.Medidas)
                    .Include(x => x.Checklist)
                    .Include(x => x.Dispositivo)
                    .Where(x => x.Dispositivo.Codigo == vm.Codigo
                             && x.Tipo != tipo)
                    .OrderByDescending(x => x.DataAtualizacao)
                    .ToListAsync();

                // Considera somente laudos que o usuário pode consultar.
                laudosOrigem = laudosOrigem
                    .Where(x => LaudoFluxo.PodeVer(
                        x, Perfil, IdUsuario))
                    .ToList();

                // Para cada tipo de origem, considera o laudo mais recente.
                var origens = laudosOrigem
                    .GroupBy(x => x.Tipo)
                    .Select(g => g.First())
                    .ToList();

                // Se o dispositivo já tem checklist em outro laudo, a lista padrão não entra de novo:
                // vale somente o que foi marcado para replicar neste tipo de laudo.
                // (Dispositivo sem laudo anterior continua começando com a lista padrão.)
                if (origens.Any(o => o.Checklist.Count > 0))
                    vm.Checklist.Clear();

                // Evita linhas repetidas: o mesmo item marcado em mais de um laudo de origem entra uma vez só.
                var chavesMedidas = new HashSet<string>();
                var chavesChecklist = new HashSet<string>(
                    vm.Checklist.Select(c => LaudoReplicacao.Chave(c.Descricao)));

                foreach (var origem in origens)
                {
                    // MEDIDAS
                    foreach (var medida in origem.Medidas
                        .OrderBy(x => x.Numero))
                    {
                        bool selecionada = tipo switch
                        {
                            TipoLaudo.Liberacao =>
                                medida.ReplicarParaLiberacao,

                            TipoLaudo.Preventiva =>
                                medida.ReplicarParaPreventiva,

                            TipoLaudo.Corretiva =>
                                medida.ReplicarParaCorretiva,

                            _ => false
                        };

                        if (!selecionada)
                            continue;

                        if (!chavesMedidas.Add(LaudoReplicacao.Chave(
                                medida.Descricao?.ToString(), medida.Especificacao, medida.MetodoInstrumento?.ToString())))
                            continue;

                        vm.Medidas.Add(new MedidaForm
                        {
                            Numero = vm.Medidas.Count + 1,
                            Descricao = medida.Descricao,
                            Especificacao = medida.Especificacao,
                            Metodo = medida.MetodoInstrumento,

                            // Não copia medições nem resultados.
                            Medicao = "",
                            Resultado = ResultadoMedida.Aguardando
                        });
                    }

                    // CHECKLIST
                    foreach (var item in origem.Checklist
                        .OrderBy(x => x.Numero))
                    {
                        bool selecionado = tipo switch
                        {
                            TipoLaudo.Liberacao =>
                                item.ReplicarParaLiberacao,

                            TipoLaudo.Preventiva =>
                                item.ReplicarParaPreventiva,

                            TipoLaudo.Corretiva =>
                                item.ReplicarParaCorretiva,

                            _ => false
                        };

                        if (!selecionado)
                            continue;

                        if (!chavesChecklist.Add(LaudoReplicacao.Chave(item.Descricao)))
                            continue;

                        vm.Checklist.Add(new ChecklistForm
                        {
                            Numero = vm.Checklist.Count + 1,
                            Descricao = item.Descricao,
                            Resultado = ResultadoChecklist.Aguardando
                        });
                    }
                }
            }
        }
        return Resultado<LaudoFormViewModel>.Ok(vm);
    }

    public async Task<Resultado<LaudoFormViewModel>> AbrirAsync(int idLaudo)
    {
        var laudo = await CarregarLaudoAsync(idLaudo);
        if (laudo == null) return Resultado<LaudoFormViewModel>.NaoEncontrado();
        if (!LaudoFluxo.PodeVer(laudo, Perfil, IdUsuario)) return Resultado<LaudoFormViewModel>.Proibido();
        var vm = LaudoFormularioMapper.MontarViewModel(laudo, Perfil, IdUsuario);
        vm.DesenhoAtual = await ObterDesenhoDoDispositivoAsync(laudo.IdDispositivo) ?? vm.DesenhoAtual;
        return Resultado<LaudoFormViewModel>.Ok(vm);
    }

    /// <summary>Listas de apoio e permissões da tela de laudo novo.</summary>
    private async Task PrepararFormularioNovoAsync(LaudoFormViewModel vm, TipoLaudo tipo, ModoLaudo modo)
    {
        vm.Tipo = tipo;
        vm.Modo = modo;
        vm.Status = StatusLaudo.EmAndamento;
        vm.IdLaudo = null;
        vm.PodeEditarEstrutura = true;
        vm.PodePreencher = modo == ModoLaudo.Legado;
        vm.NomeResponsavel = _usuario.Nome;
        vm.NomeConferente = modo == ModoLaudo.Legado ? _usuario.Nome : "";
        vm.Dispositivos = await _db.Dispositivos.AsNoTracking().Include(x => x.Produto).Where(x => x.Status != StatusDispositivo.Inativo).OrderBy(x => x.Codigo).ToListAsync();
        vm.Produtos = await _db.Produtos.AsNoTracking().Where(x => x.Ativo).OrderBy(x => x.Nome).ToListAsync();
        vm.Categorias = await _db.Categorias.AsNoTracking().Where(x => x.Ativo).OrderBy(x => x.Nome).ToListAsync();
        vm.DesenhoAtual = await ObterDesenhoPorCodigoAsync(vm.Codigo);   // dispositivo que já tem desenho em outro laudo
    }

    // ------------------------------------------------------------------ criar

    public async Task<ResultadoSalvarLaudo> CriarAsync(TipoLaudo tipo, LaudoFormViewModel vm, bool entradaValida, CancellationToken cancellationToken = default)
    {
        // Impede a criação de tipos de laudo não permitidos para o perfil.
        if (!LaudoFluxo.PodeCriar(Perfil, tipo))
            return FalhaDeAcesso(MotivoFalha.Proibido);

        var modo = LaudoFluxo.ModoDoPerfil(Perfil);
        if (modo == null) return FalhaDeAcesso(MotivoFalha.Proibido);
        var legado = modo == ModoLaudo.Legado;     // legado: o operador faz tudo, inclusive os resultados

        var erros = new List<ErroCampo>();
        LaudoFormularioMapper.ValidarCabecalho(vm, erros);

        // O dispositivo é informado pelo número: se existe, é usado; se não, nasce Pendente (exige produto e categoria).
        Dispositivo? dispositivo = null;
        if (string.IsNullOrWhiteSpace(vm.Codigo))
            erros.Add(new(nameof(vm.Codigo), "Informe o número do dispositivo."));
        else
        {
            var r = await _dispositivos.ObterOuCriarPendenteAsync(vm.Codigo, vm.IdProduto, vm.IdCategoria);
            if (!r.Sucesso || r.Valor == null) erros.Add(new(nameof(vm.Codigo), r.Erro ?? "Dispositivo inválido."));
            else dispositivo = r.Valor;
        }

        // Uma liberação por dispositivo e limite de laudos na fila por usuário/tipo.
        if (dispositivo != null && tipo == TipoLaudo.Liberacao && dispositivo.IdDispositivo != 0)
        {
            var idDispositivo = dispositivo.IdDispositivo;
            if (await _db.Laudos.AnyAsync(x => x.IdDispositivo == idDispositivo && x.Tipo == TipoLaudo.Liberacao))
                erros.Add(new(nameof(vm.Codigo), "Este dispositivo já possui um laudo de liberação."));
        }
        if (await ContarFilaAsync(tipo, IdUsuario) >= _opcoes.LimiteFila)
            erros.Add(ErroCampo.Geral($"O limite de {_opcoes.LimiteFila} laudos deste tipo em andamento foi atingido."));

        var laudo = new Laudo
        {
            Tipo = tipo,
            Modo = modo.Value,
            OrdemServico = (vm.OrdemServico ?? "").Trim(),
            DataInicio = vm.DataInicio.Date,
            // Projeto: nasce sem conferente (o primeiro operador que assumir passa a ser). Legado: o próprio operador.
            IdResponsavelProjeto = legado ? null : IdUsuario,
            IdConferente = legado ? IdUsuario : null,
            Status = StatusLaudo.EmAndamento
        };
        LaudoFormularioMapper.SincronizarMedidas(laudo, vm, preencher: legado, erros);
        LaudoFormularioMapper.SincronizarChecklist(laudo, vm, preencher: legado, erros);
        // No modo PROJETO, Corretiva fica apenas com a estrutura técnica; dados da ocorrência/Ishikawa são do operador.
        if (tipo == TipoLaudo.Corretiva && legado) LaudoFormularioMapper.AplicarCorretiva(laudo, vm, erros);

        // Corretiva PROJETO: o ModelState pode estar inválido por campos operacionais
        // (ocorrência/Ishikawa/ações) que o Projetista não deve preencher. Nesse fluxo,
        // as validações específicas de cabeçalho, dispositivo, medidas e checklist acima
        // são a fonte de validação; os campos operacionais não são exigidos.
        var modelStateValidoParaCriacao = entradaValida
            || (tipo == TipoLaudo.Corretiva && modo.Value == ModoLaudo.Projeto);

        if (!modelStateValidoParaCriacao || erros.Count > 0 || dispositivo == null)
        {
            await PrepararFormularioNovoAsync(vm, tipo, modo.Value);
            return Invalido(erros, vm);
        }

        // Dispositivo existente: só a chave. Dispositivo novo (sem Id): vai junto e é gravado na mesma operação.
        if (dispositivo.IdDispositivo != 0) laudo.IdDispositivo = dispositivo.IdDispositivo; else laudo.Dispositivo = dispositivo;
        // O histórico entra na mesma gravação: não existe laudo sem o registro de criação.
        laudo.Historico.Add(laudo.NovoHistorico(IdUsuario, "Laudo criado."));
        _db.Laudos.Add(laudo);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Falha ao gravar novo laudo do tipo {Tipo}.", tipo);
            _db.ChangeTracker.Clear();
            // Só culpa "liberação duplicada" quando o banco realmente apontou chave duplicada (MySQL 1062).
            // Qualquer outro erro (ex.: coluna faltando por migration não aplicada) vai para o log e a mensagem é genérica.
            var duplicado = ex.InnerException is MySqlConnector.MySqlException { Number: 1062 };
            erros.Add(new(nameof(vm.Codigo), duplicado && tipo == TipoLaudo.Liberacao
                ? "Este dispositivo já possui um laudo de liberação."
                : "Não foi possível salvar o laudo por um erro interno. Avise o responsável pelo sistema (detalhes no log do servidor)."));
            await PrepararFormularioNovoAsync(vm, tipo, modo.Value);
            return Invalido(erros, vm);
        }

        var avisos = await SalvarArquivosAsync(laudo.IdLaudo, vm, estrutura: true, preencher: legado, cancellationToken);
        return await FinalizarSalvamentoAsync(laudo, vm.Acao, avisos);
    }

    // ------------------------------------------------------------------ salvar

    public async Task<ResultadoSalvarLaudo> SalvarAsync(int idLaudo, LaudoFormViewModel vm, bool entradaValida, CancellationToken cancellationToken = default)
    {
        var laudo = await CarregarLaudoAsync(idLaudo);
        if (laudo == null) return FalhaDeAcesso(MotivoFalha.NaoEncontrado);

        var perfil = Perfil;
        var idUsuario = IdUsuario;
        var estrutura = LaudoFluxo.PodeEditarEstrutura(laudo, perfil, idUsuario);
        var preencher = LaudoFluxo.PodePreencher(laudo, perfil, idUsuario);
        if (!estrutura && !preencher) return FalhaDeAcesso(MotivoFalha.Proibido);   // consulta (Gerente, Programador...) não grava

        var erros = new List<ErroCampo>();
        if (estrutura)
        {
            // O número do dispositivo nunca muda depois do laudo criado; o cabeçalho só vale para quem edita a estrutura.
            LaudoFormularioMapper.ValidarCabecalho(vm, erros);
            if (entradaValida && erros.Count == 0) { laudo.OrdemServico = vm.OrdemServico!.Trim(); laudo.DataInicio = vm.DataInicio.Date; }
            LaudoFormularioMapper.SincronizarMedidas(laudo, vm, preencher, erros);
            LaudoFormularioMapper.SincronizarChecklist(laudo, vm, preencher, erros);
            // O Projetista não pode sobrescrever campos operacionais da Corretiva.
            if (laudo.Tipo == TipoLaudo.Corretiva && preencher) LaudoFormularioMapper.AplicarCorretiva(laudo, vm, erros);
        }
        else LaudoFormularioMapper.AplicarPreenchimento(laudo, vm, erros);

        if (!entradaValida || erros.Count > 0)
        {
            LaudoFormViewModel exibir;
            if (estrutura)
            {
                // Mantém o que a pessoa digitou (todas as linhas são editáveis para ela).
                exibir = vm;
                LaudoFormularioMapper.AplicarContexto(exibir, laudo, perfil, idUsuario);
                exibir.DesenhoAtual = await ObterDesenhoDoDispositivoAsync(laudo.IdDispositivo) ?? exibir.DesenhoAtual;
            }
            else
            {
                // Operador: a estrutura não é postada; parte do banco e devolve só o que ele digitou.
                _db.ChangeTracker.Clear();
                var original = await CarregarLaudoAsync(idLaudo);
                exibir = LaudoFormularioMapper.MontarViewModel(original!, perfil, idUsuario);
                foreach (var m in exibir.Medidas)
                    m.Medicao = vm.Medidas.FirstOrDefault(x => x.IdMedida == m.IdMedida)?.Medicao ?? m.Medicao;
                foreach (var c in exibir.Checklist)
                    c.Resultado = vm.Checklist.FirstOrDefault(x => x.IdChecklist == c.IdChecklist)?.Resultado ?? c.Resultado;
                exibir.DesenhoAtual = await ObterDesenhoDoDispositivoAsync(original!.IdDispositivo) ?? exibir.DesenhoAtual;
            }
            return Invalido(erros, exibir);
        }

        laudo.DataAtualizacao = DateTime.Now;
        await _db.SaveChangesAsync();
        var avisos = await SalvarArquivosAsync(idLaudo, vm, estrutura, preencher, cancellationToken);
        return await FinalizarSalvamentoAsync(laudo, vm.Acao, avisos);
    }

    /// <summary>Depois de gravar: se o botão foi "Concluir e enviar", tenta enviar; senão apenas informa que salvou.</summary>
    private async Task<ResultadoSalvarLaudo> FinalizarSalvamentoAsync(Laudo laudo, string? acao, List<string> avisosArquivos)
    {
        var avisos = new List<string>(avisosArquivos);
        string? mensagem = null;
        var enviado = false;

        if (string.Equals(acao, "enviar", StringComparison.OrdinalIgnoreCase))
        {
            var envio = await EnviarInternoAsync(laudo);
            if (envio.Sucesso) { enviado = true; mensagem = envio.Mensagem; }
            else avisos.Add("Laudo salvo, mas não foi enviado: " + envio.Erro);
        }
        else mensagem = "Laudo salvo.";

        return new ResultadoSalvarLaudo
        {
            Sucesso = true,
            Valor = new SalvamentoLaudo(laudo.IdLaudo, laudo.Tipo, enviado, mensagem, avisos)
        };
    }

    /// <summary>
    /// Grava os arquivos do formulário. Desenho técnico: quem edita a estrutura. Fotos da corretiva: quem edita
    /// a estrutura ou o operador que está preenchendo. Falhas viram avisos; o laudo já está salvo.
    /// </summary>
    private async Task<List<string>> SalvarArquivosAsync(int idLaudo, LaudoFormViewModel vm, bool estrutura, bool preencher, CancellationToken cancellationToken)
    {
        var avisos = new List<string>();

        async Task Guardar(IFormFile? arquivo, CategoriaAnexo categoria)
        {
            if (arquivo == null || arquivo.Length == 0) return;
            try
            {
                var r = await _anexos.SalvarAsync(idLaudo, categoria, arquivo, cancellationToken);
                if (!r.Sucesso) avisos.Add($"{arquivo.FileName}: {r.Erro}");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Falha ao armazenar o anexo {Arquivo} do laudo {IdLaudo}.", arquivo.FileName, idLaudo);
                avisos.Add($"{arquivo.FileName}: não foi possível armazenar o arquivo. Verifique o log do servidor.");
            }
        }

        if (estrutura) await Guardar(vm.Desenho, CategoriaAnexo.DesenhoTecnico);
        if (estrutura || preencher)
        {
            foreach (var foto in vm.FotosOcorrencia) await Guardar(foto, CategoriaAnexo.FotoOcorrencia);
            foreach (var foto in vm.FotosTrabalho) await Guardar(foto, CategoriaAnexo.FotoTrabalho);
        }
        return avisos;
    }

    // ------------------------------------------------------------------ passagem entre as pessoas

    public async Task<Resultado<LaudoRef>> EnviarAsync(int idLaudo)
    {
        var laudo = await CarregarLaudoAsync(idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();
        if (!LaudoFluxo.PodeVer(laudo, Perfil, IdUsuario)) return Resultado<LaudoRef>.Proibido();

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        var envio = await EnviarInternoAsync(laudo);
        return envio.Sucesso ? Resultado<LaudoRef>.Ok(referencia, envio.Mensagem) : Resultado<LaudoRef>.Falha(envio.Erro!, referencia);
    }

    /// <summary>
    /// PROJETO, 1º envio: o projetista entrega a estrutura e o laudo entra na fila dos operadores.
    /// LEGADO e envio do operador: tudo medido/conferido, vai para a aprovação do Programador.
    /// </summary>
    private async Task<Resultado> EnviarInternoAsync(Laudo laudo)
    {
        if (!LaudoFluxo.PodeEditarEstrutura(laudo, Perfil, IdUsuario) && !LaudoFluxo.PodePreencher(laudo, Perfil, IdUsuario))
            return Resultado.Falha("Você não pode enviar este laudo.");

        var erro = LaudoFluxo.ValidarEnvio(laudo);
        if (erro != null) return Resultado.Falha(erro);

        var envioDoProjetista = LaudoFluxo.EnvioDoProjetista(laudo);
        laudo.Status = envioDoProjetista ? StatusLaudo.AguardandoOperador : StatusLaudo.AguardandoAprovacao;
        laudo.DataEnvio = DateTime.Now;
        laudo.DataAtualizacao = DateTime.Now;
        await _db.RegistrarHistoricoAsync(laudo, IdUsuario, envioDoProjetista ? "Laudo enviado aos operadores." : "Laudo enviado para aprovação.");

        return new Resultado
        {
            Sucesso = true,
            Mensagem = envioDoProjetista
                ? "Laudo enviado aos operadores: ele aparece na fila para um operador assumir e preencher as medições."
                : "Laudo enviado para aprovação."
        };
    }

    // PROJETO enviado pelo projetista e ainda sem conferente. O primeiro operador que assume passa a ser o
    // conferente e o único que preenche as medições.
    public async Task<Resultado<LaudoRef>> AssumirAsync(int idLaudo)
    {
        if (Perfil != PerfilUsuario.Operacional) return Resultado<LaudoRef>.Proibido();
        var laudo = await _db.Laudos.FirstOrDefaultAsync(x => x.IdLaudo == idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        var idUsuario = IdUsuario;
        if (laudo.IdConferente == idUsuario && laudo.Status == StatusLaudo.AguardandoOperador)
            return Resultado<LaudoRef>.Ok(referencia);   // já é seu

        if (!LaudoFluxo.NaFilaDoOperador(laudo))
            return Resultado<LaudoRef>.Falha("Este laudo não está mais disponível para ser assumido.", referencia);

        // Atualização condicional: se dois operadores clicarem ao mesmo tempo, só um consegue alterar a linha.
        var agora = DateTime.Now;
        var alteradas = await _db.Laudos
            .Where(x => x.IdLaudo == idLaudo && x.IdConferente == null && x.Status == StatusLaudo.AguardandoOperador)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IdConferente, (int?)idUsuario).SetProperty(x => x.DataAtualizacao, agora));
        if (alteradas == 0)
            return Resultado<LaudoRef>.Falha("Outro operador assumiu este laudo primeiro.", referencia);

        await _db.RegistrarHistoricoAsync(laudo, idUsuario, "Laudo assumido pelo operador.");
        return Resultado<LaudoRef>.Ok(referencia);
    }

    // Reprovado volta para a mesa de quem vai corrigir (o motivo continua no histórico): o criador reabre para
    // EmAndamento e reenvia; o operador que assumiu um PROJETO reabre para AguardandoOperador e refaz as medições.
    public async Task<Resultado<LaudoRef>> ReabrirAsync(int idLaudo)
    {
        var laudo = await CarregarLaudoAsync(idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();
        if (!LaudoFluxo.PodeReabrir(laudo, Perfil, IdUsuario)) return Resultado<LaudoRef>.Proibido();

        var refazMedicoes = LaudoFluxo.OperadorRefazMedicoes(laudo, Perfil, IdUsuario);
        laudo.Status = LaudoFluxo.StatusAoReabrir(laudo, Perfil, IdUsuario);
        laudo.DataAtualizacao = DateTime.Now;
        await _db.RegistrarHistoricoAsync(laudo, IdUsuario, refazMedicoes
            ? "Laudo reaberto pelo operador para refazer as medições."
            : "Laudo reaberto para correção e reenvio.");
        return Resultado<LaudoRef>.Ok(new LaudoRef(laudo.IdLaudo, laudo.Tipo), refazMedicoes
            ? "Laudo reaberto: corrija as medições e envie novamente."
            : "Laudo reaberto para correção.");
    }

    // Exclusão só de rascunho: nunca enviado, EmAndamento e só por quem edita a estrutura (criador).
    public async Task<Resultado<LaudoRef>> ExcluirAsync(int idLaudo)
    {
        var laudo = await _db.Laudos.FindAsync(idLaudo);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();
        if (!LaudoFluxo.PodeEditarEstrutura(laudo, Perfil, IdUsuario)) return Resultado<LaudoRef>.Proibido();
        if (!LaudoFluxo.PodeExcluir(laudo, Perfil, IdUsuario))
            return Resultado<LaudoRef>.Falha("Só é possível excluir um laudo que ainda não foi enviado.", new LaudoRef(laudo.IdLaudo, laudo.Tipo));

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        var idDispositivo = laudo.IdDispositivo;
        _db.Laudos.Remove(laudo);
        await _db.SaveChangesAsync();
        await _dispositivos.RemoverSePendenteSemLaudosAsync(idDispositivo);   // não deixa dispositivo pendente sem laudo
        return Resultado<LaudoRef>.Ok(referencia, "Laudo excluído.");
    }

    // Reutiliza só dados técnicos (sem medições/resultados) e cria um novo laudo independente.
    public async Task<Resultado<LaudoRef>> ReaproveitarAsync(int idLaudo)
    {
        var origem = await CarregarLaudoAsync(idLaudo);
        if (origem == null) return Resultado<LaudoRef>.NaoEncontrado();

        var perfil = Perfil;
        var idUsuario = IdUsuario;
        var modo = LaudoFluxo.ModoDoPerfil(perfil);
        if (modo == null || modo != origem.Modo) return Resultado<LaudoRef>.Proibido();   // cada perfil só reaproveita o que pode criar
        if (!LaudoFluxo.PodeVer(origem, perfil, idUsuario)) return Resultado<LaudoRef>.Proibido();

        var referencia = new LaudoRef(origem.IdLaudo, origem.Tipo);
        if (origem.Tipo == TipoLaudo.Liberacao)
            return Resultado<LaudoRef>.Falha("O dispositivo já possui laudo de liberação; não é possível criar outro.", referencia);
        if (!LaudoFluxo.PodeReaproveitar(origem, perfil))
            return Resultado<LaudoRef>.Falha("Só é possível reaproveitar a estrutura de um laudo aprovado ou reprovado.", referencia);
        if (await ContarFilaAsync(origem.Tipo, idUsuario) >= _opcoes.LimiteFila)
            return Resultado<LaudoRef>.Falha($"O limite de {_opcoes.LimiteFila} laudos deste tipo em andamento foi atingido.", referencia);

        var projeto = origem.Modo == ModoLaudo.Projeto;
        var novo = new Laudo
        {
            IdDispositivo = origem.IdDispositivo, Tipo = origem.Tipo, Modo = origem.Modo,
            OrdemServico = "REUSO-" + DateTime.Now.ToString("yyyyMMddHHmmss"),
            IdResponsavelProjeto = projeto ? idUsuario : null,
            IdConferente = projeto ? null : idUsuario,
            Status = StatusLaudo.EmAndamento
        };
        foreach (var m in origem.Medidas)
            novo.Medidas.Add(new MedidaEspecificacao { Numero = m.Numero, Descricao = m.Descricao, Especificacao = m.Especificacao, LimiteMin = m.LimiteMin, LimiteMax = m.LimiteMax, MetodoInstrumento = m.MetodoInstrumento, Resultado = ResultadoMedida.Aguardando });
        foreach (var c in origem.Checklist)
            novo.Checklist.Add(new ItemChecklist { Numero = c.Numero, Descricao = c.Descricao, Resultado = ResultadoChecklist.Aguardando });
        if (origem.Tipo == TipoLaudo.Corretiva && origem.Corretiva != null)
        {
            novo.Corretiva = new LaudoCorretiva
            {
                DescricaoFalha = origem.Corretiva.DescricaoFalha,
                ComponenteAfetado = origem.Corretiva.ComponenteAfetado,
                TipoFalha = origem.Corretiva.TipoFalha,
                CausasSugeridas = origem.Corretiva.CausasSugeridas,
                OutrasInformacoes = origem.Corretiva.OutrasInformacoes,
                Ishikawa = origem.Corretiva.Ishikawa == null ? null : new Ishikawa
                {
                    Metodo = origem.Corretiva.Ishikawa.Metodo, Maquina = origem.Corretiva.Ishikawa.Maquina,
                    Material = origem.Corretiva.Ishikawa.Material, Medicao = origem.Corretiva.Ishikawa.Medicao,
                    MeioAmbiente = origem.Corretiva.Ishikawa.MeioAmbiente, MaoDeObra = origem.Corretiva.Ishikawa.MaoDeObra,
                    CausaRaiz = origem.Corretiva.Ishikawa.CausaRaiz
                }
            };
            foreach (var acao in origem.Corretiva.Acoes)
                novo.Corretiva.Acoes.Add(new AcaoCorretiva { Numero = acao.Numero, Oque = acao.Oque, Como = acao.Como });
        }
        // O desenho é reaproveitado por metadados, apontando para o mesmo arquivo físico.
        foreach (var anexo in origem.Anexos.Where(a => a.Categoria == CategoriaAnexo.DesenhoTecnico))
            novo.Anexos.Add(new Anexo { Categoria = anexo.Categoria, NomeOriginal = anexo.NomeOriginal, TipoMime = anexo.TipoMime, TamanhoBytes = anexo.TamanhoBytes, CaminhoArquivo = anexo.CaminhoArquivo, DataEnvio = DateTime.Now });

        novo.Historico.Add(novo.NovoHistorico(idUsuario, $"Estrutura reaproveitada do laudo {idLaudo}."));
        _db.Laudos.Add(novo);
        await _db.SaveChangesAsync();
        return Resultado<LaudoRef>.Ok(new LaudoRef(novo.IdLaudo, novo.Tipo), "Novo laudo criado com a estrutura do anterior. Informe a ordem de serviço.");
    }

    // ------------------------------------------------------------------ anexos

    // Upload avulso (o formulário principal já envia os arquivos ao salvar). Mantido para compatibilidade.
    public async Task<Resultado<LaudoRef>> EnviarAnexoAsync(int idLaudo, CategoriaAnexo categoria, IFormFile? arquivo, CancellationToken cancellationToken = default)
    {
        var laudo = await _db.Laudos.AsNoTracking().FirstOrDefaultAsync(x => x.IdLaudo == idLaudo, cancellationToken);
        if (laudo == null) return Resultado<LaudoRef>.NaoEncontrado();
        if (!LaudoFluxo.PodeAnexar(laudo, Perfil, IdUsuario, categoria)) return Resultado<LaudoRef>.Proibido();

        var referencia = new LaudoRef(laudo.IdLaudo, laudo.Tipo);
        try
        {
            var r = await _anexos.SalvarAsync(idLaudo, categoria, arquivo, cancellationToken);
            return r.Sucesso
                ? Resultado<LaudoRef>.Ok(referencia, "Anexo enviado com sucesso.")
                : Resultado<LaudoRef>.Falha(r.Erro ?? "Não foi possível enviar o anexo.", referencia);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Falha ao armazenar anexo do laudo {IdLaudo}.", idLaudo);
            return Resultado<LaudoRef>.Falha("Não foi possível armazenar o anexo. Verifique o log do servidor.", referencia);
        }
    }

    // Download/visualização autenticada: participantes do laudo, Programador ou Gerente.
    public async Task<Resultado<AnexoArquivo>> AbrirAnexoAsync(int idAnexo, CancellationToken cancellationToken = default)
    {
        var anexo = await _anexos.ObterAsync(idAnexo, cancellationToken);
        if (anexo == null) return Resultado<AnexoArquivo>.NaoEncontrado();
        var laudo = await _db.Laudos.AsNoTracking().FirstOrDefaultAsync(x => x.IdLaudo == anexo.IdLaudo, cancellationToken);
        if (laudo == null) return Resultado<AnexoArquivo>.NaoEncontrado();
        if (!LaudoFluxo.PodeBaixarAnexo(laudo, Perfil, IdUsuario) && !await PodeVerDesenhoCompartilhadoAsync(anexo, laudo.IdDispositivo, cancellationToken))
            return Resultado<AnexoArquivo>.Proibido();

        var conteudo = await _anexos.AbrirAsync(anexo, cancellationToken);
        if (conteudo == null) return Resultado<AnexoArquivo>.NaoEncontrado("Arquivo não encontrado no armazenamento.");
        return Resultado<AnexoArquivo>.Ok(new AnexoArquivo(conteudo, anexo.TipoMime));
    }

    /// <summary>O desenho é compartilhado entre os laudos do dispositivo: quem acessa qualquer um deles pode abri-lo.</summary>
    private async Task<bool> PodeVerDesenhoCompartilhadoAsync(Anexo anexo, int idDispositivo, CancellationToken cancellationToken)
    {
        if (anexo.Categoria != CategoriaAnexo.DesenhoTecnico) return false;
        var laudos = await _db.Laudos.AsNoTracking().Where(x => x.IdDispositivo == idDispositivo).ToListAsync(cancellationToken);
        return laudos.Any(x => LaudoFluxo.PodeVer(x, Perfil, IdUsuario) || LaudoFluxo.PodeBaixarAnexo(x, Perfil, IdUsuario));
    }

    // ------------------------------------------------------------------ apoio

    private async Task<Laudo?> CarregarLaudoAsync(int id) => await _db.Laudos
        .Include(x => x.Dispositivo).ThenInclude(x => x.Produto)
        .Include(x => x.Dispositivo).ThenInclude(x => x.Categoria)
        .Include(x => x.ResponsavelProjeto).Include(x => x.Conferente)
        .Include(x => x.Medidas).Include(x => x.Checklist).Include(x => x.Anexos)
        .Include(x => x.Historico).ThenInclude(x => x.Usuario)
        .Include(x => x.Corretiva).ThenInclude(x => x!.Ishikawa)
        .Include(x => x.Corretiva).ThenInclude(x => x!.Acoes)
        .AsSplitQuery()
        .FirstOrDefaultAsync(x => x.IdLaudo == id);

    private static ResultadoSalvarLaudo FalhaDeAcesso(MotivoFalha motivo) => new() { Sucesso = false, Motivo = motivo };

    private static ResultadoSalvarLaudo Invalido(List<ErroCampo> erros, LaudoFormViewModel formulario) => new()
    {
        Sucesso = false,
        Motivo = MotivoFalha.Regra,
        Erros = erros,
        Erro = string.Join("\n", erros.Select(e => e.Mensagem)),
        Formulario = formulario
    };
}
