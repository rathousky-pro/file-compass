using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FileCompass
{
    // Keep the existing file and worker protocol while moving off System.Web.
    internal sealed class JavaScriptSerializer
    {
        const int DefaultDepth = 100;
        static readonly UntypedValueConverter UntypedValues = new UntypedValueConverter();
        static readonly LegacyDateConverter LegacyDates = new LegacyDateConverter();
        static readonly JsonSerializerOptions DefaultOptions = CreateOptions(DefaultDepth);

        public int MaxJsonLength { get; set; } = 2097152;
        public int RecursionLimit { get; set; } = DefaultDepth;

        JsonSerializerOptions Options => RecursionLimit == DefaultDepth ? DefaultOptions : CreateOptions(RecursionLimit);

        static JsonSerializerOptions CreateOptions(int depth) => new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNameCaseInsensitive = true,
            MaxDepth = depth,
            Converters = { UntypedValues, LegacyDates }
        };

        string CheckLength(string value)
        {
            if (value.Length > MaxJsonLength) throw new ArgumentException("JSON exceeds its length limit.");
            return value;
        }

        public string Serialize(object value) => CheckLength(JsonSerializer.Serialize(value, Options));
        public T Deserialize<T>(string value)
        {
            try { return JsonSerializer.Deserialize<T>(CheckLength(value), Options); }
            catch (JsonException ex) { throw new ArgumentException(ex.Message, nameof(value), ex); }
        }
        public object DeserializeObject(string value) => Deserialize<object>(value);

        sealed class UntypedValueConverter : JsonConverter<object>
        {
            public override object Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        return JsonSerializer.Deserialize<Dictionary<string, object>>(ref reader, options);
                    case JsonTokenType.StartArray:
                        return JsonSerializer.Deserialize<object[]>(ref reader, options);
                    case JsonTokenType.String:
                        return reader.GetString();
                    case JsonTokenType.True:
                    case JsonTokenType.False:
                        return reader.GetBoolean();
                    case JsonTokenType.Number:
                        if (reader.TryGetInt32(out int integer)) return integer;
                        if (reader.TryGetInt64(out long wideInteger)) return wideInteger;
                        if (reader.TryGetDecimal(out decimal number)) return number;
                        return reader.GetDouble();
                    default:
                        throw new JsonException();
                }
            }

            public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
            {
                if (value.GetType() == typeof(object))
                {
                    writer.WriteStartObject();
                    writer.WriteEndObject();
                    return;
                }
                JsonSerializer.Serialize(writer, value, value.GetType(), options);
            }
        }

        sealed class LegacyDateConverter : JsonConverter<DateTime>
        {
            public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                string value = reader.GetString();
                if (value != null && value.StartsWith("/Date(", StringComparison.Ordinal) &&
                    value.EndsWith(")/", StringComparison.Ordinal) &&
                    Int64.TryParse(value.AsSpan(6, value.Length - 8), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out long milliseconds))
                    return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
                return reader.GetDateTime();
            }

            public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
            {
                long milliseconds = new DateTimeOffset(value.ToUniversalTime()).ToUnixTimeMilliseconds();
                writer.WriteRawValue("\"\\/Date(" + milliseconds.ToString(CultureInfo.InvariantCulture) + ")\\/\"");
            }
        }
    }
}
