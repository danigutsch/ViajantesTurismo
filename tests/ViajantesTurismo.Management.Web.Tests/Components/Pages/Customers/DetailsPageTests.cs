using Microsoft.AspNetCore.Components;
using SharedKernel.Testing;
using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers;

[TestScope(TestScope.Component)]
public sealed class DetailsPageTests : BunitContext
{
    private readonly CustomerDetailsScenario _page;

    public DetailsPageTests()
    {
        _page = new CustomerDetailsScenario(this);
    }

    [Fact]
    public void Changing_the_booking_history_owner_refreshes_the_customer_and_their_history()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var first = BuildCustomerDetailsDto();
        var secondName = first.PersonalInfo with
        {
            FirstName = "SecondHistoryCustomer"
        };
        var second = BuildCustomerDetailsDto(personalInfo: secondName);
        var firstBooking = BuildBookingDto(customerId: first.Id);
        var secondBooking = BuildBookingDto(companionId: second.Id);
        _page.Customers.AddCustomerDetails(first);
        _page.Customers.AddCustomerDetails(second);
        _page.Bookings.AddBooking(firstBooking);
        _page.Bookings.AddBooking(secondBooking);
        var cut = _page.Show(first.Id);
        cut.WaitForElement($"a[href='/bookings/{firstBooking.Id}']");

        // Act
        cut.Render(parameters => parameters.Add(page => page.Id, second.Id));

        // Assert
        cut.WaitForElement($"a[href='/bookings/{secondBooking.Id}']");
        cut.Markup.ShouldContain(second.PersonalInfo.FirstName, StringComparison.Ordinal);
        cut.FindAll($"a[href='/bookings/{firstBooking.Id}']").ShouldBeEmpty();
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public void Customer_details_defers_booking_choices_until_the_form_opens()
    {
        // Arrange
        var customer = BuildCustomerDetailsDto();
        _page.Customers.AddCustomerDetails(customer);
        foreach (var index in Enumerable.Range(0, 800))
        {
            _page.Customers.AddCustomer(BuildCustomerDto(firstName: $"Fixture{index:D3}"));
        }

        // Act
        var cut = _page.Show(customer.Id);
        cut.WaitForElement("button:contains('Add Booking')");

        // Assert
        _page.Tours.TourPageRequests.ShouldBeEmpty();
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task Booking_form_finds_a_tour_beyond_the_first_option_window_and_loads_its_details()
    {
        // Arrange
        var customer = BuildCustomerDetailsDto();
        _page.Customers.AddCustomerDetails(customer);
        foreach (var index in Enumerable.Range(0, 800))
        {
            _page.Tours.AddTour(BuildTourDto(
                id: Guid.Parse($"10000000-0000-0000-0000-{index:D12}"),
                identifier: $"FIXTURE-{index:D3}", name: $"Fixture Tour {index:D3}"));
        }

        var selected = BuildTourDto(
            id: Guid.Parse("00000000-0000-0000-0000-000000000001"),
            identifier: "TARGET-TOUR", name: "Selected Tour", maxCustomers: 12, currentCustomerCount: 5);
        _page.Tours.AddTour(selected);
        var detailIds = new List<Guid>();
        _page.Tours.SetGetTourByIdHandler((id, ct) =>
        {
            ct.ThrowIfCancellationRequested();
            detailIds.Add(id);
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, selected));
        });
        var cut = _page.Show(customer.Id);

