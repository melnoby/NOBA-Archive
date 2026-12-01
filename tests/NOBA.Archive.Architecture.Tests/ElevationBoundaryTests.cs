using System.Xml.Linq;
using Xunit;

namespace NOBA.Archive.Architecture.Tests;

/// <summary>L.4: product executables stay at the launching user's integrity level.</summary>
public sealed class ElevationBoundaryTests
{
    [Theory]
    [InlineData("src", "NOBA.Archive.App", "app.manifest")]
    [InlineData("src", "NOBA.Archive.Cli", "app.manifest")]
    public void Product_executables_explicitly_request_as_invoker(string sourceRoot, string project, string manifest)
    {
        var path = Path.Combine(RepositoryRoot(), sourceRoot, project, manifest);
        var document = XDocument.Load(path);

        var executionLevel = document
            .Descendants()
            .Single(element => element.Name.LocalName == "requestedExecutionLevel");

        Assert.Equal("asInvoker", (string?)executionLevel.Attribute("level"));
        Assert.Equal("false", (string?)executionLevel.Attribute("uiAccess"));

        var projectFile = Path.Combine(RepositoryRoot(), sourceRoot, project, $"{project}.csproj");
        var projectDocument = XDocument.Load(projectFile);
        var manifestProperty = projectDocument
            .Descendants()
            .SingleOrDefault(element => element.Name.LocalName == "ApplicationManifest");

        Assert.Equal(manifest, manifestProperty?.Value);
    }

    [Fact]
    public void Unpackaged_app_is_self_contained_for_Windows_App_SDK_runtime()
    {
        var path = Path.Combine(RepositoryRoot(), "src", "NOBA.Archive.App", "NOBA.Archive.App.csproj");
        var project = XDocument.Load(path);

        var packageType = project.Descendants().Single(element => element.Name.LocalName == "WindowsPackageType");
        var selfContained = project.Descendants().Single(element => element.Name.LocalName == "WindowsAppSDKSelfContained");

        Assert.Equal("None", packageType.Value);
        Assert.Equal("true", selfContained.Value);
    }
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NOBA.Archive.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
