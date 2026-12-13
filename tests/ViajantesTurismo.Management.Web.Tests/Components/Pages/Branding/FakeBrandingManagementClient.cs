using System.Net;
using System.Net.Http.Headers;
using SharedKernel.HttpClients;
using ViajantesTurismo.Branding.Contracts.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Branding;

/// <summary>Configurable in-memory fake of the branding management client for page tests.</summary>
internal sealed class FakeBrandingManagementClient : IBrandingManagementClient
{
    /// <summary>Source epoch reported in entity tags and returned settings.</summary>
    public Guid SourceEpoch { get; } = Guid.CreateVersion7();

    /// <summary>Source revision reported in entity tags; incremented after each successful save.</summary>
    public long SourceRevision { get; set; } = 1;

    /// <summary>Status returned by the next saves instead of storing the settings.</summary>
    public HttpStatusCode? SaveFailureStatus
    {
        get; set;
    }

    /// <summary>Entity tag received by the latest save call.</summary>
    public string? SavedEntityTag
    {
        get; private set;
    }

    /// <summary>Number of successful settings reads.</summary>
    public int GetCount
    {
        get; private set;
    }

    /// <summary>Branding settings returned by reads and replaced by successful saves.</summary>
    public BrandingSettingsDto Branding { get; set; } = CreateDefaultBranding();

    /// <summary>Gate awaited by a settings read before it answers.</summary>
    public Task LoadGate { get; set; } = Task.CompletedTask;

    /// <summary>Gate awaited by a settings save before it answers.</summary>
    public Task SaveGate { get; set; } = Task.CompletedTask;

    /// <summary>Gate awaited by a logo upload or removal, after the request was recorded and before it answers.</summary>
    public Task LogoGate { get; set; } = Task.CompletedTask;

    /// <summary>When true, reads return an empty-body outcome.</summary>
    public bool ReturnEmptyGetResponse
    {
        get; set;
    }

    /// <summary>When true, reads after a successful save return an empty-body outcome.</summary>
    public bool ReturnEmptyGetResponseAfterSave
    {
        get; set;
    }

    /// <summary>When true, saves return an empty-body outcome.</summary>
    public bool ReturnEmptySaveResponse
    {
        get; set;
    }

    /// <summary>When true, saves return a malformed 400 body outcome.</summary>
    public bool ReturnMalformedValidationProblem
    {
        get; set;
    }

    /// <summary>When set, saves return a validation problem carrying these errors.</summary>
    public IReadOnlyDictionary<string, string[]>? ValidationErrors
    {
        get; set;
    }

    /// <summary>Settings captured by the latest successful save, or null if none succeeded.</summary>
    public BrandingSettingsDto? SavedBranding
    {
        get; private set;
    }

