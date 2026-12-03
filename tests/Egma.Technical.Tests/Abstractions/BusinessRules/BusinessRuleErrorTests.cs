using Egma.Technical.Abstractions.BusinessRules;
using ErrorOr;

namespace Egma.Technical.Tests.Abstractions.BusinessRules;

public class BusinessRuleErrorTests
{
    [Fact]
    public void Create_ReturnsProvidedError()
    {
        var error = Error.Validation("rule.invalid", "Rule is invalid");

        var result = BusinessRuleError.Create(error);

        Assert.Equal(error, result);
    }
}
