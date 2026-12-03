namespace Egma.Template.Api.Features.Items;

using Application.Features.Items.Commands.Create;
using Application.Features.Items.Commands.Delete;
using Application.Features.Items.Commands.Update;
using Application.Features.Items.Models;
using Application.Features.Items.Queries.Get;
using Application.Features.Items.Queries.GetAll;
using Application.Features.Items.Queries.GetSuggestions;
using Common;
using Egma.Technical.Http;
using Contract.Items.Requests;
using Contract.Items.Responses;
using Egma.Technical.Authorizations;

/// <summary>Example CRUD endpoints: reading requires the default policy, writing requires the User policy.</summary>
public sealed class ItemsEndpointsDefinition : IV1Endpoint
{
    public void MapEndpoint(IEndpointRouteBuilder routeBuilder)
    {
        var group = routeBuilder.MapGroup(EndpointConstants.Items.BaseRoute)
            .WithTags(EndpointConstants.Items.Tag);

        group.MapGet(EndpointConstants.Items.GetAll, GetAllAsync)
            .Produces<IReadOnlyList<ItemResponse>>()
            .WithName("GetItems");

        group.MapGet(EndpointConstants.Items.Suggestions, GetSuggestionsAsync)
            .Produces<IReadOnlyList<string>>()
            .ProducesValidationProblem()
            .WithName("GetItemSuggestions");

        group.MapGet(EndpointConstants.Items.Get, GetAsync)
            .Produces<ItemResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetItem");

        group.MapPost(EndpointConstants.Items.Create, CreateAsync)
            .RequireAuthorization(AuthorizationPolicies.User)
            .Accepts<CreateItemRequest>(EndpointConstants.ApplicationTypeJson)
            .Produces<ItemResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .WithName("CreateItem");

        group.MapPut(EndpointConstants.Items.Update, UpdateAsync)
            .RequireAuthorization(AuthorizationPolicies.User)
            .Accepts<UpdateItemRequest>(EndpointConstants.ApplicationTypeJson)
            .Produces<ItemResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateItem");

        group.MapDelete(EndpointConstants.Items.Delete, DeleteAsync)
            .RequireAuthorization(AuthorizationPolicies.User)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("DeleteItem");
    }

    private static async Task<IResult> GetAllAsync(ISender sender, CancellationToken cancellationToken)
        => (await sender.Send(new GetItemsQuery(), cancellationToken))
            .Match(items => Results.Ok(items.Select(ToResponse).ToList()), EndpointHelper.Problem);

    private static async Task<IResult> GetSuggestionsAsync(string prefix, ISender sender, CancellationToken cancellationToken)
        => (await sender.Send(new GetItemSuggestionsQuery(prefix), cancellationToken))
            .Match(Results.Ok, EndpointHelper.Problem);

    private static async Task<IResult> GetAsync(Guid itemId, ISender sender, CancellationToken cancellationToken)
        => (await sender.Send(new GetItemQuery(itemId), cancellationToken))
            .Match(item => Results.Ok(ToResponse(item)), EndpointHelper.Problem);

    private static async Task<IResult> CreateAsync(CreateItemRequest request, ISender sender, CancellationToken cancellationToken)
        => (await sender.Send(new CreateItemCommand(request.Name, request.Description), cancellationToken))
            .Match(
                item => Results.Created($"/v1/api{EndpointConstants.Items.BaseRoute}/{item.Id}", ToResponse(item)),
                EndpointHelper.Problem);

    private static async Task<IResult> UpdateAsync(Guid itemId, UpdateItemRequest request, ISender sender, CancellationToken cancellationToken)
        => (await sender.Send(new UpdateItemCommand(itemId, request.Name, request.Description), cancellationToken))
            .Match(item => Results.Ok(ToResponse(item)), EndpointHelper.Problem);

    private static async Task<IResult> DeleteAsync(Guid itemId, ISender sender, CancellationToken cancellationToken)
        => (await sender.Send(new DeleteItemCommand(itemId), cancellationToken))
            .Match(_ => Results.NoContent(), EndpointHelper.Problem);

    private static ItemResponse ToResponse(ItemModel item)
        => new(item.Id, item.Name, item.Description, item.Version, item.CreatedAt, item.CreatedBy, item.UpdatedOn, item.UpdatedBy);
}
