using System.Text;
using System.Text.Json;
using CareerLiveryManager.Core.Models;

namespace CareerLiveryManager.Core.Services;

/// <summary>One livery for a multi-version aircraft that sits in a Community package.</summary>
public sealed class CommunityLiveryEntry
{
    public required string PackageFolderName { get; init; }
    public required string Vendor { get; init; }
    public required string Folder { get; init; }
    public string? Name { get; init; }
    public string? RequiredTags { get; init; }

    /// <summary>The "creator" field of the package's manifest.json.</summary>
    public string? PackageCreator { get; init; }

    /// <summary>True for a package this app created.</summary>
    public bool IsCareerLiveryManager { get; init; }

    public required string SimObjectName { get; init; }

    /// <summary>Which versions it is for; null on every aircraft but the A330 and MD-11.</summary>
    public VariantAnalysis? Coverage { get; init; }
}

/// <summary>
/// Lists the liveries of one multi-version aircraft (A330, MD-11) found in the Community folder, and
/// which of them cover a version the livery being applied also covers. Read-only: it never changes
/// anything. A loose copy of a livery (downloaded straight into Community) or an older package of this
/// app can be picked by Career instead of the new one, so the person is told about them.
/// </summary>
public sealed class CompetingLiveryScanner
{
    private readonly LiveryVariantAnalyzer _analyzer = new();
    private readonly LiveryCfgEditor _cfgEditor = new();

    /// <summary>Every loose livery in Community, for one aircraft or (null) for all of them. Aircraft
    /// packages are skipped: their own liveries are not "other liveries".</summary>
    public IReadOnlyList<CommunityLiveryEntry> ListCommunityLiveries(string communityPath, string? simObjectName = null)
    {
        var result = new List<CommunityLiveryEntry>();
        if (!Directory.Exists(communityPath))
        {
            return result;
        }

        foreach (var package in SafeDirectories(communityPath))
        {
            var roots = FindLiveriesRoots(package)
                .Where(r => simObjectName is null || string.Equals(r.SimObject, simObjectName, StringComparison.OrdinalIgnoreCase))
                // An aircraft's own liveries are not "other liveries". Decided by what is on disk: some
                // livery packs declare content_type AIRCRAFT in their manifest.
                .Where(r => !IsAircraftItself(Path.GetDirectoryName(r.Liveries)!))
                .ToList();
            if (roots.Count == 0)
            {
                continue;
            }

            var creator = ReadCreator(package);

            foreach (var (simObject, vendorDir) in roots.SelectMany(r => SafeDirectories(r.Liveries).Select(v => (r.SimObject, v))))
            {
                foreach (var liveryDir in SafeDirectories(vendorDir))
                {
                    var cfg = Path.Combine(liveryDir, "livery.cfg");
                    if (!File.Exists(cfg))
                    {
                        continue;
                    }

                    var tags = SafeRead(() => _cfgEditor.ReadRequiredTags(cfg));

                    result.Add(new CommunityLiveryEntry
                    {
                        PackageFolderName = Path.GetFileName(package),
                        Vendor = Path.GetFileName(vendorDir),
                        Folder = Path.GetFileName(liveryDir),
                        Name = SafeRead(() => _cfgEditor.ReadLiveryName(cfg)),
                        RequiredTags = tags,
                        PackageCreator = creator,
                        IsCareerLiveryManager = string.Equals(creator, "CareerLiveryManager", StringComparison.Ordinal),
                        SimObjectName = simObject,
                        Coverage = _analyzer.AnalyzeTags(simObject, tags),
                    });
                }
            }
        }

        return result;
    }

