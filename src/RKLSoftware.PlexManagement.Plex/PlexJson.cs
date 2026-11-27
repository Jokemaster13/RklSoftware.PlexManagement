using System.Text.Json;
using System.Text.Json.Serialization;

namespace RKLSoftware.PlexManagement.Plex;

internal static class PlexJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
        => new()
        {
            PropertyNameCaseInsensitive = false,
            PropertyNamingPolicy = null,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };
}
