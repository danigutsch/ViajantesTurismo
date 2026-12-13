using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Privacy;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Privacy;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Privacy;

public sealed class SubjectRequestHandlerRejectionTests
{
    private const string AdminId = SubjectRequestTestData.AdminId;

    [Fact]
    public async Task Rejecting_an_unknown_case_is_not_found()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var command = new RejectSubjectRequestCommand(
            Guid.CreateVersion7(), new RejectSubjectRequestDto { ReasonCode = "identity-not-verified" }, AdminId);

        // Act
        var result = await harness.Reject.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(SubjectRequestErrors.CaseNotFound());
        harness.Cases.Cases.ShouldBeEmpty();
    }

    [Fact]
    public async Task Opening_a_case_without_a_case_reference_is_rejected_and_stores_no_case()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var input = SubjectRequestHandlerTestData.CreateInput(Guid.CreateVersion7(), harness.Customer.Id, "Access") with
        {
            CaseReference = "   "
        };

        // Act
        var result = await harness.Open.Handle(new OpenSubjectRequestCommand(input, AdminId), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        harness.Cases.Cases.ShouldBeEmpty();
    }

    [Fact]
    public async Task Access_export_of_a_case_whose_identity_was_not_verified_is_refused_and_not_counted()
    {
        // Arrange
        var harness = new SubjectRequestHarness();
        var ct = TestContext.Current.CancellationToken;
        var caseId = Guid.CreateVersion7();
        var opened = await harness.Open.Handle(
            new OpenSubjectRequestCommand(SubjectRequestHandlerTestData.CreateInput(caseId, harness.Customer.Id, "Access"), AdminId), ct);

        // Act
        var result = await harness.Export.Handle(new DeliverSubjectAccessExportCommand(caseId, AdminId), ct);

        // Assert
        opened.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeTrue();
        harness.Cases.Cases.ShouldHaveSingleItem().ExportDeliveryCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(ContractConstants.SubjectVerificationKnownContactChannel, IdentityVerificationMethod.KnownContactChannel)]
    [InlineData(ContractConstants.SubjectVerificationIdentityDocumentSighted, IdentityVerificationMethod.IdentityDocumentSighted)]
    [InlineData(ContractConstants.SubjectVerificationRepresentativeAuthority, IdentityVerificationMethod.RepresentativeAuthority)]
    public void Every_contract_verification_method_parses_to_its_domain_method(string value, IdentityVerificationMethod expected)
    {
        // Arrange
        // Act
        var known = SubjectRequestMappings.TryParseMethod(value, out var method);

        // Assert
        known.ShouldBeTrue();
        method.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData("knowncontactchannel")]
    public void Unknown_or_numeric_verification_methods_are_not_parsed(string? value)
    {
        // Arrange
        // Act
        var known = SubjectRequestMappings.TryParseMethod(value, out _);

        // Assert
        known.ShouldBeFalse();
    }
}
