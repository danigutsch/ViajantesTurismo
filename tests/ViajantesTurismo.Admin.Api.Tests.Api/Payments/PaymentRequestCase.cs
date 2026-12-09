using System.Text;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Payments;

/// <summary>Builds payment workflow requests from a route template, with a valid body for the route.</summary>
internal static class PaymentRequestCase
{
    private const string GenerateInstructions =
        """{"expectedVersion":2,"accountId":"11111111-1111-1111-1111-111111111111","expectedAccountVersion":1,"installmentIds":[]}""";

    private const string ChangeInstructions = """{"expectedDocumentVersion":2,"reason":21,"confirmed":true,"changesRequested":true}""";

    private const string FinancesMarker = "/finances/";

    private const string AccountsPrefix = "/api/v1/payment-accounts";

    /// <summary>Creates the request, replacing each <c>{id}</c> of the template with the identifier.</summary>
    public static HttpRequestMessage Create(string method, string template, Guid id)
    {
        ArgumentNullException.ThrowIfNull(template);
        var request = new HttpRequestMessage(new HttpMethod(method), new Uri(template.Replace("{id}", id.ToString(), StringComparison.Ordinal), UriKind.Relative));
        if (request.Method != HttpMethod.Get)
        {
            request.Content = new StringContent(Body(method, template), Encoding.UTF8, "application/json");
        }

        return request;
    }

    private static string Body(string method, string template)
    {
        var finances = template.IndexOf(FinancesMarker, StringComparison.Ordinal);
        if (finances >= 0)
        {
            return PaymentEndpointInputs.ForRoute(template[(finances + FinancesMarker.Length)..]);
        }

        if (!template.StartsWith(AccountsPrefix, StringComparison.Ordinal))
        {
            return template.Contains("/bookings/", StringComparison.Ordinal) ? GenerateInstructions : ChangeInstructions;
        }

        var operation = template[AccountsPrefix.Length..] switch
        {
            "" or "/" => "create",
            "/{id}" => method == HttpMethod.Put.Method ? "update" : "create",
            var suffix => suffix["/{id}/".Length..]
        };
        return PaymentEndpointInputs.Account(operation);
    }
}
