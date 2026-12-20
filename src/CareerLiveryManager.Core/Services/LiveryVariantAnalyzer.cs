using CareerLiveryManager.Core.Models;

namespace CareerLiveryManager.Core.Services;

/// <summary>
/// What a livery for a multi-version aircraft is meant for. The Microsoft A330 (200/300/300 P2F x GE/RR)
/// and the TFDi MD-11 (passenger/freighter x GE/PW) are ONE SimObject with several versions, and Career
/// only offers a livery whose <c>[Selection] required_tags</c> all match the owned aircraft's version.
/// A livery can name one version, several (it just leaves a tag out), or none at all (then every version).
/// Only these two aircraft are analysed; every other aircraft is left exactly as before.
/// </summary>
public sealed class LiveryVariantAnalyzer
{
    private sealed record Dimension(string Name, (string Tag, string Label)[] Values);

    private sealed record Universe(string SimObjectName, string ShortName, Dimension[] Dimensions, bool CanInferFromTextures);

    private static readonly Universe[] Universes =
    [
        new("microsoft-a330", "A330",
        [
            new("exterior", [("a330_200_exterior", "A330-200"), ("a330_300_exterior", "A330-300"), ("a330_300p2f_exterior", "A330-300 P2F")]),
            new("engine", [("a330_eng_ge", "GE"), ("a330_eng_rr", "RR")]),
        ], CanInferFromTextures: false),
        // Saab 340B: passenger and cargo fuselages are told apart by required_tags, so a passenger livery
        // and a cargo livery must be able to be installed side by side.
        new("microsoft-aircraft-saab-s340b", "Saab 340",
        [
            new("type", [("fuselage_passenger", "Passenger"), ("fuselage_cargo", "Cargo")]),
        ], CanInferFromTextures: false),
        new("tfdi_design_md-11", "MD-11",
        [
            new("type", [("pax", "MD-11"), ("f", "MD-11F")]),
            new("engine", [("ge", "GE"), ("pw", "PW")]),
        ], CanInferFromTextures: true),
    ];

    private readonly LiveryCfgEditor _cfgEditor = new();

    public static bool Supports(string simObjectName) =>
        Universes.Any(u => string.Equals(u.SimObjectName, simObjectName, StringComparison.OrdinalIgnoreCase));

    /// <summary>The tags in a livery.cfg's required_tags, lower-cased ("F,GE" -> f, ge).</summary>
    public static IReadOnlyList<string> SplitTags(string? requiredTags) =>
        (requiredTags ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.Trim('"', ' ').ToLowerInvariant())
            .Where(t => t.Length > 0)
            .ToList();

    /// <summary>Analyses a livery folder: its own required_tags, or - for the MD-11 only - what its
    /// texture file names say when it declares none. Null for any other aircraft.</summary>
    public VariantAnalysis? Analyze(string simObjectName, string liveryFolderPath)
    {
        var universe = Find(simObjectName);
        if (universe is null)
        {
            return null;
        }

        var cfgPath = Path.Combine(liveryFolderPath, "livery.cfg");
        var declared = File.Exists(cfgPath) ? _cfgEditor.ReadRequiredTags(cfgPath) : null;
        var analysis = AnalyzeTags(simObjectName, declared)!;
        if (analysis.TagsDeclared || !universe.CanInferFromTextures || !Directory.Exists(liveryFolderPath))
        {
            return analysis;
        }

        return Infer(universe, liveryFolderPath) ?? analysis;
    }

