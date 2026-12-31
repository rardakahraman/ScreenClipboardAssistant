namespace ScreenClipboardAssistant.Application.Exceptions;

/// <summary>
/// Exception thrown when a request conflicts with existing state, such as a duplicate email (HTTP 409).
/// </summary>
public class ConflictException : Exception
{
    public ConflictException()
    {
    }

    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
