namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>The plain-text environment that the Admin API received from one run of the AppHost.</summary>
/// <param name="Variables">The variables by name.</param>
internal sealed record PaymentsEnvironment(IReadOnlyDictionary<string, string> Variables)
{
    /// <summary>The path of the certificate that protects the key ring.</summary>
    public string CertificatePath => Variables["Payments__Protection__CertificatePath"];

    /// <summary>The directory of the key ring.</summary>
    public string KeyDirectory => Variables["Payments__Protection__KeyDirectory"];
}
