using System.Text.Json.Serialization.Metadata;
using SharedKernel.Integrity;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Fingerprints meaningful typed inputs with canonical decimal numbers and no retained financial payload.</summary>
internal static class PaymentCommandFingerprint
{
    /// <summary>Creates an idempotency fingerprint from booking, optional target, actor and canonicalized input.</summary>
    public static string Create<T>(Guid bookingId, Guid? targetId, string actorId, T input, JsonTypeInfo<T> type)
    {
        using var hash = FramedHash.Sha256();
        return hash.Append(bookingId.ToString("N"))
            .Append(targetId?.ToString("N") ?? string.Empty)
            .Append(actorId)
            .AppendCanonicalJson(input, type)
            .FinishHex();
    }
}
