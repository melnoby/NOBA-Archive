# NOBA Archive brand assets

These are the user's final locked NOBA Archive brand assets, checked into the repository so builds do
not depend on the original `K:` drive. The design, N ribbon, wordmark, proportions, and purple identity
are preserved as supplied.

## Integration

- `01_Master_Logo` contains the approved 3D master image and its exact-preservation SVG wrapper.
- `02_Flat_Icons` contains the supplied mark-only size family and approved flat variants.
- `03_Windows/NOBA_Archive.ico` is embedded as the WinUI executable's Windows icon.
- `src/NOBA.Archive.App/Assets/NOBA_Archive_24x24.png` is the mark shown in the custom title bar.
- The sparse Explorer package logos are generated from the approved 48x48, 180x180, and 64x64 PNGs
  by `scripts/generate-brand-assets.ps1` to the exact 44x44, 150x150, and 50x50 dimensions required
  by the package manifest.
- `DesignTokens.cs` carries the approved purple and background colors into the application's light and
  dark themes; its generated WinUI dictionary is `src/NOBA.Archive.App/Themes.generated.xaml`.

The small-size icons follow the supplied mark-only rule. Do not add the wordmark to a 16x16 or 24x24
asset, and do not recolor the base mark to indicate archive state.
