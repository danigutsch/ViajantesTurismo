using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Contracts.Http;

namespace ViajantesTurismo.Admin.ContractTests.ApiClients;

/// <summary>
/// A customers client that implements only the import overloads without progress, so the interface supplies the progress overloads.
/// </summary>
internal sealed class ProgressUnawareCustomersApiClient : ICustomersApiClient
{
    private readonly List<string> _importedFileNames = [];
    private readonly List<IReadOnlyDictionary<string, string>> _committedResolutions = [];

    /// <summary>File names received by the import overload without progress.</summary>
    public IReadOnlyList<string> ImportedFileNames => _importedFileNames;

    /// <summary>Resolution maps received by the commit overload without progress.</summary>
    public IReadOnlyList<IReadOnlyDictionary<string, string>> CommittedResolutions => _committedResolutions;

    /// <inheritdoc />
    public Task<HttpOutcome<ImportResultDto>> ImportCustomers(ReadOnlyMemory<byte> fileContent, string fileName, CancellationToken ct)
    {
        _importedFileNames.Add(fileName);
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new ImportResultDto(fileContent.Length, 0)));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<ImportResultDto>> CommitImportWithResolutions(
        ReadOnlyMemory<byte> fileContent, string fileName, IReadOnlyDictionary<string, string> conflictResolutions, CancellationToken ct)
    {
        _committedResolutions.Add(conflictResolutions);
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new ImportResultDto(conflictResolutions.Count, 0)));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetCustomerPageDto>> GetCustomerPage(int page, CustomerPageSort sort, bool descending, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<GetCustomerOptionsDto>> SearchCustomerOptions(CustomerOptionSearchDto request, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<Guid?[]>> FindCustomerImportConflictIds(string[] emails, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<CustomerDetailsDto>> GetCustomerById(Guid id, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome> CreateCustomer(CreateCustomerDto dto, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome> UpdateCustomer(Guid id, UpdateCustomerDto dto, CancellationToken ct) =>
        throw new NotSupportedException();
}
