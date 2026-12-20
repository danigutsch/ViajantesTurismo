using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Mappings;

public sealed class AdminMapperGuardTests
{
    [Fact]
    public void Document_privacy_and_payment_mappings_reject_missing_inputs_and_name_the_missing_parameter()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var now = new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero);
        (string Parameter, Action Map)[] cases =
        [
            ("watermark", () => DocumentDispositionHistoryExportMapper.MapToWatermarkDto(null!)),
            ("export", () => DocumentDispositionHistoryExportMapper.MapToDto(null!)),
            ("file", () => DocumentDispositionHistoryExportMapper.MapToExport(null!)),
            ("hold", () => DocumentHoldMapper.MapToGetDocumentHoldDto(null!, now)),
            ("revision", () => DocumentMapper.MapToGetDocumentDto(document, null!, default)),
            ("state", () => PaymentAccountMappings.ToDto(null!)),
            ("domainEvent", () => SubjectRequestAuditTrailMappings.Map(null!, now)),
            ("inventory", () => SubjectRequestMappings.ToExport(Guid.CreateVersion7(), null!, null, now)),
            ("domainEvent", () => TourRetirementAuditTrailMappings.Map(null!, now)),
        ];

        // Act
        // Assert
        foreach (var (parameter, map) in cases)
        {
            map.ShouldThrow<ArgumentNullException>().ParamName.ShouldBe(parameter);
        }
    }
}
