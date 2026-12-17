using System.Text.Json;
using System.Text.Json.Serialization;

namespace EDTickMonitor.EDSM;

[JsonConverter(typeof(SystemFactionsJsonConverter))]
public record SystemFactions
(
    int Id,
    long Id64,
    string Name,
    List<Faction> Factions
);

public class SystemFactionsJsonConverter : JsonConverter<SystemFactions>
{
    public override SystemFactions? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException($"Cannot read {nameof(SystemFactions)}: expected StartObject token");

        int? id = null;
        long? id64 = null;
        string? name = null;
        List<Faction>? factions = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (id.HasValue && id64.HasValue && name is not null && factions is not null)
                    return new SystemFactions(id.Value, id64.Value, name, factions);
                throw new JsonException($"Cannot read {nameof(SystemFactions)}: missing values");
            }
            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                string? propertyName = reader.GetString();
                reader.Read();
                if (propertyName == "id")
                    id = reader.GetInt32();
                else if (propertyName == "id64")
                    id64 = reader.GetInt64();
                else if (propertyName == "name")
                    name = reader.GetString();
                else if (propertyName == "factions")
                    factions = JsonSerializer.Deserialize<List<Faction>>(ref reader, options);
                else
                    reader.Skip();
            }
        }
        throw new JsonException($"Cannot read {nameof(SystemFactions)}: expected EndObject token");
    }

    public override void Write(Utf8JsonWriter writer, SystemFactions value, JsonSerializerOptions options)
    {
        throw new NotImplementedException();
    }
}
