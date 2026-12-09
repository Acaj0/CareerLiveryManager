using CareerLiveryManager.Core.Services;
using CareerLiveryManager.Core.Tests.Support;

namespace CareerLiveryManager.Core.Tests.PackageBuilderTests;

/// <summary>
/// Asobo 787-10 (beta B02): Career priority recipe plus an invisible backfill of the model.* parts a
/// texture-only livery lacks, copied from the official "boeing" livery. Scoped to asobo_b787 only.
/// </summary>
public sealed class Boeing787Tests : IDisposable
{
    private const string SimObject = "asobo_b787";

    private readonly ApplyScenario _s = new(SimObject);

    public Boeing787Tests()
    {
        _s.AddOfficialSlotWithParts("boeing", "model.airframe", "model.tail", "model.landing_gear_nose");
    }

    public void Dispose() => _s.Dispose();

    private string Winning => Path.Combine(_s.DestVendor(), "!000000000_BA_G-ZBLK");

    [Fact]
    public void TextureOnlyLivery_GetsPriorityRecipeAndInvisibleParts()
    {
        _s.AddSourceLivery("BA_G-ZBLK");

        var result = _s.Apply("BA_G-ZBLK", useDr: false);

        var cfg = File.ReadAllText(Path.Combine(Winning, "livery.cfg"));
        Assert.Contains("tag.0 = \"Freelance\"", cfg);
        Assert.Contains("Licence_Airline", cfg);
        Assert.Equal("!000 BA_G-ZBLK", new LiveryCfgEditor().ReadLiveryName(Path.Combine(Winning, "livery.cfg")));
        Assert.Contains(result.Notes, n => n.StartsWith("Boeing 787:"));

        foreach (var part in new[] { "model.airframe", "model.tail", "model.landing_gear_nose" })
        {
            var shortName = part["model.".Length..];
            var gltf = Path.Combine(Winning, part, $"{shortName}_lod01.gltf");
            Assert.True(File.Exists(gltf), part);
            foreach (var material in Gltf.Parse(gltf)["materials"]!.AsArray())
            {
                Gltf.AssertInvisible(material!);
            }
        }
    }

    [Fact]
    public void ThePartsTheLiveryAlreadyHas_AreLeftUntouched()
    {
        _s.AddSourceLivery("BA_G-ZBLK");
        _s.AddSourceFile("BA_G-ZBLK", @"model.airframe\own.gltf", "{\"own\":true}");

        _s.Apply("BA_G-ZBLK", useDr: false);

        Assert.Equal("{\"own\":true}", File.ReadAllText(Path.Combine(Winning, "model.airframe", "own.gltf")));
        Assert.True(Directory.Exists(Path.Combine(Winning, "model.tail")));
    }

    [Fact]
    public void LooseTexturesOfTheOfficialLivery_AreNotCopiedIn()
    {
        _s.AddSourceLivery("BA_G-ZBLK");

        _s.Apply("BA_G-ZBLK", useDr: false);

        Assert.False(File.Exists(Path.Combine(Winning, "texture", "official_albd.png.ktx2")));
    }

    [Fact]
    public void WithoutTheOfficialDonor_NothingIsBackfilledAndTheApplyStillWorks()
    {
        using var s = new ApplyScenario(SimObject);
        s.AddSourceLivery("BA_G-ZBLK");

        var result = s.Apply("BA_G-ZBLK", useDr: false);

        Assert.False(Directory.Exists(Path.Combine(s.DestVendor(), "!000000000_BA_G-ZBLK", "model.tail")));
        Assert.Contains(result.Notes, n => n.StartsWith("Missing-part backfill skipped"));
    }

    [Theory]
    [InlineData("microsoft-a330")]
    [InlineData("asobo_longitude")]
    [InlineData("microsoft-a321")]
    public void EveryOtherAircraft_GetsNoBackfill(string simObject)
    {
        using var s = new ApplyScenario(simObject);
        s.AddOfficialSlotWithParts("boeing", "model.airframe", "model.tail");
        s.AddSourceLivery("Some_Livery");

        var result = s.Apply("Some_Livery", useDr: false);

        Assert.DoesNotContain(Directory.GetDirectories(s.DestVendor()), d => Directory.Exists(Path.Combine(d, "model.tail")));
        Assert.DoesNotContain(result.Notes, n => n.StartsWith("Boeing 787:"));
    }
}
