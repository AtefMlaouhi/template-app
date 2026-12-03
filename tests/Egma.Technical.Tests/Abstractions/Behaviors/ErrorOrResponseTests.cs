using Egma.Technical.Abstractions.Behaviors;
using ErrorOr;

namespace Egma.Technical.Tests.Abstractions.Behaviors;

public class ErrorOrResponseTests
{
    [Fact]
    public void FromErrors_BuildsResponseWithAllErrors()
    {
        var errors = new List<Error> { Error.Conflict("first"), Error.Validation("second") };
        var result = ErrorOrResponse<ErrorOr<int>>.FromErrors(errors);
        Assert.Equal(errors, result.Errors);
    }

    [Fact]
    public void FromErrors_RejectsResponseTypesWithoutAnErrorConversion()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => ErrorOrResponse<IErrorOr>.FromErrors([Error.Failure()]));
        Assert.Contains("use ErrorOr<T>", exception.Message);
    }
}
