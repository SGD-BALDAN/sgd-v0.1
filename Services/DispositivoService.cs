using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SgdBaldan.Infrastructure;
using SgdBaldan.Data;
using SgdBaldan.Models;
using SgdBaldan.Models.Enums;
using SgdBaldan.ViewModels;

namespace SgdBaldan.Services;

public interface IDispositivoService
{
    string NormalizarCodigo(string? codigo);
    Task<DispositivosIndexViewModel> ListarAsync();
    Task<DispositivoDetalheViewModel?> ObterDetalheAsync(string codigo);
    Task<Dispositivo?> ObterPorCodigoAsync(string codigo);

    /// <summary>
    /// Devolve o dispositivo do código ou, se não existir, cria um Pendente (produto e categoria obrigatórios).
    /// NÃO salva: quem chama salva junto com o laudo, para não sobrar dispositivo sem laudo.
    /// </summary>
    Task<Resultado<Dispositivo>> ObterOuCriarPendenteAsync(string? codigo, int? idProduto, int? idCategoria);

    Task AtivarAsync(int idDispositivo);

    /// <summary>Remove o dispositivo se ele ainda está Pendente e ficou sem nenhum laudo.</summary>
    Task RemoverSePendenteSemLaudosAsync(int idDispositivo);

    /// <summary>
    /// Depois de excluir um laudo: o dispositivo só é Ativo por ter um laudo aprovado. Se não restou nenhum, volta a Pendente
    /// (aguardando o 1º laudo aprovado) e, se ficou sem laudo algum, é removido.
    /// </summary>
    Task ReavaliarAposExclusaoAsync(int idDispositivo);
}

public class DispositivoService : IDispositivoService
{
    private static readonly Regex CodigoValido = new(@"^[A-Z0-9][A-Z0-9._/-]{0,49}$", RegexOptions.Compiled);

    private readonly SgdDbContext _db;

    public DispositivoService(SgdDbContext db) => _db = db;

    public string NormalizarCodigo(string? codigo) =>
        Regex.Replace(codigo ?? string.Empty, @"\s+", string.Empty).ToUpperInvariant();

    public async Task<Dispositivo?> ObterPorCodigoAsync(string codigo)
    {
        codigo = NormalizarCodigo(codigo);
        return await _db.Dispositivos.Include(d => d.Produto).Include(d => d.Categoria)
            .FirstOrDefaultAsync(d => d.Codigo == codigo);
    }

    private sealed class LaudoLinha
    {
        public int IdLaudo { get; set; }
        public int IdDispositivo { get; set; }
        public TipoLaudo Tipo { get; set; }
        public StatusLaudo Status { get; set; }
        public DateTime DataInicio { get; set; }
        public DateTime DataAtualizacao { get; set; }
    }

