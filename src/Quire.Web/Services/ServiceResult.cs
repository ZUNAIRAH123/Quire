namespace Quire.Web.Services;

/// <summary>
/// The outcome of an operation that can fail for an ordinary reason, such as "out of stock".
/// Exceptions are kept for things that should never happen.
/// </summary>
public record ServiceResult(bool Succeeded, string? Error = null)
{
    public static ServiceResult Success() => new(true);
    public static ServiceResult Fail(string error) => new(false, error);
}

public record ServiceResult<T>(bool Succeeded, T? Value, string? Error = null)
{
    public static ServiceResult<T> Success(T value) => new(true, value);
    public static ServiceResult<T> Fail(string error) => new(false, default, error);
}
