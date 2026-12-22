namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>Named signed-in users of component tests.</summary>
internal static class SignedInUsers
{
    /// <summary>Signs <c>admin@example.test</c> in with the Admin role.</summary>
    public static BunitAuthorizationContext SignInAsAdmin(this BunitContext context)
    {
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("admin@example.test", AuthorizationState.Authorized);
        authorization.SetRoles("Admin");
        return authorization;
    }
}
