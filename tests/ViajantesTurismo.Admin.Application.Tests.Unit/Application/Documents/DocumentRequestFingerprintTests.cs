using ViajantesTurismo.Admin.Domain.Documents;
using SharedKernel.Idempotency;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRequestFingerprintTests
{
    [Theory]
    [InlineData("abc", "1", "E00F2689192B0CB46E6AEF0203A77E3C8CE549DB5640C011D3D864ED0CAF6799")]
    [InlineData("🚌", "é", "0E25966EA49FD26AC1275DEFD6D3870F09DE6BEAE3EA7C93955B968DA09747B9")]
    public void A_fingerprint_frames_the_template_and_its_version(string templateId, string version, string expected)
    {
        // Act
        var actual = DocumentCommandIdempotency.CreateRequestFingerprint(templateId, version);

        // Assert
        actual.ShouldBe(expected);
    }

    [Theory]
    [InlineData("", "1", "templateId")]
    [InlineData(" ", "1", "templateId")]
    [InlineData("template", "", "templateVersion")]
    [InlineData("template", " ", "templateVersion")]
    public async Task Template_validation_remains_at_the_application_boundary(string templateId, string version, string expectedParameter)
    {
        // Arrange
        var coordinator = DocumentIdempotencyTestData.Over(new UnusedIdempotencyStore());
        var command = new GenerateContractDraftCommand(
            Guid.CreateVersion7(), templateId, version, DocumentAuditTestData.CreateContext(),
            IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));
        Func<Task> action = async () => await coordinator.Execute(
            command,
            new DocumentCommandOperation(
                IdempotencyScope.From("admin.documents.fingerprint"), command.IdempotencyKey, templateId, version, null,
                new DocumentRejectionAudit(DocumentAuditReasonCode.StateConflict)),
            _ => throw new InvalidOperationException("Template validation must precede source preparation."),
            CancellationToken.None);

        // Act
        var exception = await action.ShouldThrow<ArgumentException>();

        // Assert
        exception.ParamName.ShouldBe(expectedParameter);
        command.TakeRejectionAudit().ShouldBeNull();
    }
}
