using System.Text.Json;
using System.Text.Json.Nodes;

namespace CareerLiveryManager.Core.Services;

/// <summary>
/// "Not working? Raise priority" for a package this app already made. Career picks between liveries by a
/// sort order, and another livery can come out ahead of this app's one. Two steps push the package up,
/// each undoable, without needing the livery download again:
/// level 1 gives the winning livery the "!000000000_" folder / "!000 " name prefix the Airbus recipe uses;
/// level 2 also moves the package's creator folder (liveries/&lt;creator&gt;) to "!000_clm", which sorts
/// before any real creator. A Career-role package keeps its official slot folder, so for it there is one step:
/// a tagged COPY of the livery is added under "!000_clm" next to the slot (Reset deletes the copy).
/// Never touches anything but the package's own folder.
/// </summary>
public sealed class PriorityBooster
{
    public const int MaxLevel = 2;
    public const string BoostVendor = "!000_clm";
    private const string NamePrefix = "!000000000_";
    private const string DisplayPrefix = "!000 ";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly LiveryCfgEditor _cfgEditor = new();

    public sealed record BoostResult(bool Success, int Level, string Message);

    /// <summary>Raises the package one step (or two when the first step does not apply).</summary>
    public BoostResult Raise(string packageFolder)
    {
        if (!TryLoad(packageFolder, out var manifest, out var vendorDir, out var error))
        {
            return new BoostResult(false, 0, error);
        }

        var level = ReadLevel(manifest!);
        if (level >= MaxLevel)
        {
            return new BoostResult(false, level, "This package already has the highest priority the app can give it.");
        }

        var slot = ActivityFolder(manifest!);
        if (slot.Length > 0)
        {
            var copyError = AddSlotCopy(vendorDir!, slot);
            if (copyError is not null)
            {
                return new BoostResult(false, level, copyError);
            }

            manifest!["career_priority_level"] = MaxLevel;
            Save(packageFolder, manifest);
            return new BoostResult(true, MaxLevel, $"Added a copy of the livery in the '{BoostVendor}' creator folder, next to the Career slot.");
        }

        var message = string.Empty;
        if (level == 0)
        {
            var renames = TryPrefixWinningFolders(vendorDir!, manifest!);
            if (renames > 0)
            {
                level = 1;
                message = $"Gave the livery folder the '{NamePrefix}' prefix (priority 1 of {MaxLevel}).";
            }
        }

        if (level == 0 || level == 1 && message.Length == 0)
        {
            // Step 1 did not apply (the folder already sorts first, or other files point to it), or it was
            // done before: move the creator folder.
            MoveVendor(manifest!, vendorDir!);
            level = 2;
            message = $"Moved the livery to the '{BoostVendor}' creator folder (priority {MaxLevel} of {MaxLevel}).";
        }

        manifest!["career_priority_level"] = level;
        Save(packageFolder, manifest);
        return new BoostResult(true, level, message);
    }

    /// <summary>Puts the package back to what the app first made.</summary>
    public BoostResult Reset(string packageFolder)
    {
        if (!TryLoad(packageFolder, out var manifest, out var vendorDir, out var error))
        {
            return new BoostResult(false, 0, error);
        }

        if (ReadLevel(manifest!) == 0)
        {
            return new BoostResult(false, 0, "This package is already at its normal priority.");
        }

        if (ActivityFolder(manifest!).Length > 0)
        {
            var copy = Path.Combine(Path.GetDirectoryName(vendorDir!)!, BoostVendor);
            if (Directory.Exists(copy))
            {
                DeleteFolder(copy);
            }

            manifest!["career_priority_level"] = 0;
            Save(packageFolder, manifest);
            return new BoostResult(true, 0, "Back to the normal priority.");
        }

        var original = manifest!["career_priority_original_vendor"]?.GetValue<string>();
        var simObjectDir = Path.GetDirectoryName(vendorDir!)!;
        if (!string.IsNullOrEmpty(original) && !string.Equals(Path.GetFileName(vendorDir), original, StringComparison.Ordinal))
        {
            var target = Path.Combine(simObjectDir, original);
            if (Directory.Exists(target))
            {
                return new BoostResult(false, ReadLevel(manifest), $"Can't restore: a folder named '{original}' already exists in the package.");
            }

            Directory.Move(vendorDir!, target);
            vendorDir = target;
        }

        if (manifest["career_priority_renames"] is JsonArray renames)
        {
            foreach (var node in renames.OfType<JsonObject>())
            {
                var from = node["from"]!.GetValue<string>();
                var to = node["to"]!.GetValue<string>();
                var oldName = node["old_name"]?.GetValue<string>();
                var current = Path.Combine(vendorDir!, to);
                var back = Path.Combine(vendorDir!, from);
                if (!Directory.Exists(current) || Directory.Exists(back))
                {
                    continue;
                }

                Directory.Move(current, back);
                var cfg = Path.Combine(back, "livery.cfg");
                if (oldName is not null && File.Exists(cfg))
                {
                    _cfgEditor.SetLiveryName(cfg, oldName);
                }
            }
        }

        manifest["career_priority_level"] = 0;
        manifest.Remove("career_priority_original_vendor");
        manifest.Remove("career_priority_renames");
        Save(packageFolder, manifest);
        return new BoostResult(true, 0, "Back to the normal priority.");
    }

