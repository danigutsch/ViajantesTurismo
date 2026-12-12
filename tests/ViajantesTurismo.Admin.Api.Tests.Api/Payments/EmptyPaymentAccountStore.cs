using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Payment account store with no accounts that fails on any write or audit.</summary>
internal sealed class EmptyPaymentAccountStore : IPaymentAccountStore
{
    /// <summary>Returns no account.</summary>
    public Task<PaymentAccount?> GetById(Guid id, CancellationToken ct) => Task.FromResult<PaymentAccount?>(null);
    /// <inheritdoc />
    public Task<(IReadOnlyList<PaymentAccount> Items, PageWindow Window)> ListPage(int? page, int pageSize, bool verifiedOnly, CancellationToken ct) =>
        Task.FromResult<(IReadOnlyList<PaymentAccount>, PageWindow)>(([], PageWindow.Create(page, pageSize, 0)));
    /// <summary>Always throws because the HTTP boundary test must not persist.</summary>
    public void Add(PaymentAccount account) => throw new InvalidOperationException("Unexpected persistence in HTTP boundary test.");
    /// <summary>Always throws because the HTTP boundary test must not persist.</summary>
    public void Save(PaymentAccount account) => throw new InvalidOperationException("Unexpected persistence in HTTP boundary test.");
    /// <summary>Always throws because the HTTP boundary test must not persist.</summary>
    public void RequireUnchanged(PaymentAccount account) => throw new InvalidOperationException("Unexpected persistence in HTTP boundary test.");
    /// <summary>Always throws because the HTTP boundary test must not audit.</summary>
    public void AuditAccess(PaymentAccount account, string actorId, DateTimeOffset now) => throw new InvalidOperationException("Unexpected audit in HTTP boundary test.");
}
