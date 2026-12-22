using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using System.Net;
using SharedKernel.AspNetCore.Authentication.Bff;
using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.Components.Pages.Staff;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Staff;

/// <summary>Registers the staff directory client over an inspectable in-memory Admin API.</summary>
internal sealed class StaffDirectoryScenario : IDisposable
{
    /// <summary>A directory with only the signed-in Admin.</summary>
    public const string SingleAdmin = """
        {"activeApproverCount":1,"requiresSecondPerson":false,"members":[
          {"id":"01938a6e-0000-7000-8000-000000000001","subjectId":"admin-0001","displayName":"Ana","role":"Admin","isActive":true,"registeredAt":"2026-11-28T09:00:00Z"}]}
        """;

    /// <summary>A directory with one Admin and one Operator and one Reader, who never count toward two-person controls.</summary>
    public const string AdminWithOperatorAndReader = """
        {"activeApproverCount":1,"requiresSecondPerson":false,"members":[
          {"id":"01938a6e-0000-7000-8000-000000000001","subjectId":"admin-0001","displayName":"Ana","role":"Admin","isActive":true,"registeredAt":"2026-11-28T09:00:00Z"},
          {"id":"01938a6e-0000-7000-8000-000000000002","subjectId":"staff-0002","displayName":"Bruno","role":"Operator","isActive":true,"registeredAt":"2026-11-28T09:05:00Z"},
          {"id":"01938a6e-0000-7000-8000-000000000003","subjectId":"staff-0003","displayName":"Carla","role":"Reader","isActive":true,"registeredAt":"2026-11-28T09:10:00Z"}]}
        """;

    /// <summary>A directory with two active members.</summary>
    public const string TwoMembers = """
        {"activeApproverCount":2,"requiresSecondPerson":true,"members":[
          {"id":"01938a6e-0000-7000-8000-000000000001","subjectId":"admin-0001","displayName":"Ana","role":"Admin","isActive":true,"registeredAt":"2026-11-28T09:00:00Z"},
          {"id":"01938a6e-0000-7000-8000-000000000002","subjectId":"staff-0002","displayName":"Bruno","role":"Admin","isActive":true,"registeredAt":"2026-11-28T09:05:00Z"}]}
        """;

    private readonly BunitContext _context;
    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _client;
    private readonly List<Guid> _registeredIds = [];
    private readonly List<StaffRoleDto> _registeredRoles = [];
    private readonly List<bool> _registeredConfirmations = [];
    private readonly List<ChangeStaffMemberRoleDto> _roleChanges = [];

    /// <summary>Registers the client for an authorized Admin.</summary>
    public StaffDirectoryScenario(BunitContext context)
    {
        _context = context;
        context.SignInAsAdmin();
        _transport = new RecordingHttpMessageHandler(Respond);
        _client = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        context.Services.AddSingleton<IStaffDirectoryApiClient>(new StaffDirectoryApiClient(_client));
    }

    /// <summary>Gets or sets the directory the API returns.</summary>
    public string Directory
    {
        get;
        set;
    } = SingleAdmin;

    /// <summary>Gets or sets the API response status for a directory read.</summary>
    public HttpStatusCode ReadStatus
    {
        get;
        set;
    } = HttpStatusCode.OK;

    /// <summary>Gets or sets the API response status for a registration or deactivation; success when unset.</summary>
    public HttpStatusCode? ChangeStatus
    {
        get;
        set;
    }

    /// <summary>Gets or sets whether every request fails because the signed-in session has no access token.</summary>
    public bool SessionExpired
    {
        get;
        set;
    }

    /// <summary>Gets the captured requests in order, as method and path.</summary>
    public IReadOnlyList<string> Requests =>
        [.. _transport.Requests.Select(request => $"{request.Method} {request.Message.RequestUri?.AbsolutePath}")];

    /// <summary>Gets the identifiers sent by the registrations, in call order.</summary>
    public IReadOnlyList<Guid> RegisteredIds => _registeredIds.AsReadOnly();

    /// <summary>Gets the roles sent by the registrations, in call order.</summary>
    public IReadOnlyList<StaffRoleDto> RegisteredRoles => _registeredRoles.AsReadOnly();

    /// <summary>Gets whether each registration confirmed the role at the identity provider, in call order.</summary>
    public IReadOnlyList<bool> RegisteredConfirmations => _registeredConfirmations.AsReadOnly();

    /// <summary>Gets the role changes sent, in call order.</summary>
    public IReadOnlyList<ChangeStaffMemberRoleDto> RoleChanges => _roleChanges.AsReadOnly();

    /// <summary>Renders the page with a new member typed into the registration form, not yet submitted.</summary>
    public IRenderedComponent<StaffDirectory> OpenRegistering(string subject, string name)
    {
        var page = _context.Render<StaffDirectory>();
        page.WaitForAssertion(() => page.Find("#staff-subject"));
        page.Find("#staff-subject").Change(subject);
        page.Find("#staff-name").Change(name);
        return page;
    }

    /// <summary>Renders the page once the registration form can be used.</summary>
    public IRenderedComponent<StaffDirectory> OpenForm()
    {
        var page = _context.Render<StaffDirectory>();
        page.WaitForAssertion(() => page.Find("#staff-role"));
        return page;
    }

    /// <summary>Renders the page with a role chosen in the open role change form of Bruno.</summary>
    public IRenderedComponent<StaffDirectory> OpenChangingRoleOfBruno(string role)
    {
        var page = _context.Render<StaffDirectory>();
        page.WaitForElement("button[aria-label='Change the role of Bruno']").Click();
        page.Find("#change-role").Change(role);
        return page;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
        _transport.Dispose();
    }

    private HttpResponseMessage Respond(CapturedHttpRequest request)
    {
        if (SessionExpired)
        {
            throw new UserTokenUnavailableException();
        }

        if (request.Method == HttpMethod.Get)
        {
            return ReadStatus == HttpStatusCode.OK
                ? HttpResponseFactory.Json(Directory, HttpStatusCode.OK)
                : HttpResponseFactory.Json("""{"detail":"synthetic-private-staff-detail"}""", ReadStatus);
        }

        if (request.Message.RequestUri?.AbsolutePath == "/api/v1/staff")
        {
            var registration = request.Message.Content!.ReadFromJsonAsync<CreateStaffMemberDto>().GetAwaiter().GetResult()!;
            _registeredIds.Add(registration.Id);
            _registeredRoles.Add(registration.Role);
            _registeredConfirmations.Add(registration.RoleConfirmed);
        }

        if (request.Message.RequestUri?.AbsolutePath.EndsWith("/role", StringComparison.Ordinal) == true)
        {
            _roleChanges.Add(request.Message.Content!.ReadFromJsonAsync<ChangeStaffMemberRoleDto>().GetAwaiter().GetResult()!);
        }

        if (ChangeStatus is { } status && request.Message.RequestUri?.AbsolutePath != "/api/v1/staff/initial-member")
        {
            return HttpResponseFactory.Json("""{"detail":"synthetic-private-staff-detail"}""", status);
        }

        return request.Message.RequestUri?.AbsolutePath == "/api/v1/staff"
            ? new HttpResponseMessage(HttpStatusCode.Created) { Headers = { Location = new Uri("/api/v1/staff/01938a6e-0000-7000-8000-000000000003", UriKind.Relative) } }
            : new HttpResponseMessage(HttpStatusCode.NoContent);
    }
}
