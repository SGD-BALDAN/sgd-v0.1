namespace SgdBaldan.ViewModels;

/// <summary>Uma opção marcável dentro de um grupo do painel de filtros.</summary>
public class FiltroOpcao
{
    public string Valor { get; set; } = string.Empty;
    public string Rotulo { get; set; } = string.Empty;
    public bool Marcado { get; set; }
    /// <summary>Cor (#rrggbb) mostrada ao lado do rótulo, p.ex. a cor da categoria.</summary>
    public string? Cor { get; set; }
}

/// <summary>Grupo de opções: várias podem ser marcadas (caixas) ou só uma (Unico = botões de rádio).</summary>
public class FiltroGrupo
{
    public string Nome { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public bool Unico { get; set; }
    public List<FiltroOpcao> Opcoes { get; set; } = new();
}

/// <summary>Intervalo de datas (De / Até).</summary>
public class FiltroPeriodo
{
    public string Titulo { get; set; } = string.Empty;
    public string NomeDe { get; set; } = "de";
    public string NomeAte { get; set; } = "ate";
    /// <summary>Valores no formato yyyy-MM-dd.</summary>
    public string? De { get; set; }
    public string? Ate { get; set; }
}

/// <summary>
/// Barra de busca + botão "Filtros" (painel com todas as opções) usada em todas as telas com pesquisa.
/// Servidor = false: filtra no navegador, sem recarregar. Servidor = true: formulário GET (Histórico).
/// </summary>
public class FiltrosViewModel
{
    public bool Servidor { get; set; }
    public string? Action { get; set; }
    public string NomeBusca { get; set; } = "q";
    public string? Busca { get; set; }
    public string Placeholder { get; set; } = "Buscar…";
    public List<FiltroGrupo> Grupos { get; set; } = new();
    public List<FiltroPeriodo> Periodos { get; set; } = new();
}
