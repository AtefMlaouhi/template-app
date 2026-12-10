using Microsoft.EntityFrameworkCore.Design;

namespace Egma.Template.Infrastructure.Database;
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
