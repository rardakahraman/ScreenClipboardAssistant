namespace ScreenClipboardAssistant.Application.Exceptions;

/// <summary>
/// Exception thrown when request input fails domain or application validation rules (HTTP 400).
/// </summary>
public class ValidationException : Exception
{
    public ValidationException()
    {
    }

    public ValidationException(string message)
        : base(message)
    {
    }

    public ValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
