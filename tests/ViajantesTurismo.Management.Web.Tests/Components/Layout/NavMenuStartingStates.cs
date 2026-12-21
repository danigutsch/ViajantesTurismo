namespace ViajantesTurismo.Management.Web.Tests.Components.Layout;

/// <summary>Named signed-in users of the navigation menu.</summary>
internal static class NavMenuStartingStates
{
    /// <summary>Signs <paramref name="name" /> in with only <paramref name="role" />.</summary>
    public static void SignIn(this BunitAuthorizationContext authorization, string name, string role)
    {
        authorization.SetAuthorized(name, AuthorizationState.Authorized);
        authorization.SetRoles(role);
    }
}
