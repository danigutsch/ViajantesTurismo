using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure.Outcomes;

/// <summary>Builds a result of any mediator response type from a status alone.</summary>
internal static class FixedOutcomeResults
{
    /// <summary>The detail every failure built here carries.</summary>
    public const string Detail = "Synthetic outcome.";

    /// <summary>Creates the response a handler would return for the status; a success carries the identifier when the response has one.</summary>
    public static TResponse Create<TResponse>(ResultStatus status, Guid resultId)
    {
        if (status == ResultStatus.Ok)
        {
            object success = typeof(TResponse) == typeof(Result)
                ? Result.Ok()
                : typeof(TResponse) == typeof(Result<Guid>)
                    ? Result.Ok(resultId)
                    : throw new NotSupportedException($"A successful {typeof(TResponse)} needs a value this sender cannot invent.");
            return (TResponse)success;
        }

        var failure = status switch
        {
            ResultStatus.Invalid => Result.Invalid(detail: Detail, field: "synthetic", message: Detail),
            ResultStatus.NotFound => Result.NotFound(detail: Detail),
            ResultStatus.Conflict => Result.Conflict(detail: Detail),
            ResultStatus.Unavailable => Result.Unavailable(detail: Detail),
            ResultStatus.Forbidden => Result.Forbidden(detail: Detail),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported synthetic status.")
        };
        return CreateFailure<TResponse>(failure);
    }

    /// <summary>Creates the response a handler would return for the failure.</summary>
    public static TResponse CreateFailure<TResponse>(Result failure)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)failure;
        }

        if (!failure.TryGetError(out var error))
        {
            throw new InvalidOperationException("A synthetic failure carries an error.");
        }

        var fromError = typeof(TResponse).GetMethod("FromError", [typeof(ResultError)])
            ?? throw new NotSupportedException($"{typeof(TResponse)} cannot be built from an error.");
        return (TResponse)fromError.Invoke(null, [error])!;
    }
}
