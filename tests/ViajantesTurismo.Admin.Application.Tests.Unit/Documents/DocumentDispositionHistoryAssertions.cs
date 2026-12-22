using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Assertions on the refusals of the document disposition history.</summary>
internal static class DocumentDispositionHistoryAssertions
{
    /// <summary>Asserts the refusal of an export whose authentication failed.</summary>
    /// <param name="result">The refused import.</param>
    public static void ShouldBeRefusedAsAuthenticationFailed(this Result<DocumentDispositionHistorySnapshot> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportAuthenticationFailed().ConvertError<DocumentDispositionHistorySnapshot>());

    /// <summary>Asserts the refusal of an export signed with an unknown key.</summary>
    /// <param name="result">The refused import.</param>
    public static void ShouldBeRefusedAsSigningKeyUnknown(this Result<DocumentDispositionHistorySnapshot> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportSigningKeyUnknown().ConvertError<DocumentDispositionHistorySnapshot>());

    /// <summary>Asserts the refusal of an export in an unsupported format.</summary>
    /// <param name="result">The refused import.</param>
    public static void ShouldBeRefusedAsFormatUnsupported(this Result<DocumentDispositionHistorySnapshot> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportFormatUnsupported().ConvertError<DocumentDispositionHistorySnapshot>());

    /// <summary>Asserts the refusal of an export that failed its integrity check.</summary>
    /// <param name="result">The refused import.</param>
    public static void ShouldBeRefusedAsIntegrityFailed(this Result<DocumentDispositionHistorySnapshot> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportIntegrityFailed().ConvertError<DocumentDispositionHistorySnapshot>());

    /// <summary>Asserts the refusal of an export that holds an invalid entry.</summary>
    /// <param name="result">The refused import.</param>
    public static void ShouldBeRefusedAsInvalidEntry(this Result<DocumentDispositionHistorySnapshot> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionHistorySnapshot>());

    /// <summary>Asserts the refusal of an export whose entries disagree.</summary>
    /// <param name="result">The refused import.</param>
    public static void ShouldBeRefusedAsInconsistent(this Result<DocumentDispositionHistorySnapshot> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.ExportInconsistent().ConvertError<DocumentDispositionHistorySnapshot>());

    /// <summary>Asserts the refusal of an entry that is invalid.</summary>
    /// <param name="result">The refused entry.</param>
    public static void ShouldBeRefusedAsInvalidEntry(this Result<DocumentDispositionEntry> result) =>
        result.ShouldBe(DocumentDispositionHistoryErrors.InvalidEntry().ConvertError<DocumentDispositionEntry>());
}
