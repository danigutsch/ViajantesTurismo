namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Payments;

/// <summary>A booking holding 20 euro of customer credit, with two independent sessions open against its database.</summary>
internal sealed class CustomerCreditSessions : IAsyncDisposable
{
    private CustomerCreditSessions(Guid bookingId, Guid receiptId, Guid installmentId, PaymentTestSession first, PaymentTestSession second)
    {
        BookingId = bookingId;
        ReceiptId = receiptId;
        InstallmentId = installmentId;
        First = first;
        Second = second;
    }

    /// <summary>Gets the booking that holds the credit.</summary>
    public Guid BookingId
    {
        get;
    }

    /// <summary>Gets the 120 euro receipt.</summary>
    public Guid ReceiptId
    {
        get;
    }

    /// <summary>Gets the 100 euro installment.</summary>
    public Guid InstallmentId
    {
        get;
    }

    /// <summary>Gets the first session.</summary>
    public PaymentTestSession First
    {
        get;
    }

    /// <summary>Gets the second session, independent of <see cref="First" />.</summary>
    public PaymentTestSession Second
    {
        get;
    }

    /// <summary>Seeds the customer credit in <paramref name="scenario" /> and opens two sessions against it.</summary>
    public static async Task<CustomerCreditSessions> Open(PostgreSqlPaymentScenario scenario, CancellationToken ct)
    {
        var (bookingId, receiptId, installmentId) = await scenario.SeedCustomerCredit(ct);
        var first = scenario.Open();
        var second = scenario.Open();
        return new CustomerCreditSessions(bookingId, receiptId, installmentId, first, second);
    }

    /// <summary>Disposes both sessions.</summary>
    public async ValueTask DisposeAsync()
    {
        await Second.DisposeAsync();
        await First.DisposeAsync();
    }
}
