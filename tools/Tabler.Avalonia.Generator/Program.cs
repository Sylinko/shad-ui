using System.Buffers.Binary;
using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Tabler.Avalonia.Generator;
using Tabler.Avalonia.Internal;

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true
};

try
{
    if (args.Length == 0 || args[0] is "--help" or "-h")
    {
        Console.WriteLine(
            """
            Usage: dotnet run --project tools/Tabler.Avalonia.Generator -- <sync|check> [options]
              --source <dir>          Path to unpacked @tabler/icons package directory.
              --npm-version <ver>     Download @tabler/icons@<ver> (or 'latest') from npm registry.
              --library-dir <dir>     Path to src/Tabler.Avalonia (auto-detected if omitted).
              --repo-root <dir>       Path to Everywhere repository root for usage scan (auto-detected if omitted).
            """);
        return 0;
    }

    var command = args[0];
    if (command is not ("sync" or "check"))
    {
        Console.Error.WriteLine($"Unknown command '{command}'. Expected 'sync' or 'check'.");
        return 1;
    }

    var options = ParseOptions(args.Skip(1).ToArray());
    var libraryDir = ResolveLibraryDir(options.GetValueOrDefault("--library-dir"));
    var repoRoot = ResolveRepoRoot(options.GetValueOrDefault("--repo-root"), libraryDir);

    string? tempDownloadDir = null;
    try
    {
        var sourceDir = options.GetValueOrDefault("--source");
        if (string.IsNullOrWhiteSpace(sourceDir))
        {
            var npmVersion = options.GetValueOrDefault("--npm-version", "latest");
            tempDownloadDir = Path.Combine(Path.GetTempPath(), "tabler-icons-" + Guid.NewGuid().ToString("N"));
            sourceDir = await DownloadTablerPackageAsync(npmVersion, tempDownloadDir);
        }

        sourceDir = Path.GetFullPath(sourceDir);
        var sourceData = TablerSourceLoader.Load(sourceDir);

        var catalogDir = Path.Combine(libraryDir, "Catalog");
        var baselinePath = Path.Combine(catalogDir, "lucide-baseline-0.1.61.json");
        var catalogPath = Path.Combine(catalogDir, "catalog.json");
        var unmappedReportPath = Path.Combine(catalogDir, "unmapped-lucide.md");
        var enumPath = Path.Combine(libraryDir, "TablerIconKind.g.cs");
        var binPath = Path.Combine(libraryDir, "Assets", "TablerIcons.bin");

        var lucideBaseline = JsonSerializer.Deserialize<List<LucideEntry>>(File.ReadAllText(baselinePath))
            ?? throw new InvalidDataException("Failed to read lucide-baseline-0.1.61.json.");
        var usedLucideNames = ScanUsedLucideNames(repoRoot, lucideBaseline);

        CatalogDocument catalog;
        if (File.Exists(catalogPath))
        {
            var existing = JsonSerializer.Deserialize<CatalogDocument>(File.ReadAllText(catalogPath))
                ?? throw new InvalidDataException("Failed to read existing catalog.json.");
            catalog = CatalogMapper.UpdateExistingCatalog(existing, sourceData);
            ValidateCatalogPreservation(existing, catalog, lucideBaseline);
        }
        else
        {
            catalog = CatalogMapper.BuildInitialCatalog(sourceData, lucideBaseline, usedLucideNames);
            ValidateCatalogPreservation(null, catalog, lucideBaseline);
        }

        var catalogBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(catalog, jsonOptions) + Environment.NewLine);
        var enumBytes = Encoding.UTF8.GetBytes(GenerateEnumsSource(catalog));
        var binBytes = BuildBinaryArchive(catalog, sourceData.OutlineNodes, sourceData.FilledNodes);
        var reportBytes = Encoding.UTF8.GetBytes(GenerateUnmappedReport(catalog, lucideBaseline, usedLucideNames));

        var outputs = new (string Path, byte[] Bytes)[]
        {
            (catalogPath, catalogBytes),
            (enumPath, enumBytes),
            (binPath, binBytes),
            (unmappedReportPath, reportBytes)
        };

        var changed = new List<string>();
        foreach (var (path, bytes) in outputs)
        {
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
            {
                changed.Add(path);
            }
        }

        if (command == "check")
        {
            if (changed.Count > 0)
            {
                foreach (var path in changed)
                {
                    Console.Error.WriteLine($"Outdated generated artifact: {path}");
                }

                return 1;
            }

            Console.WriteLine($"Check passed: @tabler/icons@{sourceData.Version}, {catalog.Icons.Count} icons, {catalog.LegacyAliases.Count} shared aliases, {binBytes.Length:N0} bytes.");
            return 0;
        }

        foreach (var (path, bytes) in outputs)
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } dir)
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllBytes(path, bytes);
        }

        var mappedPrimaryCount = catalog.Icons.Count(x => x.Id < CatalogMapper.AppendedStartId);
        var aliasCount = catalog.LegacyAliases.Count;
        Console.WriteLine($"Synced @tabler/icons@{sourceData.Version}");
        Console.WriteLine($"  Total icons:     {catalog.Icons.Count}");
        Console.WriteLine($"  Outline icons:   {catalog.Icons.Count(x => x.HasOutline)}");
        Console.WriteLine($"  Filled icons:    {catalog.Icons.Count(x => x.HasFilled)}");
        Console.WriteLine($"  Lucide 1-to-1:   {mappedPrimaryCount} / {lucideBaseline.Count}");
        Console.WriteLine($"  Shared aliases:  {aliasCount} / {lucideBaseline.Count}");
        Console.WriteLine($"  Empty holes:     {lucideBaseline.Count - mappedPrimaryCount - aliasCount}");
        Console.WriteLine($"  Binary archive:  {binBytes.Length:N0} bytes ({binPath})");
        Console.WriteLine($"  Updated files:   {changed.Count}");
        return 0;
    }
    finally
    {
        if (tempDownloadDir is not null && Directory.Exists(tempDownloadDir))
        {
            try
            {
                Directory.Delete(tempDownloadDir, recursive: true);
            }
            catch
            {
                // Best-effort cleanup of temp download directory.
            }
        }
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.ToString());
    return 1;
}

