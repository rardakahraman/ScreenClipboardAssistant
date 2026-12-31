namespace ScreenClipboardAssistant.Application.Exceptions;

/// <summary>
/// Exception thrown when authentication fails or credentials are invalid (HTTP 401).
/// </summary>
public class UnauthorizedException : Exception
{
    public UnauthorizedException()
    {
    }

    public UnauthorizedException(string message)
        : base(message)
    {
    }

    public UnauthorizedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
