using Egma.Technical.Abstractions.BusinessRules;
using ErrorOr;

namespace Egma.Technical.Tests.Abstractions.BusinessRules;

public class BusinessRuleValidatorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyAndSatisfiedRules_ReturnSuccess(bool asyncValidation)
    {
        var rule = Rule(true, Error.Validation("unused", "unused"));

        var empty = await Validate(asyncValidation);
        var satisfied = await Validate(asyncValidation, rule);

        Assert.False(empty.IsError);
        Assert.False(satisfied.IsError);
        await rule.Received(1).IsBroken();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedRulesAndEvaluationErrors_AreAggregatedInOrder(bool asyncValidation)
    {
        var first = Error.Validation("first", "First");
        var evaluation = Error.Failure("evaluation", "Evaluation failed");
        var last = Error.Validation("last", "Last");
        var failed = Rule(false, first);
        var evaluationFailed = Rule(evaluation, Error.Validation("unused", "unused"));
        var satisfied = Rule(true, Error.Validation("unused", "unused"));
        var anotherFailure = Rule(false, last);

        var result = await Validate(asyncValidation, failed, evaluationFailed, satisfied, anotherFailure);

        Assert.True(result.IsError);
        Assert.Equal(new[] { first, evaluation, last }, result.Errors);
        await anotherFailure.Received(1).IsBroken();
    }

    private static IBusinessRule Rule(ErrorOr<bool> result, Error error)
    {
        var rule = Substitute.For<IBusinessRule>();
        rule.Error.Returns(error);
        rule.IsBroken().Returns(Task.FromResult(result));
        return rule;
    }

    private static Task<ErrorOr<Success>> Validate(bool asyncValidation, params IBusinessRule[] rules)
        => asyncValidation ? BusinessRuleValidator.ValidateAsync(rules) : Task.FromResult(BusinessRuleValidator.Validate(rules));
}
