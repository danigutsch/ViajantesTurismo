using Microsoft.AspNetCore.Mvc;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Customers.Import;

/// <summary>Named expectations about refused customer import uploads.</summary>
internal static class CustomerImportRejectionAssertions
{
    /// <summary>Asserts the problem details that do not tell why an upload was refused.</summary>
    public static void ShouldBeTheGenericFileRejection(this ProblemDetails? problem)
    {
        problem.ShouldNotBeNull();
        problem.Title.ShouldBe("Invalid customer import file.");
        problem.Detail.ShouldBe("Upload a CSV file that meets the documented import requirements.");
    }

    /// <summary>Asserts that the content was refused because the scanner could not answer.</summary>
    public static void ShouldFailClosed(this Result<ReadOnlyMemory<byte>> result)
    {
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Unavailable);
        result.ErrorDetails.ShouldNotBeNull();
        result.ErrorDetails.Detail.ShouldBe("Customer import scanner is unavailable.");
    }
}
