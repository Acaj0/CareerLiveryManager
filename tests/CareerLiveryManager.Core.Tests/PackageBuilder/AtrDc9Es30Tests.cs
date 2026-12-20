using CareerLiveryManager.Core.Services;
using CareerLiveryManager.Core.Tests.Support;

namespace CareerLiveryManager.Core.Tests.PackageBuilderTests;

/// <summary>
/// ATR (version-prefixed Career slots), SkySim DC-9 (Career priority with the codes its official
/// liveries use) and ES-30 (invisible part backfill). Each is scoped to its own SimObject(s).
/// </summary>
public sealed class AtrDc9Es30Tests
{
    // ---- ATR -------------------------------------------------------------------------------

    private static void AtrSlots(ApplyScenario s)
    {
        foreach (var slot in new[] { "42600_commercial_freelance_01", "72600_commercial_freelance_01", "72600_cargo_freelance_01", "72600_cargo_adaptivergnl_01", "42600_stol", "72600_houselivery" })
        {
            s.AddOfficialSlotWithParts(slot);
        }
    }

    [Fact]
    public void Atr_VersionPrefixedFreelanceSlots_BecomeOneActivityEach()
    {
        using var s = new ApplyScenario("microsoft_atr");
        AtrSlots(s);

        var activities = new CareerActivityDetector().DetectActivities(s.VendorPath, "microsoft_atr");

        Assert.Equal(
            new[] { "42600_commercial", "72600_cargo", "72600_commercial" },
            activities.Select(a => a.ActivityKey).OrderBy(k => k, StringComparer.Ordinal).ToArray());
        var cargo = activities.Single(a => a.ActivityKey == "72600_cargo");
        Assert.Equal("ATR 72-600 - Cargo Transport", cargo.DisplayName);
        Assert.Equal("72600_cargo_freelance_01", cargo.OfficialFolderName);
        Assert.Equal("Licence_CargoTransport", cargo.LicenceTag);
        Assert.Equal("ATR 42-600 - Commercial Flights", activities.Single(a => a.ActivityKey == "42600_commercial").DisplayName);
    }

    [Fact]
    public void Atr_ApplyOverwritesTheExactVersionSlotWithTheTags()
    {
        using var s = new ApplyScenario("microsoft_atr");
        AtrSlots(s);
        s.AddSourceLivery("Azul_PR-AKA");
        var activity = new CareerActivityDetector().DetectActivities(s.VendorPath, "microsoft_atr").Single(a => a.ActivityKey == "72600_commercial");

        s.Apply("Azul_PR-AKA", activity);

        var cfg = File.ReadAllText(Path.Combine(s.DestVendor(), "72600_commercial_freelance_01", "livery.cfg"));
        Assert.Contains("tag.0 = \"Freelance\"", cfg);
        Assert.Contains("Licence_Airline", cfg);
        Assert.False(Directory.Exists(Path.Combine(s.DestVendor(), "42600_commercial_freelance_01")));
    }

    [Fact]
    public void VersionPrefixedFolders_AreIgnoredOnEveryOtherAircraft()
    {
        using var s = new ApplyScenario("asobo_b737max");
        AtrSlots(s);

        Assert.Empty(new CareerActivityDetector().DetectActivities(s.VendorPath, "asobo_b737max"));
    }

    // ---- SkySim DC-9 -----------------------------------------------------------------------

    [Theory]
    [InlineData("skysim_dc91", "COF-PCC, PRC-PSO, PRC-PCC", "Licence_Airline")]
    [InlineData("skysim_dc93", "COF-PCC, PRC-PSO, PRC-PCC", "Licence_Airline")]
    [InlineData("skysim_dc91f", "CAR-PLC, CAR-PCC", "Licence_CargoTransport")]
    [InlineData("skysim_dc93f", "CAR-PLC, CAR-PCC", "Licence_CargoTransport")]
    public void Dc9_GetsPriorityFolderNameAndTheCodesOfItsVersion(string simObject, string codes, string licence)
    {
        using var s = new ApplyScenario(simObject);
        s.AddSourceLivery("Aeromexico_XA-DEL");

        var result = s.Apply("Aeromexico_XA-DEL", useDr: false);

        var folder = Path.Combine(s.DestVendor(), "!000000000_Aeromexico_XA-DEL");
        var cfg = File.ReadAllText(Path.Combine(folder, "livery.cfg"));
        Assert.Contains($"dressing_codes = \"{codes}\"", cfg);
        Assert.Contains("tag.0 = \"Freelance\"", cfg);
        Assert.Contains($"tag.1 = \"{licence}\"", cfg);
        Assert.Equal("!000 Aeromexico_XA-DEL", new LiveryCfgEditor().ReadLiveryName(Path.Combine(folder, "livery.cfg")));
        Assert.Contains(result.Notes, n => n.StartsWith("DC-9:"));
    }

    // ---- ES-30 -----------------------------------------------------------------------------

    [Fact]
    public void Es30_MissingPartsAreBackfilledInvisible_AndNoLooseTexturesCopied()
    {
        using var s = new ApplyScenario("asobo_es30");
        s.AddOfficialSlotWithParts("commercial_freelance_01", "model.airframe", "model.tail");
        s.AddSourceLivery("Azul_PR-OSA");

        var result = s.Apply("Azul_PR-OSA", s.Activity("commercial"));

        var winning = Path.Combine(s.DestVendor(), "commercial_freelance_01");
        foreach (var part in new[] { "model.airframe", "model.tail" })
        {
            var shortName = part["model.".Length..];
            foreach (var material in Gltf.Parse(Path.Combine(winning, part, $"{shortName}_lod01.gltf"))["materials"]!.AsArray())
            {
                Gltf.AssertInvisible(material!);
            }
        }

        Assert.False(File.Exists(Path.Combine(winning, "texture", "official_albd.png.ktx2")));
        Assert.Contains(result.Notes, n => n.StartsWith("Backfilled 'model.airframe'"));
    }

    [Theory]
    [InlineData("asobo_h125")]
    [InlineData("skysim_dc93")]
    public void EveryOtherAircraft_GetsNoEs30Backfill(string simObject)
    {
        using var s = new ApplyScenario(simObject);
        s.AddOfficialSlotWithParts("commercial_freelance_01", "model.airframe", "model.tail");
        s.AddSourceLivery("Some_Livery");

        var result = s.Apply("Some_Livery", s.Activity("commercial"));

        Assert.DoesNotContain(result.Notes, n => n.StartsWith("Backfilled"));
    }
}
