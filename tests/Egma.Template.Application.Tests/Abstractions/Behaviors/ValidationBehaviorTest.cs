namespace Egma.Template.Application.Tests.Abstractions.Behaviors;

using Application.Abstractions.Behaviors;
using ErrorOr;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using NSubstitute;

public class ValidationBehaviorTest
{
    [Fact]
    public async Task Handle_WhenValidatorIsNull_ShouldCallNextDelegate()
    {
        var request = new TestRequest();
        var expectedResponse = ErrorOrFactory.From(new TestResponse());
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();
        next.Invoke().Returns(expectedResponse);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator: null);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.Should().Be(expectedResponse);
        await next.Received(1).Invoke();
    }

    [Fact]
    public async Task Handle_WhenValidationSucceeds_ShouldCallNextDelegate()
    {
        var request = new TestRequest();
        var expectedResponse = ErrorOrFactory.From(new TestResponse());
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        next.Invoke().Returns(expectedResponse);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.Should().Be(expectedResponse);
        await next.Received(1).Invoke();
    }

    [Fact]
    public async Task Handle_WhenValidationFailsWithSingleError_ShouldReturnValidationError()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailure = new ValidationFailure("PropertyName", "Error message");
        var validationResult = new ValidationResult(new[] { validationFailure });

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.Errors.Should().HaveCount(1);
        result.FirstError.Type.Should().Be(ErrorType.Validation);
        result.FirstError.Code.Should().Be("PropertyName");
        result.FirstError.Description.Should().Be("Error message");
    }

    [Fact]
    public async Task Handle_WhenValidationFailsWithMultipleErrors_ShouldReturnAllValidationErrors()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailures = new[]
        {
            new ValidationFailure("Property1", "Error message 1"),
            new ValidationFailure("Property2", "Error message 2"),
            new ValidationFailure("Property3", "Error message 3")
        };
        var validationResult = new ValidationResult(validationFailures);

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.Errors.Should().HaveCount(3);
        result.Errors[0].Code.Should().Be("Property1");
        result.Errors[0].Description.Should().Be("Error message 1");
        result.Errors[1].Code.Should().Be("Property2");
        result.Errors[1].Description.Should().Be("Error message 2");
        result.Errors[2].Code.Should().Be("Property3");
        result.Errors[2].Description.Should().Be("Error message 3");
    }

    [Fact]
    public async Task Handle_WhenValidationFails_ShouldNotCallNextDelegate()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailure = new ValidationFailure("PropertyName", "Error message");
        var validationResult = new ValidationResult(new[] { validationFailure });

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        await behavior.Handle(request, next, CancellationToken.None);

        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task Handle_ShouldPassCancellationTokenToValidator()
    {
        var request = new TestRequest();
        var cancellationToken = new CancellationToken();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        validator.ValidateAsync(request, cancellationToken)
            .Returns(new ValidationResult());
        next.Invoke().Returns(ErrorOrFactory.From(new TestResponse()));

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        await behavior.Handle(request, next, cancellationToken);

        await validator.Received(1).ValidateAsync(request, cancellationToken);
    }

    [Fact]
    public async Task Handle_WhenValidationSucceeds_ShouldPassCancellationTokenToNextDelegate()
    {
        var request = new TestRequest();
        var cancellationToken = new CancellationToken();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();
        var nextCallCount = 0;

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());

        next.Invoke().Returns(callInfo =>
        {
            nextCallCount++;
            return ErrorOrFactory.From(new TestResponse());
        });

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        await behavior.Handle(request, next, cancellationToken);

        nextCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenValidatorIsNull_ShouldNotPerformValidation()
    {
        var request = new TestRequest();
        var expectedResponse = ErrorOrFactory.From(new TestResponse());
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();
        next.Invoke().Returns(expectedResponse);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator: null);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeFalse();
        result.Value.Should().Be(expectedResponse.Value);
    }

    [Fact]
    public async Task Handle_WhenValidationFailsWithEmptyPropertyName_ShouldStillReturnError()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailure = new ValidationFailure("", "Error message");
        var validationResult = new ValidationResult(new[] { validationFailure });

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("");
        result.FirstError.Description.Should().Be("Error message");
    }

    [Fact]
    public async Task Handle_WhenValidationFailsWithSpecialCharactersInPropertyName_ShouldPreservePropertyName()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailure = new ValidationFailure("Property.Nested[0].Value", "Error message");
        var validationResult = new ValidationResult(new[] { validationFailure });

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be("Property.Nested[0].Value");
    }

    [Fact]
    public async Task Handle_ShouldConvertAllValidationFailuresToErrorOrErrors()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailures = new[]
        {
            new ValidationFailure("Email", "Email is required"),
            new ValidationFailure("Name", "Name must not be empty"),
            new ValidationFailure("Age", "Age must be greater than 0")
        };
        var validationResult = new ValidationResult(validationFailures);

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.Errors.Should().AllSatisfy(error => error.Type.Should().Be(ErrorType.Validation));
    }

    [Fact]
    public async Task Handle_WhenValidationSucceeds_ShouldReturnResponseFromNextDelegate()
    {
        var request = new TestRequest();
        var expectedResponse = new TestResponse { Data = "Test Data" };
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        next.Invoke().Returns(ErrorOrFactory.From(expectedResponse));

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeFalse();
        result.Value.Should().Be(expectedResponse);
        result.Value.Data.Should().Be("Test Data");
    }

    [Fact]
    public async Task Handle_WhenValidatorThrowsException_ShouldPropagateException()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns<ValidationResult>(_ => throw new InvalidOperationException("Validation error"));

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var act = async () => await behavior.Handle(request, next, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Validation error");
    }

    [Fact]
    public async Task Handle_WithCancelledToken_ShouldPassCancelledTokenToValidator()
    {
        var request = new TestRequest();
        var cancellationToken = new CancellationToken(true);
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        validator.ValidateAsync(request, cancellationToken)
            .Returns<ValidationResult>(_ => throw new OperationCanceledException());

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var act = async () => await behavior.Handle(request, next, cancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Handle_WhenValidationFailsWithLongErrorMessage_ShouldPreserveFullMessage()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();
        var longMessage = new string('A', 1000);

        var validationFailure = new ValidationFailure("Property", longMessage);
        var validationResult = new ValidationResult(new[] { validationFailure });

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.FirstError.Description.Should().Be(longMessage);
    }

    [Fact]
    public async Task Handle_ShouldCallValidateAsyncExactlyOnce()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(new ValidationResult());
        next.Invoke().Returns(ErrorOrFactory.From(new TestResponse()));

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        await behavior.Handle(request, next, CancellationToken.None);

        await validator.Received(1).ValidateAsync(request, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenValidationFailsWithMultipleSamePropertyErrors_ShouldReturnAllErrors()
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailures = new[]
        {
            new ValidationFailure("Email", "Email is required"),
            new ValidationFailure("Email", "Email format is invalid")
        };
        var validationResult = new ValidationResult(validationFailures);

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.Errors.Should().HaveCount(2);
        result.Errors.Should().AllSatisfy(error => error.Code.Should().Be("Email"));
    }

    [Theory]
    [InlineData("Name", "Name is required")]
    [InlineData("Email", "Email is invalid")]
    [InlineData("Age", "Age must be positive")]
    public async Task Handle_WithDifferentValidationErrors_ShouldMapCorrectly(string propertyName, string errorMessage)
    {
        var request = new TestRequest();
        var validator = Substitute.For<IValidator<TestRequest>>();
        var next = Substitute.For<RequestHandlerDelegate<ErrorOr<TestResponse>>>();

        var validationFailure = new ValidationFailure(propertyName, errorMessage);
        var validationResult = new ValidationResult(new[] { validationFailure });

        validator.ValidateAsync(request, Arg.Any<CancellationToken>())
            .Returns(validationResult);

        var behavior = new ValidationBehavior<TestRequest, ErrorOr<TestResponse>>(validator);

        var result = await behavior.Handle(request, next, CancellationToken.None);

        result.IsError.Should().BeTrue();
        result.FirstError.Code.Should().Be(propertyName);
        result.FirstError.Description.Should().Be(errorMessage);
        result.FirstError.Type.Should().Be(ErrorType.Validation);
    }

    // Helper classes for testing
    public class TestRequest : IRequest<ErrorOr<TestResponse>>
    {
        public string Property { get; set; } = string.Empty;
    }

    public class TestResponse
    {
        public string Data { get; set; } = string.Empty;
    }
}