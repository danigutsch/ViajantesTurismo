using System.Globalization;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Renders the payment instructions artifact as HTML from the title and branding of the document and its protected snapshot.</summary>
internal static class PaymentInstructionArtifactRenderer
{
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
        switch (snapshot.Recipient.Kind)
        {
            case PaymentAccountKind.Iban:
                fields.Add(new DocumentField("IBAN", snapshot.Recipient.BankIban?.Value ?? throw new InvalidOperationException("Missing verified IBAN."), DocumentPrivacyClassification.PersonalData));
                fields.Add(new DocumentField("BIC", snapshot.Recipient.BankBic?.Value ?? throw new InvalidOperationException("Missing verified BIC."), DocumentPrivacyClassification.PersonalData));
                break;
            case PaymentAccountKind.Pix:
                var pix = snapshot.Recipient.Pix ?? throw new InvalidOperationException("Missing verified Pix key.");
                fields.Add(new DocumentField("Pix key type", pix.Type.ToString(), DocumentPrivacyClassification.Operational));
                fields.Add(new DocumentField("Pix key", pix.Value, DocumentPrivacyClassification.PersonalData));
                break;
            case PaymentAccountKind.BrazilianBank:
                fields.Add(new DocumentField("ISPB", snapshot.Recipient.BankIspb ?? string.Empty, DocumentPrivacyClassification.PersonalData));
                fields.Add(new DocumentField("Branch", snapshot.Recipient.BankBranch ?? "Not required", DocumentPrivacyClassification.PersonalData));
                fields.Add(new DocumentField("Account including verifier", snapshot.Recipient.BankAccountNumber ?? string.Empty, DocumentPrivacyClassification.PersonalData));
                fields.Add(new DocumentField("Account type", snapshot.Recipient.BankAccountType.ToString(), DocumentPrivacyClassification.PersonalData));
                fields.Add(new DocumentField("Holder CPF/CNPJ", snapshot.Recipient.HolderTaxId ?? string.Empty, DocumentPrivacyClassification.PersonalData));
                break;
            default:
                throw new InvalidOperationException("Unknown verified recipient format.");
        }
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
    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
