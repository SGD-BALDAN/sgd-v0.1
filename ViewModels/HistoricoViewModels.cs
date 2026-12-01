using SgdBaldan.Models.Enums;

namespace SgdBaldan.ViewModels;

public class HistoricoIndexViewModel
{
    public string? Busca { get; set; }
    public List<TipoLaudo> Tipos { get; set; } = new();
    public List<StatusLaudo> Statuses { get; set; } = new();
    public List<PerfilUsuario> Perfis { get; set; } = new();
    /// <summary>true = vê as ações de todos os usuários; false = só as dos laudos em que participa.</summary>
    public bool VeTodos { get; set; }
    public string? De { get; set; }
    public string? Ate { get; set; }
    public int TotalExibido { get; set; }
    public List<HistoricoItemViewModel> Registros { get; set; } = new();
}

public class HistoricoItemViewModel
{
    public int IdHistorico { get; set; }
    public int IdLaudo { get; set; }
    public string OrdemServico { get; set; } = "";
    public string CodigoDispositivo { get; set; } = "";
    public TipoLaudo Tipo { get; set; }
    public StatusLaudo Status { get; set; }
    public DateTime DataHora { get; set; }
    public string Usuario { get; set; } = "";
    public PerfilUsuario PerfilUsuario { get; set; }
    public string? Motivo { get; set; }
}