    public async Task<DispositivosIndexViewModel> ListarAsync()
    {
        var dispositivos = await _db.Dispositivos.AsNoTracking()
            .Include(d => d.Produto).Include(d => d.Categoria)
            .OrderBy(d => d.Codigo).ToListAsync();
        var laudos = await _db.Laudos.AsNoTracking()
            .Select(l => new LaudoLinha
            {
                IdLaudo = l.IdLaudo, IdDispositivo = l.IdDispositivo, Tipo = l.Tipo,
                Status = l.Status, DataInicio = l.DataInicio, DataAtualizacao = l.DataAtualizacao
            })
            .ToListAsync();
        var aprovacoes = await _db.LaudoHistorico.AsNoTracking()
            .Where(h => h.Status == StatusLaudo.Aprovado)
            .Select(h => new { h.IdLaudo, h.DataHora })
            .ToListAsync();
        var ultimaAprovacao = aprovacoes.GroupBy(a => a.IdLaudo).ToDictionary(g => g.Key, g => g.Max(x => x.DataHora));
        var laudosPorDispositivo = laudos.GroupBy(l => l.IdDispositivo).ToDictionary(g => g.Key, g => g.ToList());

        // Data fim = dia em que o laudo foi aprovado; enquanto não aprovado não há data fim.
        LaudoResumoViewModel Resumo(TipoLaudo? tipo, LaudoLinha? l)
        {
            DateTime? fim = null;
            if (l != null && l.Status == StatusLaudo.Aprovado && ultimaAprovacao.TryGetValue(l.IdLaudo, out var aprovadoEm))
                fim = aprovadoEm;
            return new LaudoResumoViewModel
            {
                Tipo = tipo, IdLaudo = l?.IdLaudo, Status = l?.Status, DataInicio = l?.DataInicio, DataFim = fim
            };
        }

        var itens = new List<DispositivoListaItemViewModel>();
        foreach (var d in dispositivos)
        {
            var ls = (laudosPorDispositivo.TryGetValue(d.IdDispositivo, out var lista) ? lista : new List<LaudoLinha>())
                .OrderByDescending(l => l.DataAtualizacao).ToList();
            var aprovados = ls.Where(l => l.Status == StatusLaudo.Aprovado).ToList();
            DateTime? ultima = aprovados.Count == 0 ? null
                : aprovados.Where(l => ultimaAprovacao.ContainsKey(l.IdLaudo)).Select(l => (DateTime?)ultimaAprovacao[l.IdLaudo]).Max();
            LaudoLinha? Ultimo(TipoLaudo t) => ls.FirstOrDefault(l => l.Tipo == t);

            itens.Add(new DispositivoListaItemViewModel
            {
                Codigo = d.Codigo,
                Produto = d.Produto.Nome,
                Categoria = d.Categoria.Nome,
                CategoriaCor = d.Categoria.Cor,
                Status = d.Status,
                UltimaAtualizacao = ultima, // só para ordenar a lista; a tela mostra início/fim do laudo
                StatusMaisRecente = ls.Count == 0 ? null : ls[0].Status,
                AprovadosLiberacao = aprovados.Count(l => l.Tipo == TipoLaudo.Liberacao),
                AprovadosPreventiva = aprovados.Count(l => l.Tipo == TipoLaudo.Preventiva),
                AprovadosCorretiva = aprovados.Count(l => l.Tipo == TipoLaudo.Corretiva),
                UltimoLiberacao = Ultimo(TipoLaudo.Liberacao)?.IdLaudo,
                UltimoPreventiva = Ultimo(TipoLaudo.Preventiva)?.IdLaudo,
                UltimoCorretiva = Ultimo(TipoLaudo.Corretiva)?.IdLaudo,
                Geral = ls.Count == 0 ? Resumo(null, null) : Resumo(ls[0].Tipo, ls[0]),
                PorTipo = Enum.GetValues<TipoLaudo>().ToDictionary(t => t, t => Resumo(t, Ultimo(t)))
            });
        }

        // Filtro de categoria: todas as categorias que têm dispositivo (inclusive as desativadas depois).
        var categorias = itens.GroupBy(i => new { i.Categoria, i.CategoriaCor })
            .Select(g => new CategoriaOpcaoViewModel { Nome = g.Key.Categoria, Cor = g.Key.CategoriaCor })
            .OrderBy(c => c.Nome).ToList();
        return new DispositivosIndexViewModel
        {
            Itens = itens.OrderByDescending(i => i.UltimaAtualizacao ?? DateTime.MinValue).ThenBy(i => i.Codigo).ToList(),
            Categorias = categorias
        };
    }

    public async Task<DispositivoDetalheViewModel?> ObterDetalheAsync(string codigo)
    {
        var dispositivo = await ObterPorCodigoAsync(codigo);
        if (dispositivo == null) return null;

        var laudos = await _db.Laudos.AsNoTracking()
            .Where(l => l.IdDispositivo == dispositivo.IdDispositivo)
            .Include(l => l.ResponsavelProjeto).Include(l => l.Conferente)
            .Include(l => l.Historico).ThenInclude(h => h.Usuario)
            .OrderByDescending(l => l.DataAtualizacao)
            .ToListAsync();

        LaudoHistorico? Aprovacao(Laudo l) =>
            l.Historico.Where(h => h.Status == StatusLaudo.Aprovado).OrderByDescending(h => h.DataHora).FirstOrDefault();

        var aprovados = laudos.Where(l => l.Status == StatusLaudo.Aprovado).ToList();
        var itens = aprovados.Select(l =>
        {
            var ap = Aprovacao(l);
            return new LaudoAprovadoItemViewModel
            {
                IdLaudo = l.IdLaudo,
                Tipo = l.Tipo,
                OrdemServico = l.OrdemServico,
                Responsavel = (l.Conferente ?? l.ResponsavelProjeto)?.Nome,
                AprovadoPor = ap?.Usuario.Nome,
                AprovadoEm = ap?.DataHora
            };
        }).OrderByDescending(i => i.AprovadoEm).ToList();

        var modelo = new DispositivoDetalheViewModel
        {
            IdDispositivo = dispositivo.IdDispositivo,
            Codigo = dispositivo.Codigo,
            Produto = dispositivo.Produto.Nome,
            Categoria = dispositivo.Categoria.Nome,
            CategoriaCor = dispositivo.Categoria.Cor,
            Status = dispositivo.Status,
            UltimaAtualizacao = itens.Count == 0 ? null : itens.Max(i => i.AprovadoEm),
            StatusMaisRecente = laudos.Count == 0 ? null : laudos[0].Status,
            TemLiberacao = laudos.Any(l => l.Tipo == TipoLaudo.Liberacao),
            Aprovados = itens
        };

        var vigente = aprovados.FirstOrDefault(l => l.Tipo == TipoLaudo.Liberacao);
        if (vigente != null)
        {
            var completo = await _db.Laudos.AsNoTracking()
                .Include(l => l.Medidas).Include(l => l.Checklist)
                .FirstAsync(l => l.IdLaudo == vigente.IdLaudo);
            var ap = Aprovacao(vigente);
            modelo.LiberacaoVigente = new LiberacaoVigenteViewModel
            {
                IdLaudo = vigente.IdLaudo,
                DataInicio = vigente.DataInicio,
                OrdemServico = vigente.OrdemServico,
                ResponsavelProjeto = vigente.ResponsavelProjeto?.Nome,
                Conferente = vigente.Conferente?.Nome,
                AprovadoPor = ap?.Usuario.Nome,
                AprovadoEm = ap?.DataHora,
                Medidas = completo.Medidas.OrderBy(m => m.Numero).Select(m => new MedidaLeituraViewModel
                {
                    Numero = m.Numero,
                    Descricao = m.Descricao,
                    Especificacao = m.Especificacao,
                    Minimo = m.LimiteMin,
                    Maximo = m.LimiteMax,
                    Metodo = m.MetodoInstrumento,
                    Medicao = m.Medicao,
                    Resultado = m.Resultado.Rotulo()
                }).ToList(),
                Checklist = completo.Checklist.OrderBy(c => c.Numero).Select(c => new ChecklistLeituraViewModel
                {
                    Numero = c.Numero,
                    Descricao = c.Descricao,
                    Resultado = c.Resultado.Rotulo()
                }).ToList()
            };
        }
        return modelo;
    }

