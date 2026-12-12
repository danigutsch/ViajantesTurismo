using System.Net;
using SharedKernel.Testing.Contracts;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

/// <summary>Builds clients of a Catalog API that answers every write with a coded conflict, and the requests they send.</summary>
internal static class CatalogConflictResponses
{
    /// <summary>The images of a tour, as the API lists them.</summary>
    public const string TourImagesJson = """
        [{
          "id":"33333333-3333-3333-3333-333333333333",
          "responsiveVariants":[],
          "altText":"Cyclist on a mountain pass",
          "isDecorative":false,
          "requiresHumanReview":true,
          "isAiGenerated":false
        }]
        """;

    /// <summary>The stored public content entry.</summary>
    public const string ContentJson = """
        {
          "id":"01980000-0000-7000-8000-000000000001",
          "key":"HOME.HERO",
          "sourceLanguage":"en-US",
          "variants":[{"language":"en-US","title":"Welcome","body":"Ride with us","requiresHumanReview":false}],
          "publicationState":"Draft"
        }
        """;

    /// <summary>The identifier of the image in <see cref="TourImagesJson" />.</summary>
    public static Guid StoredImageId { get; } = Guid.Parse("33333333-3333-3333-3333-333333333333");

    /// <summary>Answers writes with a conflict that carries the code, and reads with the given response.</summary>
    /// <param name="code">The conflict code, as the problem-code handler reports it.</param>
    /// <param name="read">Answers a read; null when the client must not read.</param>
    public static HttpClient CreateClient(string code, Func<HttpResponseMessage>? read = null) =>
        ContractHttpClientTestHelper.CreateClient(request =>
        {
            if (request.Method == HttpMethod.Get)
            {
                return (read ?? throw new InvalidOperationException("Unexpected read."))();
            }

            request.Options.Set(ApiProblemCodes.ConflictCode, code);
            return new HttpResponseMessage(HttpStatusCode.Conflict);
        });

    /// <summary>Creates an upload with the identifier.</summary>
    public static CatalogTourImageUploadRequest CreateUpload(Guid imageId, Stream content) =>
        new(imageId, content, content.Length, "mountain.jpg", "image/jpeg", "Cyclist on a mountain pass", null);

    /// <summary>Creates a content entry.</summary>
    public static UpsertPublicContentRequest CreateContent() =>
        new()
        {
            Id = Guid.CreateVersion7(),
            SourceLanguage = PublicContentLanguageTags.EnglishUnitedStates
        };
}
