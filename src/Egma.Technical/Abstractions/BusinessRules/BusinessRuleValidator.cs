namespace Egma.Technical.Abstractions.BusinessRules;

public static class BusinessRuleValidator
{
    public static async Task<ErrorOr<Success>> ValidateAsync(params IBusinessRule[] rules)
    {
        var errors = new List<Error>();
        foreach (var rule in rules)
        {
            (await rule.IsBroken()).Switch(
                isSatisfied => { if (!isSatisfied) errors.Add(rule.Error); },
                errors.AddRange);
        }
        return errors.Count != 0 ? (ErrorOr<Success>)errors : new Success();
    }

    public static ErrorOr<Success> Validate(params IBusinessRule[] rules)
    {
        var errors = new List<Error>();

        foreach (var rule in rules)
        {
            rule.IsBroken().GetAwaiter().GetResult().Switch(
                isSatisfied => { if (!isSatisfied) errors.Add(rule.Error); },
                errors.AddRange);
        }

        return errors.Count != 0 ? (ErrorOr<Success>)errors : new Success();
    }
}
