using SharedKernel.BuildingBlocks;
using SharedKernel.Domain;
using JetBrains.Annotations;
using SharedKernel.Results;
using static ViajantesTurismo.Admin.Domain.Customers.CustomerErrors;

namespace ViajantesTurismo.Admin.Domain.Customers;

/// <summary>
/// Represents contact information of a customer.
/// </summary>
public sealed class ContactInfo : ValueObject
{
    private ContactInfo(EmailAddress email, PhoneNumber mobile, string? instagram, string? facebook)
    {
        Email = email;
        Mobile = mobile;
        Instagram = instagram;
        Facebook = facebook;
    }

    /// <summary>
    /// DO NOT USE. This constructor is required by Entity Framework Core for materialization.
    /// </summary>
    [UsedImplicitly]
    private ContactInfo()
    {
    }

    /// <summary>Email address, stored in lower case.</summary>
    public EmailAddress Email
    {
        get; private set;
    }

    /// <summary>Mobile phone number: its digits, led by + when it was entered with one.</summary>
    public PhoneNumber Mobile
    {
        get; private set;
    }

    /// <summary>Instagram handle.</summary>
    public string? Instagram
    {
        get; private set;
    }

    /// <summary>Facebook profile.</summary>
    public string? Facebook
    {
        get; private set;
    }

    /// <summary>
    /// Creates a new instance of the <see cref="ContactInfo"/> class. The email is validated by <see cref="EmailAddress"/>
    /// and kept within <see cref="AdminDomainLimits.MaxNameLength"/>; the mobile is validated by <see cref="PhoneNumber"/>
    /// and kept within <see cref="AdminDomainLimits.MaxDefaultLength"/> characters as typed.
    /// </summary>
    /// <param name="email">The email address.</param>
    /// <param name="mobile">The mobile phone number.</param>
    /// <param name="instagram">The Instagram handle.</param>
    /// <param name="facebook">The Facebook profile.</param>
    /// <returns>A Result containing the ContactInfo.</returns>
    public static Result<ContactInfo> Create(string email, string mobile, string? instagram, string? facebook)
    {
        var errors = new ValidationErrors();
        var emailAddress = CreateEmail(errors, email);
        var phoneNumber = CustomerPhoneNumbers.Create(errors, mobile, "Mobile", InvalidPhoneFormat);
        var sanitizedInstagram = SanitizedText.Optional(errors, instagram, "Instagram", "Instagram", AdminDomainLimits.MaxDefaultLength);
        var sanitizedFacebook = SanitizedText.Optional(errors, facebook, "Facebook", "Facebook", AdminDomainLimits.MaxDefaultLength);

        if (errors.HasErrors)
        {
            return errors.ToResult<ContactInfo>();
        }

        return Result.Ok(new ContactInfo(emailAddress!, phoneNumber!, sanitizedInstagram, sanitizedFacebook));
    }

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Email;
        yield return Mobile;
        yield return Instagram;
        yield return Facebook;
    }

    private static EmailAddress? CreateEmail(ValidationErrors errors, string? value)
    {
        var email = SanitizedText.Required(errors, value, "Email", "Email", AdminDomainLimits.MaxNameLength);
        if (email is null)
        {
            return null;
        }

        // WHY: U+FFFD only appears where text was already corrupted in transit, so the address could never be delivered to.
        var address = EmailAddress.Create(email);
        if (address.IsFailure || email.Contains('\uFFFD', StringComparison.Ordinal))
        {
            errors.Add(InvalidEmailFormat());
            return null;
        }

        return address.Value;
    }
}
