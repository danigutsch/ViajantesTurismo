using System.Security.Cryptography.X509Certificates;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

/// <summary>Assertions on the payment material that the AppHost generates.</summary>
internal static class PaymentsShouldExtensions
{
    /// <summary>Asserts that the Admin API runs with payments on.</summary>
    public static void ShouldEnablePayments(this PaymentsEnvironment environment) =>
        environment.Variables["Payments__Enabled"].ShouldBe("true");

    /// <summary>Asserts that the certificate stays valid for more than a year.</summary>
    public static void ShouldBeValidForMoreThanAYear(this X509Certificate2 certificate) =>
        certificate.NotAfter.ToUniversalTime().ShouldBeGreaterThan(TimeProvider.System.GetUtcNow().UtcDateTime.AddYears(1));
}
