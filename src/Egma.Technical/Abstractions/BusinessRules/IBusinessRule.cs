namespace Egma.Technical.Abstractions.BusinessRules;

public interface IBusinessRule
{
    Task<ErrorOr<bool>> IsBroken();
    Error Error { get; }
}
