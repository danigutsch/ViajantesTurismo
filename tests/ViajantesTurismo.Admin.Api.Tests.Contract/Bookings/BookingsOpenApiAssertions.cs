using SharedKernel.Testing.Contracts;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Bookings;

/// <summary>
/// Expectations on the bookings OpenAPI contract slice.
/// </summary>
internal static class BookingsOpenApiAssertions
{
    /// <summary>
    /// Expects the canonical bookings contract slice values that consumers rely on.
    /// </summary>
    public static void ShouldMatchCanonicalConsumerSlice(this BookingsOpenApiContractDto contract)
    {
        contract.OpenApiVersion.ShouldBe("3.2.0");
        contract.Title.ShouldBe("ViajantesTurismo.Admin.Api | bookings");
        contract.GetBookingPageOperationId.ShouldBe("GetBookingPage");
        contract.GetBookingByIdOperationId.ShouldBe("GetBookingById");
        contract.CreateBookingOperationId.ShouldBe("CreateBooking");
        contract.CreateBookingSchemaReference.ShouldBe("#/components/schemas/CreateBookingDto");
        contract.DeleteBookingOperationId.ShouldBe("DeleteBooking");
        contract.GetTourBookingPageOperationId.ShouldBe("GetTourBookingPage");
        contract.GetCustomerBookingPageOperationId.ShouldBe("GetCustomerBookingPage");
        contract.UpdateBookingDiscountOperationId.ShouldBe("UpdateBookingDiscount");
        contract.UpdateBookingDiscountSchemaReference.ShouldBe("#/components/schemas/UpdateBookingDiscountDto");
        contract.UpdateBookingDetailsOperationId.ShouldBe("UpdateBookingDetails");
        contract.UpdateBookingDetailsSchemaReference.ShouldBe("#/components/schemas/UpdateBookingDetailsDto");
        contract.UpdateBookingNotesOperationId.ShouldBe("UpdateBookingNotes");
        contract.UpdateBookingNotesSchemaReference.ShouldBe("#/components/schemas/UpdateBookingNotesDto");
        contract.ConfirmBookingOperationId.ShouldBe("ConfirmBooking");
        contract.CancelBookingOperationId.ShouldBe("CancelBooking");
        contract.CompleteBookingOperationId.ShouldBe("CompleteBooking");
    }

    /// <summary>
    /// Expects the generated bookings contract slice to stay compatible with the canonical one.
    /// </summary>
    public static void ShouldMatchCanonicalArtifact(
        this BookingsOpenApiContractDto generatedContract,
        BookingsOpenApiContractDto canonicalContract)
    {
        ContractArtifactAssertions.MatchesGeneratedArtifact(canonicalContract, generatedContract);
    }

    /// <summary>
    /// Expects a document without the superseded bookings operations: no GET on the collection and no history paths by owner.
    /// </summary>
    public static void ShouldNotDefineSupersededOperations(this BookingsOpenApiDocumentDto document)
    {
        var paths = document.Paths.ShouldNotBeNull();
        var collection = paths.GetValueOrDefault(BookingsOpenApiDocumentClient.RoutePrefix).ShouldNotBeNull();

        collection.Get.ShouldBeNull();
        paths.ContainsKey($"{BookingsOpenApiDocumentClient.RoutePrefix}/tour/{{tourId}}").ShouldBeFalse();
        paths.ContainsKey($"{BookingsOpenApiDocumentClient.RoutePrefix}/customer/{{customerId}}").ShouldBeFalse();
    }
}