static Dictionary<string, string> ParseOptions(string[] args)
{
    var dict = new Dictionary<string, string>(StringComparer.Ordinal);
    for (var i = 0; i < args.Length; i += 2)
    {
        if (i + 1 >= args.Length || !args[i].StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException($"Invalid option at index {i}: '{args[i]}'.");
        }

        dict[args[i]] = args[i + 1];
    }

    return dict;
}

static string ResolveLibraryDir(string? explicitPath)
{
    if (!string.IsNullOrWhiteSpace(explicitPath))
    {
        return Path.GetFullPath(explicitPath);
    }

    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null)
    {
        var candidate = Path.Combine(current.FullName, "src", "Tabler.Avalonia");
        if (Directory.Exists(candidate))
        {
            return candidate;
        }

        var nested = Path.Combine(current.FullName, "3rd", "shad-ui", "src", "Tabler.Avalonia");
        if (Directory.Exists(nested))
        {
            return nested;
        }

        current = current.Parent;
    }

    throw new DirectoryNotFoundException("Could not locate src/Tabler.Avalonia. Pass --library-dir explicitly.");
}

static string? ResolveRepoRoot(string? explicitPath, string libraryDir)
{
    if (!string.IsNullOrWhiteSpace(explicitPath))
    {
        return Path.GetFullPath(explicitPath);
    }

    var current = new DirectoryInfo(libraryDir);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "Everywhere.slnx")))
        {
            return current.FullName;
        }

        current = current.Parent;
    }

    return null;
}

static async Task<string> DownloadTablerPackageAsync(string version, string destinationDir)
{
    Directory.CreateDirectory(destinationDir);
    using var http = new HttpClient();
    http.DefaultRequestHeaders.UserAgent.ParseAdd("Tabler.Avalonia.Generator/1.0");

    var metaUrl = version == "latest"
        ? "https://registry.npmjs.org/@tabler/icons/latest"
        : $"https://registry.npmjs.org/@tabler/icons/{version}";
    var metaJson = await http.GetStringAsync(metaUrl);
    using var metaDoc = JsonDocument.Parse(metaJson);
    var tarballUrl = metaDoc.RootElement.GetProperty("dist").GetProperty("tarball").GetString()
        ?? throw new InvalidDataException("Missing tarball URL in npm metadata.");

    await using var tarballStream = await http.GetStreamAsync(tarballUrl);
    await using var gzip = new GZipStream(tarballStream, CompressionMode.Decompress);
    await TarFile.ExtractToDirectoryAsync(gzip, destinationDir, overwriteFiles: true);
    return Path.Combine(destinationDir, "package");
}