    public async Task<Resultado<Dispositivo>> ObterOuCriarPendenteAsync(string? codigo, int? idProduto, int? idCategoria)
    {
        var normalizado = NormalizarCodigo(codigo);
        if (normalizado.Length == 0) return Resultado<Dispositivo>.Falha("Informe o número do dispositivo.");
        if (!CodigoValido.IsMatch(normalizado))
            return Resultado<Dispositivo>.Falha("Número do dispositivo inválido. Use letras, números, ponto, hífen, barra ou sublinhado (até 50 caracteres).");

        var existente = await ObterPorCodigoAsync(normalizado);
        if (existente != null)
        {
            if (existente.Status == StatusDispositivo.Inativo)
                return Resultado<Dispositivo>.Falha("Este dispositivo está inativo. Procure a Gestão.");
            return Resultado<Dispositivo>.Ok(existente);
        }

        if (idProduto is null || idCategoria is null)
            return Resultado<Dispositivo>.Falha("Dispositivo novo: selecione o produto e a categoria.");
        var produto = await _db.Produtos.FirstOrDefaultAsync(p => p.IdProduto == idProduto && p.Ativo);
        var categoria = await _db.Categorias.FirstOrDefaultAsync(c => c.IdCategoria == idCategoria && c.Ativo);
        if (produto == null) return Resultado<Dispositivo>.Falha("Produto inválido ou desativado.");
        if (categoria == null) return Resultado<Dispositivo>.Falha("Categoria inválida ou desativada.");

        var novo = new Dispositivo
        {
            Codigo = normalizado,
            Produto = produto,
            Categoria = categoria,
            Status = StatusDispositivo.Pendente
        };
        _db.Dispositivos.Add(novo);
        return Resultado<Dispositivo>.Ok(novo);
    }

    public async Task AtivarAsync(int idDispositivo)
    {
        var d = await _db.Dispositivos.FindAsync(idDispositivo);
        if (d == null || d.Status != StatusDispositivo.Pendente) return;
        d.Ativar();
        await _db.SaveChangesAsync();
    }

    public async Task ReavaliarAposExclusaoAsync(int idDispositivo)
    {
        var d = await _db.Dispositivos.FirstOrDefaultAsync(x => x.IdDispositivo == idDispositivo);
        if (d == null) return;
        if (d.Status == StatusDispositivo.Ativo
            && !await _db.Laudos.AnyAsync(l => l.IdDispositivo == idDispositivo && l.Status == StatusLaudo.Aprovado))
        {
            d.Status = StatusDispositivo.Pendente;
            await _db.SaveChangesAsync();
        }
        await RemoverSePendenteSemLaudosAsync(idDispositivo);
    }

    public async Task RemoverSePendenteSemLaudosAsync(int idDispositivo)
    {
        var d = await _db.Dispositivos.FirstOrDefaultAsync(x => x.IdDispositivo == idDispositivo);
        if (d == null || d.Status != StatusDispositivo.Pendente) return;
        if (await _db.Laudos.AnyAsync(l => l.IdDispositivo == idDispositivo)) return;
        _db.Dispositivos.Remove(d);
        await _db.SaveChangesAsync();
    }
}
