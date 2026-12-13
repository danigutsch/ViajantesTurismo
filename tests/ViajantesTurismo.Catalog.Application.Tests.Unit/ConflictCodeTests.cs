using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Covers the conflicts that a caller has to tell from any other conflict.</summary>
public sealed class ConflictCodeTests
{
    public static TheoryData<ResultError?, string> CodedConflicts => new()
    {
        { CreationErrors.AlreadyCreated().ErrorDetails, ApiProblemCodes.AlreadyCreated },
        { PublicContentErrors.KeyAlreadyUsed().ErrorDetails, ApiProblemCodes.ContentKeyInUse },
        { PublicContentErrors.KeyCannotChange().ErrorDetails, ApiProblemCodes.ContentKeyCannotChange },
        { PublicContentErrors.VersionRequired().ErrorDetails, ApiProblemCodes.PreconditionRequired },
        { PhotoCreditErrors.VersionRequired().ErrorDetails, ApiProblemCodes.PreconditionRequired },
        { PhotoCreditErrors.ChangedSinceRead().ErrorDetails, ApiProblemCodes.ConcurrencyConflict },
        { PhotoCreditErrors.RecordedMeanwhile().ErrorDetails, ApiProblemCodes.ConcurrencyConflict },
        { CatalogTourErrors.SlugInUse().ErrorDetails, ApiProblemCodes.TourSlugInUse }
    };

    [Theory]
    [MemberData(nameof(CodedConflicts))]
    public void A_conflict_carries_the_code_that_the_clients_read(ResultError? error, string expected)
    {
        // Act
        var code = error.ShouldNotBeNull().Code;

        // Assert
        code.ShouldBe(expected);
    }
}
