using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Infrastructure.Payments;

/// <summary>Persists payment accounts as protected rows.</summary>
/// <param name="context">The write database context.</param>
/// <param name="protection">Protects and unprotects account state.</param>
internal sealed class PaymentAccountStore(AdminWriteDbContext context, PaymentProtection protection) : IPaymentAccountStore
{
    /// <summary>Returns the account, or null when not found.</summary>
    public async Task<PaymentAccount?> GetById(Guid id, CancellationToken ct)
    {
        var row = await context.Set<PaymentAccountRow>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        return row is null ? null : Decode(row);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<PaymentAccount> Items, PageWindow Window)> ListPage(
        int? page, int pageSize, bool verifiedOnly, CancellationToken ct)
    {
        var query = context.Set<PaymentAccountRow>().AsNoTracking();
        if (verifiedOnly)
        {
            query = query.Where(row => row.Status == PaymentAccountStatus.Verified);
        }

        var total = await query.CountAsync(ct);
        var window = PageWindow.Create(page, pageSize, total);
        var rows = await query.OrderBy(row => row.Id).Skip(window.Skip).Take(window.Take).ToArrayAsync(ct);
        return ([.. rows.Select(Decode)], window);
    }

    /// <inheritdoc />
    public void Add(PaymentAccount account)
    {
        var row = new PaymentAccountRow { Id = account.Id, Version = account.Version };
        Write(account, row, account.Version);
        context.Add(row);
    }

    /// <inheritdoc />
    public void Save(PaymentAccount account)
    {
        var entry = TrackAsRead(account);
        Write(account, entry.Entity, account.Version + 1); // WHY: The save raises the version of the row to the same number.
        entry.State = EntityState.Modified;
    }

    /// <inheritdoc />
    public void RequireUnchanged(PaymentAccount account) => TrackAsRead(account).RequireUnchanged();

    // The account was read without tracking, so the save compares the stored version with the version of the account itself.
    private EntityEntry<PaymentAccountRow> TrackAsRead(PaymentAccount account)
    {
        var entry = context.Set<PaymentAccountRow>().Local.FindEntry(account.Id) ?? context.Attach(new PaymentAccountRow { Id = account.Id });
        var version = entry.Property(row => row.Version);
        version.OriginalValue = account.Version;
        version.CurrentValue = account.Version;
        return entry;
    }

    // The protected state repeats the version of its row, so an older state copied into a newer row is refused when it is read.
    private void Write(PaymentAccount account, PaymentAccountRow row, long version)
    {
        row.Revision = account.Current.Number;
        row.Status = account.Status;
        var state = account.ExportState() with
        {
            Version = version
        };
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(state, PaymentPersistenceJsonContext.Default.PaymentAccountState);
        try
        {
            row.ProtectedState = protection.Accounts.Protect(account.Id.ToString("N"), plaintext);
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
        foreach (var item in account.GetDomainEvents().OfType<PaymentAccountLifecycleDomainEvent>())
        {
            context.Add(new PaymentAuditRow
            {
                Id = item.Id,
                ResourceId = item.AccountId,
                Revision = item.Revision,
                ActorId = item.ActorId,
                OccurredAt = item.OccurredAt,
                Operation = "AccountLifecycle",
                Reason = item.Reason.ToString(),
                SelfApproved = item.SelfApproved,
                ActiveStaffCount = item.ActiveStaffCount
            });
        }
        account.ClearDomainEvents();
    }

    /// <summary>Stages an audit row for a sensitive access to the account by the actor.</summary>
    public void AuditAccess(PaymentAccount account, string actorId, DateTimeOffset now) => context.Add(new PaymentAuditRow
    {
        Id = Guid.CreateVersion7(),
        ResourceId = account.Id,
        Revision = account.Current.Number,
        ActorId = actorId,
        OccurredAt = now,
        Operation = "AccountSensitiveAccess",
        Reason = PaymentAccountReason.SensitiveAccess.ToString(),
        SelfApproved = false
    });

    private PaymentAccount Decode(PaymentAccountRow row)
    {
        var plaintext = protection.Accounts.Unprotect(row.Id.ToString("N"), row.ProtectedState);
        try
        {
            var state = JsonSerializer.Deserialize(plaintext, PaymentPersistenceJsonContext.Default.PaymentAccountState);
            var restored = PaymentAccount.Restore(state);
            if (restored.IsFailure || restored.Value.Id != row.Id || restored.Value.Version != row.Version
                || restored.Value.Current.Number != row.Revision || restored.Value.Status != row.Status)
            {
                throw new CryptographicException("Protected payment account state is invalid.");
            }
            return restored.Value;
        }
        finally { CryptographicOperations.ZeroMemory(plaintext); }
    }
}
