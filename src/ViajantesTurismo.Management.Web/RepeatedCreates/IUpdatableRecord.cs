using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Is a record whose update endpoint takes every value of its create form.</summary>
/// <typeparam name="TRequest">The values that the form sends.</typeparam>
internal interface IUpdatableRecord<TRequest> : ICreatedRecord<TRequest>
    where TRequest : class
{
    /// <summary>Replaces the stored record with the values of the form.</summary>
    /// <param name="request">The current values of the form.</param>
    /// <param name="ct">Cancels the request.</param>
    Task<HttpOutcome> Update(TRequest request, CancellationToken ct);
}
