using SgdBaldan.Models.Enums;

namespace SgdBaldan.Models;

public class MedidaEspecificacao
{
    public int IdMedida { get; set; }
    public int IdLaudo { get; set; }
    public Laudo Laudo { get; set; } = null!;
    public int Numero { get; set; }
    /// <summary>Nome da opção do Catálogo (ex.: "Altura").</summary>
    public string? Descricao { get; set; }
    /// <summary>Ex.: "50 ± 0,5".</summary>
    public string? Especificacao { get; set; }
    public decimal? LimiteMin { get; set; }
    public decimal? LimiteMax { get; set; }
    /// <summary>Nome da opção do Catálogo (ex.: "Trena").</summary>
    public string? MetodoInstrumento { get; set; }
    public decimal? Medicao { get; set; }
    public ResultadoMedida Resultado { get; set; } = ResultadoMedida.Aguardando;
    // Tipos de laudo para os quais esta medida será replicada.
    public bool ReplicarParaLiberacao { get; set; }

    public bool ReplicarParaPreventiva { get; set; }

    public bool ReplicarParaCorretiva { get; set; }
}