    /// <summary>Analysis of a required_tags string alone (no folder): what a livery declaring these
    /// tags covers. Used for liveries already installed in Community.</summary>
    public VariantAnalysis? AnalyzeTags(string simObjectName, string? requiredTags)
    {
        var universe = Find(simObjectName);
        if (universe is null)
        {
            return null;
        }

        var tags = SplitTags(requiredTags);
        var known = universe.Dimensions.SelectMany(d => d.Values.Select(v => v.Tag)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = tags.Where(t => !known.Contains(t)).ToList();
        var used = tags.Where(known.Contains).ToList();

        var combos = AllCombos(universe)
            .Where(c => used.All(t => c.Tags.Contains(t, StringComparer.OrdinalIgnoreCase)))
            .ToList();

        var notes = new List<string>();
        if (unknown.Count > 0)
        {
            notes.Add($"Unrecognised tag(s) in required_tags: {string.Join(", ", unknown)}.");
        }

        if (tags.Count == 0)
        {
            notes.Add("This livery declares no required_tags, so Career considers it for every version of the aircraft.");
        }

        return Build(universe, combos, tagsDeclared: tags.Count > 0, inferred: false, requiredTagsToWrite: null, notes);
    }

    /// <summary>The covered versions stored in a manifest's career_variant ("A;B") as a set of labels.</summary>
    public static IReadOnlySet<string> ParseKey(string? key) =>
        (key ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    // ---- internals ---------------------------------------------------------------------------

    private static Universe? Find(string simObjectName) =>
        Universes.FirstOrDefault(u => string.Equals(u.SimObjectName, simObjectName, StringComparison.OrdinalIgnoreCase));

    private sealed record Combo(string Label, HashSet<string> Tags);

    private static List<Combo> AllCombos(Universe universe)
    {
        var combos = new List<Combo> { new(string.Empty, new HashSet<string>(StringComparer.OrdinalIgnoreCase)) };
        foreach (var dimension in universe.Dimensions)
        {
            combos = combos
                .SelectMany(c => dimension.Values.Select(v =>
                {
                    var tags = new HashSet<string>(c.Tags, StringComparer.OrdinalIgnoreCase) { v.Tag };
                    var label = c.Label.Length == 0 ? v.Label : $"{c.Label} {v.Label}";
                    return new Combo(label, tags);
                }))
                .ToList();
        }

        return combos;
    }

    private static VariantAnalysis Build(Universe universe, List<Combo> covered, bool tagsDeclared, bool inferred, string? requiredTagsToWrite, List<string> notes)
    {
        var total = AllCombos(universe).Count;
        var labels = covered.Select(c => c.Label).OrderBy(l => l, StringComparer.Ordinal).ToList();
        var key = covered.Count == total ? "all" : string.Join(';', labels);
        var display = covered.Count == total
            ? $"every {universe.ShortName} version"
            : string.Join(", ", labels);

        return new VariantAnalysis
        {
            Key = key,
            Display = display,
            CoveredVersions = labels,
            CoversEveryVersion = covered.Count == total,
            TagsDeclared = tagsDeclared,
            InferredFromTextures = inferred,
            RequiredTagsToWrite = requiredTagsToWrite,
            Notes = notes,
        };
    }

    private static VariantAnalysis? Infer(Universe universe, string liveryFolderPath)
    {
        // MD-11 texture names: tf_md11_fuse1_pax_albd, tf_md11_fuse1_f_albd, tf_md11_freighter_door,
        // tf_md11_nacelles_ge_albd, tf_md11_tail_pw_albd.
        bool pax = false, freighter = false, ge = false, pw = false;
        foreach (var file in Directory.EnumerateFiles(liveryFolderPath, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(file).ToLowerInvariant();
            pax |= name.Contains("_pax");
            freighter |= name.Contains("_f_") || name.Contains("_f-") || name.Contains("freighter");
            ge |= name.Contains("_ge_") || name.Contains("_ge.") || name.Contains("_ge-");
            pw |= name.Contains("_pw_") || name.Contains("_pw.") || name.Contains("_pw-");
        }

        if (!pax && !freighter && !ge && !pw)
        {
            return null; // nothing to go on: keep the "no tags" analysis
        }

        var types = new List<string>();
        if (pax || !freighter) types.Add("pax");
        if (freighter || !pax) types.Add("f");
        var engines = new List<string>();
        if (ge || !pw) engines.Add("ge");
        if (pw || !ge) engines.Add("pw");

        var covered = AllCombos(universe)
            .Where(c => types.Any(t => c.Tags.Contains(t)) && engines.Any(e => c.Tags.Contains(e)))
            .ToList();

        // Write only the dimensions the textures pin down to a single value.
        var toWrite = new List<string>();
        if (types.Count == 1) toWrite.Add(types[0].ToUpperInvariant());
        if (engines.Count == 1) toWrite.Add(engines[0].ToUpperInvariant());

        var notes = new List<string>
        {
            "This livery declares no required_tags, so the version was worked out from its texture file names.",
        };

        return Build(universe, covered, tagsDeclared: false, inferred: true,
            requiredTagsToWrite: toWrite.Count == 0 ? null : string.Join(",", toWrite), notes);
    }
}

/// <summary>The versions of a multi-version aircraft a livery is meant for.</summary>
public sealed class VariantAnalysis
{
    /// <summary>"all" or the covered versions joined with ';'. Stored in the package manifest.</summary>
    public required string Key { get; init; }

    /// <summary>Plain text for the screen, e.g. "A330-300 P2F RR" or "every MD-11 version".</summary>
    public required string Display { get; init; }

    public required IReadOnlyList<string> CoveredVersions { get; init; }
    public bool CoversEveryVersion { get; init; }

    /// <summary>True when the livery.cfg has a non-empty required_tags.</summary>
    public bool TagsDeclared { get; init; }

    public bool InferredFromTextures { get; init; }

    /// <summary>For an inferred MD-11 livery: the required_tags to add (e.g. "F,GE"); null when nothing is pinned down.</summary>
    public string? RequiredTagsToWrite { get; init; }

    public required IReadOnlyList<string> Notes { get; init; }
}
