using Egma.Template.Infrastructure.Database;
using Egma.Template.Infrastructure.Extensions;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Egma.Template.Infrastructure.Tests.Database;

public class SqlConnectionLifetimeTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScopedConnection_IsSharedByContexts_AndDisposedWithItsScope(bool asyncDispose)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["UseFake"] = "true";
        builder.Configuration["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com";
        builder.Configuration["ExternalServices:GitHub:OAuth2:httpClientName"] = "Egma.Technical.OAuth2";
        builder.Configuration["ConnectionStrings:Default"] = "Server=localhost;Database=egma;";
        builder.Configuration["Redis:Enabled"] = "false";
        builder.Configuration["Redis:ConnectionString"] = "localhost:6379";
        builder.AddInfrastructure(builder.Configuration);
        builder.Services.AddSingleton(Substitute.For<IPublisher>());

        await using var provider = builder.Services.BuildServiceProvider();
        var scope = provider.CreateAsyncScope();
        var connection = scope.ServiceProvider.GetRequiredService<SqlConnection>();
        var disposalCount = 0;
        connection.Disposed += (_, _) => disposalCount++;

        var appContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var massTransitContext = scope.ServiceProvider.GetRequiredService<MassTransitDbContext>();
        Assert.Same(connection, appContext.Database.GetDbConnection());
        Assert.Same(connection, massTransitContext.Database.GetDbConnection());

        using (var otherScope = provider.CreateScope())
        {
            Assert.NotSame(connection, otherScope.ServiceProvider.GetRequiredService<SqlConnection>());
        }

        appContext.Dispose();
        massTransitContext.Dispose();
        Assert.Equal(0, disposalCount);

        if (asyncDispose)
            await scope.DisposeAsync();
        else
            scope.Dispose();

        Assert.Equal(1, disposalCount);
    }
}
