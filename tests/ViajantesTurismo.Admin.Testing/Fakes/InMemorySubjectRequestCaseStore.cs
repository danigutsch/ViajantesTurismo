using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Keeps data-subject request cases in memory; added cases are visible immediately, as after a save.</summary>
public sealed class InMemorySubjectRequestCaseStore : ISubjectRequestCaseStore
{
    private readonly List<SubjectRequestCase> _cases = [];

    /// <summary>Gets the stored cases in insertion order.</summary>
    public IReadOnlyList<SubjectRequestCase> Cases => _cases.AsReadOnly();

    /// <inheritdoc />
    public void Add(SubjectRequestCase subjectCase)
    {
        ArgumentNullException.ThrowIfNull(subjectCase);
        _cases.Add(subjectCase);
    }

    /// <inheritdoc />
    public Task<SubjectRequestCase?> GetById(Guid id, CancellationToken ct) =>
        Task.FromResult(_cases.SingleOrDefault(subjectCase => subjectCase.Id == id));
}
