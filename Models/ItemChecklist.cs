using SgdBaldan.Models.Enums;

namespace SgdBaldan.Models;

public class ItemChecklist
{
    public int IdChecklist { get; set; }
    public int IdLaudo { get; set; }
    public Laudo Laudo { get; set; } = null!;
    public int Numero { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public ResultadoChecklist Resultado { get; set; } = ResultadoChecklist.Ok;
    // Tipos de laudo para os quais este item ser� replicado.
    public bool ReplicarParaLiberacao { get; set; }

    public bool ReplicarParaPreventiva { get; set; }

    public bool ReplicarParaCorretiva { get; set; }
}
