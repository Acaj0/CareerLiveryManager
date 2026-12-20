namespace CareerLiveryManager.Core.Models;

/// <summary>
/// A Community package previously created by this app.
/// </summary>
public sealed class InstalledPackageInfo
{
    public required string PackageFolder { get; init; }
    public required string Title { get; init; }
    public required string AircraftSimObjectName { get; init; }
    public string? ThumbnailPath { get; init; }

    /// <summary>Activity key (e.g. "cargo"), empty for single-livery/pre-activity-system packages.</summary>
    public string ActivityKey { get; init; } = string.Empty;

    /// <summary>Human-readable activity name for the UI, e.g. "Cargo Transport". Empty when <see cref="ActivityKey"/> is.</summary>
    public string ActivityDisplayName { get; init; } = string.Empty;

    public bool HasActivity => !string.IsNullOrEmpty(ActivityKey);

    /// <summary>For the A330 and MD-11 only: which versions the livery covers ("all" or "A;B"). Empty for
    /// every other package, including ones made by an older app version.</summary>
    public string VariantKey { get; init; } = string.Empty;

    /// <summary>Plain text of <see cref="VariantKey"/> for the UI, e.g. "MD-11F GE". Empty when it is.</summary>
    public string VariantDisplay { get; init; } = string.Empty;

    public bool HasVariant => !string.IsNullOrEmpty(VariantKey);

    /// <summary>How far "Raise priority" has pushed the package: 0 (as made), 1 or 2.</summary>
    public int PriorityLevel { get; init; }

    /// <summary>Packages for a Career role keep the official slot folder name, so they can't be raised.</summary>
    public bool CanRaisePriority => !HasActivity;
}
