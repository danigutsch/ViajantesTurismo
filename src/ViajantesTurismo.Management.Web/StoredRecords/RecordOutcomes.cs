using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Reads the outcomes of the requests for one stored record.</summary>
internal static class RecordOutcomes
{
    /// <summary>Returns whether the API already has the record. No other conflict has a location.</summary>
    /// <param name="outcome">The outcome of a create.</param>
    public static bool AlreadyExisted(this HttpOutcome outcome) => outcome is { Kind: HttpOutcomeKind.Conflict, Location: not null };

    /// <summary>Returns whether an update stored nothing because the record has a newer version than the one it names.</summary>
    /// <param name="outcome">The outcome of an update.</param>
    public static bool IsStale(this HttpOutcome outcome) => outcome.StatusCode == HttpStatusCode.PreconditionFailed;

    /// <summary>Drops the record that an answer returned and keeps everything else that it says.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <typeparam name="TStored">What the API returns.</typeparam>
    public static HttpOutcome WithoutValue<TStored>(this HttpOutcome<TStored> outcome) => new()
    {
        Kind = outcome.Kind,
        StatusCode = outcome.StatusCode,
        Location = outcome.Location,
        ValidationErrors = outcome.ValidationErrors,
        ProblemCode = outcome.ProblemCode,
        Message = outcome.Message
    };

    /// <summary>Finds the values of a form in what a read returned, and keeps its entity tag. A read without them is not found.</summary>
    /// <param name="outcome">The outcome of the read.</param>
    /// <param name="find">Returns the values of the form, or null when the read does not contain the record.</param>
    /// <typeparam name="TStored">What the API returns.</typeparam>
    /// <typeparam name="TRequest">The values that the form sends.</typeparam>
    public static HttpOutcome<TRequest> Find<TStored, TRequest>(this HttpOutcome<TStored> outcome, Func<TStored, TRequest?> find)
        where TRequest : class
    {
        if (outcome is not { Kind: HttpOutcomeKind.Succeeded, Value: { } stored })
        {
            return new HttpOutcome<TRequest>
            {
                Kind = outcome.Kind,
                StatusCode = outcome.StatusCode
            };
        }

        return find(stored) is { } found
            ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, found) with
            {
                ETag = outcome.ETag
            }
            : HttpOutcomeMapper.Status<TRequest>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
    }
}