    /// <summary>Entries sharing at least one version with <paramref name="coverage"/>, leaving out the packages
    /// that are about to be replaced.</summary>
    public IReadOnlyList<CommunityLiveryEntry> FindOverlapping(
        string communityPath, string simObjectName, VariantAnalysis coverage, IReadOnlyCollection<string> packageFoldersBeingReplaced)
    {
        var replaced = packageFoldersBeingReplaced
            .Select(p => Path.GetFileName(Path.TrimEndingDirectorySeparator(p)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mine = coverage.CoveredVersions.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return ListCommunityLiveries(communityPath, simObjectName)
            .Where(e => !replaced.Contains(e.PackageFolderName))
            .Where(e => e.Coverage?.CoveredVersions.Any(mine.Contains) == true)
            .ToList();
    }

    /// <summary>The warning shown on the Apply screen, or empty when nothing overlaps.</summary>
    public static string DescribeOverlaps(IReadOnlyList<CommunityLiveryEntry> overlaps)
    {
        if (overlaps.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        sb.Append("Other liveries for this aircraft are installed for the same version(s). Career may pick one of them instead of this one. ");
        sb.Append("If the wrong livery shows up, remove the ones you don't want from your Community folder: ");
        sb.Append(string.Join("; ", overlaps.Take(6).Select(e =>
            $"'{e.Name ?? e.Folder}' (package {e.PackageFolderName}, creator folder {e.Vendor}{(e.IsCareerLiveryManager ? ", made by this app" : string.Empty)})")));
        if (overlaps.Count > 6)
        {
            sb.Append($"; and {overlaps.Count - 6} more");
        }

        sb.Append('.');
        return sb.ToString();
    }

    private static IEnumerable<(string SimObject, string Liveries)> FindLiveriesRoots(string packageFolder)
    {
        // Directory names are case-insensitive on Windows, so one spelling is enough.
        var airplanes = Path.Combine(packageFolder, "simobjects", "airplanes");
        if (!Directory.Exists(airplanes))
        {
            yield break;
        }

        foreach (var sim in SafeDirectories(airplanes))
        {
            var liveries = Path.Combine(sim, "liveries");
            if (Directory.Exists(liveries))
            {
                yield return (Path.GetFileName(sim), liveries);
            }
        }
    }

    private static bool IsAircraftItself(string simObjectFolder) =>
        Directory.Exists(Path.Combine(simObjectFolder, "presets")) ||
        Directory.Exists(Path.Combine(simObjectFolder, "attachments")) ||
        File.Exists(Path.Combine(simObjectFolder, "aircraft.cfg")) ||
        File.Exists(Path.Combine(simObjectFolder, "config", "aircraft.cfg"));

    /// <summary>
    /// The other packages' liveries that may be picked instead of the one about to be written. For a Career
    /// activity slot that is another package providing the same slot folder; otherwise any livery whose folder
    /// name or display name sorts before ours. Alphabetical order is what was seen in testing, not a
    /// documented rule, so this is a hint.
    /// </summary>
    public IReadOnlyList<CommunityLiveryEntry> FindAhead(
        string communityPath, string simObjectName, string winningFolder, bool isActivitySlot,
        VariantAnalysis? coverage, IReadOnlyCollection<string> packageFoldersBeingReplaced, string? winningVendor = null)
    {
        var replaced = packageFoldersBeingReplaced
            .Select(p => Path.GetFileName(Path.TrimEndingDirectorySeparator(p)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var winningName = DisplayNameFor(winningFolder);

        return ListCommunityLiveries(communityPath, simObjectName)
            .Where(e => !replaced.Contains(e.PackageFolderName))
            .Where(e => coverage is null || e.Coverage is null || e.Coverage.CoveredVersions.Any(coverage.CoveredVersions.Contains))
            .Where(e => isActivitySlot
                ? string.Equals(e.Folder, winningFolder, StringComparison.OrdinalIgnoreCase)
                : (winningVendor is not null && SortsBefore(e.Vendor, winningVendor)) ||
                  ((winningVendor is null || string.Equals(e.Vendor, winningVendor, StringComparison.OrdinalIgnoreCase)) &&
                   (SortsBefore(e.Folder, winningFolder) || SortsBefore(e.Name ?? e.Folder, winningName))))
            .OrderBy(e => e.Vendor, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Folder, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Community liveries that may show instead of an installed package of this app: the same Career
    /// slot, or a livery that comes before it by creator folder, then folder or name. A clue, not proof.</summary>
    public static IReadOnlyList<CommunityLiveryEntry> RivalsFor(
        IReadOnlyList<CommunityLiveryEntry> all, string packageFolder, string simObjectName, bool isActivitySlot)
    {
        var packageName = Path.GetFileName(Path.TrimEndingDirectorySeparator(packageFolder));
        var sameAircraft = all.Where(e => string.Equals(e.SimObjectName, simObjectName, StringComparison.OrdinalIgnoreCase)).ToList();

        // The package's best-placed livery: its "!" or slot folder in the creator folder that sorts first.
        var mine = sameAircraft
            .Where(e => string.Equals(e.PackageFolderName, packageName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.Vendor, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Folder, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (mine.Count == 0)
        {
            return [];
        }

        var best = mine[0];
        var slots = mine.Select(e => e.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = best.Name ?? best.Folder;

        return sameAircraft
            .Where(e => !string.Equals(e.PackageFolderName, packageName, StringComparison.OrdinalIgnoreCase))
            // Another role of this app never competes with this one.
            .Where(e => !(isActivitySlot && e.IsCareerLiveryManager))
            .Where(e => best.Coverage is null || e.Coverage is null || e.Coverage.CoveredVersions.Any(best.Coverage.CoveredVersions.Contains))
            .Where(e => (isActivitySlot && slots.Contains(e.Folder)) ||
                        SortsBefore(e.Vendor, best.Vendor) ||
                        (string.Equals(e.Vendor, best.Vendor, StringComparison.OrdinalIgnoreCase) &&
                         (SortsBefore(e.Folder, best.Folder) || SortsBefore(e.Name ?? e.Folder, name))))
            .OrderBy(e => e.Vendor, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Folder, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The warning for <see cref="FindAhead"/>'s result, or empty.</summary>
    public static string DescribeAhead(IReadOnlyList<CommunityLiveryEntry> ahead, bool isActivitySlot)
    {
        if (ahead.Count == 0)
        {
            return string.Empty;
        }

        var reason = isActivitySlot
            ? "Other packages replace the same Career slot"
            : "These liveries come before yours in the order the game seems to use (creator folder first, then livery name)";
        var list = string.Join("; ", ahead.Take(6).Select(e => $"'{e.Name ?? e.Folder}' (folder {e.PackageFolderName})"));
        var more = ahead.Count > 6 ? $"; and {ahead.Count - 6} more" : string.Empty;
        return $"{reason}, so the game may show one of them instead: {list}{more}. If that happens, move those folders out of Community.";
    }

    private static bool SortsBefore(string a, string b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0;

    /// <summary>The display name this app gives a winning folder ("!000000000_x" is named "!000 x").</summary>
    private static string DisplayNameFor(string winningFolder) =>
        winningFolder.StartsWith("!000000000_", StringComparison.Ordinal) ? "!000 " + winningFolder["!000000000_".Length..] : winningFolder;

    private static string? ReadCreator(string packageFolder)
    {
        var manifest = Path.Combine(packageFolder, "manifest.json");
        if (!File.Exists(manifest))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
            return doc.RootElement.TryGetProperty("creator", out var el) && el.ValueKind == JsonValueKind.String ? el.GetString() : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return null;
        }
    }

    private static IEnumerable<string> SafeDirectories(string path)
    {
        try
        {
            return Directory.EnumerateDirectories(path).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static T? SafeRead<T>(Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return default;
        }
    }
}
