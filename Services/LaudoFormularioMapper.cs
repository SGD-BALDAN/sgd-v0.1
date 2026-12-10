using SgdBaldan.Models;
using SgdBaldan.Models.Enums;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Services;

/// <summary>
/// Conversão entre o formulário (LaudoFormViewModel) e a entidade Laudo, nos dois sentidos.
/// Sem banco e sem HTTP: erros de validação são devolvidos na lista recebida (em vez de ModelState),
/// e quem chama (LaudoService) decide o que fazer com eles.
/// </summary>
internal static class LaudoFormularioMapper
{
    // ------------------------------------------------------------------ entidade → formulário

    public static LaudoFormViewModel MontarViewModel(Laudo l, PerfilUsuario perfil, int idUsuario)
    {
        var vm = new LaudoFormViewModel
        {
            Codigo = l.Dispositivo.Codigo,
            IdProduto = l.Dispositivo.IdProduto,
            IdCategoria = l.Dispositivo.IdCategoria,
            OrdemServico = l.OrdemServico,
            DataInicio = l.DataInicio,
            Medidas = l.Medidas.OrderBy(x => x.Numero).Select(m => new MedidaForm
            {
                IdMedida = m.IdMedida, Numero = m.Numero, Descricao = m.Descricao, Especificacao = m.Especificacao,
                Metodo = m.MetodoInstrumento, Medicao = LaudoFluxo.Formatar(m.Medicao),
                LimiteMin = m.LimiteMin, LimiteMax = m.LimiteMax, Resultado = m.Resultado,
                 // Opções de replicação
                ReplicarParaLiberacao = m.ReplicarParaLiberacao,
                ReplicarParaPreventiva = m.ReplicarParaPreventiva,
                ReplicarParaCorretiva = m.ReplicarParaCorretiva
            }).ToList(),
            Checklist = l.Checklist.OrderBy(x => x.Numero).Select(c => new ChecklistForm
            {
                IdChecklist = c.IdChecklist, Numero = c.Numero, Descricao = c.Descricao, Resultado = c.Resultado,
                // Opções de replicação
                ReplicarParaLiberacao = c.ReplicarParaLiberacao,
                ReplicarParaPreventiva = c.ReplicarParaPreventiva,
                ReplicarParaCorretiva = c.ReplicarParaCorretiva
            }).ToList()
        };

        var cor = l.Corretiva;
        if (cor != null)
        {
            vm.DescricaoFalha = cor.DescricaoFalha;
            vm.ComponenteAfetado = cor.ComponenteAfetado;
            vm.TipoFalha = cor.TipoFalha;
            vm.CausasSugeridas = cor.CausasSugeridas;
            vm.OutrasInformacoes = cor.OutrasInformacoes;
            vm.CausaRaiz = cor.Ishikawa?.CausaRaiz;
            vm.CausasMetodo = Dividir(cor.Ishikawa?.Metodo);
            vm.CausasMaquina = Dividir(cor.Ishikawa?.Maquina);
            vm.CausasMaterial = Dividir(cor.Ishikawa?.Material);
            vm.CausasMedicao = Dividir(cor.Ishikawa?.Medicao);
            vm.CausasMeioAmbiente = Dividir(cor.Ishikawa?.MeioAmbiente);
            vm.CausasMaoDeObra = Dividir(cor.Ishikawa?.MaoDeObra);
            vm.Acoes = cor.Acoes.OrderBy(a => a.Numero).Select(a => new AcaoForm { Numero = a.Numero, Oque = a.Oque, Como = a.Como }).ToList();
        }

        AplicarContexto(vm, l, perfil, idUsuario);
        return vm;
    }

