namespace AriaHR.Modules.Scheduling.Application.Exceptions;

/// <summary>
/// Raised when a shift was changed by another request between reading and saving it.
/// </summary>
public class ShiftConcurrencyException : Exception
{
    public ShiftConcurrencyException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
