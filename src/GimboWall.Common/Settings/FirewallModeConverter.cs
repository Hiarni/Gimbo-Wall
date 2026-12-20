using System.Text.Json;
using System.Text.Json.Serialization;
using GimboWall.Common.Models;

namespace GimboWall.Common.Settings;

/// <summary>By name, so the meaning never depends on enum order; the numeric values of older files are still read.</summary>
public sealed class FirewallModeConverter : JsonConverter<FirewallMode>
{
    public override FirewallMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number)
        {
            var legacy = reader.GetInt32();
            return Enum.IsDefined(typeof(FirewallMode), legacy)
                ? (FirewallMode)legacy
                : FirewallMode.Ask;
        }

        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (Enum.TryParse<FirewallMode>(text, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
                return parsed;
        }

        return FirewallMode.Ask;
    }

    public override void Write(Utf8JsonWriter writer, FirewallMode value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString());
}
