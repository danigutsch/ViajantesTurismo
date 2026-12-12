using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Keeps payment accounts in memory; a saved account is visible immediately, as after a commit.</summary>
internal sealed class InMemoryPaymentAccountStore : IPaymentAccountStore
{
    private readonly List<PaymentAccount> _accounts = [];

    /// <summary>Gets every account in the store.</summary>
    public IReadOnlyList<PaymentAccount> Stored => _accounts;

    /// <summary>Gets the accounts passed to <c>Save</c>, in call order.</summary>
    public List<PaymentAccount> Saved { get; } = [];

    /// <summary>Gets the accounts that must not change before the save, in call order.</summary>
    public List<PaymentAccount> RequiredUnchanged { get; } = [];

    /// <inheritdoc />
    public void Add(PaymentAccount account) => _accounts.Add(account);

    /// <inheritdoc />
    public Task<PaymentAccount?> GetById(Guid id, CancellationToken ct) => Task.FromResult(_accounts.SingleOrDefault(account => account.Id == id));

    /// <inheritdoc />
    public Task<(IReadOnlyList<PaymentAccount> Items, PageWindow Window)> ListPage(int? page, int pageSize, bool verifiedOnly, CancellationToken ct)
    {
        var matching = _accounts.Where(account => !verifiedOnly || account.Status == PaymentAccountStatus.Verified).ToArray();
        var window = PageWindow.Create(page, pageSize, matching.Length);
        return Task.FromResult<(IReadOnlyList<PaymentAccount>, PageWindow)>(([.. matching.Skip(window.Skip).Take(window.Take)], window));
    }

    /// <inheritdoc />
    public void Save(PaymentAccount account) => Saved.Add(account);

    /// <inheritdoc />
    public void RequireUnchanged(PaymentAccount account) => RequiredUnchanged.Add(account);

    /// <summary>Always throws because the command handlers under test never read sensitive account details.</summary>
    public void AuditAccess(PaymentAccount account, string actorId, DateTimeOffset now) =>
        throw new InvalidOperationException("A payment command must not audit sensitive account access.");
}
