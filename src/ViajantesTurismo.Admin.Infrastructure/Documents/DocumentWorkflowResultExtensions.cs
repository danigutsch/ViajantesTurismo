using SharedKernel.BuildingBlocks;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Reads outcomes of the document workflow storage where only success lets the unit of work continue.</summary>
internal static class DocumentWorkflowResultExtensions
{
    /// <summary>Returns the value of a success.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The storage outcome.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ConcurrencyConflictException">Thrown when the lineage changed since it was read.</exception>
    /// <exception cref="InvalidOperationException">Thrown for any other failure, which only inconsistent stored state can cause.</exception>
    public static T Required<T>(this Result<T> result)
        where T : notnull
    {
        if (!result.TryGetError(out var error))
        {
            return result.Value;
        }

        throw error.Code == ResultErrorCodes.ConcurrencyConflict
            ? new ConcurrencyConflictException()
            : new InvalidOperationException($"The document workflow storage refused the operation: {error.Detail}");
    }

    /// <summary>Requires that the artifact store staged the sealed bytes of a revision.</summary>
    /// <param name="result">The outcome of staging the bytes.</param>
    /// <exception cref="ConcurrencyConflictException">Thrown when another writer already sealed the revision.</exception>
    /// <exception cref="InvalidOperationException">Thrown for any other failure, which only inconsistent state can cause.</exception>
    public static void StagedBody(this Result<string> result)
    {
        if (!result.TryGetError(out var error))
        {
            return;
        }

        throw error.Code == ResultErrorCodes.Conflict
            ? new ConcurrencyConflictException()
            : new InvalidOperationException($"The document artifact store refused the operation: {error.Detail}");
    }
}