    // ---- internals ---------------------------------------------------------------------------

    private static int ReadLevel(JsonObject manifest) =>
        manifest["career_priority_level"] is JsonValue v && v.TryGetValue<int>(out var n) ? n : 0;

    private bool TryLoad(string packageFolder, out JsonObject? manifest, out string? vendorDir, out string error)
    {
        manifest = null;
        vendorDir = null;
        error = string.Empty;

        var manifestPath = Path.Combine(packageFolder, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            error = "The package has no manifest.json.";
            return false;
        }

        try
        {
            manifest = JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject;
        }
        catch (JsonException)
        {
            manifest = null;
        }

        if (manifest is null || manifest["creator"]?.GetValue<string>() != "CareerLiveryManager")
        {
            error = "This isn't a package made by Career Livery Manager.";
            return false;
        }

        var simObject = manifest["career_simobject"]?.GetValue<string>();
        var liveries = string.IsNullOrEmpty(simObject)
            ? null
            : Path.Combine(packageFolder, "simobjects", "airplanes", simObject, "liveries");
        var vendors = liveries is not null && Directory.Exists(liveries) ? Directory.GetDirectories(liveries) : [];
        // A raised Career-role package also has the copy's creator folder; the slot's own is the other one.
        if (ActivityFolder(manifest).Length > 0)
        {
            vendors = vendors.Where(v => !string.Equals(Path.GetFileName(v), BoostVendor, StringComparison.Ordinal)).ToArray();
        }

        if (vendors.Length != 1)
        {
            error = "The package layout isn't the one this app makes, so it was left alone.";
            return false;
        }

        vendorDir = vendors[0];
        return true;
    }

    private static string ActivityFolder(JsonObject manifest) =>
        string.IsNullOrEmpty(manifest["career_activity"]?.GetValue<string>())
            ? string.Empty
            : manifest["career_activity_folder"]?.GetValue<string>() ?? string.Empty;

    /// <summary>Copies the slot's livery to liveries/!000_clm. Returns an error message, or null when done.</summary>
    private string? AddSlotCopy(string vendorDir, string slot)
    {
        var source = Path.Combine(vendorDir, slot);
        if (!Directory.Exists(source))
        {
            return "The Career slot folder isn't in this package, so it was left alone.";
        }

        var boostDir = Path.Combine(Path.GetDirectoryName(vendorDir)!, BoostVendor);
        var target = Path.Combine(boostDir, NamePrefix + slot);
        if (Directory.Exists(boostDir))
        {
            DeleteFolder(boostDir); // left over from an interrupted run
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                var dest = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(file, dest);
                File.SetAttributes(dest, FileAttributes.Normal);
                if (string.Equals(Path.GetFileName(file), "texture.cfg", StringComparison.OrdinalIgnoreCase))
                {
                    KeepFallbacks(file, dest, vendorDir, source);
                }
            }
        }
        catch
        {
            if (Directory.Exists(boostDir))
            {
                DeleteFolder(boostDir);
            }

            throw;
        }

