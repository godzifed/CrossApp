namespace Web.Contracts;

public sealed record ApiResult(
    bool Ok,
    string? Message = null,
    Dictionary<string, string[]>? Errors = null);

public sealed record ApiResult<T>(
    bool Ok,
    T? Value = default,
    string? Message = null,
    Dictionary<string, string[]>? Errors = null);

public sealed record ProblemDetailsResponse(
    string? Title,
    string? Detail,
    Dictionary<string, string[]>? Errors);