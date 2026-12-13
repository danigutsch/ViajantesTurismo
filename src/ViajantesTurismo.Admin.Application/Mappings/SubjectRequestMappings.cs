using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Customers;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Application.Mappings;

/// <summary>Maps data-subject request contract values to domain values and subject records to the access export.</summary>
internal static class SubjectRequestMappings
{
    /// <summary>Parses a contract request kind; numbers and unknown names are rejected.</summary>
    /// <param name="value">The submitted kind.</param>
    /// <param name="kind">The parsed kind.</param>
    /// <returns><see langword="true" /> when the kind is known.</returns>
    public static bool TryParseKind(string? value, out SubjectRequestKind kind)
    {
        (var known, kind) = value switch
        {
            ContractConstants.SubjectRequestKindAccess => (true, SubjectRequestKind.Access),
            ContractConstants.SubjectRequestKindErasure => (true, SubjectRequestKind.Erasure),
            _ => (false, default),
        };
        return known;
    }

    /// <summary>Parses a contract verification method; numbers and unknown names are rejected.</summary>
    /// <param name="value">The submitted method.</param>
    /// <param name="method">The parsed method.</param>
    /// <returns><see langword="true" /> when the method is known.</returns>
    public static bool TryParseMethod(string? value, out IdentityVerificationMethod method)
    {
        (var known, method) = value switch
        {
            ContractConstants.SubjectVerificationKnownContactChannel => (true, IdentityVerificationMethod.KnownContactChannel),
            ContractConstants.SubjectVerificationIdentityDocumentSighted => (true, IdentityVerificationMethod.IdentityDocumentSighted),
            ContractConstants.SubjectVerificationRepresentativeAuthority => (true, IdentityVerificationMethod.RepresentativeAuthority),
            _ => (false, default),
        };
        return known;
    }

    /// <summary>Builds the access export from the subject's records.</summary>
    /// <param name="caseId">The case the export fulfils.</param>
    /// <param name="inventory">The subject's records.</param>
    /// <param name="customer">The subject's customer profile, or <see langword="null" /> when it no longer exists.</param>
    /// <param name="generatedAt">When the export was generated.</param>
    /// <returns>The export.</returns>
    public static GetSubjectAccessExportDto ToExport(Guid caseId, SubjectRecordInventory inventory, Customer? customer, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        return new GetSubjectAccessExportDto
        {
            CaseId = caseId,
            SubjectCustomerId = inventory.CustomerId,
            GeneratedAt = generatedAt,
            Customer = customer is null ? null : ToExport(customer),
            Bookings =
            [
                .. inventory.Bookings.Select(booking => new GetSubjectBookingExportDto
                {
                    BookingId = booking.BookingId,
                    Status = booking.Status.ToString(),
                    Role = booking.IsPrincipal ? "Principal" : "Companion",
                    NotesWithheld = booking.HasNotes,
                    FinancialRecordsRestricted = booking.HasFinancialRecords,
                }),
            ],
            Documents =
            [
                .. inventory.Documents
                    .OrderBy(document => document.CreatedAt)
                    .ThenBy(document => document.Revision)
                    .Select(document => new GetSubjectDocumentExportDto
                    {
                        DocumentId = document.DocumentId,
                        DocumentLineageId = document.DocumentLineageId,
                        BookingId = document.BookingId,
                        Type = document.Type.ToString(),
                        Status = document.Status.ToString(),
                        Revision = document.Revision,
                        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(document.CreatedAt, DateTimeKind.Utc)),
                        FinalizedAt = document.FinalizedAt is { } finalizedAt
                            ? new DateTimeOffset(DateTime.SpecifyKind(finalizedAt, DateTimeKind.Utc))
                            : null,
                    }),
            ],
        };
    }

    private static GetSubjectCustomerExportDto ToExport(Customer customer) => new()
    {
        FirstName = customer.PersonalInfo.FirstName,
        LastName = customer.PersonalInfo.LastName,
        Gender = customer.PersonalInfo.Gender,
        BirthDate = customer.PersonalInfo.BirthDate.Value,
        Nationality = customer.PersonalInfo.Nationality,
        Occupation = customer.PersonalInfo.Occupation,
        NationalId = customer.IdentificationInfo.NationalId,
        IdNationality = customer.IdentificationInfo.IdNationality,
        Email = customer.ContactInfo.Email.Value,
        Mobile = customer.ContactInfo.Mobile.Value,
        Instagram = customer.ContactInfo.Instagram,
        Facebook = customer.ContactInfo.Facebook,
        Street = customer.Address.Street,
        Complement = customer.Address.Complement,
        Neighborhood = customer.Address.Neighborhood!, // Required of every customer, see AddressDefinition.
        PostalCode = customer.Address.PostalCode,
        City = customer.Address.City,
        State = customer.Address.State!, // Required of every customer, see AddressDefinition.
        Country = customer.Address.Country.Value,
        WeightKg = customer.PhysicalInfo.WeightKg,
        HeightCentimeters = customer.PhysicalInfo.HeightCentimeters,
        BikeType = customer.PhysicalInfo.BikeType.ToString(),
        RoomType = customer.AccommodationPreferences.RoomType.ToString(),
        BedType = customer.AccommodationPreferences.BedType.ToString(),
        Allergies = customer.MedicalInfo.Allergies,
        AdditionalMedicalInfo = customer.MedicalInfo.AdditionalInfo,
        EmergencyContactWithheld = !customer.IsAnonymized,
        CompanionWithheld = customer.AccommodationPreferences.CompanionId is not null,
        IsAnonymized = customer.IsAnonymized,
    };
}
