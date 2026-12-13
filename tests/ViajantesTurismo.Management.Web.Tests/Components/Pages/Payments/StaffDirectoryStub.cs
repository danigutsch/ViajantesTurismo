using System.Net;
using SharedKernel.Testing.Http;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Serves a fixed staff directory to payment pages over an in-memory transport.</summary>
internal sealed class StaffDirectoryStub : IDisposable
{
    private readonly RecordingHttpMessageHandler _transport;
    private readonly HttpClient _http;

    /// <summary>Serves a directory with two active members.</summary>
    public StaffDirectoryStub()
    {
        _transport = new RecordingHttpMessageHandler(_ => HttpResponseFactory.Json(PaymentPageData.TwoActiveStaff, HttpStatusCode.OK));
        _http = new HttpClient(_transport, disposeHandler: false) { BaseAddress = new Uri("https://admin.example.test") };
        Client = new StaffDirectoryApiClient(_http);
    }

    /// <summary>Gets the staff directory client.</summary>
    public IStaffDirectoryApiClient Client
    {
        get;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _http.Dispose();
        _transport.Dispose();
    }
}
