using System.Reflection;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using SharedKernel.Tabular;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Api.Errors;

/// <summary>Builds the error documentation entries from the generated Admin error catalogs.</summary>
internal static class ErrorDocumentationCatalog
{
    /// <summary>Gets the assemblies whose generated error catalogs the Admin API documents.</summary>
    public static IReadOnlyList<Assembly> Assemblies { get; } = [typeof(TourErrors).Assembly, typeof(IQueryService).Assembly, typeof(CsvDocument).Assembly];

    /// <summary>Reads the generated catalogs of the assemblies as documentation entries ordered by identifier.</summary>
    /// <param name="assemblies">The assemblies whose generated catalogs are documented.</param>
    /// <returns>The documentation entries, ordered by identifier using ordinal comparison.</returns>
    /// <exception cref="InvalidOperationException">Thrown when two catalog entries share an identifier.</exception>
    public static IReadOnlyList<GetErrorDocumentationDto> Read(IEnumerable<Assembly> assemblies) =>
    [
        .. ResultErrorCatalog.Read(assemblies).Select(static entry => new GetErrorDocumentationDto
        {
            Identifier = entry.Identifier,
            DocumentationPath = entry.DocumentationPath,
            ProviderType = entry.ProviderType,
            MemberName = entry.MemberName,
            Status = entry.Status.ToString(),
            HttpStatusCode = entry.Status.ToHttpStatusCode(),
            Code = entry.Code,
            DetailTemplate = entry.DetailTemplate,
            Summary = entry.Summary,
        }),
    ];
}
