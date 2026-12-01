using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SgdBaldan.Data;
using SgdBaldan.Infrastructure;
using SgdBaldan.Models;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Services;

public interface ICatalogoService
{
    Task<List<ProdutoViewModel>> ListarProdutosAsync(bool apenasAtivos = false);
    Task<List<CategoriaViewModel>> ListarCategoriasAsync(bool apenasAtivas = false);
    Task<Resultado> CriarProdutoAsync(string? nome);
    Task<Resultado> AlterarProdutoAsync(int id, bool ativo);
    Task<Resultado> RenomearProdutoAsync(int id, string? nome);
    Task<Resultado> CriarCategoriaAsync(string? nome, string? cor);
    Task<Resultado> AlterarCategoriaAsync(int id, bool ativa);
    Task<Resultado> EditarCategoriaAsync(int id, string? nome, string? cor);
    /// <summary>Primeira cor sugerida que ainda não é usada por nenhuma categoria.</summary>
    Task<string> SugerirCorAsync();

    // Descrições de medida (Altura, Largura...) e métodos/instrumentos (Paquímetro, Trena...).
    Task<List<OpcaoCatalogoViewModel>> ListarDescricoesAsync();
    Task<Resultado> CriarDescricaoAsync(string? nome);
    Task<Resultado> RenomearDescricaoAsync(int id, string? nome);
    Task<Resultado> AlterarDescricaoAsync(int id, bool ativo);
    Task<Resultado> ExcluirDescricaoAsync(int id);

    Task<List<OpcaoCatalogoViewModel>> ListarMetodosAsync();
    Task<Resultado> CriarMetodoAsync(string? nome);
    Task<Resultado> RenomearMetodoAsync(int id, string? nome);
    Task<Resultado> AlterarMetodoAsync(int id, bool ativo);
    Task<Resultado> ExcluirMetodoAsync(int id);

    /// <summary>Só as opções ativas, na ordem alfabética, para os selects do laudo.</summary>
    Task<OpcoesMedidaViewModel> ObterOpcoesMedidaAsync();
}

/// <summary>Produtos e categorias. Quem pode alterar (somente o Programador) é garantido no controller.</summary>
public class CatalogoService : ICatalogoService
{
    private static readonly string[] Sugestoes =
        { "#e40d2c", "#59808a", "#fcc208", "#785994", "#ed7d52", "#334f5c", "#c26669", "#c2a3cf" };

    private readonly SgdDbContext _db;

    public CatalogoService(SgdDbContext db) => _db = db;

    private static string Normalizar(string? texto) => Regex.Replace((texto ?? string.Empty).Trim(), @"\s+", " ");

    public async Task<List<ProdutoViewModel>> ListarProdutosAsync(bool apenasAtivos = false)
    {
        var consulta = _db.Produtos.AsNoTracking().AsQueryable();
        if (apenasAtivos) consulta = consulta.Where(p => p.Ativo);
        var lista = await consulta.OrderBy(p => p.Nome).ToListAsync();
        var usos = (await _db.Dispositivos.AsNoTracking().GroupBy(d => d.IdProduto)
            .Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Id, x => x.N);
        return lista.Select(p => new ProdutoViewModel { IdProduto = p.IdProduto, Nome = p.Nome, Ativo = p.Ativo, EmUso = usos.GetValueOrDefault(p.IdProduto) }).ToList();
    }

