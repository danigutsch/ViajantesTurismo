using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Sends the record of a create form to its API.</summary>
/// <typeparam name="TRequest">The values that the form sends.</typeparam>
internal interface ICreatedRecord<TRequest> : IStoredRecord<TRequest>
    where TRequest : class
{
    /// <summary>Sends the create.</summary>
    /// <param name="request">The current values of the form.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>The outcome. When the API already has the record, a conflict with the location of that record.</returns>
    Task<HttpOutcome> Create(TRequest request, CancellationToken ct);
}
