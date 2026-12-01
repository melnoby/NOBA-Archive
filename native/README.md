# Native runtime dependencies

## 7-Zip 26.05, Windows x64 and ARM64

`x64/7z.dll` and `arm64/7z.dll` are the unmodified full libraries from the official architecture-
specific installers for 7-Zip 26.05 (released 2026-10-21). They are kept as loose DLLs beside NOBA's
host executable so they remain replaceable under LGPL-2.1-or-later. Do not substitute `7za.dll` or
`7zxa.dll` from the Extra archive: those reduced libraries support 7z only and are not compatible with
NOBA's full format contract.

- Official release: <https://github.com/ip7z/7zip/releases/tag/26.05>
- Official x64 installer: <https://github.com/ip7z/7zip/releases/download/26.05/7z2605-x64.exe>
- Official ARM64 installer: <https://github.com/ip7z/7zip/releases/download/26.05/7z2605-arm64.exe>
- License and required notices: [LICENSE-7zip.txt](LICENSE-7zip.txt)
- Exact binary SHA-256 and version: [native-manifest.json](../installer/native-manifest.json)

NOBA uses the DLL only through its documented 7-Zip interfaces. RAR is read-only; NOBA does not
create RAR archives. Recipients must be able to replace the DLL with a compatible build.
