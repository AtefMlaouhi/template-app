using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Egma.Template.Infrastructure.Database;

using Egma.Technical.Abstractions.Repositories;
using Application.Extensions.Options;
using Configurations.MassTransits;
using Domain.Items;
using Domain.Tenants;
using Marker;

/// <summary>
/// Business data. Implements the unit of work: <see cref="CommitAsync"/> saves this context and the MassTransit outbox
/// in a single SQL transaction, so a message is only published if the data is committed.
/// </summary>
public sealed partial class AppDbContext(
    DbContextOptions<AppDbContext> options,
    IOptions<AppOptions> appOptions,
    ILogger<AppDbContext>? logger = null,
    MassTransitDbContext? massTransitDbContext = null) : DbContext(options), IUnityOfWork
{
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Tenant> Tenants => Set<Tenant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(appOptions.Value.AppSchema);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(IAssemblyMarkerInfrastructure).Assembly,
            type => !type.IsDefined(typeof(MassTransitDbConfigurationAttribute), inherit: false));
    }

    public async Task<ErrorOr<int>> CommitAsync(CancellationToken cancellationToken = default)
    {
        var strategy = Database.CreateExecutionStrategy();
        try
        {
            return await strategy.ExecuteAsync(() => CommitTransactionAsync(cancellationToken));
        }
        catch (DbUpdateConcurrencyException exception)
        {
            if (logger is not null)
                LogConcurrencyConflict(logger, exception);
            return Error.Conflict("Database.ConcurrencyConflict", "The data was modified by another operation. Reload it before retrying.");
        }
        catch (Exception exception)
        {
            if (logger is not null)
                LogCommitFailed(logger, exception);
            return Error.Failure("Database.CommitFailed", "An error occurred while saving changes to the database (transaction rolled back).");
        }
        finally
        {
            if (massTransitDbContext?.Database.CurrentTransaction is not null)
                await massTransitDbContext.Database.UseTransactionAsync(null, CancellationToken.None);
        }
    }

    private async Task<int> CommitTransactionAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (massTransitDbContext is not null)
                await massTransitDbContext.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);

            // Domain events are dispatched while saving: their integration events land in the MassTransit context.
            var result = await SaveChangesAsync(false, cancellationToken);
            if (massTransitDbContext is not null)
                await massTransitDbContext.SaveChangesAsync(false, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            ChangeTracker.AcceptAllChanges();
            massTransitDbContext?.ChangeTracker.AcceptAllChanges();
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Database changes were rejected due to a concurrency conflict.")]
    private static partial void LogConcurrencyConflict(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Database changes could not be saved; the transaction was rolled back.")]
    private static partial void LogCommitFailed(ILogger logger, Exception exception);
}
