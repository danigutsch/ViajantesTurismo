using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Import;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Customers.Import;

/// <summary>Named expectations about CSV documents and the refusal to build one.</summary>
internal static class CsvDocumentAssertions
{
    /// <summary>Asserts the headers FirstName, LastName and Email and the one row John Doe with his email.</summary>
    public static void ShouldHoldOnlyJohnDoe(this CsvDocument document)
    {
        document.Headers.Count.ShouldBe(3);
        document.Headers[0].ShouldBe("FirstName");
        document.Headers[1].ShouldBe("LastName");
        document.Headers[2].ShouldBe("Email");

        var row = document.Rows.ShouldHaveSingleItem();
        row[0].ShouldBe("John");
        row[1].ShouldBe("Doe");
        row[2].ShouldBe("john.doe@example.com");
    }

    /// <summary>Asserts that no document was built and the error detail contains the text.</summary>
    public static void ShouldBeRefusedWith(this Result<CsvDocument> result, string detail)
    {
        result.IsSuccess.ShouldBeFalse();
        result.ErrorDetails.ShouldNotBeNull();
        result.ErrorDetails.Detail.ShouldContain(detail, StringComparison.Ordinal);
    }
}
