using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Assertions on a started sign-in.</summary>
internal static class SignInAssertions
{
    /// <summary>Asserts the sign-in was sent to the identity provider to come back to <paramref name="localPath" />.</summary>
    public static void ShouldReturnTo(this HttpResponseMessage response, string localPath) =>
        response.Headers.GetValues(RecordingAuthenticationHandler.ChallengeRedirectHeaderName).ShouldHaveSingleItem().ShouldBe(localPath);
}
