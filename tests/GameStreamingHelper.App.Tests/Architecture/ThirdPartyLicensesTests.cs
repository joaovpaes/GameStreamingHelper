using System.Xml.Linq;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>NB9: whatever ships in the package, or is downloaded by the app, is in THIRD_PARTY_LICENSES.md.</summary>
public sealed class ThirdPartyLicensesTests
{
    private static readonly string _licenses = File.ReadAllText(Path.Combine(ReferencePictures.RepositoryRoot, "THIRD_PARTY_LICENSES.md"));

    [Fact]
    public void Every_library_that_ships_is_listed()
    {
        string source = Path.Combine(ReferencePictures.RepositoryRoot, "src");
        var shipped = Directory.EnumerateFiles(source, "*.csproj", SearchOption.AllDirectories)
            .SelectMany(project => XDocument.Load(project).Descendants("PackageReference"))
            .Where(package => (string?)package.Attribute("PrivateAssets") != "all")
            .Select(package => (string?)package.Attribute("Include"))
            .Distinct()
            .ToList();

        shipped.ShouldContain("Velopack");
        foreach (string? package in shipped)
        {
            _licenses.ShouldContain("[" + package + "]");
        }
    }

    [Fact]
    public void Every_program_the_app_installs_is_listed()
    {
        foreach (var component in ApprovedComponents.All.Where(component => component.Id != ComponentId.Rtss))
        {
            // https://github.com/<owner>/<project>
            _licenses.ShouldContain(string.Concat(component.Address.GetLeftPart(UriPartial.Authority), string.Concat(component.Address.Segments[..3]).TrimEnd('/')));
        }

        _licenses.ShouldContain("(RTSS)");
    }

    [Theory]
    [InlineData("build-package.yml")]
    [InlineData("ci.yml")]
    public void The_package_carries_the_file(string workflow) =>
        File.ReadAllText(Path.Combine(ReferencePictures.RepositoryRoot, ".github", "workflows", workflow))
            .ShouldContain("Copy-Item 'LICENSE', 'THIRD_PARTY_LICENSES.md' $stage");
}