    /// <summary>Permissões, nomes e anexos do laudo (nada disso vem do navegador). As regras ficam em LaudoFluxo.</summary>
    public static void AplicarContexto(LaudoFormViewModel vm, Laudo l, PerfilUsuario perfil, int idUsuario)
    {
        vm.IdLaudo = l.IdLaudo;
        vm.Tipo = l.Tipo;
        vm.Modo = l.Modo;
        vm.Status = l.Status;
        vm.Codigo = l.Dispositivo.Codigo;
        vm.IdProduto = l.Dispositivo.IdProduto;
        vm.IdCategoria = l.Dispositivo.IdCategoria;
        vm.NomeProduto = l.Dispositivo.Produto?.Nome ?? "";
        vm.NomeCategoria = l.Dispositivo.Categoria?.Nome ?? "";
        vm.NomeResponsavel = l.ResponsavelProjeto?.Nome ?? l.Conferente?.Nome ?? "";
        vm.NomeConferente = l.Conferente?.Nome ?? "";

        // Reserva de edição de outra pessoa: o laudo fica só para consulta até ela salvar, cancelar ou a reserva expirar.
        var livre = !LaudoFluxo.ReservaDeOutro(l, idUsuario);
        vm.Versao = l.Versao;
        vm.EdicaoBloqueadaPor = livre ? null : LaudoFluxo.NomeDoEditor(l);
        vm.ReservaExpiraEm = LaudoFluxo.ReservaMinha(l, idUsuario) ? l.EdicaoExpiraEm : null;
        vm.EmRevisao = LaudoFluxo.EmRevisao(l, perfil, idUsuario);
        vm.PodeIniciarRevisao = LaudoFluxo.PodeIniciarRevisao(l, perfil, idUsuario);

        vm.PodeEditarEstrutura = livre && LaudoFluxo.PodeEditarEstrutura(l, perfil, idUsuario);
        vm.PodePreencher = livre && LaudoFluxo.PodePreencher(l, perfil, idUsuario);
        vm.PodeAssumir = livre && LaudoFluxo.PodeAssumir(l, perfil);
        vm.PodeDecidir = livre && LaudoFluxo.PodeDecidir(l, perfil);
        vm.PodeRegistrarCustos = livre && LaudoFluxo.PodeRegistrarCustos(l, perfil);
        vm.PodeReabrir = livre && LaudoFluxo.PodeReabrir(l, perfil, idUsuario);
        vm.PodeExcluir = LaudoFluxo.PodeExcluir(l, perfil, idUsuario);   // já considera a reserva
        vm.PodeReaproveitar = LaudoFluxo.PodeReaproveitar(l, perfil);

        vm.MotivoReprovacao = l.Status == StatusLaudo.Reprovado
            ? l.Historico.OrderByDescending(h => h.DataHora).FirstOrDefault(h => h.Status == StatusLaudo.Reprovado && !string.IsNullOrWhiteSpace(h.Motivo))?.Motivo
            : null;
        vm.CustoMaterial = l.CustoMaterial;
        vm.CustoMaoObra = l.CustoMaoObra;

        vm.DesenhoAtual = l.Anexos.Where(a => a.Categoria == CategoriaAnexo.DesenhoTecnico).OrderByDescending(a => a.DataEnvio).FirstOrDefault();
        vm.FotosOcorrenciaAtuais = l.Anexos.Where(a => a.Categoria == CategoriaAnexo.FotoOcorrencia).OrderBy(a => a.DataEnvio).ToList();
        vm.FotosTrabalhoAtuais = l.Anexos.Where(a => a.Categoria == CategoriaAnexo.FotoTrabalho).OrderBy(a => a.DataEnvio).ToList();
    }

    // ------------------------------------------------------------------ formulário → entidade

    /// <summary>Cabeçalho (ordem de serviço e data). O número do dispositivo é validado à parte.</summary>
    public static void ValidarCabecalho(LaudoFormViewModel vm, List<ErroCampo> erros)
    {
        var ordem = (vm.OrdemServico ?? "").Trim();
        if (ordem.Length == 0) erros.Add(new(nameof(vm.OrdemServico), "Informe a ordem de serviço."));
        else if (ordem.Length > 30) erros.Add(new(nameof(vm.OrdemServico), "A ordem de serviço pode ter até 30 caracteres."));
        if (vm.DataInicio.Year < 2000) erros.Add(new(nameof(vm.DataInicio), "Informe a data de início."));
    }

