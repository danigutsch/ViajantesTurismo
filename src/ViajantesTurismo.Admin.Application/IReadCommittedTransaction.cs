namespace ViajantesTurismo.Admin.Application;

/// <summary>Executes a unit of work inside an explicit read-committed transaction.</summary>
public interface IReadCommittedTransaction
{
    /// <summary>Runs the unit once and commits its changes. A failure rolls back and reaches the caller, who decides whether to try again.</summary>
    /// <typeparam name="T">The value returned by the unit of work.</typeparam>
    /// <param name="unit">The work to run inside the transaction.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The unit's value after the transaction commits.</returns>
    Task<T> Execute<T>(Func<Task<T>> unit, CancellationToken ct);
}
