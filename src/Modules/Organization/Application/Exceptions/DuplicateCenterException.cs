namespace AriaHR.Modules.Organization.Application.Exceptions;

/// <summary>
/// Thrown when a center identity value (name, code, phone, manager mobile or
/// manager email) is already used by another record.
///
/// It derives from <see cref="ArgumentException"/> so existing callers that
/// treat a rejected value as a validation failure keep working, while the API
/// returns <c>409 Conflict</c> with an <c>errors</c> entry the client can attach
/// to the matching form control.
/// </summary>
public class DuplicateCenterException : ArgumentException
{
    public DuplicateCenterException(string message, string fieldName)
        : base(message, string.IsNullOrWhiteSpace(fieldName) ? "Name" : fieldName)
    {
        FieldName = string.IsNullOrWhiteSpace(fieldName) ? "Name" : fieldName;
    }

    public DuplicateCenterException(string message, string fieldName, Exception innerException)
        : base(message, string.IsNullOrWhiteSpace(fieldName) ? "Name" : fieldName, innerException)
    {
        FieldName = string.IsNullOrWhiteSpace(fieldName) ? "Name" : fieldName;
    }

    /// <summary>Request field that caused the conflict, for example <c>Name</c>.</summary>
    public string FieldName { get; }
}
