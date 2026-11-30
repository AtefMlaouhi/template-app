namespace Egma.Template.Api.Features.OutboxArchive;

using Egma.Template.Api.Common;
using Egma.Template.Api.Features;
using Egma.Template.Infrastructure.Authorizations;
using Egma.Template.Infrastructure.Database;
using Egma.Template.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

public sealed class OutboxArchiveEndpointsDefinition : IV1Endpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        var group = routeBuilder.MapGroup(EndpointConstants.OutboxArchive.BaseRoute)
            // Reading message bodies and replaying messages on RabbitMQ is an administration task.
            .RequireAuthorization(AuthorizationPolicies.Admin)
            .WithTags(EndpointConstants.OutboxArchive.Tag);

        group.MapGet(EndpointConstants.OutboxArchive.Get, GetAsync)
            .Produces<OutboxMessageArchive>()
            .Produces(StatusCodes.Status404NotFound)
            .WithName("GetOutboxArchiveMessage");

        group.MapGet(EndpointConstants.OutboxArchive.GetByMessageId, GetByMessageIdAsync)
            .Produces<OutboxMessageArchive>()
            .Produces(StatusCodes.Status404NotFound)
            .WithName("GetOutboxArchiveMessageByMessageId");

        group.MapPost(EndpointConstants.OutboxArchive.Replay, ReplayAsync)
            .Produces(StatusCodes.Status202Accepted)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status400BadRequest)
            .WithName("ReplayOutboxArchiveMessage");
    }

    private static async Task<IResult> GetAsync(long archiveId, MassTransitDbContext dbContext, CancellationToken cancellationToken)
    {
        var archive = await dbContext.OutboxMessageArchives
            .AsNoTracking()
            .FirstOrDefaultAsync(message => message.ArchiveId == archiveId, cancellationToken);
        return archive is null ? Results.NotFound() : Results.Ok(archive);
    }

    private static async Task<IResult> GetByMessageIdAsync(Guid messageId, MassTransitDbContext dbContext, CancellationToken cancellationToken)
    {
        var archive = await dbContext.OutboxMessageArchives
            .AsNoTracking()
            .FirstOrDefaultAsync(message => message.MessageId == messageId, cancellationToken);
        return archive is null ? Results.NotFound() : Results.Ok(archive);
    }

    private static async Task<IResult> ReplayAsync(long archiveId, OutboxReplayService replayService, CancellationToken cancellationToken)
    {
        try
        {
            await replayService.ReplayAsync(archiveId, cancellationToken);
            return Results.Accepted($"{EndpointConstants.OutboxArchive.BaseRoute}/{archiveId}");
        }
        catch (KeyNotFoundException)
        {
            return Results.NotFound();
        }
        catch (InvalidOperationException exception)
        {
            return Results.BadRequest(new { error = exception.Message });
        }
    }
}