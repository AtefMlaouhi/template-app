using Egma.Template.Application.Extensions;
using Egma.Template.Application.Features.Items.Commands.Create;
using Egma.Template.Application.Features.Items.Commands.Delete;
using Egma.Template.Infrastructure.Database;
using Egma.Template.Infrastructure.Extensions;
using Egma.Template.Application.Abstractions.ExternalServices;
using NSubstitute;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;

namespace Egma.Template.Integration.Tests.Items;

public sealed class ItemPersistenceTests(SqlServerFixture sqlServer) : IAsyncLifetime, IClassFixture<SqlServerFixture>
{
    private ServiceProvider? _services;
    private ServiceProvider Services => _services ?? throw new InvalidOperationException("The test services were not initialized.");

    public Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Localhost" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = new SqlConnectionStringBuilder(sqlServer.ConnectionString)
            {
                InitialCatalog = $"egma_test_{Guid.NewGuid():N}"
            }.ConnectionString,
            ["UseFake"] = "true",
            ["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com",
            ["ExternalServices:GitHub:OAuth2:httpClientName"] = "Egma.Technical.OAuth2",
            ["Redis:Enabled"] = "false",
            ["Redis:ConnectionString"] = "localhost:6379",
            ["Options:AppSchema"] = "dbo",
            ["Options:MassTransitSchema"] = "massTransit",
            ["Messaging:RabbitMq:Host"] = "localhost",
            ["Messaging:RabbitMq:Username"] = "guest",
            ["Messaging:RabbitMq:Password"] = "guest"
        });
        builder.AddApplication();
        builder.Services.AddMemoryCache();
        builder.AddInfrastructure(builder.Configuration);
        builder.Services.AddScoped(_ => Substitute.For<IGitHubService>());
        _services = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        _services.ApplyMigrations(isAuthorizedEnvironmentForDatabaseMigration: true);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_services is not null)
            await _services.DisposeAsync();
    }

    [Fact]
    public async Task CreateItem_PersistsTheItem_PublishesThroughTheOutbox_AndArchivesTheMessage()
    {
        await using var scope = Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateItemCommand("Apple", "Red"));

        Assert.False(result.IsError);
        Assert.NotEqual(default, result.Value.CreatedAt);

        await using var verification = Services.CreateAsyncScope();
        var appDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        var massTransitDb = verification.ServiceProvider.GetRequiredService<MassTransitDbContext>();
        Assert.Equal("Apple", (await appDb.Items.SingleAsync()).Name);
        var outbox = await massTransitDb.OutboxMessages.ToListAsync();
        var archive = await massTransitDb.OutboxMessageArchives.ToListAsync();
        Assert.Equal(4, outbox.Count);
        Assert.All(outbox, message => Assert.Contains("egma-template.item-created", message.MessageType));
        Assert.Equal(
            outbox.Select(message => message.MessageId).OrderBy(id => id),
            archive.Select(message => message.MessageId).OrderBy(id => id));
    }

    [Fact]
    public async Task DeletedItem_IsHiddenFromQueries()
    {
        Guid itemId;
        await using (var scope = Services.CreateAsyncScope())
            itemId = (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateItemCommand("Banana", null))).Value.Id;
        await using (var scope = Services.CreateAsyncScope())
            Assert.False((await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DeleteItemCommand(itemId))).IsError);

        await using var verification = Services.CreateAsyncScope();
        var appDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await appDb.Items.AnyAsync(item => item.Id == new Domain.Items.ItemId(itemId)));
        Assert.True(await appDb.Items.IgnoreQueryFilters().AnyAsync(item => item.IsDeleted));
    }

}

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithCreateParameterModifier(parameters => parameters.Platform = "linux/amd64")
        .Build();

    public string ConnectionString => _sqlServer.GetConnectionString();

    public Task InitializeAsync() => _sqlServer.StartAsync();

    public async Task DisposeAsync() => await _sqlServer.DisposeAsync();
}
