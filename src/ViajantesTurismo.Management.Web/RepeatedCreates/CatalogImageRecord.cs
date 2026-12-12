using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Is one image of the upload page. The file of an entry never changes, and no plain update endpoint takes its text.</summary>
/// <param name="upload">Uploads the file with the current text.</param>
internal sealed class CatalogImageRecord(Func<CancellationToken, Task<HttpOutcome<CatalogMediaImageDto>>> upload) : ICreatedRecord<CatalogImageText>
{
    private CatalogMediaImageDto? _stored;

    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CatalogImageText request, CancellationToken ct)
    {
        var outcome = await upload(ct);
        _stored = outcome.Value;
        return new HttpOutcome
        {
            Kind = outcome.Kind,
            StatusCode = outcome.StatusCode,
            Location = outcome.Location
        };
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogImageText>> ReadStored(CatalogImageText request, CancellationToken ct) =>
        // The answer to a repeated upload contains the stored image, so there is nothing more to read.
        Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogImageText(_stored?.AltText, _stored?.Caption)));

    /// <inheritdoc />
    public bool AreSame(CatalogImageText first, CatalogImageText second) => Comparable(first) == Comparable(second);

    private static CatalogImageText Comparable(CatalogImageText text) => new(ComparableText.Line(text.AltText), ComparableText.Line(text.Caption));
}
