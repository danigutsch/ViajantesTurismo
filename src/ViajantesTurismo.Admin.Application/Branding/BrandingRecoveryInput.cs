namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Normalizes the operator text and subject of a recovery request before it reaches the fence or the audit.</summary>
internal static class BrandingRecoveryInput
{
    /// <summary>Trims required operator text and accepts it only when it is present, bounded and free of NUL characters.</summary>
    /// <param name="value">The submitted text.</param>
    /// <param name="normalized">The trimmed text when valid.</param>
    /// <returns><see langword="true" /> when the text can be stored.</returns>
    public static bool TryNormalizeText(string? value, out string normalized)
    {
        normalized = value?.Trim() ?? string.Empty;
        return normalized.Length is > 0 and <= BrandingRecoveryLimits.MaxTextLength
            && !normalized.Contains('\0', StringComparison.Ordinal);
    }

    /// <summary>Gets whether the authenticated subject can be recorded as the actor.</summary>
    /// <param name="actorId">The subject identifier.</param>
    /// <returns><see langword="true" /> when it is present and bounded.</returns>
    public static bool IsRecordableActor(string? actorId) =>
        !string.IsNullOrWhiteSpace(actorId) && actorId.Length <= BrandingRecoveryLimits.MaxActorIdLength;
}
