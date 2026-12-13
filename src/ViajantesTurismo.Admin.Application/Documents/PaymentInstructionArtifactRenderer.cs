using System.Globalization;
using SharedKernel.BuildingBlocks;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Renders the payment instructions artifact as HTML from the title and branding of the document and its protected snapshot.</summary>
internal static class PaymentInstructionArtifactRenderer
{
    private const string NotProvided = "Not provided";

    /// <summary>Renders payment terms, verified recipient details and installments as deterministic HTML bytes.</summary>
    public static byte[] Render(DocumentContent content, PaymentInstructionSnapshot snapshot)
    {
        var terms = snapshot.Terms;
        var owed = terms.ObligationCurrency.Code;
        var currency = terms.SettlementCurrency.Code;
        var fields = new List<DocumentField>
        {
            new("Payment reference", terms.Reference, DocumentPrivacyClassification.Operational),
            new("Obligation selected", Money(terms.ObligationAmount) + " " + owed, DocumentPrivacyClassification.PersonalData),
            new("Settlement currency", currency, DocumentPrivacyClassification.Operational),
            new("Amount to transfer", Money(terms.SettlementAmount) + " " + currency, DocumentPrivacyClassification.PersonalData),
            new("Recipient", snapshot.Recipient.RecipientName, DocumentPrivacyClassification.PersonalData)
        };
        if (terms.Quote is { } quote)
        {
            fields.Add(new DocumentField($"Agreed {currency} per {owed}", quote.Rate.ToString("0.########", CultureInfo.InvariantCulture), DocumentPrivacyClassification.PersonalData));
            fields.Add(new DocumentField("Quote reference", quote.Source + " / " + quote.Reference, DocumentPrivacyClassification.PersonalData));
            fields.Add(new DocumentField("Quote expires (UTC)", quote.ExpiresAt.ToString("O", CultureInfo.InvariantCulture), DocumentPrivacyClassification.Operational));
        }
        fields.AddRange(RecipientFields(snapshot.Recipient));
        var sections = new List<DocumentSection> { new("Payment details", fields) };
        foreach (var installment in terms.Installments)
        {
            sections.Add(new DocumentSection("Installment due " + installment.DueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            [
                new DocumentField("Credit", Money(installment.ObligationAmount) + " " + owed, DocumentPrivacyClassification.PersonalData),
                new DocumentField("Settlement amount", Money(installment.SettlementAmount) + " " + currency, DocumentPrivacyClassification.PersonalData),
                new DocumentField("Rounding adjustment", Money(installment.RoundingAdjustment) + " " + currency, DocumentPrivacyClassification.Operational)
            ]));
        }
        return new HtmlDocumentRenderer().Render(new DocumentRenderRequest(content.Language, content.Title, sections, content.Branding));
    }

    private static DocumentField[] RecipientFields(PaymentRecipientDetails recipient) => recipient.Kind switch
    {
        PaymentAccountKind.Iban =>
        [
            Sensitive("IBAN", recipient.BankIban?.Value ?? throw new InvalidOperationException("Missing verified IBAN.")),
            Sensitive("BIC", recipient.BankBic?.Value ?? throw new InvalidOperationException("Missing verified BIC."))
        ],
        PaymentAccountKind.Pix => PixFields(recipient.Pix ?? throw new InvalidOperationException("Missing verified Pix key.")),
        PaymentAccountKind.BrazilianBank =>
        [
            Sensitive("ISPB", recipient.BankIspb ?? string.Empty),
            Sensitive("Branch", recipient.BankBranch ?? "Not required"),
            Sensitive("Account including verifier", recipient.BankAccountNumber ?? string.Empty),
            Sensitive("Account type", recipient.BankAccountType.ToString()),
            Sensitive("Holder CPF/CNPJ", recipient.HolderTaxId ?? string.Empty)
        ],
        PaymentAccountKind.UsBank => UsBankFields(recipient.UsBank ?? throw new InvalidOperationException("Missing verified US bank account.")),
        _ => throw new InvalidOperationException("Unknown verified recipient format.")
    };

    private static DocumentField[] PixFields(PixKey pix) =>
    [
        new("Pix key type", pix.Type.ToString(), DocumentPrivacyClassification.Operational),
        Sensitive("Pix key", pix.Value)
    ];

    private static DocumentField[] UsBankFields(UsBankAccount account) =>
    [
        Sensitive("Recipient address", OneLine(account.RecipientAddress)),
        Sensitive("Account number", account.AccountNumber),
        Sensitive("Account type", account.AccountType.ToString()),
        Sensitive("Routing number for ACH transfers", account.AchRoutingNumber?.Value ?? NotProvided),
        Sensitive("Routing number for wire transfers", account.WireRoutingNumber?.Value ?? NotProvided),
        Sensitive("SWIFT/BIC for transfers from outside the United States", account.Bic?.Value ?? NotProvided),
        Sensitive("Bank", account.BankName),
        Sensitive("Bank address", OneLine(account.BankAddress))
    ];

    private static string OneLine(PostalAddress address) =>
        string.Join(", ", new[] { address.Street, address.City, address.State, address.PostalCode, address.Country.EnglishName }.OfType<string>());

    private static DocumentField Sensitive(string label, string value) => new(label, value, DocumentPrivacyClassification.PersonalData);

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
