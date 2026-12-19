using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Source-generated JSON metadata for staff directory requests.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CreateStaffMemberDto))]
[JsonSerializable(typeof(ChangeStaffMemberRoleDto))]
[JsonSerializable(typeof(DeactivateStaffMemberDto))]
[JsonSerializable(typeof(GetStaffDirectoryDto))]
[JsonSerializable(typeof(ContractValidationProblemDto))]
internal sealed partial class StaffDirectoryApiClientJsonContext : JsonSerializerContext;
