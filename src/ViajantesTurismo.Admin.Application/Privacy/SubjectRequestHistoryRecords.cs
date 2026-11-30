using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Privacy;

/// <summary>
/// Writes the changes a command made to a data-subject request case into the disposition history, in the transaction that
/// saves the case, so a restore replay can bring the case to its recorded state. A change that cannot form its entry is a
/// programming error.
/// </summary>
internal static class SubjectRequestHistoryRecords
{
    /// <summary>Stages one history entry for every change made to the case since the last call.</summary>
    /// <param name="history">The disposition history.</param>
    /// <param name="subjectCase">The changed case.</param>
    public static void Record(IDocumentDispositionHistoryStore history, SubjectRequestCase subjectCase)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(subjectCase);

        foreach (var change in subjectCase.TakeUnrecordedChanges())
        {
            var entry = DocumentDispositionEntry.SubjectRequestChanged(change);
            history.Add(entry.IsSuccess
                ? entry.Value
                : throw new InvalidOperationException("A data-subject request change could not form its disposition history entry."));
        }
    }
}
