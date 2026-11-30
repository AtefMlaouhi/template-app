using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Infrastructure.Database;

using Application.Extensions.Options;

/// <summary>Design-time factory used by the EF Core tools (migrations).</summary>
[ExcludeFromCodeCoverage]
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var configuration = DesignTimeConfiguration.Build();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(DesignTimeConfiguration.ConnectionString(configuration), sqlServer => sqlServer.MigrationsHistoryTable("__EFMigrationsHistory"))
            .Options;
        return new AppDbContext(options, Options.Create(DesignTimeConfiguration.AppOptions(configuration)));
    }
}
