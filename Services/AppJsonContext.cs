using System.Text.Json;
using System.Text.Json.Serialization;
using NetSentinel.Models;

namespace NetSentinel.Services;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true,
    AllowTrailingCommas = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(HistoryArchive))]
[JsonSerializable(typeof(JsonExportDocument))]
[JsonSerializable(typeof(ScanReport))]
[JsonSerializable(typeof(HistoryEntry))]
[JsonSerializable(typeof(HostResult))]
internal partial class AppJsonContext : JsonSerializerContext
{
}
