namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Import;

/// <summary>A customer import or commit request that reaches the API and stays in flight until the test answers it.</summary>
internal sealed class HeldImportRequest
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HeldImportRequest()
    {
    }

    /// <summary>Completes, faults or cancels the request.</summary>
    public TaskCompletionSource<ImportResultDto> Reply
    {
        get;
    } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The cancellation token the page passed with the request.</summary>
    public CancellationToken RequestToken
    {
        get;
        private set;
    }

    /// <summary>Completes when the request is in flight.</summary>
    public Task Started => _started.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);

    /// <summary>Makes every file upload sent to <paramref name="customers" /> wait for this reply.</summary>
    public static HeldImportRequest OnImport(FakeCustomersApiClient customers)
    {
        var held = new HeldImportRequest();
        customers.SetImportCustomersHandler((_, _, _, ct) => held.Receive(ct));
        return held;
    }

    /// <summary>Makes every commit of duplicate resolutions sent to <paramref name="customers" /> wait for this reply.</summary>
    public static HeldImportRequest OnCommit(FakeCustomersApiClient customers)
    {
        var held = new HeldImportRequest();
        customers.SetCommitImportHandler((_, _, _, _, ct) => held.Receive(ct));
        return held;
    }

    private Task<ImportResultDto> Receive(CancellationToken ct)
    {
        RequestToken = ct;
        _started.TrySetResult();
        return Reply.Task;
    }
}