static HashSet<string> ScanUsedLucideNames(string? repoRoot, IReadOnlyList<LucideEntry> baseline)
{
    var used = new HashSet<string>(StringComparer.Ordinal);
    if (repoRoot is null)
    {
        return used;
    }

    var baselineNames = baseline.Select(x => x.Name).ToHashSet(StringComparer.Ordinal);
    var roots = new[]
    {
        Path.Combine(repoRoot, "src"),
        Path.Combine(repoRoot, "mods"),
        Path.Combine(repoRoot, "3rd", "shad-ui", "src")
    };

    var regexes = new[]
    {
        new Regex(@"LucideIconKind\.([A-Za-z0-9_]+)", RegexOptions.Compiled),
        new Regex(@"<LucideIcon[^>]*\bKind=""([A-Za-z0-9_]+)""", RegexOptions.Compiled),
        new Regex(@"\{LucideIconContent\s+([A-Za-z0-9_]+)", RegexOptions.Compiled),
        new Regex(@"<shadui:NavigationBarItem[^>]*\bIcon=""([A-Za-z0-9_]+)""", RegexOptions.Compiled)
    };

    foreach (var root in roots)
    {
        if (!Directory.Exists(root))
        {
            continue;
        }

        foreach (var file in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories))
        {
            if ((!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
                 !file.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase)) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var content = File.ReadAllText(file);
            foreach (var regex in regexes)
            {
                foreach (Match match in regex.Matches(content))
                {
                    var candidate = match.Groups[1].Value;
                    if (baselineNames.Contains(candidate))
                    {
                        used.Add(candidate);
                    }
                }
            }
        }
    }

    return used;
}

static void ValidateCatalogPreservation(
    CatalogDocument? previous,
    CatalogDocument current,
    IReadOnlyList<LucideEntry> lucideBaseline)
{
    var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var seenSlugs = new HashSet<string>(StringComparer.Ordinal);
    var seenIds = new HashSet<int>();
    var lastId = -1;

    foreach (var entry in current.Icons)
    {
        if (entry.Id <= lastId)
        {
            throw new InvalidDataException($"Catalog IDs must be strictly increasing (saw {entry.Id} after {lastId}).");
        }

        lastId = entry.Id;
        if (!seenIds.Add(entry.Id) || !seenNames.Add(entry.Name) || !seenSlugs.Add(entry.Slug))
        {
            throw new InvalidDataException($"Duplicate catalog entry detected: Id={entry.Id}, Name={entry.Name}, Slug={entry.Slug}.");
        }

        if (entry.Id < CatalogMapper.AppendedStartId)
        {
            if (entry.Id < 0 || entry.Id >= lucideBaseline.Count || lucideBaseline[entry.Id].Value != entry.Id)
            {
                throw new InvalidDataException($"Mapped ID {entry.Id} is outside Lucide baseline.");
            }
        }
    }

    var seenAliasIds = new HashSet<int>();
    foreach (var alias in current.LegacyAliases)
    {
        if (alias.LucideId < 0 || alias.LucideId >= CatalogMapper.AppendedStartId ||
            seenIds.Contains(alias.LucideId) || !seenAliasIds.Add(alias.LucideId))
        {
            throw new InvalidDataException($"Invalid or colliding legacy alias slot: {alias.LucideId} ({alias.LucideName}).");
        }

        if (!seenSlugs.Contains(alias.TargetSlug))
        {
            throw new InvalidDataException($"Legacy alias '{alias.LucideName}' targets unknown Tabler slug '{alias.TargetSlug}'.");
        }
    }

    if (previous is null)
    {
        return;
    }

    var currentById = current.Icons.ToDictionary(x => x.Id);
    foreach (var oldEntry in previous.Icons)
    {
        if (!currentById.TryGetValue(oldEntry.Id, out var newEntry) ||
            newEntry.Name != oldEntry.Name ||
            newEntry.Slug != oldEntry.Slug)
        {
            throw new InvalidDataException($"Existing catalog identity mutated: {oldEntry.Id} ({oldEntry.Name}/{oldEntry.Slug}).");
        }
    }

    var currentAliasById = current.LegacyAliases.ToDictionary(x => x.LucideId);
    foreach (var oldAlias in previous.LegacyAliases)
    {
        if (!currentAliasById.TryGetValue(oldAlias.LucideId, out var newAlias) ||
            newAlias.TargetSlug != oldAlias.TargetSlug)
        {
            throw new InvalidDataException($"Existing legacy alias mutated: {oldAlias.LucideId} ({oldAlias.LucideName}).");
        }
    }
}

