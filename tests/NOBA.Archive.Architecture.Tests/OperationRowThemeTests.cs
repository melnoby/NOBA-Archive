using Xunit;

namespace NOBA.Archive.Architecture.Tests;

public sealed class OperationRowThemeTests
{
    [Fact]
    public void Programmatic_operation_rows_resolve_colors_from_the_active_design_tokens()
    {
        var root = FindRepositoryRoot();
        var row = File.ReadAllText(Path.Combine(root, "src", "NOBA.Archive.App", "Views", "OperationRow.cs"));
        var page = File.ReadAllText(Path.Combine(root, "src", "NOBA.Archive.App", "Views", "OperationsPage.xaml.cs"));
        var window = File.ReadAllText(Path.Combine(root, "src", "NOBA.Archive.App", "MainWindow.xaml.cs"));

        Assert.Contains("DesignTokens.Colors(theme)", row, StringComparison.Ordinal);
        Assert.DoesNotContain("PaintSurface(Element, \"NobaSurfaceRaised\"", row, StringComparison.Ordinal);
        Assert.Contains("ApplyTheme(ThemeMode theme)", page, StringComparison.Ordinal);
        Assert.Contains("Operations.ApplyTheme(Shell.Theme)", window, StringComparison.Ordinal);
        Assert.Contains("PaintSurface(Element, \"surface.raised\", \"border.subtle\", _theme)", row, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NOBA.Archive.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the NOBA Archive repository root.");
    }
}
