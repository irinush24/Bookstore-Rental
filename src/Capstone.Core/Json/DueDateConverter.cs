using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Capstone.Core.Json;

/// <summary>Writes "2026-12-24". Also reads "2026-12-24T00:00:00", which files saved before due dates were DateOnly have.</summary>
public sealed class DueDateConverter : JsonConverter<DateOnly>
{
    public override DateOnly Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        DateOnly.TryParseExact(reader.GetString()?.Split('T')[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date)
            ? date
            : throw new JsonException("A due date looks like 2026-12-24.");

    public override void Write(Utf8JsonWriter writer, DateOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
}
