
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace SgdBaldan.Data;

public sealed class SgdDbContextFactory : IDesignTimeDbContextFactory<SgdDbContext>
{
    public SgdDbContext CreateDbContext(string[] args)
    {
        var ambiente =
            Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Development";

        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{ambiente}.json", optional: true)
            .AddUserSecrets<SgdDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var conexao = config.GetConnectionString("Sgd");

        if (string.IsNullOrWhiteSpace(conexao))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:Sgd não foi configurada."
            );
        }

        var versaoTexto =
            config["Database:MySqlVersion"] ?? "8.0.46";

        var opcoes = new DbContextOptionsBuilder<SgdDbContext>()
            .UseMySql(
                conexao,
                new MySqlServerVersion(Version.Parse(versaoTexto))
            )
            .Options;

        return new SgdDbContext(opcoes);
    }
}
