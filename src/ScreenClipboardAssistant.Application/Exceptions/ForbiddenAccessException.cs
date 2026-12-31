namespace ScreenClipboardAssistant.Application.Exceptions;

/// <summary>
/// Exception thrown when an authenticated caller lacks permission for the target resource (HTTP 403).
/// </summary>
public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException()
    {
    }

    public ForbiddenAccessException(string message)
        : base(message)
    {
    }

    public ForbiddenAccessException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
