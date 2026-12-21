using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soenneker.GitHub.Repositories.PullRequests;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(RebaseRequest))]
internal partial class RebaseJsonContext : JsonSerializerContext;
