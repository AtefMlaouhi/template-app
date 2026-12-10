using Egma.Template.Application.Extensions;
using Egma.Template.Application.Features.Items.Commands.Create;
using Egma.Template.Application.Features.Items.Commands.Delete;
using Egma.Template.Infrastructure.Database;
using Egma.Template.Infrastructure.Extensions;
using Egma.Template.Application.Abstractions.ExternalServices;
using NSubstitute;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;

namespace Egma.Template.Integration.Tests.Items;

/// <summary>
/// Real SQL Server: a command goes through the whole pipeline (validation, transaction, domain events, outbox) and every
/// published message is archived by the trigger created by the MassTransit migration.
/// </summary>
public sealed class ItemPersistenceTests : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithCreateParameterModifier(parameters => parameters.Platform = "linux/amd64")
        .Build();

    private ServiceProvider _services = null!;

    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Localhost" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = _sqlServer.GetConnectionString(),
            ["UseFake"] = "true",
            ["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com",
            ["ExternalServices:GitHub:OAuth2:httpClientName"] = "Egma.Technical.OAuth2",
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
        await _services.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    [Fact]
    public async Task CreateItem_PersistsTheItem_PublishesThroughTheOutbox_AndArchivesTheMessage()
    {
        await using var scope = _services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateItemCommand("Apple", "Red"));

        Assert.False(result.IsError);
        Assert.NotEqual(default, result.Value.CreatedAt);

        await using var verification = _services.CreateAsyncScope();
        var appDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        var massTransitDb = verification.ServiceProvider.GetRequiredService<MassTransitDbContext>();
        Assert.Equal("Apple", (await appDb.Items.SingleAsync()).Name);
        var outbox = await massTransitDb.OutboxMessages.SingleAsync();
        Assert.Contains("egma-template.item-created", outbox.MessageType);
        var archive = await massTransitDb.OutboxMessageArchives.SingleAsync();
        Assert.Equal(outbox.MessageId, archive.MessageId);
    }

    [Fact]
    public async Task DeletedItem_IsHiddenFromQueries()
    {
        Guid itemId;
        await using (var scope = _services.CreateAsyncScope())
            itemId = (await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateItemCommand("Banana", null))).Value.Id;
        await using (var scope = _services.CreateAsyncScope())
            Assert.False((await scope.ServiceProvider.GetRequiredService<ISender>().Send(new DeleteItemCommand(itemId))).IsError);

        await using var verification = _services.CreateAsyncScope();
        var appDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await appDb.Items.AnyAsync(item => item.Id == new Domain.Items.ItemId(itemId)));
        Assert.True(await appDb.Items.IgnoreQueryFilters().AnyAsync(item => item.IsDeleted));
    }
}
