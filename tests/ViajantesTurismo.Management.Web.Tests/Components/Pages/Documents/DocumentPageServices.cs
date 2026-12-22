using SharedKernel.Blazor;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>The services and signed-in user that the document pages need.</summary>
internal static class DocumentPageServices
{
    /// <summary>Registers the documents API and signs in an administrator.</summary>
    public static void AddAdminDocumentServices(this BunitContext context, IDocumentsApiClient documents)
    {
        context.Services.AddUiFailureReporting();
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        context.Services.AddSingleton(documents);
    }
}