    public async Task<List<CategoriaViewModel>> ListarCategoriasAsync(bool apenasAtivas = false)
    {
        var consulta = _db.Categorias.AsNoTracking().AsQueryable();
        if (apenasAtivas) consulta = consulta.Where(c => c.Ativo);
        var lista = await consulta.OrderBy(c => c.Nome).ToListAsync();
        var usos = (await _db.Dispositivos.AsNoTracking().GroupBy(d => d.IdCategoria)
            .Select(g => new { Id = g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Id, x => x.N);
        return lista.Select(c => new CategoriaViewModel { IdCategoria = c.IdCategoria, Nome = c.Nome, Cor = c.Cor, Ativo = c.Ativo, EmUso = usos.GetValueOrDefault(c.IdCategoria) }).ToList();
    }

    public async Task<Resultado> CriarProdutoAsync(string? nome)
    {
        nome = Normalizar(nome);
        if (nome.Length == 0) return Resultado.Falha("Informe o nome do produto.");
        if (nome.Length > 40) return Resultado.Falha("O nome do produto deve ter no máximo 40 caracteres.");
        if (await _db.Produtos.AnyAsync(p => p.Nome == nome)) return Resultado.Falha("Já existe um produto com esse nome.");

        _db.Produtos.Add(new Produto { Nome = nome });
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Resultado.Falha("Já existe um produto com esse nome."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> AlterarProdutoAsync(int id, bool ativo)
    {
        var produto = await _db.Produtos.FindAsync(id);
        if (produto == null) return Resultado.Falha("Produto não encontrado.");
        produto.Ativo = ativo;
        await _db.SaveChangesAsync();
        return Resultado.Ok();
    }

    public async Task<Resultado> CriarCategoriaAsync(string? nome, string? cor)
    {
        nome = Normalizar(nome);
        cor = (cor ?? string.Empty).Trim().ToLowerInvariant();
        if (nome.Length == 0) return Resultado.Falha("Informe o nome da categoria.");
        if (nome.Length > 30) return Resultado.Falha("O nome da categoria deve ter no máximo 30 caracteres.");
        if (!CoresHelper.EhHexValido(cor)) return Resultado.Falha("Escolha uma cor válida.");
        if (await _db.Categorias.AnyAsync(c => c.Nome == nome)) return Resultado.Falha("Já existe uma categoria com esse nome.");
        if (await _db.Categorias.AnyAsync(c => c.Cor == cor)) return Resultado.Falha("Essa cor já é usada por outra categoria. Escolha uma cor diferente.");

        _db.Categorias.Add(new Categoria { Nome = nome, Cor = cor });
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Resultado.Falha("Já existe uma categoria com esse nome ou cor."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> AlterarCategoriaAsync(int id, bool ativa)
    {
        var categoria = await _db.Categorias.FindAsync(id);
        if (categoria == null) return Resultado.Falha("Categoria não encontrada.");
        categoria.Ativo = ativa;
        await _db.SaveChangesAsync();
        return Resultado.Ok();
    }

    public async Task<string> SugerirCorAsync()
    {
        var usadas = await _db.Categorias.AsNoTracking().Select(c => c.Cor).ToListAsync();
        var usadasMin = usadas.Select(c => c.ToLowerInvariant()).ToHashSet();
        return Sugestoes.FirstOrDefault(c => !usadasMin.Contains(c)) ?? "#ffffff";
    }
    public async Task<Resultado> RenomearProdutoAsync(int id, string? nome)
    {
        nome = Normalizar(nome);
        if (nome.Length == 0) return Resultado.Falha("Informe o nome do produto.");
        if (nome.Length > 40) return Resultado.Falha("O nome do produto deve ter no máximo 40 caracteres.");

        var produto = await _db.Produtos.FindAsync(id);
        if (produto == null) return Resultado.Falha("Produto não encontrado.");
        if (await _db.Produtos.AnyAsync(p => p.Nome == nome && p.IdProduto != id))
            return Resultado.Falha("Já existe um produto com esse nome.");

        produto.Nome = nome;
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Resultado.Falha("Já existe um produto com esse nome."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> EditarCategoriaAsync(int id, string? nome, string? cor)
    {
        nome = Normalizar(nome);
        cor = (cor ?? string.Empty).Trim().ToLowerInvariant();
        if (nome.Length == 0) return Resultado.Falha("Informe o nome da categoria.");
        if (nome.Length > 30) return Resultado.Falha("O nome da categoria deve ter no máximo 30 caracteres.");
        if (!CoresHelper.EhHexValido(cor)) return Resultado.Falha("Escolha uma cor válida.");

        var categoria = await _db.Categorias.FindAsync(id);
        if (categoria == null) return Resultado.Falha("Categoria não encontrada.");
        if (await _db.Categorias.AnyAsync(c => c.Nome == nome && c.IdCategoria != id))
            return Resultado.Falha("Já existe uma categoria com esse nome.");
        if (await _db.Categorias.AnyAsync(c => c.Cor == cor && c.IdCategoria != id))
            return Resultado.Falha("Essa cor já é usada por outra categoria. Escolha uma cor diferente.");

        categoria.Nome = nome;
        categoria.Cor = cor;
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Resultado.Falha("Já existe uma categoria com esse nome ou cor."); }
        return Resultado.Ok();
    }

    // ------------------------------------------------------------------ descrições de medida e métodos/instrumentos
    // As medidas dos laudos guardam o NOME da opção. Por isso renomear atualiza também as medidas já gravadas, e só
    // é possível excluir uma opção que nenhuma medida usa (as demais são desativadas e somem apenas dos laudos novos).

    private const int LimiteNomeOpcao = 30;

    private static string? ValidarNomeOpcao(string nome, string rotulo)
    {
        if (nome.Length == 0) return $"Informe o nome d{rotulo}.";
        if (nome.Length > LimiteNomeOpcao) return $"O nome d{rotulo} deve ter no máximo {LimiteNomeOpcao} caracteres.";
        return null;
    }

    public async Task<List<OpcaoCatalogoViewModel>> ListarDescricoesAsync()
    {
        var lista = await _db.DescricoesMedida.AsNoTracking().OrderBy(x => x.Nome).ToListAsync();
        var usos = await _db.Medidas.AsNoTracking().Where(m => m.Descricao != null)
            .GroupBy(m => m.Descricao!).Select(g => new { Nome = g.Key, N = g.Count() }).ToListAsync();
        var mapa = usos.ToDictionary(x => x.Nome, x => x.N, StringComparer.OrdinalIgnoreCase);
        return lista.Select(x => new OpcaoCatalogoViewModel { Id = x.IdDescricao, Nome = x.Nome, Ativo = x.Ativo, EmUso = mapa.GetValueOrDefault(x.Nome) }).ToList();
    }

    public async Task<List<OpcaoCatalogoViewModel>> ListarMetodosAsync()
    {
        var lista = await _db.MetodosInstrumento.AsNoTracking().OrderBy(x => x.Nome).ToListAsync();
        var usos = await _db.Medidas.AsNoTracking().Where(m => m.MetodoInstrumento != null)
            .GroupBy(m => m.MetodoInstrumento!).Select(g => new { Nome = g.Key, N = g.Count() }).ToListAsync();
        var mapa = usos.ToDictionary(x => x.Nome, x => x.N, StringComparer.OrdinalIgnoreCase);
        return lista.Select(x => new OpcaoCatalogoViewModel { Id = x.IdMetodo, Nome = x.Nome, Ativo = x.Ativo, EmUso = mapa.GetValueOrDefault(x.Nome) }).ToList();
    }

    public async Task<OpcoesMedidaViewModel> ObterOpcoesMedidaAsync() => new()
    {
        Descricoes = await _db.DescricoesMedida.AsNoTracking().Where(x => x.Ativo).OrderBy(x => x.Nome).Select(x => x.Nome).ToListAsync(),
        Metodos = await _db.MetodosInstrumento.AsNoTracking().Where(x => x.Ativo).OrderBy(x => x.Nome).Select(x => x.Nome).ToListAsync()
    };

    public async Task<Resultado> CriarDescricaoAsync(string? nome)
    {
        nome = Normalizar(nome);
        var erro = ValidarNomeOpcao(nome, "a descrição");
        if (erro != null) return Resultado.Falha(erro);
        if (await _db.DescricoesMedida.AnyAsync(x => x.Nome == nome)) return Resultado.Falha("Já existe uma descrição com esse nome.");

        _db.DescricoesMedida.Add(new DescricaoMedidaOpcao { Nome = nome });
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Resultado.Falha("Já existe uma descrição com esse nome."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> CriarMetodoAsync(string? nome)
    {
        nome = Normalizar(nome);
        var erro = ValidarNomeOpcao(nome, "o método/instrumento");
        if (erro != null) return Resultado.Falha(erro);
        if (await _db.MetodosInstrumento.AnyAsync(x => x.Nome == nome)) return Resultado.Falha("Já existe um método/instrumento com esse nome.");

        _db.MetodosInstrumento.Add(new MetodoInstrumentoOpcao { Nome = nome });
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Resultado.Falha("Já existe um método/instrumento com esse nome."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> AlterarDescricaoAsync(int id, bool ativo)
    {
        var item = await _db.DescricoesMedida.FindAsync(id);
        if (item == null) return Resultado.Falha("Descrição não encontrada.");
        item.Ativo = ativo;
        await _db.SaveChangesAsync();
        return Resultado.Ok();
    }

    public async Task<Resultado> AlterarMetodoAsync(int id, bool ativo)
    {
        var item = await _db.MetodosInstrumento.FindAsync(id);
        if (item == null) return Resultado.Falha("Método/instrumento não encontrado.");
        item.Ativo = ativo;
        await _db.SaveChangesAsync();
        return Resultado.Ok();
    }

    public async Task<Resultado> RenomearDescricaoAsync(int id, string? nome)
    {
        nome = Normalizar(nome);
        var erro = ValidarNomeOpcao(nome, "a descrição");
        if (erro != null) return Resultado.Falha(erro);

        var item = await _db.DescricoesMedida.FindAsync(id);
        if (item == null) return Resultado.Falha("Descrição não encontrada.");
        if (await _db.DescricoesMedida.AnyAsync(x => x.Nome == nome && x.IdDescricao != id))
            return Resultado.Falha("Já existe uma descrição com esse nome.");

        var antigo = item.Nome;
        if (antigo == nome) return Resultado.Ok();
        try
        {
            await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transacao = await _db.Database.BeginTransactionAsync();
                item.Nome = nome;
                await _db.SaveChangesAsync();
                await _db.Medidas.Where(m => m.Descricao == antigo).ExecuteUpdateAsync(s => s.SetProperty(m => m.Descricao, nome));
                await transacao.CommitAsync();
            });
        }
        catch (DbUpdateException) { _db.ChangeTracker.Clear(); return Resultado.Falha("Já existe uma descrição com esse nome."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> RenomearMetodoAsync(int id, string? nome)
    {
        nome = Normalizar(nome);
        var erro = ValidarNomeOpcao(nome, "o método/instrumento");
        if (erro != null) return Resultado.Falha(erro);

        var item = await _db.MetodosInstrumento.FindAsync(id);
        if (item == null) return Resultado.Falha("Método/instrumento não encontrado.");
        if (await _db.MetodosInstrumento.AnyAsync(x => x.Nome == nome && x.IdMetodo != id))
            return Resultado.Falha("Já existe um método/instrumento com esse nome.");

        var antigo = item.Nome;
        if (antigo == nome) return Resultado.Ok();
        try
        {
            await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transacao = await _db.Database.BeginTransactionAsync();
                item.Nome = nome;
                await _db.SaveChangesAsync();
                await _db.Medidas.Where(m => m.MetodoInstrumento == antigo).ExecuteUpdateAsync(s => s.SetProperty(m => m.MetodoInstrumento, nome));
                await transacao.CommitAsync();
            });
        }
        catch (DbUpdateException) { _db.ChangeTracker.Clear(); return Resultado.Falha("Já existe um método/instrumento com esse nome."); }
        return Resultado.Ok();
    }

    public async Task<Resultado> ExcluirDescricaoAsync(int id)
    {
        var item = await _db.DescricoesMedida.FindAsync(id);
        if (item == null) return Resultado.Falha("Descrição não encontrada.");
        var nome = item.Nome;
        if (await _db.Medidas.AnyAsync(m => m.Descricao == nome))
            return Resultado.Falha($"“{nome}” já é usada em medidas de laudos e não pode ser excluída. Desative para ocultá-la dos laudos novos.");
        _db.DescricoesMedida.Remove(item);
        await _db.SaveChangesAsync();
        return Resultado.Ok();
    }

    public async Task<Resultado> ExcluirMetodoAsync(int id)
    {
        var item = await _db.MetodosInstrumento.FindAsync(id);
        if (item == null) return Resultado.Falha("Método/instrumento não encontrado.");
        var nome = item.Nome;
        if (await _db.Medidas.AnyAsync(m => m.MetodoInstrumento == nome))
            return Resultado.Falha($"“{nome}” já é usado em medidas de laudos e não pode ser excluído. Desative para ocultá-lo dos laudos novos.");
        _db.MetodosInstrumento.Remove(item);
        await _db.SaveChangesAsync();
        return Resultado.Ok();
    }
}
