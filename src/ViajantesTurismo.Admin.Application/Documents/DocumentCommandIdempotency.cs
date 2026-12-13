using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Runs document commands that return a document identifier once per operation key.</summary>
/// <param name="runner">Claims the operation key and repeats the stored identifier.</param>
public sealed class DocumentCommandIdempotency(IdempotentCommandRunner runner)
{
    /// <summary>The scope prefix shared by every document idempotency entry.</summary>
    public const string ScopePrefix = "admin.documents.";

    /// <summary>How long a document idempotency entry can replay, matching the unfinalized draft retention period.</summary>
    public static readonly TimeSpan ReplayWindow = TimeSpan.FromDays(DocumentLimits.DraftRetentionDays);

    /// <summary>Creates the validation error for a required document operation key.</summary>
    /// <returns>The stable required-key validation problem.</returns>
    public static Result RequiredKeyError() => InvalidField.Required("Idempotency-Key");

    /// <summary>Creates the key persisted for a caller key, so the caller's raw value is never stored.</summary>
    /// <param name="key">The caller-supplied key.</param>
    /// <returns>The uppercase SHA-256 hex digest of the UTF-8 encoded key.</returns>
    public static IdempotencyKey DigestKey(IdempotencyKey key) =>
        IdempotencyKey.From(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key.Value))));

    /// <summary>Creates the persisted request fingerprint for a document template and version.</summary>
    /// <param name="templateId">The unchanged, nonblank template identifier.</param>
    /// <param name="templateVersion">The unchanged, nonblank template version.</param>
    /// <returns>The uppercase SHA-256 hash of the UTF-8 encoded, invariant UTF-16 length frames.</returns>
    /// <exception cref="ArgumentNullException">A template argument is null.</exception>
    /// <exception cref="ArgumentException">A template argument is empty or whitespace.</exception>
    public static string CreateRequestFingerprint(string templateId, string templateVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateId);
        ArgumentException.ThrowIfNullOrWhiteSpace(templateVersion);
        var source = string.Create(CultureInfo.InvariantCulture, $"{templateId.Length}:{templateId}:{templateVersion.Length}:{templateVersion}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
    }

    /// <summary>
    /// Generates a document once per operation key, or repeats the identifier that an identical request created. The claim, the
    /// document and the completion belong to the transaction of the command, so a failed generation leaves the key free.
    /// </summary>
    /// <param name="command">The command that records a reused key as a rejection.</param>
    /// <param name="operation">The operation key, its meaningful inputs and its owner.</param>
    /// <param name="generate">Generates and stores the document.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The document identifier, or why the document was not generated.</returns>
    internal async ValueTask<Result<Guid>> Execute(
        DocumentRejectionAuditedCommand<Result<Guid>> command,
        DocumentCommandOperation operation,
        Func<CancellationToken, ValueTask<Result<Guid>>> generate,
        CancellationToken ct)
    {
        command.ClearRejectionAudit();
        if (operation.Key == default)
        {
            return RequiredKeyError().ConvertError<Guid>();
        }

        if (command.AuditContext is null)
        {
            return DocumentAuditErrors.AuditContextRequired().ConvertError<Guid>();
        }

        var generated = false;
        var result = await runner.Execute(
            new IdempotencyOperation(operation.Scope, DigestKey(operation.Key)),
            CreateRequestFingerprint(operation.TemplateId, operation.TemplateVersion),
            operation.LineageId?.ToString("N"),
            async ct =>
            {
                generated = true;
                return await generate(ct);
            },
            ct);
        if (!generated && result.Status == ResultStatus.Conflict)
        {
            command.DeferRejectionAudit(operation.KeyConflict);
        }

        return result;
    }
}
