using CareerLiveryManager.Core.Services;

namespace CareerLiveryManager.Core.Tests.PackageBuilderTests;

public sealed class LiveryOrderTests : IDisposable
{
    private readonly string _community = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_community, true);

    private void Add(string package, string folder, string contentType = "LIVERY", bool isAircraft = false)
    {
        var sim = Path.Combine(_community, package, "SimObjects", "Airplanes", "a310-300");
        var livery = Path.Combine(sim, "liveries", "v", folder);
        Directory.CreateDirectory(livery);
        File.WriteAllText(Path.Combine(livery, "livery.cfg"), "[General]\n");
        File.WriteAllText(Path.Combine(_community, package, "manifest.json"), $"{{\"content_type\":\"{contentType}\"}}");
        if (isAircraft) Directory.CreateDirectory(Path.Combine(sim, "presets"));
    }

    [Fact]
    public void LiveryPackDeclaringAircraft_IsListed_ButARealAircraftIsNot()
    {
        Add("fake", "Azul", "AIRCRAFT");
        Add("plane", "House", "AIRCRAFT", isAircraft: true);

        var entry = Assert.Single(new CompetingLiveryScanner().ListCommunityLiveries(_community));
        Assert.Equal("fake", entry.PackageFolderName);
    }

    [Fact]
    public void FindAhead_ReturnsOnlyWhatSortsBeforeOurs_AndRankingSaysSo()
    {
        Add("trick", "!000 Delta");
        Add("later", "Zulu");

        var scanner = new CompetingLiveryScanner();
        var ahead = scanner.FindAhead(_community, "a310-300", "!Ours", false, null, []);

        Assert.Equal("trick", Assert.Single(ahead).PackageFolderName);
        Assert.Contains("=> This app has no livery here.", LiveryRanking.Build([], scanner.ListCommunityLiveries(_community)));
    }
}
