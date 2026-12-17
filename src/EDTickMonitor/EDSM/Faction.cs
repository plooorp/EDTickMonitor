using System.Text.Json;
using System.Text.Json.Serialization;

namespace EDTickMonitor.EDSM;

[JsonConverter(typeof(FactionJsonConverter))]
public record Faction
(
    int Id,
    string Name,
    double Influence,
    DateTimeOffset LastUpdate
);

public class FactionJsonConverter : JsonConverter<Faction>
{
    public override Faction? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException($"Failed to read {nameof(Faction)}: expected StartObject token");

        int? id = null;
        string? name = null;
        double? influence = null;
        DateTimeOffset? lastUpdate = null;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                if (id.HasValue && influence.HasValue && name is not null && lastUpdate.HasValue)
                    return new Faction(id.Value, name, influence.Value, lastUpdate.Value);
                throw new JsonException($"Cannot read {nameof(Faction)}: missing values");
            }
            if (reader.TokenType == JsonTokenType.PropertyName)
            {
                string? propertyName = reader.GetString();
                reader.Read();
                if (propertyName == "id")
                    id = reader.GetInt32();
                else if (propertyName == "name")
                    name = reader.GetString();
                else if (propertyName == "influence")
                    influence = reader.GetDouble();
                else if (propertyName == "lastUpdate")
                    lastUpdate = DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64());
                else
                    reader.Skip();
            }
        }
        throw new JsonException($"Failed to read {nameof(Faction)}: expected EndObject token");
    }

    public override void Write(Utf8JsonWriter writer, Faction value, JsonSerializerOptions options)
    {
        throw new NotImplementedException();
    }
}