        var cfg = Path.Combine(target, "livery.cfg");
        if (File.Exists(cfg))
        {
            var name = _cfgEditor.ReadLiveryName(cfg) ?? slot;
            _cfgEditor.SetLiveryName(cfg, DisplayPrefix + name.TrimStart('!'));
        }

        return null;
    }

    /// <summary>A fallback that points at a sibling in the slot's creator folder (a "_common" folder)
    /// would point nowhere from the copy, so it is re-written to reach the same folder.</summary>
    private static void KeepFallbacks(string originalCfg, string copiedCfg, string vendorDir, string slotDir)
    {
        var lines = File.ReadAllLines(copiedCfg);
        var changed = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var parts = lines[i].Split('=', 2);
            if (parts.Length != 2 || !parts[0].Trim().StartsWith("fallback.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = parts[1].Trim().Trim('"').Replace('\\', Path.DirectorySeparatorChar);
            var resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(originalCfg)!, relative));
            if (IsInside(resolved, vendorDir) && !IsInside(resolved, slotDir))
            {
                lines[i] = $"{parts[0].Trim()}={Path.GetRelativePath(Path.GetDirectoryName(copiedCfg)!, resolved).Replace(Path.DirectorySeparatorChar, '\\')}";
                changed = true;
            }
        }

        if (changed)
        {
            File.WriteAllLines(copiedCfg, lines);
        }
    }

    private static bool IsInside(string path, string folder) =>
        path.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static void DeleteFolder(string folder)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(folder, recursive: true);
    }

    private int TryPrefixWinningFolders(string vendorDir, JsonObject manifest)
    {
        var candidates = Directory.GetDirectories(vendorDir)
            .Select(Path.GetFileName)
            .Where(n => n is not null && n.StartsWith('!') && !n.StartsWith(NamePrefix, StringComparison.Ordinal))
            .Cast<string>()
            .ToList();
        if (candidates.Count == 0)
        {
            return 0;
        }

        // Another file pointing at one of these folders by name (a Citation X winglets folder borrowing paint
        // from the standard one) would break when it is renamed: leave the folder names alone then.
        var references = Directory.EnumerateFiles(vendorDir, "*.cfg", SearchOption.AllDirectories)
            .Where(f => string.Equals(Path.GetFileName(f), "texture.cfg", StringComparison.OrdinalIgnoreCase))
            .Select(File.ReadAllText)
            .Any(text => candidates.Any(c => text.Contains(c, StringComparison.OrdinalIgnoreCase)));
        if (references)
        {
            return 0;
        }

        var log = new JsonArray();
        foreach (var name in candidates)
        {
            var newName = NamePrefix + name.TrimStart('!');
            var source = Path.Combine(vendorDir, name);
            var target = Path.Combine(vendorDir, newName);
            if (Directory.Exists(target))
            {
                continue;
            }

            var cfg = Path.Combine(source, "livery.cfg");
            var oldName = File.Exists(cfg) ? _cfgEditor.ReadLiveryName(cfg) : null;
            Directory.Move(source, target);

            var newCfg = Path.Combine(target, "livery.cfg");
            if (File.Exists(newCfg))
            {
                _cfgEditor.SetLiveryName(newCfg, DisplayPrefix + (oldName ?? name).TrimStart('!'));
            }

            log.Add(new JsonObject { ["from"] = name, ["to"] = newName, ["old_name"] = oldName });
        }

        manifest["career_priority_renames"] = log;
        return log.Count;
    }

    private static void MoveVendor(JsonObject manifest, string vendorDir)
    {
        var current = Path.GetFileName(vendorDir);
        if (string.Equals(current, BoostVendor, StringComparison.Ordinal))
        {
            return;
        }

        var target = Path.Combine(Path.GetDirectoryName(vendorDir)!, BoostVendor);
        if (Directory.Exists(target))
        {
            throw new IOException($"A folder named '{BoostVendor}' already exists in the package.");
        }

        Directory.Move(vendorDir, target);
        manifest["career_priority_original_vendor"] = current;
    }

    private static void Save(string packageFolder, JsonObject manifest)
    {
        File.WriteAllText(Path.Combine(packageFolder, "manifest.json"), manifest.ToJsonString(JsonOptions));
        PackageBuilder.WriteLayoutJson(packageFolder);
    }
}