    /// <summary>
    /// Estrutura das medidas (Nº, descrição, especificação, método). Linhas existentes são atualizadas no lugar
    /// (preserva medições já feitas); linhas novas são criadas; as que saíram do formulário são removidas.
    /// A medição só é aceita de quem pode preencher, e o resultado é sempre calculado aqui.
    /// </summary>
    public static void SincronizarMedidas(Laudo laudo, LaudoFormViewModel vm, bool preencher, List<ErroCampo> erros)
    {
        var existentes = laudo.Medidas.Where(m => m.IdMedida != 0).ToDictionary(m => m.IdMedida);
        var mantidas = new HashSet<int>();
        var numero = 0;
        foreach (var item in vm.Medidas)
        {
            if (string.IsNullOrWhiteSpace(item.Especificacao)) continue;   // linha em branco
            numero++;
            if (item.Especificacao.Trim().Length > 30)
            { erros.Add(ErroCampo.Geral($"Medida {numero}: a especificação pode ter até 30 caracteres.")); continue; }
            if (!LaudoFluxo.TentarInterpretarEspecificacao(item.Especificacao, out var min, out var max))
            { erros.Add(ErroCampo.Geral($"Medida {numero}: especificação inválida ({item.Especificacao.Trim()}). Use, por exemplo, 50 ± 0,5.")); continue; }

            decimal? medicao = null;
            if (preencher && !LaudoFluxo.TentarLerMedicao(item.Medicao, out medicao))
            { erros.Add(ErroCampo.Geral($"Medida {numero}: medição inválida ({item.Medicao}).")); continue; }
            if (medicao.HasValue && Math.Abs(medicao.Value) >= 1_000_000m)
            { erros.Add(ErroCampo.Geral($"Medida {numero}: medição fora do limite permitido.")); continue; }

            var descricao = string.IsNullOrWhiteSpace(item.Descricao) ? null : item.Descricao.Trim();
            var metodo = string.IsNullOrWhiteSpace(item.Metodo) ? null : item.Metodo.Trim();
            if ((descricao?.Length ?? 0) > 30 || (metodo?.Length ?? 0) > 30)
            { erros.Add(ErroCampo.Geral($"Medida {numero}: descrição e método/instrumento podem ter até 30 caracteres.")); continue; }

            MedidaEspecificacao alvo;
            if (item.IdMedida != 0 && existentes.TryGetValue(item.IdMedida, out var atual)) alvo = atual;
            else { alvo = new MedidaEspecificacao(); laudo.Medidas.Add(alvo); }

            alvo.Numero = numero;
            alvo.Descricao = descricao;
            alvo.Especificacao = item.Especificacao.Trim();
            alvo.LimiteMin = min;
            alvo.LimiteMax = max;
            alvo.MetodoInstrumento = metodo;
            // Opções de replicação
            alvo.ReplicarParaLiberacao = item.ReplicarParaLiberacao;
            alvo.ReplicarParaPreventiva = item.ReplicarParaPreventiva;
            alvo.ReplicarParaCorretiva = item.ReplicarParaCorretiva;

            if (preencher) alvo.Medicao = medicao;
            alvo.Resultado = LaudoFluxo.CalcularResultado(alvo.Medicao, min, max);
            if (alvo.IdMedida != 0) mantidas.Add(alvo.IdMedida);
        }
        foreach (var removida in laudo.Medidas.Where(m => m.IdMedida != 0 && !mantidas.Contains(m.IdMedida)).ToList())
            laudo.Medidas.Remove(removida);
    }

    public static void SincronizarChecklist(Laudo laudo, LaudoFormViewModel vm, bool preencher, List<ErroCampo> erros)
    {
        var existentes = laudo.Checklist.Where(c => c.IdChecklist != 0).ToDictionary(c => c.IdChecklist);
        var mantidos = new HashSet<int>();
        var numero = 0;
        foreach (var item in vm.Checklist)
        {
            if (string.IsNullOrWhiteSpace(item.Descricao)) continue;
            numero++;
            if (item.Descricao.Trim().Length > 255)
            { erros.Add(ErroCampo.Geral($"Checklist {numero}: a descrição pode ter até 255 caracteres.")); continue; }

            ItemChecklist? alvo = null;
            if (item.IdChecklist != 0) existentes.TryGetValue(item.IdChecklist, out alvo);
            if (alvo == null) { alvo = new ItemChecklist { Resultado = ResultadoChecklist.Aguardando }; laudo.Checklist.Add(alvo); }

            alvo.Numero = numero;
            alvo.Descricao = item.Descricao.Trim();
            // Opções de replicação
            alvo.ReplicarParaLiberacao = item.ReplicarParaLiberacao;
            alvo.ReplicarParaPreventiva = item.ReplicarParaPreventiva;
            alvo.ReplicarParaCorretiva = item.ReplicarParaCorretiva;

            if (preencher) alvo.Resultado = item.Resultado;   // OK / NÃO OK / N/A (ou Aguardando)
            if (alvo.IdChecklist != 0) mantidos.Add(alvo.IdChecklist);
        }
        foreach (var removido in laudo.Checklist.Where(c => c.IdChecklist != 0 && !mantidos.Contains(c.IdChecklist)).ToList())
            laudo.Checklist.Remove(removido);
    }

    /// <summary>Operador num laudo de PROJETO: só medições e resultados do checklist (a estrutura não muda).</summary>
    public static void AplicarPreenchimento(Laudo laudo, LaudoFormViewModel vm, List<ErroCampo> erros)
    {
        foreach (var medida in laudo.Medidas)
        {
            var entrada = vm.Medidas.FirstOrDefault(x => x.IdMedida == medida.IdMedida);
            if (entrada == null) continue;
            if (!LaudoFluxo.TentarLerMedicao(entrada.Medicao, out var valor) || (valor.HasValue && Math.Abs(valor.Value) >= 1_000_000m))
            { erros.Add(ErroCampo.Geral($"Medida {medida.Numero}: medição inválida ({entrada.Medicao}).")); continue; }
            medida.Medicao = valor;
            medida.Resultado = LaudoFluxo.CalcularResultado(valor, medida.LimiteMin, medida.LimiteMax);
        }
        foreach (var item in laudo.Checklist)
        {
            var entrada = vm.Checklist.FirstOrDefault(x => x.IdChecklist == item.IdChecklist);
            if (entrada != null) item.Resultado = entrada.Resultado;
        }
    }

