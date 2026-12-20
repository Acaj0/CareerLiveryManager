using System.Text;
using CareerLiveryManager.Core.Models;

namespace CareerLiveryManager.Core.Services;

/// <summary>
/// For the diagnostic report: per aircraft, the official livery folders, this app's and the other loose
/// Community ones in one alphabetical list, to see whether something sorts ahead of the app's livery.
/// A clue only: the game's real choice also depends on tags and aircraft version.
/// </summary>
public static class LiveryRanking
{
    private const int Shown = 10;

    private sealed record Item(string Folder, string Name, string Source, bool IsApp, VariantAnalysis? Coverage, string Vendor = "");

    public static string Build(IReadOnlyList<AircraftInfo> aircraft, IReadOnlyList<CommunityLiveryEntry> community)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Alphabetical order per aircraft (a clue, not proof of what Career picks).");
        sb.AppendLine("Official liveries are known by folder name only.");
        sb.AppendLine();

        foreach (var group in community.GroupBy(e => e.SimObjectName, StringComparer.OrdinalIgnoreCase)
                     .OrderByDescending(g => g.Any(e => e.IsCareerLiveryManager))
                     .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var officialVendor = aircraft
                .Where(a => string.Equals(a.SimObjectName, group.Key, StringComparison.OrdinalIgnoreCase))
                .Select(a => Path.GetFileName(Path.TrimEndingDirectorySeparator(a.VendorPath)))
                .FirstOrDefault() ?? string.Empty;
            var official = aircraft
                .Where(a => string.Equals(a.SimObjectName, group.Key, StringComparison.OrdinalIgnoreCase))
                .SelectMany(a => OfficialFolders(a.VendorPath))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            sb.AppendLine($"== {group.Key}");

            // An app package that overwrites an official slot folder competes by slot, not by order.
            var slots = group.Where(e => e.IsCareerLiveryManager && official.Contains(e.Folder, StringComparer.OrdinalIgnoreCase)).ToList();
            foreach (var slot in slots)
            {
                var same = group.Where(e => !e.IsCareerLiveryManager && string.Equals(e.Folder, slot.Folder, StringComparison.OrdinalIgnoreCase))
                    .Select(e => e.PackageFolderName).ToList();
                sb.AppendLine($"  Career slot '{slot.Folder}' is replaced by this app ({slot.PackageFolderName})" +
                              (same.Count == 0 ? "." : $" - WARNING: also replaced by: {string.Join(", ", same)}."));
            }

            // Career-slot aircraft (every app package overwrites a slot): the alphabetical order says nothing.
            if (slots.Count > 0 && group.Where(e => e.IsCareerLiveryManager).Count() == slots.Count)
            {
                foreach (var other in group.Where(e => !e.IsCareerLiveryManager))
                {
                    sb.AppendLine($"  Also in Community: '{other.Folder}' (name '{other.Name}') from {other.PackageFolderName}.");
                }

                sb.AppendLine();
                continue;
            }

            var overridden = group.Select(e => e.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var items = group
                .Select(e => new Item(e.Folder, e.Name ?? e.Folder,
                    e.IsCareerLiveryManager ? $"APP, {e.PackageFolderName}" : $"COMMUNITY, {e.PackageFolderName}", e.IsCareerLiveryManager, e.Coverage, e.Vendor ?? string.Empty))
                .Concat(official.Where(f => !overridden.Contains(f)).Select(f => new Item(f, f, "OFFICIAL", false, null, officialVendor)))
                .ToList();

            var versions = items.Where(i => i.IsApp && i.Coverage is not null)
                .SelectMany(i => i.Coverage!.CoveredVersions)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(v => v, StringComparer.Ordinal)
                .ToList();
            if (versions.Count == 0)
            {
                AppendOrder(sb, items);
            }
            else
            {
                foreach (var version in versions)
                {
                    sb.AppendLine($"  -- {version}");
                    AppendOrder(sb, items.Where(i => i.Coverage is null || i.Coverage.CoveredVersions.Contains(version)).ToList());
                }
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void AppendOrder(StringBuilder sb, List<Item> items)
    {
        var byFolder = items.OrderBy(i => i.Folder, StringComparer.OrdinalIgnoreCase).ToList();
        var byName = items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();

        // The creator folder (liveries/<creator>/) is the first thing the order seems to follow: a livery in a
        // creator folder that sorts earlier than the one this app uses came out ahead in the tests.
        var byVendor = items.OrderBy(i => i.Vendor, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Folder, StringComparer.OrdinalIgnoreCase).ToList();
        sb.AppendLine("  by creator folder, then folder name (the order that seems to matter most):");
        PrintVendor(sb, byVendor);

        sb.AppendLine("  by folder name:");
        Print(sb, byFolder);
        if (!byName.Take(Shown).SequenceEqual(byFolder.Take(Shown)))
        {
            sb.AppendLine("  by livery name:");
            Print(sb, byName);
        }

        if (!items.Any(i => i.IsApp))
        {
            sb.AppendLine("  => This app has no livery here.");
            return;
        }

        var ahead = byVendor.TakeWhile(i => !i.IsApp).Concat(byFolder.TakeWhile(i => !i.IsApp)).Concat(byName.TakeWhile(i => !i.IsApp)).Distinct().ToList();
        sb.AppendLine(ahead.Count == 0
            ? "  => This app's livery is first."
            : $"  => WARNING: ahead of this app's livery: {string.Join("; ", ahead.Take(Shown).Select(i => $"'{i.Folder}' [{i.Source}]"))}");
    }

    private static void PrintVendor(StringBuilder sb, List<Item> ordered)
    {
        for (var n = 0; n < ordered.Count; n++)
        {
            if (n < Shown || ordered[n].Source != "OFFICIAL")
            {
                sb.AppendLine($"    {n + 1}. {ordered[n].Vendor}/{ordered[n].Folder}  (name '{ordered[n].Name}') [{ordered[n].Source}]");
            }
        }
    }

    private static void Print(StringBuilder sb, List<Item> ordered)
    {
        for (var n = 0; n < Math.Min(Shown, ordered.Count); n++)
        {
            sb.AppendLine($"    {n + 1}. {ordered[n].Folder}  (name '{ordered[n].Name}') [{ordered[n].Source}]");
        }

        // Community liveries are what the report is about: listed even past the first ones.
        for (var n = Shown; n < ordered.Count; n++)
        {
            if (ordered[n].Source != "OFFICIAL")
            {
                sb.AppendLine($"    {n + 1}. {ordered[n].Folder}  (name '{ordered[n].Name}') [{ordered[n].Source}]");
            }
        }

        if (ordered.Count > Shown)
        {
            sb.AppendLine($"    ({ordered.Count} in total; official ones past the first {Shown} are left out)");
        }
    }

    private static IEnumerable<string> OfficialFolders(string vendorPath)
    {
        try
        {
            return Directory.EnumerateDirectories(vendorPath).Select(d => Path.GetFileName(d)).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
