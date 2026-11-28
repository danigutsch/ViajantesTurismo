using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Source-generated JSON metadata for the Admin data-subject request client.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(GetSubjectRequestsDto))]
[JsonSerializable(typeof(CreateSubjectRequestDto))]
[JsonSerializable(typeof(VerifySubjectIdentityDto))]
[JsonSerializable(typeof(RejectSubjectRequestDto))]
[JsonSerializable(typeof(GetSubjectAccessExportDto))]
[JsonSerializable(typeof(ContractValidationProblemDto))]
internal sealed partial class SubjectRequestApiClientJsonContext : JsonSerializerContext;
