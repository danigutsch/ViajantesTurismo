namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>
/// The subject's own customer profile in an access export. The emergency contact and the companion link identify other
/// people, so they are withheld unless their disclosure is approved.
/// </summary>
public sealed record GetSubjectCustomerExportDto
{
    /// <summary>Gets the first name.</summary>
    public required string FirstName
    {
        get; init;
    }

    /// <summary>Gets the last name.</summary>
    public required string LastName
    {
        get; init;
    }

    /// <summary>Gets the gender.</summary>
    public required string Gender
    {
        get; init;
    }

    /// <summary>Gets the date of birth.</summary>
    public required DateOnly BirthDate
    {
        get; init;
    }

    /// <summary>Gets the nationality.</summary>
    public required string Nationality
    {
        get; init;
    }

    /// <summary>Gets the occupation.</summary>
    public required string Occupation
    {
        get; init;
    }

    /// <summary>Gets the national identification number.</summary>
    public required string NationalId
    {
        get; init;
    }

    /// <summary>Gets the issuing nationality of the identification.</summary>
    public required string IdNationality
    {
        get; init;
    }

    /// <summary>Gets the e-mail address.</summary>
    public required string Email
    {
        get; init;
    }

    /// <summary>Gets the mobile number.</summary>
    public required string Mobile
    {
        get; init;
    }

    /// <summary>Gets the Instagram handle.</summary>
    public string? Instagram
    {
        get; init;
    }

    /// <summary>Gets the Facebook handle.</summary>
    public string? Facebook
    {
        get; init;
    }

    /// <summary>Gets the street.</summary>
    public required string Street
    {
        get; init;
    }

    /// <summary>Gets the address complement.</summary>
    public string? Complement
    {
        get; init;
    }

    /// <summary>Gets the neighborhood.</summary>
    public required string Neighborhood
    {
        get; init;
    }

    /// <summary>Gets the postal code.</summary>
    public required string PostalCode
    {
        get; init;
    }

    /// <summary>Gets the city.</summary>
    public required string City
    {
        get; init;
    }

    /// <summary>Gets the state.</summary>
    public required string State
    {
        get; init;
    }

    /// <summary>Gets the ISO country code.</summary>
    public required string Country
    {
        get; init;
    }

    /// <summary>Gets the weight in kilograms.</summary>
    public required decimal WeightKg
    {
        get; init;
    }

    /// <summary>Gets the height in centimetres.</summary>
    public required int HeightCentimeters
    {
        get; init;
    }

    /// <summary>Gets the bike preference.</summary>
    public required string BikeType
    {
        get; init;
    }

    /// <summary>Gets the room preference.</summary>
    public required string RoomType
    {
        get; init;
    }

    /// <summary>Gets the bed preference.</summary>
    public required string BedType
    {
        get; init;
    }

    /// <summary>Gets the recorded allergies.</summary>
    public string? Allergies
    {
        get; init;
    }

    /// <summary>Gets the additional medical information.</summary>
    public string? AdditionalMedicalInfo
    {
        get; init;
    }

    /// <summary>Gets whether an emergency contact, another person's data, is held and withheld.</summary>
    public required bool EmergencyContactWithheld
    {
        get; init;
    }

    /// <summary>Gets whether a preferred companion, another person, is held and withheld.</summary>
    public required bool CompanionWithheld
    {
        get; init;
    }

    /// <summary>Gets whether the profile was anonymized after an erasure.</summary>
    public required bool IsAnonymized
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "GetSubjectCustomerExportDto [redacted]";
}
