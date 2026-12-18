using System.Text.Json.Serialization;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api;

/// <summary>
/// JSON serialization context for Native AOT compatibility.
/// Only top-level types used in API endpoints need to be listed.
/// </summary>
[JsonSerializable(typeof(CreateTourDto))]
[JsonSerializable(typeof(UpdateTourDto))]
[JsonSerializable(typeof(GetTourDto))]
[JsonSerializable(typeof(GetTourRetirementDto))]
[JsonSerializable(typeof(CreateCustomerDto))]
[JsonSerializable(typeof(UpdateCustomerDto))]
[JsonSerializable(typeof(GetCustomerDto))]
[JsonSerializable(typeof(CustomerDetailsDto))]
[JsonSerializable(typeof(CreateBookingDto))]
[JsonSerializable(typeof(GetBookingDto))]
[JsonSerializable(typeof(UpdateBookingDetailsDto))]
[JsonSerializable(typeof(UpdateBookingDiscountDto))]
[JsonSerializable(typeof(UpdateBookingNotesDto))]
[JsonSerializable(typeof(ImportResultDto))]
[JsonSerializable(typeof(DocumentMaintenanceHistoryDto))]
[JsonSerializable(typeof(GetDocumentMaintenanceTimelineDto))]
[JsonSerializable(typeof(GetDocumentMaintenanceExecutionsDto))]
[JsonSerializable(typeof(CreateDocumentMaintenanceControlDto))]
[JsonSerializable(typeof(GetMessagingHealthDto))]
[JsonSerializable(typeof(GetCatalogDeliveryPageDto))]
[JsonSerializable(typeof(GetOutboxDeliveryPageDto))]
[JsonSerializable(typeof(GetTourSettingsDto))]
[JsonSerializable(typeof(UpdateTourSettingsDto))]
[JsonSerializable(typeof(CreateStaffMemberDto))]
[JsonSerializable(typeof(ChangeStaffMemberRoleDto))]
[JsonSerializable(typeof(GetStaffDirectoryDto))]
[JsonSerializable(typeof(CreateSubjectRequestDto))]
[JsonSerializable(typeof(VerifySubjectIdentityDto))]
[JsonSerializable(typeof(RejectSubjectRequestDto))]
[JsonSerializable(typeof(GetSubjectRequestsDto))]
[JsonSerializable(typeof(GetSubjectRequestDto))]
[JsonSerializable(typeof(GetSubjectAccessExportDto))]
[JsonSerializable(typeof(GetBrandingProjectionRecoveryDto))]
[JsonSerializable(typeof(CreateBrandingProjectionRecoveryDto))]
[JsonSerializable(typeof(CreateBrandingReseedAuthorizationDto))]
[JsonSerializable(typeof(CreateDocumentDispositionWatermarkDto))]
[JsonSerializable(typeof(GetDocumentDispositionWatermarkDto))]
[JsonSerializable(typeof(DocumentDispositionHistoryExportDto))]
[JsonSerializable(typeof(GetDocumentDispositionReplayDto))]
[JsonSerializable(typeof(CreateMessagingControlDto))]
[JsonSerializable(typeof(MessagingBodyDto))]
[JsonSerializable(typeof(MessagingDiagnosticsExportDto))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(Guid?[]))]
internal sealed partial class AppJsonSerializerContext : JsonSerializerContext;
