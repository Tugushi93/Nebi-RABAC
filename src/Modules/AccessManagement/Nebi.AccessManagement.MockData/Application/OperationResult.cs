namespace Nebi.AccessManagement.MockData.Application;

/// <summary>
/// Why an administrative operation did not succeed.
/// </summary>
/// <remarks>
/// These are the module's own codes, not authorization reason codes. The Presentation layer maps
/// them to HTTP; nothing else interprets them.
/// </remarks>
public static class OperationErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string Forbidden = "forbidden";
    public const string Unauthenticated = "unauthenticated";

    /// <summary>
    /// The draft was refused because it would have left the configuration internally invalid.
    /// Reaching this is a bug in a use case rather than bad input.
    /// </summary>
    public const string InvariantViolated = "invariant_violated";
}

/// <summary>The outcome of an administrative operation.</summary>
public class OperationResult
{
    protected OperationResult(bool succeeded, string? errorCode, string? message)
    {
        Succeeded = succeeded;
        ErrorCode = errorCode;
        Message = message;
    }

    public bool Succeeded { get; }

    public string? ErrorCode { get; }

    public string? Message { get; }

    public static OperationResult Success() => new(true, null, null);

    public static OperationResult Failure(string errorCode, string message) => new(false, errorCode, message);

    public static OperationResult Invalid(string message) => Failure(OperationErrorCodes.ValidationFailed, message);

    public static OperationResult NotFound(string what, string id)
        => Failure(OperationErrorCodes.NotFound, $"{what} '{id}' does not exist.");

    public static OperationResult Conflict(string message) => Failure(OperationErrorCodes.Conflict, message);

    public static OperationResult Forbidden(string message) => Failure(OperationErrorCodes.Forbidden, message);
}

/// <summary>The outcome of an administrative operation that returns a value.</summary>
public sealed class OperationResult<T> : OperationResult
{
    private OperationResult(bool succeeded, T? value, string? errorCode, string? message)
        : base(succeeded, errorCode, message)
        => Value = value;

    public T? Value { get; }

    public static OperationResult<T> Success(T value) => new(true, value, null, null);

    public static new OperationResult<T> Failure(string errorCode, string message) => new(false, default, errorCode, message);

    public static new OperationResult<T> Invalid(string message) => Failure(OperationErrorCodes.ValidationFailed, message);

    public static new OperationResult<T> NotFound(string what, string id)
        => Failure(OperationErrorCodes.NotFound, $"{what} '{id}' does not exist.");

    public static new OperationResult<T> Conflict(string message) => Failure(OperationErrorCodes.Conflict, message);

    public static new OperationResult<T> Forbidden(string message) => Failure(OperationErrorCodes.Forbidden, message);

    public static OperationResult<T> From(OperationResult result)
        => Failure(result.ErrorCode ?? OperationErrorCodes.ValidationFailed, result.Message ?? "The operation failed.");
}
