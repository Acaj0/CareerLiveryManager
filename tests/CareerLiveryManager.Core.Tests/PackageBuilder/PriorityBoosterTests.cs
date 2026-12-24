using System.Text.Json;
using CareerLiveryManager.Core.Services;
using CareerLiveryManager.Core.Tests.Support;

namespace CareerLiveryManager.Core.Tests.PackageBuilderTests;

/// <summary>"Not working? Raise priority": the package is rewritten in place and can be put back.</summary>
public sealed class PriorityBoosterTests
{
    private static string Vendors(ApplyScenario s) =>
        Path.Combine(s.PackageFolder(), "simobjects", "airplanes", s.SimObject, "liveries");

    private static string[] VendorNames(ApplyScenario s) => Directory.GetDirectories(Vendors(s)).Select(Path.GetFileName).Cast<string>().ToArray();

    private static string[] LiveryFolders(ApplyScenario s) =>
        Directory.GetDirectories(Directory.GetDirectories(Vendors(s)).Single()).Select(Path.GetFileName).Cast<string>().OrderBy(n => n, StringComparer.Ordinal).ToArray();

    private static ApplyScenario Installed(string simObject = "microsoft_sf50")
    {
        var s = new ApplyScenario(simObject);
        s.AddSourceLivery("SF50_N1WA", "SF50 N1WA");
        s.Apply("SF50_N1WA", useDr: false);
        return s;
    }

    [Fact]
    public void Raise_StepOne_PrefixesTheWinningFolderAndItsName()
    {
        using var s = Installed();
        var result = new PriorityBooster().Raise(s.PackageFolder());

        Assert.True(result.Success);
        Assert.Equal(1, result.Level);
        Assert.Equal(new[] { "!000000000_SF50_N1WA" }, LiveryFolders(s));
        var cfg = File.ReadAllText(Path.Combine(s.DestVendor(), "!000000000_SF50_N1WA", "livery.cfg"));
        Assert.Contains("Name=\"!000 SF50_N1WA\"", cfg.Replace(" ", string.Empty).Replace("Name=\"!000SF50_N1WA\"", "Name=\"!000 SF50_N1WA\""));
        Assert.Equal(new[] { "asobo" }, VendorNames(s));
    }

    [Fact]
    public void Raise_StepTwo_MovesTheCreatorFolder_AndRewritesLayout()
    {
        using var s = Installed();
        var booster = new PriorityBooster();
        booster.Raise(s.PackageFolder());
        var result = booster.Raise(s.PackageFolder());

        Assert.True(result.Success);
        Assert.Equal(2, result.Level);
        Assert.Equal(new[] { PriorityBooster.BoostVendor }, VendorNames(s));
        var layout = File.ReadAllText(Path.Combine(s.PackageFolder(), "layout.json"));
        Assert.Contains($"liveries/{PriorityBooster.BoostVendor}/", layout);
        Assert.DoesNotContain("liveries/asobo/", layout);
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(s.PackageFolder(), "manifest.json")));
        Assert.Equal(2, manifest.RootElement.GetProperty("career_priority_level").GetInt32());
    }

    [Fact]
    public void Raise_AtTheTop_DoesNothing()
    {
        using var s = Installed();
        var booster = new PriorityBooster();
        booster.Raise(s.PackageFolder());
        booster.Raise(s.PackageFolder());

        var third = booster.Raise(s.PackageFolder());

        Assert.False(third.Success);
        Assert.Equal(2, third.Level);
    }

    [Fact]
    public void Reset_PutsBackTheOriginalFolderNamesAndLiveryName()
    {
        using var s = Installed();
        var before = File.ReadAllText(Path.Combine(s.DestVendor(), "!SF50_N1WA", "livery.cfg"));
        var booster = new PriorityBooster();
        booster.Raise(s.PackageFolder());
        booster.Raise(s.PackageFolder());

        var result = booster.Reset(s.PackageFolder());

        Assert.True(result.Success);
        Assert.Equal(new[] { "asobo" }, VendorNames(s));
        Assert.Equal(new[] { "!SF50_N1WA" }, LiveryFolders(s));
        Assert.Equal(before, File.ReadAllText(Path.Combine(s.DestVendor(), "!SF50_N1WA", "livery.cfg")));
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(s.PackageFolder(), "manifest.json")));
        Assert.Equal(0, manifest.RootElement.GetProperty("career_priority_level").GetInt32());
    }

    [Fact]
    public void Raise_WhenTheFolderAlreadySortsFirst_GoesStraightToTheCreatorFolder()
    {
        using var s = Installed("microsoft-a330"); // Airbus-style recipe: already "!000000000_"

        var result = new PriorityBooster().Raise(s.PackageFolder());

        Assert.Equal(2, result.Level);
        Assert.Equal(new[] { PriorityBooster.BoostVendor }, VendorNames(s));
    }

    [Fact]
    public void Raise_CareerRole_AddsACopyAndKeepsTheSlot_ResetRemovesIt()
    {
        using var s = new ApplyScenario("asobo_es30");
        s.AddOfficialSlotWithParts("commercial_freelance_01");
        s.AddSourceLivery("Qantas", fallback1: @"..\..\_common\texture");
        var activity = new CareerActivityDetector().DetectActivities(s.VendorPath, "asobo_es30").Single();
        s.Apply("Qantas", activity);
        var booster = new PriorityBooster();

        var raised = booster.Raise(s.PackageFolder());

        Assert.True(raised.Success);
        Assert.Equal(2, raised.Level);
        Assert.True(Directory.Exists(Path.Combine(s.DestVendor(), "commercial_freelance_01")));
        var copy = Path.Combine(Vendors(s), PriorityBooster.BoostVendor, "!000000000_commercial_freelance_01");
        Assert.Contains("Freelance", File.ReadAllText(Path.Combine(copy, "livery.cfg")));
        Assert.Contains(@"..\..\..\asobo\_common\texture", File.ReadAllText(Path.Combine(copy, "texture", "texture.cfg")));
        Assert.Contains($"{PriorityBooster.BoostVendor}/", File.ReadAllText(Path.Combine(s.PackageFolder(), "layout.json")));

        Assert.True(booster.Reset(s.PackageFolder()).Success);
        Assert.Equal(new[] { "asobo" }, VendorNames(s));
    }

    [Fact]
    public void Rivals_EarlierCreatorIsListed_UntilThePackageIsRaised()
    {
        using var s = Installed();
        var other = Path.Combine(s.Community, "other", "SimObjects", "Airplanes", s.SimObject, "liveries", "alxcpt", "Delta");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "livery.cfg"), "[GENERAL]\nName=\"Delta\"\n");
        IReadOnlyList<CommunityLiveryEntry> Rivals() => CompetingLiveryScanner.RivalsFor(
            new CompetingLiveryScanner().ListCommunityLiveries(s.Community), s.PackageFolder(), s.SimObject, isActivitySlot: false);

        Assert.Equal("Delta", Assert.Single(Rivals()).Folder);

        var booster = new PriorityBooster();
        booster.Raise(s.PackageFolder());
        booster.Raise(s.PackageFolder());

        Assert.Empty(Rivals());
    }

    [Fact]
    public void Raise_IgnoresPackagesThatAreNotOurs()
    {
        using var tree = new TestTree();
        var folder = tree.At("Community", "theirs");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "manifest.json"), "{\"creator\":\"Someone\"}");

        var result = new PriorityBooster().Raise(folder);

        Assert.False(result.Success);
    }

    [Fact]
    public void InstalledPackages_ReportTheLevel()
    {
        using var s = Installed();
        new PriorityBooster().Raise(s.PackageFolder());

        var info = new InstalledPackagesManager().List(s.Community).Single();

        Assert.Equal(1, info.PriorityLevel);
    }
}