        // Act
        await cut.WaitForElement("button:contains('Add Booking')").ClickAsync();
        var form = cut.FindComponent<CustomerBookingCreateForm>();
        form.WaitForAssertion(() => form.FindAll("#tourId option").Count.ShouldBe(21));
        var firstWindow = form.Find("#tourId").TextContent;
        await form.Find("#tourSearch").InputAsync(new ChangeEventArgs { Value = "target-tour" });
        await form.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = selected.Id.ToString() });

        // Assert
        firstWindow.ShouldNotContain(selected.Name, StringComparison.Ordinal);
        form.WaitForAssertion(() => form.Markup.ShouldContain("7 spots available", StringComparison.Ordinal));
        form.Markup.ShouldContain("Price Breakdown", StringComparison.Ordinal);
        detailIds.ShouldBe([selected.Id]);
        _page.Tours.TourPageRequests.ShouldBeEmpty();
    }

    [Fact]
    public void Displays_page_title_and_header()
    {
        // Arrange
        var customer = _page.Store(BuildCustomerDetailsDto());

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var heading = cut.Find("h1");
        heading.TextContent.ShouldContain("Customer Details", StringComparison.Ordinal);
        heading.InnerHtml.ShouldContain("bi-person-circle", StringComparison.Ordinal);
    }

    [Fact]
    public void Displays_back_to_customers_button()
    {
        // Arrange
        var customer = _page.Store(BuildCustomerDetailsDto());

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var backButton = cut.Find("a.btn-outline-secondary[href='/customers']");
        backButton.TextContent.ShouldContain("Back to Customers", StringComparison.Ordinal);
    }

    [Fact]
    public void Displays_edit_customer_button()
    {
        // Arrange
        var customer = _page.Store(BuildCustomerDetailsDto());

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var editButton = cut.Find($"a.btn-primary[href='/customers/{customer.Id}/edit']");
        editButton.TextContent.ShouldContain("Edit Customer", StringComparison.Ordinal);
    }

    [Fact]
    public void Displays_personal_information_card()
    {
        // Arrange
        var personalInfo = new PersonalInfoDto
        {
            FirstName = "Jane",
            LastName = "Smith",
            Gender = "Female",
            BirthDate = DateOnly.FromDateTime(new DateTime(1990, 5, 15, 0, 0, 0, DateTimeKind.Unspecified)),
            Nationality = "Canada",
            Occupation = "Software Developer"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(personalInfo: personalInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Personal Information", "Jane Smith", "15/05/1990", "Female", "Canada", "Software Developer");
    }

    [Fact]
    public void Displays_contact_information_card()
    {
        // Arrange
        var contactInfo = new ContactInfoDto
        {
            Email = "test@example.com",
            Mobile = "+1-555-0123",
            Instagram = null,
            Facebook = null
        };
        var customer = _page.Store(BuildCustomerDetailsDto(contactInfo: contactInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldLinkTo("mailto:test@example.com", "test@example.com");

        cut.ShouldLinkTo("tel:+1-555-0123", "+1-555-0123");
    }

    [Fact]
    public void Displays_instagram_when_present()
    {
        // Arrange
        var contactInfo = new ContactInfoDto
        {
            Email = "test@example.com",
            Mobile = "+1234567890",
            Instagram = "johndoe",
            Facebook = null
        };
        var customer = _page.Store(BuildCustomerDetailsDto(contactInfo: contactInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldLinkToProfile("https://instagram.com/johndoe", "johndoe");
    }

    [Fact]
    public void Does_not_display_instagram_when_empty()
    {
        // Arrange
        var contactInfo = new ContactInfoDto
        {
            Email = "test@example.com",
            Mobile = "+1234567890",
            Instagram = null,
            Facebook = null
        };
        var customer = _page.Store(BuildCustomerDetailsDto(contactInfo: contactInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var html = cut.Markup;
        html.ShouldNotContain("Instagram", StringComparison.Ordinal);
    }

    [Fact]
    public void Displays_facebook_when_present()
    {
        // Arrange
        var contactInfo = new ContactInfoDto
        {
            Email = "test@example.com",
            Mobile = "+1234567890",
            Instagram = null,
            Facebook = "john.doe"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(contactInfo: contactInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldLinkToProfile("https://facebook.com/john.doe", "john.doe");
    }

    [Fact]
    public void Displays_identification_information()
    {
        // Arrange
        var identificationInfo = new IdentificationInfoDto
        {
            NationalId = "XYZ987654",
            IdNationality = "Brazil"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(identificationInfo: identificationInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Identification", "XYZ987654", "Brazil");
    }

    [Fact]
    public void Displays_address_information()
    {
        // Arrange
        var address = new AddressDto
        {
            Street = "456 Oak Avenue",
            Complement = "Apt 7B",
            Neighborhood = "Westside",
            PostalCode = "90210",
            City = "Los Angeles",
            State = "CA",
            Country = "US"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(address: address));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Address", "456 Oak Avenue", "Apt 7B", "Westside", "90210", "Los Angeles", "CA", "United States");
    }

    [Fact]
    public void Does_not_display_address_complement_when_empty()
    {
        // Arrange
        var address = new AddressDto
        {
            Street = "123 Main St",
            Complement = null,
            Neighborhood = "Downtown",
            PostalCode = "10001",
            City = "New York",
            State = "NY",
            Country = "US"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(address: address));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var card = cut.Find("div.card:has(h5:contains('Address'))");
        var complementLabel = card.QuerySelector("dt:contains('Complement')");
        complementLabel.ShouldBeNull();
    }

    [Fact]
    public void Displays_physical_information()
    {
        // Arrange
        var physicalInfo = new PhysicalInfoDto
        {
            WeightKg = 82,
            HeightCentimeters = 180,
            BikeType = BikeTypeDto.EBike
        };
        var customer = _page.Store(BuildCustomerDetailsDto(physicalInfo: physicalInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Physical Information", "82 kg", "180 cm", "EBike");
    }

    [Fact]
    public void Displays_accommodation_preferences()
    {
        // Arrange
        var accommodationPreferences = new AccommodationPreferencesDto
        {
            RoomType = RoomTypeDto.SingleOccupancy,
            BedType = BedTypeDto.DoubleBed,
            CompanionId = null
        };
        var customer = _page.Store(BuildCustomerDetailsDto(accommodationPreferences: accommodationPreferences));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Accommodation Preferences", "Single", "Double Bed");
    }

    [Fact]
    public void Displays_companion_ID_when_present()
    {
        // Arrange
        var companionId = Guid.NewGuid();
        var accommodationPreferences = new AccommodationPreferencesDto
        {
            RoomType = RoomTypeDto.DoubleOccupancy,
            BedType = BedTypeDto.DoubleBed,
            CompanionId = companionId
        };
        var customer = _page.Store(BuildCustomerDetailsDto(accommodationPreferences: accommodationPreferences));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Accommodation Preferences", companionId.ToString());
    }

    [Fact]
    public void Displays_emergency_contact_information()
    {
        // Arrange
        var emergencyContact = new EmergencyContactDto
        {
            Name = "Sarah Connor",
            Mobile = "+1-555-HELP"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(emergencyContact: emergencyContact));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Emergency Contact", "Sarah Connor");

        cut.ShouldLinkTo("tel:+1-555-HELP", "+1-555-HELP");
    }

    [Fact]
    public void Displays_medical_information_when_present()
    {
        // Arrange
        var medicalInfo = new MedicalInfoDto
        {
            Allergies = "Peanuts, Shellfish",
            AdditionalInfo = "Requires insulin"
        };
        var customer = _page.Store(BuildCustomerDetailsDto(medicalInfo: medicalInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Medical Information", "Peanuts, Shellfish", "Requires insulin");
    }

    [Fact]
    public void Displays_no_medical_info_message_when_empty()
    {
        // Arrange
        var medicalInfo = new MedicalInfoDto
        {
            Allergies = null,
            AdditionalInfo = null
        };
        var customer = _page.Store(BuildCustomerDetailsDto(medicalInfo: medicalInfo));

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        cut.ShouldShowInCard("Medical Information", "No medical information provided");
    }

    [Fact]
    public void Displays_bookings_section_header()
    {
        // Arrange
        var customer = _page.Store(BuildCustomerDetailsDto());

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var bookingsCard = cut.Find("div.card:has(h5:contains('Bookings'))");
        _ = bookingsCard.ShouldNotBeNull();

        var addBookingButton = cut.Find("button:contains('Add Booking')");
        _ = addBookingButton.ShouldNotBeNull();
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task Create_booking_validation_problem_shows_server_validation_errors()
    {
        // Arrange
        var (customer, tour) = _page.StoreBookableCustomer();
        _page.Bookings.SetCreateBookingOutcome(new HttpOutcome
        {
            Kind = HttpOutcomeKind.ValidationProblem,
            StatusCode = HttpStatusCode.BadRequest,
            ValidationErrors = new Dictionary<string, string[]>
            {
                [nameof(CreateBookingDto.TourId)] = ["Select an available tour."]
            }
        });

        var cut = await _page.OpenForBooking(customer.Id);

        // Act
        await cut.SubmitNewBooking(tour.Id);

        // Assert
        await cut.ShouldKeepBookingFormWithMessage("Select an available tour.");
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task Create_booking_validation_problem_withholds_unknown_and_hostile_server_text()
    {
        // Arrange
        const string Hostile = "<script>alert(1)</script> at Server.Internal.Handler() in /src/Secret.cs:line 42";
        var (customer, tour) = _page.StoreBookableCustomer();
        _page.Bookings.SetCreateBookingOutcome(new HttpOutcome
        {
            Kind = HttpOutcomeKind.ValidationProblem,
            StatusCode = HttpStatusCode.BadRequest,
            ValidationErrors = new Dictionary<string, string[]>
            {
                ["internalRuleSet"] = [Hostile],
                [nameof(CreateBookingDto.TourId)] = [Hostile]
            }
        });
        var cut = await _page.OpenForBooking(customer.Id);
        var form = await cut.FillBookingForm(tour.Id);

        // Act
        await cut.InvokeAsync(() => form.Find("form").Submit());

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            cut.Markup.ShouldContain("Failed to create booking. Please try again.", StringComparison.Ordinal);
            cut.Markup.ShouldContain("This value is not valid. Check it and try again.", StringComparison.Ordinal);
        });
        cut.Markup.ShouldNotContain("alert(1)", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Secret.cs", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ApiProblemCodes.ConcurrencyConflict, "We couldn't create the booking, because the tour changed at the same time. Nothing was saved. Try again.")]
    [InlineData("conflict", "We couldn't create the booking, because the tour or a traveler does not allow it. The tour can be full or retired, or a traveler's data can have been erased. Check the tour and the travelers before you try again.")]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task A_conflict_of_a_new_booking_says_whether_to_try_again_or_to_check_the_tour_and_keeps_the_form(string code, string expected)
    {
        // Arrange
        var (customer, tour) = _page.StoreBookableCustomer();
        _page.Bookings.SetCreateBookingOutcome(
            ConflictOutcomes.Create(code));

        var cut = await _page.OpenForBooking(customer.Id);

        // Act
        await cut.SubmitNewBooking(tour.Id);

        // Assert
        await cut.ShouldKeepBookingFormWithMessage(expected);
    }

    [Fact]
    [Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
    [Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
    public async Task Create_booking_success_shows_confirmation_and_closes_form()
    {
        // Arrange
        JSInterop.Mode = JSRuntimeMode.Loose;
        var (customer, tour) = _page.StoreBookableCustomer();

        var cut = await _page.OpenForBooking(customer.Id);

        // Act
        await cut.SubmitNewBooking(tour.Id);

        // Assert
        await cut.WaitForAssertionAsync(() =>
        {
            cut.Markup.ShouldContain("Booking created successfully.", StringComparison.Ordinal);
            cut.Markup.ShouldNotContain("Create New Booking", StringComparison.Ordinal);
            cut.Markup.ShouldNotContain("No bookings found.", StringComparison.Ordinal);
        });
        _page.Bookings.HistoryRequests.ShouldBe(Enumerable.Repeat((customer.Id, false, 1, BookingPageSort.Default, false), 2));
    }

    [Fact]
    public void Has_toastnotification_component()
    {
        // Arrange
        var customer = _page.Store(BuildCustomerDetailsDto());

        // Act
        var cut = _page.Open(customer.Id);

        // Assert
        var toast = cut.FindComponent<SharedKernel.Blazor.ToastNotification>();
        _ = toast.ShouldNotBeNull();
    }

    [Fact]
    public void Transport_failure_while_loading_shows_a_safe_error_message()
    {
        // Arrange
        _page.Customers.SetGetCustomerByIdOutcome(FakeApiClientOutcomes.TransportFailure<CustomerDetailsDto>());

        // Act
        var cut = _page.Show(Guid.NewGuid());

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.ShouldBe("The customer could not be loaded."));
    }
}
