using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tabler.Avalonia.Generator;

internal sealed record LucideEntry(
    [property: JsonPropertyName("Name")] string Name,
    [property: JsonPropertyName("Value")] int Value);

internal sealed record CatalogEntry(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("slug")] string Slug,
    [property: JsonPropertyName("lucideName")] string? LucideName,
    [property: JsonPropertyName("hasOutline")] bool HasOutline,
    [property: JsonPropertyName("hasFilled")] bool HasFilled);

internal sealed record LegacySlotAlias(
    [property: JsonPropertyName("lucideId")] int LucideId,
    [property: JsonPropertyName("lucideName")] string LucideName,
    [property: JsonPropertyName("targetSlug")] string TargetSlug);

internal sealed record CatalogDocument(
    [property: JsonPropertyName("tablerVersion")] string TablerVersion,
    [property: JsonPropertyName("lucideBaselineCount")] int LucideBaselineCount,
    [property: JsonPropertyName("icons")] List<CatalogEntry> Icons,
    [property: JsonPropertyName("legacyAliases")] List<LegacySlotAlias> LegacyAliases);

internal sealed record TablerSvgNode(string Tag, Dictionary<string, string> Attributes);

internal sealed record TablerSourceData(
    string Version,
    Dictionary<string, List<TablerSvgNode>> OutlineNodes,
    Dictionary<string, List<TablerSvgNode>> FilledNodes,
    Dictionary<string, List<string>> TagsBySlug);

internal static class TablerSourceLoader
{
    public static TablerSourceData Load(string sourceDirectory)
    {
        var packageJsonPath = Path.Combine(sourceDirectory, "package.json");
        var iconsJsonPath = Path.Combine(sourceDirectory, "icons.json");
        var outlinePath = Path.Combine(sourceDirectory, "tabler-nodes-outline.json");
        var filledPath = Path.Combine(sourceDirectory, "tabler-nodes-filled.json");

        if (!File.Exists(packageJsonPath) || !File.Exists(iconsJsonPath) || !File.Exists(outlinePath) || !File.Exists(filledPath))
        {
            throw new FileNotFoundException($"Invalid @tabler/icons package directory: {sourceDirectory}");
        }

        using var packageDoc = JsonDocument.Parse(File.ReadAllText(packageJsonPath));
        var version = packageDoc.RootElement.GetProperty("version").GetString()
            ?? throw new InvalidDataException("Missing version in package.json.");

        var outline = ParseNodes(outlinePath);
        var filled = ParseNodes(filledPath);
        var tagsBySlug = ParseTags(iconsJsonPath);
        return new TablerSourceData(version, outline, filled, tagsBySlug);
    }

    private static Dictionary<string, List<TablerSvgNode>> ParseNodes(string jsonPath)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
        var result = new Dictionary<string, List<TablerSvgNode>>(StringComparer.Ordinal);
        foreach (var iconProp in doc.RootElement.EnumerateObject())
        {
            var list = new List<TablerSvgNode>();
            foreach (var nodeEl in iconProp.Value.EnumerateArray())
            {
                if (nodeEl.GetArrayLength() < 2)
                {
                    throw new InvalidDataException($"Invalid node tuple in {jsonPath} for {iconProp.Name}.");
                }

                var tag = nodeEl[0].GetString() ?? throw new InvalidDataException("Null SVG tag.");
                var attrs = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var attrProp in nodeEl[1].EnumerateObject())
                {
                    attrs[attrProp.Name] = attrProp.Value.GetString() ?? string.Empty;
                }

                list.Add(new TablerSvgNode(tag, attrs));
            }

            result.Add(iconProp.Name, list);
        }

        return result;
    }

    private static Dictionary<string, List<string>> ParseTags(string iconsJsonPath)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(iconsJsonPath));
        var result = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var iconProp in doc.RootElement.EnumerateObject())
        {
            var tags = new List<string>();
            if (iconProp.Value.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in tagsEl.EnumerateArray())
                {
                    var raw = item.ValueKind switch
                    {
                        JsonValueKind.String => item.GetString(),
                        JsonValueKind.Number => item.GetRawText(),
                        _ => null
                    };

                    if (string.IsNullOrWhiteSpace(raw))
                    {
                        continue;
                    }

                    var normalized = NormalizeTag(raw);
                    if (normalized.Length >= 3)
                    {
                        tags.Add(normalized);
                    }
                }
            }

            result[iconProp.Name] = tags;
        }

        return result;
    }

    private static string NormalizeTag(string raw)
    {
        var sb = new StringBuilder(raw.Length);
        var prevHyphen = true;
        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToLowerInvariant(ch));
                prevHyphen = false;
            }
            else if (!prevHyphen)
            {
                sb.Append('-');
                prevHyphen = true;
            }
        }

        if (sb.Length > 0 && sb[^1] == '-')
        {
            sb.Length--;
        }

        return sb.ToString();
    }
}
