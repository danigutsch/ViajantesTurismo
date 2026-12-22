using System.Text;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Builds minimal mutation requests for admin API boundary tests.</summary>
internal static class AdminApiMutationRequestFactory
{
    /// <summary>Creates a request for the method and path with an empty CSV upload for customer import or an empty JSON body otherwise.</summary>
    public static HttpRequestMessage Create(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), new Uri(path, UriKind.Relative));
        if (path.StartsWith("/api/v1/customers/import", StringComparison.Ordinal))
        {
            request.Content = EmptyCsvUpload();
            return request;
        }

        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        return request;
    }

    /// <summary>Creates a multipart customer import upload whose CSV file is empty.</summary>
    public static MultipartFormDataContent EmptyCsvUpload()
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent([]);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
            ContractConstants.CustomerImportTextCsvContentType);
        content.Add(file, "file", "customers.csv");
        return content;
    }
}
