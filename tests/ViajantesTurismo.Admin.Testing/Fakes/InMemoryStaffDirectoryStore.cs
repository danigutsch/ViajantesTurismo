using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Keeps staff members in memory; added members are visible immediately, as after a save.</summary>
public sealed class InMemoryStaffDirectoryStore : IStaffDirectoryStore
{
    private readonly StaffDirectory _directory = StaffDirectory.Create();
    private readonly List<StaffMember> _members = [];

    /// <summary>Gets the stored members in insertion order.</summary>
    public IReadOnlyList<StaffMember> Members => _members.AsReadOnly();

    /// <inheritdoc />
    public Task<StaffDirectory?> GetDirectory(CancellationToken ct) => Task.FromResult(_members.Count > 0 ? _directory : null);

    /// <inheritdoc />
    public Task<IReadOnlyList<StaffTenure>> GetTenures(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<StaffTenure>>(
            [.. _members.Select(member => new StaffTenure(member.SubjectId, member.RegisteredAt, member.IsActive ? null : member.DeactivatedAt))]);

    /// <inheritdoc />
    public Task<StaffMember?> GetById(Guid id, CancellationToken ct) =>
        Task.FromResult(_members.SingleOrDefault(member => member.Id == id));

    /// <inheritdoc />
    public Task<StaffMember?> FindBySubject(string subjectId, CancellationToken ct) =>
        Task.FromResult(_members.SingleOrDefault(member => string.Equals(member.SubjectId, subjectId, StringComparison.Ordinal)));

    /// <summary>Does nothing: the directory appears with its first member.</summary>
    public void Add(StaffDirectory directory)
    {
    }

    /// <inheritdoc />
    public void Add(StaffMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        _members.Add(member);
    }
}
