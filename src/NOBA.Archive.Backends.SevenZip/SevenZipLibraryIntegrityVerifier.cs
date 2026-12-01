using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace NOBA.Archive.Backends.SevenZip;

/// <summary>Checks the application-local 7-Zip library against its packaged manifest.</summary>
/// <remarks>
/// A replacement remains loadable, as required by the dependency licence. A mismatch is surfaced to the
/// user so an unexpected replacement is visible; it does not disable archive support.
/// </remarks>
public static class SevenZipLibraryIntegrityVerifier
{
    public static string? Verify(string libraryPath, string manifestPath, Architecture architecture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(libraryPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);

        if (!File.Exists(manifestPath))
        {
            return "The native-library manifest is missing.";
        }

        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (!manifest.RootElement.TryGetProperty("binaries", out var binaries)
                || binaries.ValueKind != JsonValueKind.Array)
            {
                return "The native-library manifest has no binaries list.";
            }

            var architectureName = architecture.ToString().ToLowerInvariant();
            JsonElement? match = null;
            foreach (var binary in binaries.EnumerateArray())
            {
                if (binary.TryGetProperty("architecture", out var architectureElement)
                    && string.Equals(architectureElement.GetString(), architectureName, StringComparison.OrdinalIgnoreCase))
                {
                    match = binary;
                    break;
                }
            }

            if (match is not { } record
                || !record.TryGetProperty("sha256", out var hashElement)
                || hashElement.GetString() is not { Length: > 0 } expectedHash)
            {
                return $"The native-library manifest has no SHA-256 entry for {architectureName}.";
            }

            using var library = File.OpenRead(libraryPath);
            var actualHash = SHA256.HashData(library);
            var expectedHashBytes = Convert.FromHexString(expectedHash);
            if (expectedHashBytes.Length != actualHash.Length
                || !CryptographicOperations.FixedTimeEquals(expectedHashBytes, actualHash))
            {
                return $"The application-local 7-Zip library does not match its {architectureName} manifest SHA-256.";
            }

            return null;
        }
        catch (Exception exception) when (exception is IOException
                                          or UnauthorizedAccessException
                                          or JsonException
                                          or InvalidOperationException
                                          or FormatException
                                          or CryptographicException)
        {
            return $"The application-local 7-Zip library could not be verified: {exception.Message}";
        }
    }
}
