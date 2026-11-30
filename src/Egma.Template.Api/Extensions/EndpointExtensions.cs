using Swashbuckle.AspNetCore.Annotations;

namespace Egma.Template.Api.Extensions;

using Common;

[ExcludeFromCodeCoverage]
internal static class EndpointExtensions
{
    public static TBuilder WithEndpointDescription<TBuilder>(this TBuilder builder, string description) where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(b =>
        {
            b.Metadata.Add(new SwaggerOperationAttribute(description, description));
        });

        return builder;
    }

    public static RouteHandlerBuilder Produces400And500AndValidationErrors(this RouteHandlerBuilder builder, string? contentType = null, params string[] additionalContentTypes)
        => builder
            .Produces(StatusCodes.Status500InternalServerError, null, contentType, additionalContentTypes)
            .Produces(StatusCodes.Status400BadRequest, null, contentType, additionalContentTypes)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem();


    public static RouteHandlerBuilder WithName(this RouteHandlerBuilder builder, string endpointName, string displayName, string? description = null)
        => builder.WithName(endpointName)
            .WithDisplayName(displayName)
            .WithEndpointDescription(description ?? displayName);

    internal static RouteHandlerBuilder AcceptApplicationJson<T>(this RouteHandlerBuilder builder) where T : class
        => builder.Accepts<T>(EndpointConstants.ApplicationTypeJson);


    internal static RouteHandlerBuilder WithOpenApi(this RouteHandlerBuilder builder, string summary, string description)
        => builder.WithSummary(summary)
            .WithDescription(description);


}
