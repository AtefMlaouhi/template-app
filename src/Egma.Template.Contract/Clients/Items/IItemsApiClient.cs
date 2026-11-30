namespace Egma.Template.Contract.Clients.Items;

using Contract.Items.Requests;
using Contract.Items.Responses;
using Refit;

[Headers("Authorization: Bearer")]
public interface IItemsApiClient
{
    [Get("/v1/api/items")]
    Task<ApiResponse<IReadOnlyList<ItemResponse>>> GetAllAsync();

    [Get("/v1/api/items/{itemId}")]
    Task<ApiResponse<ItemResponse>> GetAsync(Guid itemId);

    [Post("/v1/api/items")]
    Task<ApiResponse<ItemResponse>> CreateAsync([Body] CreateItemRequest request);

    [Put("/v1/api/items/{itemId}")]
    Task<ApiResponse<ItemResponse>> UpdateAsync(Guid itemId, [Body] UpdateItemRequest request);

    [Delete("/v1/api/items/{itemId}")]
    Task<IApiResponse> DeleteAsync(Guid itemId);
}