    /// <summary>Returns the current branding with an entity tag, or an empty-body outcome when configured.</summary>
    public async Task<HttpOutcome<BrandingManagementDocument>> GetSettings(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await LoadGate.WaitAsync(ct);
        if (ReturnEmptyGetResponse || (ReturnEmptyGetResponseAfterSave && SavedBranding is not null))
        {
            return HttpOutcomeMapper.Status<BrandingManagementDocument>(HttpOutcomeKind.EmptyBody, HttpStatusCode.OK);
        }

        GetCount++;
        var document = new BrandingManagementDocument(ToManagement(Branding), BrandingEntityTags.Format(SourceEpoch, SourceRevision));
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, document);
    }

    /// <summary>Records the entity tag, then applies the configured failure or stores the request as the new branding.</summary>
    public async Task<HttpOutcome<BrandingManagementSettingsDto>> SaveSettings(BrandingSettingsDto request, string entityTag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await SaveGate.WaitAsync(ct);
        SavedEntityTag = entityTag;

        if (SaveFailureStatus is { } status)
        {
            return Failure(status);
        }

        if (ReturnMalformedValidationProblem)
        {
            return HttpOutcomeMapper.Status<BrandingManagementSettingsDto>(
                HttpOutcomeKind.MalformedBody,
                HttpStatusCode.BadRequest);
        }

        if (ValidationErrors is not null)
        {
            return new HttpOutcome<BrandingManagementSettingsDto>
            {
                Kind = HttpOutcomeKind.ValidationProblem,
                StatusCode = HttpStatusCode.BadRequest,
                ValidationErrors = ValidationErrors
            };
        }

        if (ReturnEmptySaveResponse)
        {
            return HttpOutcomeMapper.Status<BrandingManagementSettingsDto>(HttpOutcomeKind.EmptyBody, HttpStatusCode.OK);
        }

        SavedBranding = request;
        Branding = request;
        SourceRevision++;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, ToManagement(request));
    }

    /// <summary>Entity tag received by the latest upload call.</summary>
    public string? UploadedEntityTag
    {
        get; private set;
    }

    /// <summary>Content type received by the latest upload call.</summary>
    public string? UploadedContentType
    {
        get; private set;
    }

    /// <summary>Bytes received by the latest upload call.</summary>
    public byte[]? UploadedContent
    {
        get; private set;
    }

    /// <summary>When set, uploads fail with this status as an unexpected-status outcome.</summary>
    public HttpStatusCode? UploadFailureStatus
    {
        get; set;
    }

    /// <summary>Cancellation token received by the latest upload call.</summary>
    public CancellationToken UploadedToken
    {
        get; private set;
    }

    /// <summary>
    /// Validates the declared type like the real client, so a blank value throws <see cref="ArgumentException"/> and a
    /// malformed one <see cref="FormatException"/>; then reads and records the upload, then stores a generated logo URL
    /// or applies the configured failure.
    /// </summary>
    public async Task<HttpOutcome<BrandingManagementSettingsDto>> UploadLogo(
        Stream content,
        string contentType,
        string entityTag,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        _ = new MediaTypeHeaderValue(contentType);
        UploadedToken = ct;
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        UploadedContent = buffer.ToArray();
        UploadedContentType = contentType;
        UploadedEntityTag = entityTag;
        await LogoGate.WaitAsync(ct);

        if (UploadFailureStatus is { } status)
        {
            return status == HttpStatusCode.BadRequest
                ? new HttpOutcome<BrandingManagementSettingsDto> { Kind = HttpOutcomeKind.ValidationProblem, StatusCode = status }
                : Failure(status);
        }

        Branding.LogoUri = "/api/v1/public/branding/logo/" + new string('a', 64);
        SourceRevision++;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, ToManagement(Branding));
    }

    /// <summary>Entity tag received by the latest remove call.</summary>
    public string? RemovedEntityTag
    {
        get; private set;
    }

    /// <summary>Records the remove call, then clears the stored logo URL or applies the configured upload failure.</summary>
    public async Task<HttpOutcome<BrandingManagementSettingsDto>> RemoveLogo(string entityTag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await LogoGate.WaitAsync(ct);
        RemovedEntityTag = entityTag;
        if (UploadFailureStatus is { } status)
        {
            return Failure(status);
        }

        Branding.LogoUri = null;
        SourceRevision++;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, ToManagement(Branding));
    }

    private static HttpOutcome<BrandingManagementSettingsDto> Failure(HttpStatusCode status) =>
        HttpOutcomeMapper.Status<BrandingManagementSettingsDto>(
            status switch
            {
                HttpStatusCode.PreconditionFailed => HttpOutcomeKind.PreconditionFailed,
                HttpStatusCode.PreconditionRequired => HttpOutcomeKind.PreconditionRequired,
                _ => HttpOutcomeKind.UnexpectedStatus,
            },
            status);

    private BrandingManagementSettingsDto ToManagement(BrandingSettingsDto settings) => new()
    {
        BrandName = settings.BrandName,
        LogoUri = string.IsNullOrEmpty(settings.LogoUri) ? null : new Uri(settings.LogoUri, UriKind.RelativeOrAbsolute),
        PrimaryColor = settings.PrimaryColor,
        AccentColor = settings.AccentColor,
        BackgroundColor = settings.BackgroundColor,
        TextColor = settings.TextColor,
        HeadingFontFamily = settings.HeadingFontFamily,
        BodyFontFamily = settings.BodyFontFamily,
        SourceEpoch = SourceEpoch,
        SourceRevision = SourceRevision
    };

    private static BrandingSettingsDto CreateDefaultBranding()
    {
        return new BrandingSettingsDto
        {
            BrandName = "Viajantes Turismo",
            LogoUri = string.Empty,
            PrimaryColor = "#0F766E",
            AccentColor = "#F97316",
            BackgroundColor = "#FFFBF5",
            TextColor = "#1F2937",
            HeadingFontFamily = "Georgia",
            BodyFontFamily = "system-ui"
        };
    }
}