/// <summary>Saab pax/cargo packages, ATR cargo tags, C172 backfill and the ranking by creator folder.</summary>
public sealed class StableFixesTests
{
    private readonly LiveryVariantAnalyzer _analyzer = new();

    [Fact]
    public void Saab_PassengerAndCargo_AreSeparateVersions()
    {
        var pax = _analyzer.AnalyzeTags("microsoft-aircraft-saab-s340b", "fuselage_passenger")!;
        var cargo = _analyzer.AnalyzeTags("microsoft-aircraft-saab-s340b", "fuselage_cargo")!;

        Assert.Equal(new[] { "Passenger" }, pax.CoveredVersions);
        Assert.Equal(new[] { "Cargo" }, cargo.CoveredVersions);
        Assert.NotEqual(pax.Key, cargo.Key);
    }

    [Fact]
    public void Saab_Apply_WritesTheVersionIntoTheManifest()
    {
        using var s = new ApplyScenario("microsoft-aircraft-saab-s340b");
        s.AddSourceLivery("alpine_cargo", extraLiveryCfg: "[Selection]\r\nrequired_tags = \"fuselage_cargo\"\r\n");

        s.Apply("alpine_cargo", useDr: false);

        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(s.PackageFolder(), "manifest.json")));
        Assert.Equal("Cargo", manifest.RootElement.GetProperty("career_variant").GetString());
    }

    [Fact]
    public void Atr_CargoSlot_TakesTheOfficialSlotsRequiredTags()
    {
        using var s = new ApplyScenario("microsoft_atr");
        s.AddOfficialSlotWithParts("72600_cargo_freelance_01");
        s.AddOfficialFile("72600_cargo_freelance_01", "livery.cfg", "[Selection]\r\nrequired_tags = \"atr72600f\"\r\n");
        s.AddSourceLivery("Caraibes", extraLiveryCfg: "[Selection]\r\nrequired_tags = \"default72600\"\r\n");
        var activity = new CareerActivityDetector().DetectActivities(s.VendorPath, "microsoft_atr").Single();

        var result = s.Apply("Caraibes", activity);

        var cfg = File.ReadAllText(Path.Combine(s.DestVendor(), "72600_cargo_freelance_01", "livery.cfg"));
        Assert.Contains("atr72600f", cfg);
        Assert.DoesNotContain("default72600", cfg);
        Assert.Contains(result.Notes, n => n.StartsWith("Set required_tags"));
    }

    [Fact]
    public void C172_BackfillsTheOfficialModelParts()
    {
        using var s = new ApplyScenario("asobo_c172sp_g1000");
        s.AddOfficialSlotWithParts("cargo_freelance_01", "model.airframe", "model.tail");
        s.AddSourceLivery("N733EC");
        var activity = new CareerActivityDetector().DetectActivities(s.VendorPath, "asobo_c172sp_g1000").Single();

        var result = s.Apply("N733EC", activity);

        Assert.True(Directory.Exists(Path.Combine(s.DestVendor(), "cargo_freelance_01", "model.airframe")));
        Assert.Contains(result.Notes, n => n.Contains("Backfilled"));
    }
}
