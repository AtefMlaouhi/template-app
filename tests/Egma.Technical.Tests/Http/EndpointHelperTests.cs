using Egma.Technical.Http;
using ErrorOr;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Egma.Technical.Tests.Http;

public class EndpointHelperTests
{
    [Theory]
    [InlineData(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ErrorType.Unauthorized, StatusCodes.Status401Unauthorized)]
    [InlineData(ErrorType.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ErrorType.Failure, StatusCodes.Status502BadGateway)]
    [InlineData(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [InlineData(ErrorType.Unexpected, StatusCodes.Status500InternalServerError)]
    public void Problem_MapsFirstErrorToHttpStatus(ErrorType type, int status)
    {
        var error = Error.Custom((int)type, "code", "description");
        var result = Assert.IsType<ProblemHttpResult>(EndpointHelper.Problem([error, Error.Failure()]));

        Assert.Equal(status, result.StatusCode);
        Assert.Equal("description", result.ProblemDetails.Detail);
    }

    [Fact]
    public void Problem_HandlesEmptyAndNullErrors()
    {
        var result = Assert.IsType<ProblemHttpResult>(EndpointHelper.Problem([]));
        Assert.Equal(StatusCodes.Status500InternalServerError, result.StatusCode);
        Assert.Equal("Something went wrong", result.ProblemDetails.Detail);
        Assert.Throws<ArgumentNullException>(() => EndpointHelper.Problem(null!));
    }
}
