using System.Globalization;
using SgdBaldan.Models;
using SgdBaldan.Models.Enums;

namespace SgdBaldan.Services;

/// <summary>
/// Regras do ciclo de vida do laudo, separadas por perfil e sem acesso a banco/HTTP.
/// Tudo que a tela mostra (campos editáveis, botões) e tudo que o servidor aceita sai daqui.
///
///  • Projetista  → cria laudo modo PROJETO: define a estrutura (medidas/checklist) e envia ao operador. Não mede nem confere.
///  • Operacional → (a) assume laudo PROJETO da fila e preenche medições/checklist; 
///                  (b) cria laudo modo LEGADO: faz o papel do projetista E preenche os resultados.
///  • Programador → aprova/reprova (e registra custos) e pode excluir qualquer laudo; não cria nem edita o conteúdo.
///  • Gerente     → somente leitura de todos os laudos.
///
/// Depois de enviar o laudo, o autor continua podendo alterá-lo (e o criador, excluí-lo) até a aprovação. Para isso ele pede
/// uma RESERVA DE EDIÇÃO: enquanto ela vale, mais ninguém grava no laudo (o próximo da etapa só consulta). A reserva é
/// renovada pela tela enquanto o autor trabalha e expira sozinha se ele sumir (ver ReservaAtiva).
/// </summary>
public static class LaudoFluxo
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    // ------------------------------------------------------------------ perfis e modos

    /// <summary>Modo do laudo que o perfil pode criar. Null = o perfil não cria laudo.</summary>
    public static ModoLaudo? ModoDoPerfil(PerfilUsuario perfil) => perfil switch
    {
        PerfilUsuario.Projetista => ModoLaudo.Projeto,
        PerfilUsuario.Operacional => ModoLaudo.Legado,
        _ => null
    };

    public static bool PodeCriar(PerfilUsuario perfil) => ModoDoPerfil(perfil).HasValue;
    public static bool PodeCriar(PerfilUsuario perfil, TipoLaudo tipo)
    {
        return PodeCriar(perfil);
    }

    // ------------------------------------------------------------------ estados

    /// <summary>Laudo ainda na mesa de quem o criou (pode alterar a estrutura).</summary>
    public static bool LaudoAberto(Laudo l) => l.Status is StatusLaudo.EmAndamento or StatusLaudo.Reprovado;

    /// <summary>PROJETO enviado pelo projetista, aguardando um operador assumir.</summary>
    public static bool NaFilaDoOperador(Laudo l) =>
        l.Modo == ModoLaudo.Projeto && l.Status == StatusLaudo.AguardandoOperador && l.IdConferente == null;

    /// <summary>
    /// Laudo que ocupa a "fila" do usuário (limite por tipo). Rascunho e reprovado ocupam a fila de quem os criou.
    /// Já enviado e aguardando operador (PROJETO) sai da fila do projetista; só ocupa a fila do operador que o assumiu (conferente).
    /// </summary>
    public static bool OcupaFila(StatusLaudo s, int? idConferente, int idUsuario) => s switch
    {
        StatusLaudo.EmAndamento or StatusLaudo.Reprovado => true,
        StatusLaudo.AguardandoOperador => idConferente == idUsuario,
        _ => false
    };

    // ------------------------------------------------------------------ reserva de edição

    /// <summary>Há um autor editando o laudo agora (reserva ainda dentro do prazo).</summary>
    public static bool ReservaAtiva(Laudo l) =>
        l.IdEditorAtual.HasValue && l.EdicaoExpiraEm.HasValue && l.EdicaoExpiraEm.Value > DateTime.Now;

    public static bool ReservaMinha(Laudo l, int idUsuario) => ReservaAtiva(l) && l.IdEditorAtual == idUsuario;

    /// <summary>Outra pessoa está editando: quem não é ela não grava nada neste laudo.</summary>
    public static bool ReservaDeOutro(Laudo l, int idUsuario) => ReservaAtiva(l) && l.IdEditorAtual != idUsuario;

    public static string NomeDoEditor(Laudo l) => l.EditorAtual?.Nome ?? "outro usuário";

    /// <summary>Mensagem para quem tentou mexer num laudo reservado por outra pessoa; null quando não há bloqueio.</summary>
    public static string? AvisoReserva(Laudo l, int idUsuario) =>
        ReservaDeOutro(l, idUsuario)
            ? $"Este laudo está sendo editado por {NomeDoEditor(l)}. Tente novamente quando a edição terminar."
            : null;

    // ------------------------------------------------------------------ autoria

    /// <summary>Quem fez o laudo: o projetista (modo Projeto) ou o operador que o criou (modo Legado). Só ele exclui o laudo.</summary>
    public static bool EhCriador(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        (perfil == PerfilUsuario.Projetista && l.IdResponsavelProjeto == idUsuario)
        || (perfil == PerfilUsuario.Operacional && l.Modo == ModoLaudo.Legado && l.IdConferente == idUsuario);

    /// <summary>
    /// Participou do laudo com uma etapa própria: o projetista que o criou ou o operador que o preencheu (criou, no Legado,
    /// ou assumiu, no Projeto). Cada um só altera a sua parte.
    /// </summary>
    public static bool EhAutor(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        (perfil == PerfilUsuario.Projetista && l.IdResponsavelProjeto == idUsuario)
        || (perfil == PerfilUsuario.Operacional && l.IdConferente == idUsuario);

    /// <summary>
    /// O laudo já saiu da mesa deste autor e ele pode voltar a alterá-lo (com reserva) até a aprovação.
    /// Aprovado não se altera mais. Enquanto o laudo ainda está na mesa do autor (rascunho, ou operador preenchendo/refazendo)
    /// vale o fluxo normal, sem reserva.
    /// </summary>
    public static bool PodeRevisar(Laudo l, PerfilUsuario perfil, int idUsuario)
    {
        if (l.Status == StatusLaudo.Aprovado) return false;
        return perfil switch
        {
            // Projetista: depois do envio a estrutura continua sendo dele, inclusive nos reprovados.
            PerfilUsuario.Projetista => l.IdResponsavelProjeto == idUsuario && (l.Status != StatusLaudo.EmAndamento || JaFoiEnviado(l)),
            // Operador: depois que enviou para a aprovação do Programador (preenchendo/refazendo, vale o fluxo normal).
            PerfilUsuario.Operacional => l.IdConferente == idUsuario && l.Status == StatusLaudo.AguardandoAprovacao,
            _ => false
        };
    }

    /// <summary>O autor está com a reserva vigente: pode alterar a sua parte.</summary>
    public static bool EmRevisao(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        PodeRevisar(l, perfil, idUsuario) && ReservaMinha(l, idUsuario);

    /// <summary>O autor pode pedir a reserva agora: o laudo já seguiu adiante e ninguém está editando.</summary>
    public static bool PodeIniciarRevisao(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        PodeRevisar(l, perfil, idUsuario) && !ReservaAtiva(l);

    // ------------------------------------------------------------------ permissões

    /// <summary>No LEGADO o operador que criou o laudo é projetista + conferente enquanto o laudo está aberto.</summary>
    public static bool EhCriadorLegado(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        perfil == PerfilUsuario.Operacional && l.Modo == ModoLaudo.Legado && l.IdConferente == idUsuario && LaudoAberto(l);

    /// <summary>
    /// Altera medidas, checklist, cabeçalho e dados da corretiva.
    /// Projetista: no rascunho (EmAndamento e nunca enviado) ou, depois do envio, com a reserva de edição.
    /// Operador do LEGADO: enquanto o laudo está aberto ou, depois de enviado, com a reserva de edição.
    /// O operador de um PROJETO nunca altera a estrutura: ela é do projetista.
    /// </summary>
    public static bool PodeEditarEstrutura(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        !ReservaDeOutro(l, idUsuario)   // outra pessoa está editando: ninguém mais grava
        && ((perfil == PerfilUsuario.Projetista && l.IdResponsavelProjeto == idUsuario
            && l.Status == StatusLaudo.EmAndamento && !JaFoiEnviado(l))
        || EhCriadorLegado(l, perfil, idUsuario)
        || (EmRevisao(l, perfil, idUsuario) && EhCriador(l, perfil, idUsuario)));

    /// <summary>Preenche medições e resultados do checklist (o operador, também depois de enviar, com a reserva de edição).</summary>
    public static bool PodePreencher(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        !ReservaDeOutro(l, idUsuario)   // o projetista está editando o laudo enviado: o operador só consulta até ele terminar
        && ((perfil == PerfilUsuario.Operacional && l.Modo == ModoLaudo.Projeto && l.IdConferente == idUsuario && l.Status == StatusLaudo.AguardandoOperador)
            || EhCriadorLegado(l, perfil, idUsuario)
            || (EmRevisao(l, perfil, idUsuario) && perfil == PerfilUsuario.Operacional));

    /// <summary>Abre o laudo (mesmo que só para leitura).</summary>
    public static bool PodeVer(Laudo l, PerfilUsuario perfil, int idUsuario) => perfil switch
    {
        PerfilUsuario.Programador or PerfilUsuario.Gerente => true,
        PerfilUsuario.Projetista => l.IdResponsavelProjeto == idUsuario,
        PerfilUsuario.Operacional => l.IdConferente == idUsuario || l.IdResponsavelProjeto == idUsuario || NaFilaDoOperador(l),
        _ => false
    };

    /// <summary>Operador pode assumir um PROJETO que está na fila.</summary>
    public static bool PodeAssumir(Laudo l, PerfilUsuario perfil) =>
        perfil == PerfilUsuario.Operacional && NaFilaDoOperador(l);

    /// <summary>Quem decide (aprova/reprova) e registra custos.</summary>
    public static bool EhDecisor(PerfilUsuario perfil) => perfil == PerfilUsuario.Programador;

    public static bool PodeDecidir(Laudo l, PerfilUsuario perfil) =>
        EhDecisor(perfil) && l.Status == StatusLaudo.AguardandoAprovacao;

    public static bool PodeRegistrarCustos(Laudo l, PerfilUsuario perfil) =>
        EhDecisor(perfil) && (l.Status == StatusLaudo.AguardandoAprovacao || l.Status == StatusLaudo.Aprovado);

    /// <summary>Operador que assumiu um PROJETO reprovado: pode refazer as medições (a estrutura continua sendo do projetista).</summary>
    public static bool OperadorRefazMedicoes(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        l.Status == StatusLaudo.Reprovado && perfil == PerfilUsuario.Operacional
        && l.Modo == ModoLaudo.Projeto && l.IdConferente == idUsuario;

    /// <summary>
    /// Reprovado só é reaberto por quem tem o laudo nas mãos: o operador que assumiu o PROJETO (refaz as medições)
    /// ou o operador que criou o LEGADO. O projetista nunca reabre, para não disputar o laudo com o operador.
    /// </summary>
    public static bool PodeReabrir(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        l.Status == StatusLaudo.Reprovado && (OperadorRefazMedicoes(l, perfil, idUsuario) || EhCriadorLegado(l, perfil, idUsuario));

    /// <summary>Para onde o laudo vai ao ser reaberto: o operador devolve ao próprio passo (aguardando operador); os demais, à mesa de quem criou.</summary>
    public static StatusLaudo StatusAoReabrir(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        OperadorRefazMedicoes(l, perfil, idUsuario) ? StatusLaudo.AguardandoOperador : StatusLaudo.EmAndamento;

    /// <summary>O laudo já saiu da mesa de quem o criou alguma vez (DataEnvio nunca é apagada, nem ao reabrir um reprovado).</summary>
    public static bool JaFoiEnviado(Laudo l) => l.DataEnvio.HasValue;

    /// <summary>
    /// Direito de excluir, sem olhar a reserva. O Programador exclui qualquer laudo, em qualquer status.
    /// O criador (projetista, ou operador do modo Legado) exclui o seu, antes ou depois de enviar, até a aprovação;
    /// laudo aprovado só o Programador exclui.
    /// </summary>
    public static bool TemDireitoDeExcluir(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        perfil == PerfilUsuario.Programador
        || (EhCriador(l, perfil, idUsuario) && l.Status != StatusLaudo.Aprovado);

    /// <summary>Pode excluir agora: tem o direito e ninguém mais está editando o laudo.</summary>
    public static bool PodeExcluir(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        TemDireitoDeExcluir(l, perfil, idUsuario) && !ReservaDeOutro(l, idUsuario);

    /// <summary>Cada perfil só reaproveita o que pode criar, e só laudos já decididos (liberação nunca se repete).</summary>
    public static bool PodeReaproveitar(Laudo l, PerfilUsuario perfil) =>
    PodeCriar(perfil, l.Tipo)
    && l.Tipo != TipoLaudo.Liberacao
    && ModoDoPerfil(perfil) == l.Modo
    && (l.Status == StatusLaudo.Aprovado || l.Status == StatusLaudo.Reprovado);

    /// <summary>Quem edita a estrutura anexa tudo; o operador que preenche anexa só fotos; o Programador também anexa.</summary>
    public static bool PodeAnexar(Laudo l, PerfilUsuario perfil, int idUsuario, CategoriaAnexo categoria) =>
        PodeEditarEstrutura(l, perfil, idUsuario)
        || (PodePreencher(l, perfil, idUsuario) && categoria is CategoriaAnexo.FotoOcorrencia or CategoriaAnexo.FotoTrabalho)
        || perfil == PerfilUsuario.Programador;

    /// <summary>Download/visualização: participantes do laudo, Programador ou Gerente.</summary>
    public static bool PodeBaixarAnexo(Laudo l, PerfilUsuario perfil, int idUsuario) =>
        perfil is PerfilUsuario.Programador or PerfilUsuario.Gerente
        || l.IdResponsavelProjeto == idUsuario || l.IdConferente == idUsuario;

    // ------------------------------------------------------------------ revisão do autor

    /// <summary>Conteúdo mínimo que um laudo já enviado precisa continuar tendo depois de ser alterado pelo autor. Null = ok.</summary>
    public static string? ValidarAposRevisao(Laudo l)
    {
        if (l.Medidas.Count == 0 && l.Checklist.Count == 0)
            return "Defina ao menos uma medida ou um item de checklist.";
        if (l.Tipo == TipoLaudo.Corretiva && l.Status == StatusLaudo.AguardandoAprovacao
            && string.IsNullOrWhiteSpace(l.Corretiva?.DescricaoFalha))
            return "Descreva a falha encontrada.";
        return null;
    }

    /// <summary>Medida ou item de checklist ainda sem medição/resultado.</summary>
    public static bool TemItensSemPreenchimento(Laudo l) =>
        l.Medidas.Any(x => x.Resultado == ResultadoMedida.Aguardando)
        || l.Checklist.Any(x => x.Resultado == ResultadoChecklist.Aguardando);

    /// <summary>
    /// Para onde volta um laudo que estava com o Programador quando o autor o altera e sobram itens sem preencher
    /// (ex.: o projetista incluiu uma medida): quem preenche precisa completá-lo antes de ele ser aprovado.
    /// </summary>
    public static StatusLaudo StatusAoDevolverParaPreenchimento(Laudo l) =>
        l.Modo == ModoLaudo.Projeto ? StatusLaudo.AguardandoOperador : StatusLaudo.EmAndamento;

    // ------------------------------------------------------------------ medidas

    /// <summary>Lê tolerância bilateral ("50 ± 0,5") ou unilateral ("50 +0,5" / "50 -0,5").</summary>
    public static bool TentarInterpretarEspecificacao(string? texto, out decimal minimo, out decimal maximo)
    {
        minimo = maximo = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        texto = texto.Trim().Replace("+/-", "±");
        const NumberStyles estilo = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

        // Tolerância bilateral: 50 ± 0,5
        var partes = texto.Split('±', StringSplitOptions.TrimEntries);
        if (partes.Length == 2
            && decimal.TryParse(partes[0].Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var nominalBilateral)
            && decimal.TryParse(partes[1].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var toleranciaBilateral)
            && toleranciaBilateral >= 0)
        {
            minimo = nominalBilateral - toleranciaBilateral;
            maximo = nominalBilateral + toleranciaBilateral;
            return true;
        }

        // Tolerância unilateral: 50 +0,5 (somente positiva) ou 50 -0,5 (somente negativa).
        var unilateral = System.Text.RegularExpressions.Regex.Match(
            texto, @"^\s*(-?\d+(?:[,.]\d+)?)\s*([+-])\s*(\d+(?:[,.]\d+)?)\s*$");
        if (!unilateral.Success
            || !decimal.TryParse(unilateral.Groups[1].Value.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var nominal)
            || !decimal.TryParse(unilateral.Groups[3].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var tolerancia))
            return false;

        if (unilateral.Groups[2].Value == "+")
        {
            minimo = nominal;
            maximo = nominal + tolerancia;
        }
        else
        {
            minimo = nominal - tolerancia;
            maximo = nominal;
        }
        return true;
    }

    /// <summary>Lê a medição digitada (aceita "50,5" e "50.5"). Vazio = sem medição (true com valor nulo).</summary>
    public static bool TentarLerMedicao(string? texto, out decimal? valor)
    {
        valor = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        var t = texto.Trim();
        // "1.234,5" → 1234.5 | "50,5" → 50.5 | "50.5" → 50.5
        t = t.Contains(',') ? t.Replace(".", "").Replace(',', '.') : t;
        if (!decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v)) return false;
        valor = v;
        return true;
    }

    /// <summary>Aprovação/reprovação sempre calculada no servidor.</summary>
    public static ResultadoMedida CalcularResultado(decimal? medicao, decimal? min, decimal? max)
    {
        if (!medicao.HasValue || !min.HasValue || !max.HasValue) return ResultadoMedida.Aguardando;
        return medicao.Value >= min.Value && medicao.Value <= max.Value ? ResultadoMedida.Aprovado : ResultadoMedida.Reprovado;
    }

    public static string Formatar(decimal? valor) => valor.HasValue ? valor.Value.ToString("0.####", PtBr) : string.Empty;

    // ------------------------------------------------------------------ envio

    /// <summary>
    /// Confere se o laudo pode ser enviado agora. Retorna null quando está tudo certo, ou a mensagem para o usuário.
    /// Projeto (1º envio): o projetista entrega só a estrutura. Legado / envio do operador: tudo medido e conferido.
    /// </summary>
    public static string? ValidarEnvio(Laudo l)
    {
        if (l.Status != StatusLaudo.EmAndamento && l.Status != StatusLaudo.AguardandoOperador)
            return l.Status == StatusLaudo.Reprovado
                ? "Reabra o laudo para correção antes de reenviar."
                : "Este laudo não pode ser enviado no status atual.";

        if (l.Medidas.Count == 0 && l.Checklist.Count == 0)
            return "Defina ao menos uma medida ou um item de checklist antes de enviar.";

        var envioDoProjetista = EnvioDoProjetista(l);
        // No primeiro envio de Corretiva PROJETO, o Projetista entrega apenas
        // a estrutura técnica; a descrição da ocorrência é responsabilidade do Operador.
        // Exigir DescricaoFalha aqui impedia o envio para AguardandoOperador.
        if (!envioDoProjetista && l.Tipo == TipoLaudo.Corretiva
            && string.IsNullOrWhiteSpace(l.Corretiva?.DescricaoFalha))
            return "Descreva a falha encontrada antes de enviar.";

        if (envioDoProjetista) return null;

        if (l.Medidas.Any(x => x.Resultado == ResultadoMedida.Aguardando))
            return "Preencha todas as medições antes de enviar.";
        if (l.Checklist.Any(x => x.Resultado == ResultadoChecklist.Aguardando))
            return "Preencha todos os itens do checklist antes de enviar (OK, NÃO OK ou N/A).";
        return null;
    }

    /// <summary>Primeiro envio do PROJETO: vai para a fila dos operadores.</summary>
    public static bool EnvioDoProjetista(Laudo l) => l.Modo == ModoLaudo.Projeto && l.Status == StatusLaudo.EmAndamento;
}
