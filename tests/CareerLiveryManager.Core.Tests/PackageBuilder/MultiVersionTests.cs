using CareerLiveryManager.Core.Services;
using CareerLiveryManager.Core.Tests.Support;

namespace CareerLiveryManager.Core.Tests.PackageBuilderTests;

/// <summary>A330 and MD-11 (several aircraft versions in one SimObject): version analysis, '000' prefix, gating.</summary>
public sealed class MultiVersionTests
{
    private readonly LiveryVariantAnalyzer _analyzer = new();

    [Fact]
    public void A330_DeclaredTags_PinOneVersion()
    {
        var a = _analyzer.AnalyzeTags("microsoft-a330", "a330_300p2f_exterior, a330_eng_rr")!;
        Assert.Equal(new[] { "A330-300 P2F RR" }, a.CoveredVersions);
        Assert.False(a.CoversEveryVersion);
    }

    [Fact]
    public void A330_MissingEngineTag_CoversBothEngines()
    {
        var a = _analyzer.AnalyzeTags("microsoft-a330", "a330_300_exterior")!;
        Assert.Equal(2, a.CoveredVersions.Count);
        Assert.All(a.CoveredVersions, v => Assert.StartsWith("A330-300 ", v));
    }

    [Fact]
    public void NoTags_CoversEveryVersion()
    {
        var a = _analyzer.AnalyzeTags("tfdi_design_md-11", null)!;
        Assert.True(a.CoversEveryVersion);
        Assert.Equal("all", a.Key);
        Assert.Equal(4, a.CoveredVersions.Count);
    }

    [Fact]
    public void OtherAircraft_AreNotAnalysed()
    {
        Assert.Null(_analyzer.AnalyzeTags("asobo_b787", "x"));
        Assert.False(LiveryVariantAnalyzer.Supports("asobo_c172sp"));
    }

    [Fact]
    public void Md11_NoTags_InfersCargoGeFromTextureNames()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "livery.cfg"), "[GENERAL]\nName = \"X\"\n");
            Directory.CreateDirectory(Path.Combine(dir, "texture.exterior"));
            File.WriteAllText(Path.Combine(dir, "texture.exterior", "tf_md11_fuse1_f_albd.dds"), "");
            File.WriteAllText(Path.Combine(dir, "texture.exterior", "tf_md11_nacelles_ge_albd.dds"), "");

            var a = _analyzer.Analyze("tfdi_design_md-11", dir)!;

            Assert.True(a.InferredFromTextures);
            Assert.Equal("F,GE", a.RequiredTagsToWrite);
            Assert.Equal(new[] { "MD-11F GE" }, a.CoveredVersions);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Md11_PaxAndFreighterTextures_CoverBothTypes()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "livery.cfg"), "[GENERAL]\nName = \"X\"\n");
            File.WriteAllText(Path.Combine(dir, "tf_md11_fuse1_pax_albd.dds"), "");
            File.WriteAllText(Path.Combine(dir, "tf_md11_fuse1_f_albd.dds"), "");
            File.WriteAllText(Path.Combine(dir, "tf_md11_tail_pw_albd.dds"), "");

            var a = _analyzer.Analyze("tfdi_design_md-11", dir)!;

            Assert.Equal("PW", a.RequiredTagsToWrite);
            Assert.Equal(2, a.CoveredVersions.Count);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("microsoft-a330")]
    [InlineData("tfdi_design_md-11")]
    public void PrefixOnly_RecipeAddsNoTags(string simObject)
    {
        using var s = new ApplyScenario(simObject);
        s.AddSourceLivery("Some_Livery");

        var preview = new PackageBuilder().Preview(s.Request("Some_Livery", useDr: false), s.Community);

        Assert.Equal("!000000000_Some_Livery", preview.WinningLiveryName);
    }
}