static byte[] BuildBinaryArchive(
    CatalogDocument catalog,
    IReadOnlyDictionary<string, List<TablerSvgNode>> outlineNodes,
    IReadOnlyDictionary<string, List<TablerSvgNode>> filledNodes)
{
    var slotCount = catalog.Icons.Count == 0 ? 0 : catalog.Icons.Max(x => x.Id) + 1;
    var headerAndTableSize = TablerBinaryFormat.HeaderSize + slotCount * TablerBinaryFormat.SlotEntrySize;

    using var stream = new MemoryStream();
    var headerAndTable = new byte[headerAndTableSize];
    BinaryPrimitives.WriteUInt32LittleEndian(headerAndTable.AsSpan(0, 4), TablerBinaryFormat.Magic);
    BinaryPrimitives.WriteInt32LittleEndian(headerAndTable.AsSpan(4, 4), slotCount);
    BinaryPrimitives.WriteInt32LittleEndian(headerAndTable.AsSpan(8, 4), catalog.Icons.Count);

    stream.Write(headerAndTable);

    var offsetsBySlug = new Dictionary<string, (uint Outline, uint Filled)>(catalog.Icons.Count, StringComparer.Ordinal);
    foreach (var entry in catalog.Icons)
    {
        uint outlineOffset = 0;
        if (outlineNodes.TryGetValue(entry.Slug, out var outline))
        {
            outlineOffset = checked((uint)stream.Position);
            BinaryPrimitives.WriteUInt32LittleEndian(
                headerAndTable.AsSpan(TablerBinaryFormat.HeaderSize + entry.Id * TablerBinaryFormat.SlotEntrySize, 4),
                outlineOffset);
            WriteOutlineRecord(stream, outline);
        }

        uint filledOffset = 0;
        if (filledNodes.TryGetValue(entry.Slug, out var filled))
        {
            filledOffset = checked((uint)stream.Position);
            BinaryPrimitives.WriteUInt32LittleEndian(
                headerAndTable.AsSpan(TablerBinaryFormat.HeaderSize + entry.Id * TablerBinaryFormat.SlotEntrySize + 4, 4),
                filledOffset);
            WriteFilledRecord(stream, filled);
        }

        offsetsBySlug.Add(entry.Slug, (outlineOffset, filledOffset));
    }

    // Populate legacy compatibility slots by pointing directly to existing artwork offsets (0 extra payload bytes).
    foreach (var alias in catalog.LegacyAliases)
    {
        var tableOffset = TablerBinaryFormat.HeaderSize + alias.LucideId * TablerBinaryFormat.SlotEntrySize;
        var existingOutline = BinaryPrimitives.ReadUInt32LittleEndian(headerAndTable.AsSpan(tableOffset, 4));
        var existingFilled = BinaryPrimitives.ReadUInt32LittleEndian(headerAndTable.AsSpan(tableOffset + 4, 4));
        if (existingOutline != 0 || existingFilled != 0)
        {
            throw new InvalidDataException($"Legacy alias slot {alias.LucideId} already occupied.");
        }

        var (outlineOffset, filledOffset) = offsetsBySlug[alias.TargetSlug];
        BinaryPrimitives.WriteUInt32LittleEndian(headerAndTable.AsSpan(tableOffset, 4), outlineOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(headerAndTable.AsSpan(tableOffset + 4, 4), filledOffset);
    }

    stream.Position = 0;
    stream.Write(headerAndTable);
    return stream.ToArray();
}

static void WriteOutlineRecord(Stream stream, IReadOnlyList<TablerSvgNode> nodes)
{
    var strokePaths = new List<string>();
    var fillPaths = new List<string>();
    var fillAndStrokePaths = new List<string>();
    var halfOpacityPaths = new List<string>();

    foreach (var node in nodes)
    {
        if (node.Tag != "path" || !node.Attributes.TryGetValue("d", out var d) || string.IsNullOrWhiteSpace(d))
        {
            throw new InvalidDataException($"Unsupported outline SVG node '{node.Tag}'.");
        }

        node.Attributes.TryGetValue("fill", out var fill);
        node.Attributes.TryGetValue("stroke", out var stroke);
        node.Attributes.TryGetValue("opacity", out var opacity);

        if (fill == "currentColor" && stroke == "none")
        {
            fillPaths.Add(d);
        }
        else if (fill == "currentColor")
        {
            fillAndStrokePaths.Add(d);
        }
        else if (opacity is not null)
        {
            if (opacity != ".5" && opacity != "0.5")
            {
                throw new InvalidDataException($"Unsupported outline opacity value: '{opacity}'.");
            }

            halfOpacityPaths.Add(d);
        }
        else
        {
            strokePaths.Add(d);
        }
    }

    var mask = TablerLayerFlags.None;
    if (strokePaths.Count > 0) mask |= TablerLayerFlags.Stroke;
    if (fillPaths.Count > 0) mask |= TablerLayerFlags.Fill;
    if (fillAndStrokePaths.Count > 0) mask |= TablerLayerFlags.FillAndStroke;
    if (halfOpacityPaths.Count > 0) mask |= TablerLayerFlags.HalfOpacityStroke;

    if (mask == TablerLayerFlags.None)
    {
        throw new InvalidDataException("Outline icon produced zero renderable layers.");
    }

    stream.WriteByte((byte)mask);
    if (strokePaths.Count > 0) stream.Write(PathCompiler.Compile(strokePaths));
    if (fillPaths.Count > 0) stream.Write(PathCompiler.Compile(fillPaths));
    if (fillAndStrokePaths.Count > 0) stream.Write(PathCompiler.Compile(fillAndStrokePaths));
    if (halfOpacityPaths.Count > 0) stream.Write(PathCompiler.Compile(halfOpacityPaths));
}

static void WriteFilledRecord(Stream stream, IReadOnlyList<TablerSvgNode> nodes)
{
    var fillPaths = new List<string>(nodes.Count);
    foreach (var node in nodes)
    {
        if (node.Tag != "path" || !node.Attributes.TryGetValue("d", out var d) || string.IsNullOrWhiteSpace(d))
        {
            throw new InvalidDataException($"Unsupported filled SVG node '{node.Tag}'.");
        }

        fillPaths.Add(d);
    }

    stream.WriteByte((byte)TablerLayerFlags.Fill);
    stream.Write(PathCompiler.Compile(fillPaths));
}

static string GenerateEnumsSource(CatalogDocument catalog)
{
    var sb = new StringBuilder(512 * 1024);
    sb.AppendLine("// <auto-generated />");
    sb.AppendLine($"// Source: @tabler/icons@{catalog.TablerVersion}");
    sb.AppendLine("namespace Tabler.Avalonia;");
    sb.AppendLine();

    WriteEnum(
        sb,
        "TablerIconKind",
        "All available Tabler icon kinds. Values 0..1701 preserve Lucide.Avalonia 0.1.61 serialization compatibility.",
        catalog.Icons);
    sb.AppendLine();

    WriteEnum(
        sb,
        "TablerOutlineIconKind",
        "Tabler icon kinds that provide outline artwork. Values match TablerIconKind.",
        catalog.Icons.Where(x => x.HasOutline));
    sb.AppendLine();

    WriteEnum(
        sb,
        "TablerFilledIconKind",
        "Tabler icon kinds that provide filled artwork. Values match TablerIconKind.",
        catalog.Icons.Where(x => x.HasFilled));

    return sb.ToString();

    static void WriteEnum(StringBuilder builder, string enumName, string summary, IEnumerable<CatalogEntry> entries)
    {
        builder.AppendLine("/// <summary>");
        builder.AppendLine($"/// {summary}");
        builder.AppendLine("/// </summary>");
        builder.AppendLine($"public enum {enumName}");
        builder.AppendLine("{");
        foreach (var entry in entries)
        {
            builder.AppendLine($"    /// <summary>The {entry.Slug} icon.</summary>");
            builder.AppendLine($"    {entry.Name} = {entry.Id},");
        }

        builder.AppendLine("}");
    }
}

static string GenerateUnmappedReport(
    CatalogDocument catalog,
    IReadOnlyList<LucideEntry> lucideBaseline,
    IReadOnlySet<string> usedLucideNames)
{
    var mappedIds = catalog.Icons
        .Where(x => x.Id < lucideBaseline.Count)
        .ToDictionary(x => x.Id);
    var entryBySlug = catalog.Icons.ToDictionary(x => x.Slug, StringComparer.Ordinal);
    var aliasesById = catalog.LegacyAliases.ToDictionary(x => x.LucideId);

    var aliasedUsed = new List<(LucideEntry Lucide, CatalogEntry Target)>();
    var aliasedUnused = new List<(LucideEntry Lucide, CatalogEntry Target)>();
    var emptyUsed = new List<LucideEntry>();
    var emptyUnused = new List<LucideEntry>();

    foreach (var lucide in lucideBaseline)
    {
        if (mappedIds.ContainsKey(lucide.Value))
        {
            continue;
        }

        if (aliasesById.TryGetValue(lucide.Value, out var alias))
        {
            var target = entryBySlug[alias.TargetSlug];
            if (usedLucideNames.Contains(lucide.Name))
            {
                aliasedUsed.Add((lucide, target));
            }
            else
            {
                aliasedUnused.Add((lucide, target));
            }
        }
        else if (usedLucideNames.Contains(lucide.Name))
        {
            emptyUsed.Add(lucide);
        }
        else
        {
            emptyUnused.Add(lucide);
        }
    }

    var sb = new StringBuilder();
    sb.AppendLine("# Lucide 0.1.61 Slot Compatibility Report");
    sb.AppendLine();
    sb.AppendLine($"- Tabler version: `@tabler/icons@{catalog.TablerVersion}`");
    sb.AppendLine($"- Total Lucide baseline slots: **{lucideBaseline.Count}** (`0..{lucideBaseline.Count - 1}`)");
    sb.AppendLine($"- Canonical 1-to-1 mapped slots: **{mappedIds.Count}**");
    sb.AppendLine($"- Shared-offset legacy aliases (0 extra payload bytes): **{catalog.LegacyAliases.Count}** (Referenced in code/XAML: **{aliasedUsed.Count}**, Other: **{aliasedUnused.Count}**)");
    sb.AppendLine($"- Remaining empty slots: **{emptyUsed.Count + emptyUnused.Count}** (Referenced in code/XAML: **{emptyUsed.Count}**, Unused: **{emptyUnused.Count}**)");
    sb.AppendLine();

    sb.AppendLine("## Referenced in Everywhere / ShadUI — Shared-Offset Aliases (Target Enum for Code Migration)");
    sb.AppendLine();
    if (aliasedUsed.Count == 0)
    {
        sb.AppendLine("_None — all referenced Lucide icons have canonical 1-to-1 slots._");
    }
    else
    {
        sb.AppendLine("| Lucide ID | Lucide Name | Shared Target `TablerIconKind` | Target ID |");
        sb.AppendLine("| ---: | --- | --- | ---: |");
        foreach (var (lucide, target) in aliasedUsed)
        {
            sb.AppendLine($"| {lucide.Value} | `{lucide.Name}` | `{target.Name}` | {target.Id} |");
        }
    }

    sb.AppendLine();
    sb.AppendLine("## Referenced in Everywhere / ShadUI — Remaining Empty Slots");
    sb.AppendLine();
    if (emptyUsed.Count == 0)
    {
        sb.AppendLine("_None — every Lucide icon referenced in Everywhere / ShadUI resolves to a Tabler artwork!_");
    }
    else
    {
        sb.AppendLine("| Lucide ID | Lucide Name |");
        sb.AppendLine("| ---: | --- |");
        foreach (var item in emptyUsed)
        {
            sb.AppendLine($"| {item.Value} | `{item.Name}` |");
        }
    }

    sb.AppendLine();
    sb.AppendLine("## All Shared-Offset Legacy Aliases");
    sb.AppendLine();
    sb.AppendLine("| Lucide ID | Lucide Name | Shared Target `TablerIconKind` | Target ID |");
    sb.AppendLine("| ---: | --- | --- | ---: |");
    foreach (var (lucide, target) in aliasedUsed.Concat(aliasedUnused).OrderBy(x => x.Lucide.Value))
    {
        sb.AppendLine($"| {lucide.Value} | `{lucide.Name}` | `{target.Name}` | {target.Id} |");
    }

    sb.AppendLine();
    sb.AppendLine("## Remaining Empty Slots (No Tabler Equivalent)");
    sb.AppendLine();
    if (emptyUsed.Count + emptyUnused.Count == 0)
    {
        sb.AppendLine("_None — 100% of Lucide 0.1.61 slots are covered!_");
    }
    else
    {
        sb.AppendLine("| Lucide ID | Lucide Name |");
        sb.AppendLine("| ---: | --- |");
        foreach (var item in emptyUsed.Concat(emptyUnused).OrderBy(x => x.Value))
        {
            sb.AppendLine($"| {item.Value} | `{item.Name}` |");
        }
    }

    return sb.ToString();
}
