namespace SgdBaldan.Models;

/// <summary>Opção do campo "Descrição" das medidas (Altura, Largura...). Cadastrada no Catálogo pelo Programador.</summary>
public class DescricaoMedidaOpcao
{
    public int IdDescricao { get; set; }
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
}

/// <summary>Opção do campo "Método / instrumento" das medidas (Paquímetro, Trena...). Cadastrada no Catálogo.</summary>
public class MetodoInstrumentoOpcao
{
    public int IdMetodo { get; set; }
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; } = true;
}
