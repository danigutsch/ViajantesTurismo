using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>
/// Keeps what one create form sent, so that a form sent again after a lost reply never reports later edits as saved.
/// Use one instance for each record identifier.
/// </summary>
/// <typeparam name="TRequest">The values that the form sends.</typeparam>
internal sealed class RepeatedCreate<TRequest>
    where TRequest : class
{
    private readonly List<TRequest> _sent = [];
    private Uri? _location;

    /// <summary>Gets whether the latest values of the form are stored.</summary>
    public RepeatedCreateStatus Status
    {
        get; private set;
    }

    /// <summary>Gets whether the API has an earlier version of the record, so the next submit of an updatable record saves changes.</summary>
    public bool HasEarlierVersion => Status != RepeatedCreateStatus.None;

    /// <summary>Creates the record. When an earlier version is known and the API can update the record, saves the changes to it instead.</summary>
    /// <param name="request">The current values of the form.</param>
    /// <param name="record">The record of the form.</param>
    /// <param name="ct">Cancels the request.</param>
    /// <returns>
    /// A success when the API stores the current values, also when an earlier attempt stored them. A conflict with a location when
    /// the API stores other values: <see cref="Status"/> then says why. Any other outcome is the failure of the request.
    /// </returns>
    public async Task<HttpOutcome> Submit(TRequest request, ICreatedRecord<TRequest> record, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(record);

        return HasEarlierVersion && record is IUpdatableRecord<TRequest> updatable
            ? await SaveChanges(request, updatable, ct)
            : await Create(request, record, ct);
    }

    private async Task<HttpOutcome> Create(TRequest request, ICreatedRecord<TRequest> record, CancellationToken ct)
    {
        Status = RepeatedCreateStatus.None;
        Remember(request, record);
        var outcome = await record.Create(request, ct);
        if (!outcome.AlreadyExisted())
        {
            return outcome;
        }

        _location = outcome.Location;
        if (_sent.Count == 1)
        {
            // Every attempt sent these values, so they are the stored ones.
            return Stored();
        }

        // More than one version was sent, and only the API knows which one it stored.
        var stored = await record.ReadStored(request, ct);
        if (stored is not { Kind: HttpOutcomeKind.Succeeded, Value: { } current })
        {
            Status = RepeatedCreateStatus.ChangesNotSaved;
            return outcome;
        }

        return Compare(request, current, record) ?? outcome;
    }

    private async Task<HttpOutcome> SaveChanges(TRequest request, IUpdatableRecord<TRequest> record, CancellationToken ct)
    {
        Status = RepeatedCreateStatus.ChangesNotSaved;
        var stored = await record.ReadStored(request, ct);
        if (stored is not { Kind: HttpOutcomeKind.Succeeded, Value: { } current })
        {
            return new HttpOutcome
            {
                Kind = stored.Kind,
                StatusCode = stored.StatusCode
            };
        }

        if (Compare(request, current, record) is { } saved)
        {
            return saved;
        }

        if (Status == RepeatedCreateStatus.ChangedByOthers)
        {
            return new HttpOutcome
            {
                Kind = HttpOutcomeKind.Conflict,
                StatusCode = HttpStatusCode.Conflict,
                Location = _location
            };
        }

        // The reply to the update can be lost too. The next read then finds these values, which nobody else wrote.
        Remember(request, record);
        var outcome = await record.Update(request, ct);
        return outcome.Kind == HttpOutcomeKind.Succeeded ? Stored() : outcome;
    }

    private HttpOutcome? Compare(TRequest request, TRequest current, ICreatedRecord<TRequest> record)
    {
        if (record.AreSame(current, request))
        {
            return Stored();
        }

        Status = record is not IUpdatableRecord<TRequest> || WasSent(current, record)
            ? RepeatedCreateStatus.ChangesNotSaved
            : RepeatedCreateStatus.ChangedByOthers;
        return null;
    }

    private HttpOutcome Stored()
    {
        Status = RepeatedCreateStatus.None;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, _location);
    }

    private void Remember(TRequest request, ICreatedRecord<TRequest> record)
    {
        if (!WasSent(request, record))
        {
            _sent.Add(request);
        }
    }

    private bool WasSent(TRequest values, ICreatedRecord<TRequest> record) => _sent.Exists(sent => record.AreSame(sent, values));
}
