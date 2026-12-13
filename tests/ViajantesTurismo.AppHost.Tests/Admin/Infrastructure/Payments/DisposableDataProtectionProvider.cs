using Microsoft.AspNetCore.DataProtection;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>A data protection provider that records whether its owner disposed it.</summary>
internal sealed class DisposableDataProtectionProvider : IDataProtectionProvider, IDisposable
{
    private readonly EphemeralDataProtectionProvider inner = new();

    /// <summary>Whether the provider was disposed.</summary>
    public bool Disposed
    {
        get; private set;
    }

    /// <inheritdoc />
    public IDataProtector CreateProtector(string purpose) => inner.CreateProtector(purpose);

    /// <inheritdoc />
    public void Dispose() => Disposed = true;
}
