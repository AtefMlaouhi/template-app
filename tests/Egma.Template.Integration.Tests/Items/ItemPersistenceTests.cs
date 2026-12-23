using Egma.Technical.Messaging;
using Egma.Template.Application.Extensions;
using Egma.Template.Application.Features.Items.Commands.Create;
using Egma.Template.Application.Features.Items.Commands.Delete;
using Egma.Template.Domain.Items;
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

// The tests share one migrated database: each one only looks at the item it created.
public sealed class ItemPersistenceTests(ItemPersistenceFixture fixture) : IClassFixture<ItemPersistenceFixture>
{
    [Fact]
    public async Task CreateItem_PersistsTheItem_PublishesThroughTheOutbox_AndArchivesTheMessage()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateItemCommand("Apple", "Red"));

        Assert.False(result.IsError);
        Assert.NotEqual(default, result.Value.CreatedAt);
        var itemId = result.Value.Id.ToString();

        await using var verification = fixture.Services.CreateAsyncScope();
        var appDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        var massTransitDb = verification.ServiceProvider.GetRequiredService<MassTransitDbContext>();
        Assert.Equal("Apple", (await appDb.Items.SingleAsync(item => item.Id == new ItemId(result.Value.Id))).Name);
        var outbox = await massTransitDb.OutboxMessages.Where(message => message.Body.Contains(itemId)).ToListAsync();
        var archive = await massTransitDb.OutboxMessageArchives.Where(message => message.Body.Contains(itemId)).ToListAsync();
        // Internal, External and Both: two events for RabbitMQ and two envelopes relayed to Azure Service Bus.
        Assert.Equal(2, outbox.Count(message => message.MessageType.Contains("egma-template.item-created")));
        Assert.Equal(2, outbox.Count(message => message.MessageType.Contains(nameof(ExternalBusMessage))));
        Assert.Equal(4, outbox.Count);
        Assert.Equal(
            outbox.Select(message => message.MessageId).OrderBy(id => id),
            archive.Select(message => message.MessageId).OrderBy(id => id));
    }

    [Fact]
    public async Task DeletedItem_IsHiddenFromQueries()
    {
        Guid itemId;
        await using (var scope = fixture.Services.CreateAsyncScope())
            itemId = (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateItemCommand("Banana", null))).Value.Id;
        await using (var scope = fixture.Services.CreateAsyncScope())
            Assert.False((await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DeleteItemCommand(itemId))).IsError);

        await using var verification = fixture.Services.CreateAsyncScope();
        var appDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await appDb.Items.AnyAsync(item => item.Id == new ItemId(itemId)));
        Assert.True(await appDb.Items.IgnoreQueryFilters().AnyAsync(item => item.Id == new ItemId(itemId) && item.IsDeleted));
    }
}

public sealed class ItemPersistenceFixture : IAsyncLifetime
{
    // Connection string of a SQL Server that is already running. Starting the container is slow where its
    // amd64 image is emulated (Apple silicon): set this variable to skip it. A dedicated database is created and dropped.
    public const string ExistingServerVariable = "EGMA_TEST_SQLSERVER_CONNECTION_STRING";

    private readonly string _database = $"egma_test_{Guid.NewGuid():N}";
    private MsSqlContainer? _container;
    private string? _server;
    private ServiceProvider? _services;

    public ServiceProvider Services => _services ?? throw new InvalidOperationException("The test services were not initialized.");

    public async Task InitializeAsync()
    {
        _server = Environment.GetEnvironmentVariable(ExistingServerVariable) ?? await StartContainerAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Localhost" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ConnectionString,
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
    }

    public async Task DisposeAsync()
    {
        await (_services?.DisposeAsync() ?? ValueTask.CompletedTask);
        // The container takes its database with it; an existing server keeps running, so the test database is dropped.
        await (_container?.DisposeAsync() ?? DropDatabaseAsync());
    }

    private async Task<string> StartContainerAsync()
    {
        _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
            .WithCreateParameterModifier(parameters => parameters.Platform = "linux/amd64")
            .Build();
        await _container.StartAsync();
        return _container.GetConnectionString();
    }

    private async ValueTask DropDatabaseAsync()
    {
        if (_server is null)
            return;

        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(_server) { InitialCatalog = "master" }.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        // The name is generated above, never taken from input.
        command.CommandText = $"""
            IF DB_ID(N'{_database}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_database}];
            END
            """;
        await command.ExecuteNonQueryAsync();
    }
}
