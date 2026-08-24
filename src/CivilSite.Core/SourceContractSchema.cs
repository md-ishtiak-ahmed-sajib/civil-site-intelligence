using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace CivilSite.Core;

internal static class SourceContractSchema
{
    internal static string Checksum(string content)
    {
        IReadOnlyList<string> fields;
        if (content.TrimStart().StartsWith('<'))
        {
            var xml = XDocument.Parse(content);
            fields = xml.Descendants().Where(element => element.Name.LocalName is "Name" or "Dimension")
                .Select(element => $"{element.Name.LocalName}:{element.Value.Trim()}")
                .ToArray();
        }
        else
        {
            using var document = JsonDocument.Parse(content);
            // Materialize while the owner document is alive. JsonElement values
            // cannot be enumerated after JsonDocument.Dispose has run.
            fields = JsonSchema(document.RootElement).ToArray();
        }

        var material = string.Join('|', fields.Order(StringComparer.OrdinalIgnoreCase));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }

    private static IEnumerable<string> JsonSchema(JsonElement root)
    {
        var collection = root.TryGetProperty("fields", out var arcFields) ? arcFields
            : root.TryGetProperty("columns", out var socrataFields) ? socrataFields
            : default;
        if (collection.ValueKind == JsonValueKind.Array)
        {
            foreach (var field in collection.EnumerateArray())
                yield return $"{Text(field, "name") ?? Text(field, "fieldName")}:{Text(field, "type") ?? Text(field, "dataTypeName")}";
            yield break;
        }

        foreach (var property in root.EnumerateObject())
            yield return $"root:{property.Name}:{property.Value.ValueKind}";
    }

    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) ? value.ToString() : null;
}
