namespace Egma.Template.Application.Abstractions.Messaging.Commands;

/// <summary>
/// Builds a command response that must reflect the state after the commit performed by the
/// transaction pipeline (values generated on save: ShortId, DailyShortId, audit dates...).
/// </summary>
public interface IPostCommitResponse
{
    /// <summary>Builds the response now and builds it again once the command has been committed.</summary>
    TResponse Build<TResponse>(Func<TResponse> factory);
}
