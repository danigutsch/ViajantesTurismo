using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Source-generated JSON serialization context for the Tours API client.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ContractValidationProblemDto))]
[JsonSerializable(typeof(GetTourDto))]
[JsonSerializable(typeof(GetTourPageDto))]
[JsonSerializable(typeof(TourOptionSearchDto))]
[JsonSerializable(typeof(GetTourOptionsDto))]
[JsonSerializable(typeof(CreateTourDto))]
[JsonSerializable(typeof(UpdateTourDto))]
[JsonSerializable(typeof(GetTourSettingsDto))]
[JsonSerializable(typeof(UpdateTourSettingsDto))]
internal sealed partial class ToursApiClientJsonContext : JsonSerializerContext;
