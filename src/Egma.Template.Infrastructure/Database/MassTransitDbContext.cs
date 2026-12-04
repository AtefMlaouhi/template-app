using Microsoft.Extensions.Logging;

namespace Egma.Template.Infrastructure.Database;

using Egma.Technical.Configurations;
using Configurations.MassTransits;
using Egma.Technical.Messaging;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;

public sealed partial class MassTransitDbContext(
    DbContextOptions<MassTransitDbContext> options,
    IOptions<AppOptions> appOptions,
    ILogger<MassTransitDbContext>? logger = null) : DbContext(options)
{
    private const string DefaultSchema = "massTransit";

    public DbSet<OutboxMessageArchive> OutboxMessageArchives => Set<OutboxMessageArchive>();
    public DbSet<InboxState> InboxStates => Set<InboxState>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<OutboxState> OutboxStates => Set<OutboxState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(appOptions.Value.MassTransitSchema ?? DefaultSchema);
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(MassTransitDbContext).Assembly,
            type => type.IsDefined(typeof(MassTransitDbConfigurationAttribute), inherit: false));
    }

    public async Task<ErrorOr<int>> CommitAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            if (logger is not null)
            {
                LogCommitFailed(logger, exception);
            }

            return Error.Failure("[MassTransitDbContext]", "An error occurred while saving MassTransit persistence changes.");
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to commit MassTransit persistence changes.")]
    private static partial void LogCommitFailed(ILogger logger, Exception exception);
}
