using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>The fields and the review state of one photo credit. A change of the credit asks for a new state.</summary>
/// <param name="Credit">The credit fields.</param>
/// <param name="Status">The review state. New fields are always <see cref="CatalogPhotoCreditStatus.Recorded"/>.</param>
internal sealed record PhotoCreditState(CatalogPhotoCreditDto Credit, CatalogPhotoCreditStatus Status);
