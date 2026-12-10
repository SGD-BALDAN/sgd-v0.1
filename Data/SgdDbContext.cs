using Microsoft.EntityFrameworkCore;
using System.Text;
using SgdBaldan.Models;

namespace SgdBaldan.Data;

public class SgdDbContext : DbContext
{
    public SgdDbContext(DbContextOptions<SgdDbContext> opcoes) : base(opcoes) { }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<DescricaoMedidaOpcao> DescricoesMedida => Set<DescricaoMedidaOpcao>();
    public DbSet<MetodoInstrumentoOpcao> MetodosInstrumento => Set<MetodoInstrumentoOpcao>();
    public DbSet<Dispositivo> Dispositivos => Set<Dispositivo>();
    public DbSet<Laudo> Laudos => Set<Laudo>();
    public DbSet<LaudoCorretiva> LaudosCorretiva => Set<LaudoCorretiva>();
    public DbSet<MedidaEspecificacao> Medidas => Set<MedidaEspecificacao>();
    public DbSet<ItemChecklist> Checklist => Set<ItemChecklist>();
    public DbSet<Ishikawa> Ishikawa => Set<Ishikawa>();
    public DbSet<AcaoCorretiva> AcoesCorretivas => Set<AcaoCorretiva>();
    public DbSet<Anexo> Anexos => Set<Anexo>();
    public DbSet<LaudoHistorico> LaudoHistorico => Set<LaudoHistorico>();

    // Toda gravação que altera a linha do laudo sobe a versão. Assim nenhum ponto do sistema precisa lembrar de fazer isso,
    // e o "UPDATE ... WHERE versao = <a que foi lida>" do EF recusa a gravação de quem leu uma versão antiga.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SubirVersaoDosLaudos();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        SubirVersaoDosLaudos();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void SubirVersaoDosLaudos()
    {
        foreach (var entrada in ChangeTracker.Entries<Laudo>().Where(e => e.State == EntityState.Modified))
        {
            var versao = entrada.Property(x => x.Versao);
            versao.CurrentValue = versao.OriginalValue + 1;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SgdDbContext).Assembly);

        // Colunas em snake_case, como no DER (IdLaudo -> id_laudo).
        foreach (var entidade in modelBuilder.Model.GetEntityTypes())
            foreach (var propriedade in entidade.GetProperties())
                propriedade.SetColumnName(ParaSnakeCase(propriedade.Name));
    }

    private static string ParaSnakeCase(string nome)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < nome.Length; i++)
        {
            var c = nome[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
