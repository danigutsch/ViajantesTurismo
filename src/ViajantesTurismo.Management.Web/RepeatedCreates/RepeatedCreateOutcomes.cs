using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Reads the outcomes of a create that the API already has.</summary>
internal static class RepeatedCreateOutcomes
{
    /// <summary>Returns whether the API already has the record. No other conflict has a location.</summary>
    /// <param name="outcome">The outcome of a create.</param>
    public static bool AlreadyExisted(this HttpOutcome outcome) => outcome is { Kind: HttpOutcomeKind.Conflict, Location: not null };

    /// <summary>Finds the values of a form in what a read returned. A read without them is not found.</summary>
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
            ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, found)
            : HttpOutcomeMapper.Status<TRequest>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
    }
}
