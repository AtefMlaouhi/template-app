namespace Egma.Template.Domain.Core.Errors;

[ExcludeFromCodeCoverage]
public sealed class Error
{
    public Error(string code, string name) : this(code, name, null)
    {
    }

    public Error(string code, string name, Exception? exception) : this(code, name, exception, ErrorType.Unexpected)
    {
    }

    public Error(string code, string name, ErrorType type) : this(code, name, null, type)
    {
    }

    public Error(string code, string name, Exception? exception, ErrorType type)
    {
        Code = code;
        Name = name;
        Exception = exception;
        Type = type;
    }

    public string Code { get; }
    public string Name { get; }
    public Exception? Exception { get; }
    public ErrorType Type { get; }
}