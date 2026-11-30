using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Infrastructure.Database;

using Application.Extensions.Options;

/// <summary>Design-time factory used by the EF Core tools (migrations).</summary>
[ExcludeFromCodeCoverage]
public sealed class MassTransitDbContextFactory : IDesignTimeDbContextFactory<MassTransitDbContext>
{
    public MassTransitDbContext CreateDbContext(string[] args)
    {
        var configuration = DesignTimeConfiguration.Build();
        var options = new DbContextOptionsBuilder<MassTransitDbContext>()
            .UseSqlServer(DesignTimeConfiguration.ConnectionString(configuration), sqlServer => sqlServer.MigrationsHistoryTable("__EFMigrationsHistory_MassTransit"))
            .Options;
        return new MassTransitDbContext(options, Options.Create(DesignTimeConfiguration.AppOptions(configuration)));
    }
}