    /// <summary>Campos exclusivos da corretiva: falha, Ishikawa 6M (uma causa por linha) e plano de ação.</summary>
    public static void AplicarCorretiva(Laudo laudo, LaudoFormViewModel vm, List<ErroCampo> erros)
    {
        Limite(vm.DescricaoFalha, 1500, "Descrição da falha", erros);
        Limite(vm.ComponenteAfetado, 150, "Componente afetado", erros);
        Limite(vm.CausasSugeridas, 1500, "Possíveis causas raízes", erros);
        Limite(vm.OutrasInformacoes, 1500, "Outras informações", erros);
        Limite(vm.CausaRaiz, 500, "Efeito", erros);

        var corretiva = laudo.Corretiva ??= new LaudoCorretiva();
        corretiva.DescricaoFalha = Limpar(vm.DescricaoFalha);
        corretiva.ComponenteAfetado = Limpar(vm.ComponenteAfetado);
        corretiva.TipoFalha = vm.TipoFalha;
        corretiva.CausasSugeridas = Limpar(vm.CausasSugeridas);
        corretiva.OutrasInformacoes = Limpar(vm.OutrasInformacoes);   // campos de IA (relato/resumo) continuam sem uso

        var ishikawa = corretiva.Ishikawa ??= new Ishikawa();
        ishikawa.Metodo = Juntar(vm.CausasMetodo, "Método", erros);
        ishikawa.Maquina = Juntar(vm.CausasMaquina, "Máquina", erros);
        ishikawa.Material = Juntar(vm.CausasMaterial, "Material", erros);
        ishikawa.Medicao = Juntar(vm.CausasMedicao, "Medição", erros);
        ishikawa.MeioAmbiente = Juntar(vm.CausasMeioAmbiente, "Meio ambiente", erros);
        ishikawa.MaoDeObra = Juntar(vm.CausasMaoDeObra, "Mão de obra", erros);
        ishikawa.CausaRaiz = Limpar(vm.CausaRaiz);

        corretiva.Acoes.Clear();
        var n = 0;
        foreach (var acao in vm.Acoes)
        {
            if (string.IsNullOrWhiteSpace(acao.Oque)) continue;
            n++;
            Limite(acao.Oque, 1000, $"Ação {n} (o que)", erros);
            Limite(acao.Como, 1000, $"Ação {n} (como)", erros);
            corretiva.Acoes.Add(new AcaoCorretiva { Numero = n, Oque = acao.Oque.Trim(), Como = Limpar(acao.Como) });
        }
    }

    /// <summary>Devolve ao formulário o que a pessoa digitou na ocorrência da corretiva (usado quando a validação falha).</summary>
    public static void CopiarCamposCorretiva(LaudoFormViewModel origem, LaudoFormViewModel destino)
    {
        destino.DescricaoFalha = origem.DescricaoFalha;
        destino.ComponenteAfetado = origem.ComponenteAfetado;
        destino.TipoFalha = origem.TipoFalha;
        destino.CausasSugeridas = origem.CausasSugeridas;
        destino.OutrasInformacoes = origem.OutrasInformacoes;
        destino.CausaRaiz = origem.CausaRaiz;
        destino.CausasMetodo = origem.CausasMetodo;
        destino.CausasMaquina = origem.CausasMaquina;
        destino.CausasMaterial = origem.CausasMaterial;
        destino.CausasMedicao = origem.CausasMedicao;
        destino.CausasMeioAmbiente = origem.CausasMeioAmbiente;
        destino.CausasMaoDeObra = origem.CausasMaoDeObra;
        destino.Acoes = origem.Acoes;
    }

    // ------------------------------------------------------------------ auxiliares

    private static void Limite(string? valor, int maximo, string campo, List<ErroCampo> erros)
    {
        if (valor != null && valor.Trim().Length > maximo)
            erros.Add(ErroCampo.Geral($"{campo}: máximo de {maximo} caracteres."));
    }

    private static string? Juntar(List<string> causas, string campo, List<ErroCampo> erros)
    {
        var limpas = causas.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim().Replace("\r", " ").Replace("\n", " ")).ToList();
        if (limpas.Count == 0) return null;
        var texto = string.Join("\n", limpas);
        if (texto.Length > 1500) erros.Add(ErroCampo.Geral($"Ishikawa — {campo}: texto muito longo (máximo de 1500 caracteres)."));
        return texto;
    }

    private static string? Limpar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static List<string> Dividir(string? texto) =>
        (texto ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}
