using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>Source-generated JSON metadata for confirmed messaging controls.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(CreateMessagingControlDto))]
[JsonSerializable(typeof(MessagingBodyDto))]
[JsonSerializable(typeof(MessagingDiagnosticsExportDto))]
[JsonSerializable(typeof(ContractValidationProblemDto))]
internal sealed partial class MessagingControlApiClientJsonContext : JsonSerializerContext;
