using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Source-generated JSON metadata for the disposition history client.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CreateDocumentDispositionWatermarkDto))]
[JsonSerializable(typeof(GetDocumentDispositionWatermarkDto))]
[JsonSerializable(typeof(GetDocumentDispositionReplayDto))]
[JsonSerializable(typeof(ContractValidationProblemDto))]
internal sealed partial class DispositionHistoryApiClientJsonContext : JsonSerializerContext;
