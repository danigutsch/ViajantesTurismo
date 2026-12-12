using SharedKernel.Mediator;
using ViajantesTurismo.Admin.Application.Payments;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Routes instruction commands straight to their handlers, standing in for the mediator without its transaction pipeline.</summary>
internal sealed class PaymentInstructionSender : ISender
{
    /// <summary>Gets or sets the workflow the handlers delegate to; set once the workflow that owns this sender exists.</summary>
    public PaymentInstructionWorkflow? Workflow
    {
        get; set;
    }

    /// <summary>Gets the commands dispatched so far, in order.</summary>
    public List<object> Sent { get; } = [];

    /// <inheritdoc />
    public async ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct)
    {
        var workflow = Workflow ?? throw new InvalidOperationException("The workflow was not attached to the sender.");
        Sent.Add(request);
        object response = request switch
        {
            ApprovePaymentInstructionsCommand command => await new ApprovePaymentInstructionsCommandHandler(workflow).Handle(command, ct),
            FinalizePaymentInstructionsCommand command => await new FinalizePaymentInstructionsCommandHandler(workflow).Handle(command, ct),
            WithdrawPaymentInstructionApprovalCommand command => await new WithdrawPaymentInstructionApprovalCommandHandler(workflow).Handle(command, ct),
            VoidPaymentInstructionsCommand command => await new VoidPaymentInstructionsCommandHandler(workflow).Handle(command, ct),
            ReviewPaymentInstructionsCommand command => await new ReviewPaymentInstructionsCommandHandler(workflow).Handle(command, ct),
            DownloadPaymentInstructionsCommand command => await new DownloadPaymentInstructionsCommandHandler(workflow).Handle(command, ct),
            _ => throw new InvalidOperationException("The payment instruction workflow sent an unexpected command.")
        };
        return (TResponse)response;
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TResponse> Send<TResponse>(IStreamRequest<TResponse> request, CancellationToken ct) => throw new NotSupportedException();
}
