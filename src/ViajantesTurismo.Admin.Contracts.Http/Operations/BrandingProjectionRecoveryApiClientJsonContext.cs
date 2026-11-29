using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Source-generated JSON metadata for the Admin Branding projection recovery client.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(GetBrandingProjectionRecoveryDto))]
[JsonSerializable(typeof(CreateBrandingProjectionRecoveryDto))]
[JsonSerializable(typeof(CreateBrandingReseedAuthorizationDto))]
[JsonSerializable(typeof(ContractValidationProblemDto))]
internal sealed partial class BrandingProjectionRecoveryApiClientJsonContext : JsonSerializerContext;
