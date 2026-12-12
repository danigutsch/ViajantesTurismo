using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>
/// Sends each payment-instruction command with a representative request for the client tests.
/// </summary>
internal static class PaymentInstructionsApiClientTestsHelpers
{
    /// <summary>The booking generation commands target.</summary>
    public static readonly Guid BookingId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>The instruction document every other command targets.</summary>
    public static readonly Guid InstructionId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>Sends the named command with expected document version 4 and the given idempotency key.</summary>
    public static async Task<HttpOutcome<GetPaymentInstructionDto>> Send(
        PaymentInstructionsApiClient sut, string command, string key, CancellationToken ct)
    {
        var generate = new GeneratePaymentInstructionsDto
        {
            ExpectedDocumentVersion = 4,
            ExpectedVersion = 7,
            AccountId = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            ExpectedAccountVersion = 2,
            InstallmentIds = [Guid.Parse("66666666-6666-6666-6666-666666666666")],
        };
        var update = new UpdatePaymentInstructionsDto
        {
            ExpectedDocumentVersion = 4,
            Reason = FinancialReasonDto.InstructionApproved,
            Confirmed = true,
        };
        return command switch
        {
            "Generate" => await sut.Generate(BookingId, generate, key, ct),
            "Regenerate" => await sut.Regenerate(BookingId, InstructionId, generate, key, ct),
            "Approve" => await sut.Approve(InstructionId, update, key, ct),
            "Finalize" => await sut.Finalize(InstructionId, update, key, ct),
            "WithdrawApproval" => await sut.WithdrawApproval(InstructionId, update, key, ct),
            "Void" => await sut.Void(InstructionId, update, key, ct),
            "Review" => await sut.Review(InstructionId, new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = 4, ChangesRequested = false }, key, ct),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };
    }
}
