using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace UnderCover.Backend.Data;

internal static class JsonConversionExtensions
{
    // Stores a value as JSON in one column and compares it by its JSON.
    public static PropertyBuilder<T> HasJsonConversion<T>(this PropertyBuilder<T> property)
        where T : class, new() =>
        property.HasConversion(
            value => Serialize(value),
            json => Deserialize<T>(json),
            new ValueComparer<T>(
                (a, b) => Serialize(a) == Serialize(b),
                value => Serialize(value).GetHashCode(),
                value => Deserialize<T>(Serialize(value))));

    private static string Serialize<T>(T value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    private static T Deserialize<T>(string json)
        where T : new() =>
        JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web) ?? new();
}
