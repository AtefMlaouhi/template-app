using System.Net;
using System.Text.Json;
using Egma.Template.Api.Middlewares.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Egma.Template.Integration.Tests;

public sealed class ExceptionHandlingTests
{
    [Fact]
    public async Task UnexpectedException_InProduction_ReturnsGenericProblemWithoutExceptionMessage()
    {
        var (status, body) = await SendAsync("Prod", () => throw new InvalidOperationException("secret connection string"));

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Equal("InternalServerError", body.GetProperty("code").GetString());
        Assert.False(body.TryGetProperty("exception", out _));
        Assert.DoesNotContain("secret", body.GetRawText());
    }

    [Fact]
    public async Task UnexpectedException_InDevelopment_ExposesExceptionMessage()
    {
        var (status, body) = await SendAsync("Development", () => throw new InvalidOperationException("boom"));

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Equal("boom", body.GetProperty("exception").GetString());
    }

    [Fact]
    public async Task FluentValidationException_ReturnsBadRequestWithErrorsByProperty()
    {
        var (status, body) = await SendAsync("Prod", () => throw new FluentValidation.ValidationException(
            [new FluentValidation.Results.ValidationFailure("Name", "must not be empty"),
             new FluentValidation.Results.ValidationFailure("Name", "is too long")]));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        var messages = body.GetProperty("errors").GetProperty("Name").EnumerateArray().Select(m => m.GetString());
        Assert.Equal(["must not be empty", "is too long"], messages);
    }

    [Fact]
    public async Task UnauthorizedAccessException_ReturnsForbidden()
    {
        var (status, body) = await SendAsync("Prod", () => throw new UnauthorizedAccessException("no"));

        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Equal("Forbidden", body.GetProperty("code").GetString());
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> SendAsync(string environment, Action throwingAction)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Services.AddExceptionHandling();

        await using var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        app.UseExceptionHandler();
        app.MapGet("/throw", () =>
        {
            throwingAction();
            return Results.Ok();
        });
        await app.StartAsync();

        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var response = await client.GetAsync("/throw");
            var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
            return (response.StatusCode, body);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
