using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SgdBaldan.Infrastructure;
using SgdBaldan.Services;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Controllers;

/// <summary>Produtos e categorias: somente o Programador visualiza e altera (exige o login do Marco 3).</summary>
[Authorize(Roles = Papeis.Programador)]
[Route("catalogo")]
public class CatalogoController : Controller
{
    private readonly ICatalogoService _catalogo;

    public CatalogoController(ICatalogoService catalogo) => _catalogo = catalogo;

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new CatalogoViewModel
    {
        Produtos = await _catalogo.ListarProdutosAsync(),
        Categorias = await _catalogo.ListarCategoriasAsync(),
        Descricoes = await _catalogo.ListarDescricoesAsync(),
        Metodos = await _catalogo.ListarMetodosAsync(),
        CorSugerida = await _catalogo.SugerirCorAsync()
    });

    [HttpPost("produtos")]
    public async Task<IActionResult> CriarProduto(string? nome) =>
        Voltar(await _catalogo.CriarProdutoAsync(nome), "Produto adicionado.", "produtosCard");

    [HttpPost("produtos/alterar")]
    public async Task<IActionResult> AlterarProduto(int id, bool ativo) =>
        Voltar(await _catalogo.AlterarProdutoAsync(id, ativo), ativo ? "Produto reativado." : "Produto desativado.", "produtosCard");

    [HttpPost("categorias")]
    public async Task<IActionResult> CriarCategoria(string? nome, string? cor) =>
        Voltar(await _catalogo.CriarCategoriaAsync(nome, cor), "Categoria adicionada.", "tiposCard");

    [HttpPost("categorias/alterar")]
    public async Task<IActionResult> AlterarCategoria(int id, bool ativa) =>
        Voltar(await _catalogo.AlterarCategoriaAsync(id, ativa), ativa ? "Categoria reativada." : "Categoria desativada.", "tiposCard");
    [HttpPost("produtos/renomear")]
    public async Task<IActionResult> RenomearProduto(int id, string? nome) =>
    Voltar(await _catalogo.RenomearProdutoAsync(id, nome), "Produto atualizado.", "produtosCard");

    [HttpPost("categorias/editar")]
    public async Task<IActionResult> EditarCategoria(int id, string? nome, string? cor) =>
        Voltar(await _catalogo.EditarCategoriaAsync(id, nome, cor), "Categoria atualizada.", "tiposCard");

    // ------------------------------------------------------------------ descrições de medida
    [HttpPost("descricoes")]
    public async Task<IActionResult> CriarDescricao(string? nome) =>
        Voltar(await _catalogo.CriarDescricaoAsync(nome), "Descrição adicionada.", "descricoesCard");

    [HttpPost("descricoes/editar")]
    public async Task<IActionResult> EditarDescricao(int id, string? nome) =>
        Voltar(await _catalogo.RenomearDescricaoAsync(id, nome), "Descrição atualizada.", "descricoesCard");

    [HttpPost("descricoes/alterar")]
    public async Task<IActionResult> AlterarDescricao(int id, bool ativo) =>
        Voltar(await _catalogo.AlterarDescricaoAsync(id, ativo), ativo ? "Descrição reativada." : "Descrição desativada.", "descricoesCard");

    [HttpPost("descricoes/excluir")]
    public async Task<IActionResult> ExcluirDescricao(int id) =>
        Voltar(await _catalogo.ExcluirDescricaoAsync(id), "Descrição excluída.", "descricoesCard");

    // ------------------------------------------------------------------ métodos / instrumentos
    [HttpPost("metodos")]
    public async Task<IActionResult> CriarMetodo(string? nome) =>
        Voltar(await _catalogo.CriarMetodoAsync(nome), "Método/instrumento adicionado.", "metodosCard");

    [HttpPost("metodos/editar")]
    public async Task<IActionResult> EditarMetodo(int id, string? nome) =>
        Voltar(await _catalogo.RenomearMetodoAsync(id, nome), "Método/instrumento atualizado.", "metodosCard");

    [HttpPost("metodos/alterar")]
    public async Task<IActionResult> AlterarMetodo(int id, bool ativo) =>
        Voltar(await _catalogo.AlterarMetodoAsync(id, ativo), ativo ? "Método/instrumento reativado." : "Método/instrumento desativado.", "metodosCard");

    [HttpPost("metodos/excluir")]
    public async Task<IActionResult> ExcluirMetodo(int id) =>
        Voltar(await _catalogo.ExcluirMetodoAsync(id), "Método/instrumento excluído.", "metodosCard");

    private IActionResult Voltar(Resultado resultado, string sucesso, string ancora)
    {
        if (resultado.Sucesso) TempData["Sucesso"] = sucesso;
        else TempData["Erro"] = resultado.Erro;
        return Redirect(Url.Action(nameof(Index)) + "#" + ancora);
    }
}
