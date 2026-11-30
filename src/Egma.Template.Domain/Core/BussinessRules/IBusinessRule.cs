namespace Egma.Template.Domain.Core.BusinessRules;

public interface IBusinessRule
{
    Task<ErrorOr<bool>> IsBroken();
    Error Error { get; }
}
