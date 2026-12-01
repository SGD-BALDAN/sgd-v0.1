using SgdBaldan.Infrastructure;

namespace SgdBaldan.ViewModels;

public class ProdutoViewModel
{
    public int IdProduto { get; set; }
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; }
    /// <summary>Quantos dispositivos usam este produto.</summary>
    public int EmUso { get; set; }
}

public class CategoriaViewModel
{
    public int IdCategoria { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Cor { get; set; } = "#4a4a4a";
    public bool Ativo { get; set; }
    /// <summary>Quantos dispositivos usam esta categoria.</summary>
    public int EmUso { get; set; }
    public string TextoSobre => CoresHelper.TextoSobre(Cor);
}

/// <summary>Descrição de medida ou método/instrumento: cadastro simples (nome + ativo).</summary>
public class OpcaoCatalogoViewModel
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public bool Ativo { get; set; }
    /// <summary>Quantas medidas de laudos usam esta opção.</summary>
    public int EmUso { get; set; }
}

/// <summary>Opções ativas para os selects do formulário de laudo.</summary>
public class OpcoesMedidaViewModel
{
    public List<string> Descricoes { get; set; } = new();
    public List<string> Metodos { get; set; } = new();
}

/// <summary>Seção de lista simples do Catálogo (descrições de medida e métodos/instrumentos).</summary>
public class CatalogoSecaoViewModel
{
    public string Id { get; set; } = string.Empty;          // âncora/aba: descricoesCard, metodosCard
    public string Titulo { get; set; } = string.Empty;
    public string Descricao { get; set; } = string.Empty;
    public string Icone { get; set; } = "grid";
    public string Rotulo { get; set; } = string.Empty;       // "descrição", "método / instrumento"
    public string Exemplo { get; set; } = string.Empty;
    public string ControllerRota { get; set; } = "Catalogo";
    public string AcaoCriar { get; set; } = string.Empty;
    public string AcaoEditar { get; set; } = string.Empty;
    public string AcaoAlterar { get; set; } = string.Empty;
    public string AcaoExcluir { get; set; } = string.Empty;
    public List<OpcaoCatalogoViewModel> Itens { get; set; } = new();
}

/// <summary>Tela /catalogo (somente Programador).</summary>
public class CatalogoViewModel
{
    public List<ProdutoViewModel> Produtos { get; set; } = new();
    public List<CategoriaViewModel> Categorias { get; set; } = new();
    public List<OpcaoCatalogoViewModel> Descricoes { get; set; } = new();
    public List<OpcaoCatalogoViewModel> Metodos { get; set; } = new();
    public string CorSugerida { get; set; } = "#e40d2c";
}
