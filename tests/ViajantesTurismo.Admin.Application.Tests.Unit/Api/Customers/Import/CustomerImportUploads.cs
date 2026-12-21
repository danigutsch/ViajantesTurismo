using Microsoft.AspNetCore.Http;
using SharedKernel.Testing.AspNetCore;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing.MalwareScanning;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api.Customers.Import;

/// <summary>Builds the uploaded files and malware scanners of the customer import endpoint tests.</summary>
internal static class CustomerImportUploads
{
    /// <summary>Creates a form file over the stream; by default a CSV file whose declared length is the stream's.</summary>
    public static FormFile File(
        Stream stream,
        long? length = null,
        string fileName = "customers.csv",
        string contentType = ContractConstants.CustomerImportTextCsvContentType) =>
        new(stream, 0, length ?? stream.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };

    /// <summary>Creates a form file that only offers its content as a stream, declaring the given length.</summary>
    public static StreamFormFile Streamed(Stream stream, long declaredLength) =>
        new(stream, declaredLength, "customers.csv", ContractConstants.CustomerImportTextCsvContentType);

    /// <summary>Creates a scanner that keeps the bytes it receives and answers with the result, or passes.</summary>
    public static TestMalwareScanner CapturingScanner(MalwareScanResult? result = null) =>
        result is { } answer
            ? new TestMalwareScanner { Result = answer, ContentHandling = MalwareScanContentHandling.Capture }
            : new TestMalwareScanner { ContentHandling = MalwareScanContentHandling.Capture };
}
