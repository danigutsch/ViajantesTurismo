using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Sends the record of a create form to its API, and reads what the API stored for it.</summary>
/// <typeparam name="TRequest">The values that the form sends.</typeparam>
internal interface ICreatedRecord<TRequest>
    where TRequest : class
{
    /// <summary>Sends the create.</summary>
    /// <param name="request">The current values of the form.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The outcome. When the API already has the record, a conflict with the location of that record.</returns>
    Task<HttpOutcome> Create(TRequest request, CancellationToken ct);

    /// <summary>Reads the stored record as the values that a form would send for it.</summary>
    /// <param name="request">The current values of the form.</param>
    /// <param name="ct">Cancels the request.</param>
    Task<HttpOutcome<TRequest>> ReadStored(TRequest request, CancellationToken ct);

    /// <summary>Returns whether the API stores the same record for both, so a difference that the API removes does not count.</summary>
    /// <param name="first">The values of a form or of a stored record.</param>
    /// <param name="second">The values of a form or of a stored record.</param>
    bool AreSame(TRequest first, TRequest second);
}
