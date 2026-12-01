using System.Runtime.InteropServices;
using System.Text;
using NOBA.Archive.Backends.SevenZip.Interop;
using Xunit;

namespace NOBA.Archive.Integration.Tests;

public sealed class BStrInteropTests
{
    [Theory]
    [InlineData("")]
    [InlineData("secret-123")]
    [InlineData("كلمة المرور")]
    [InlineData("archive-🔐-name")]
    public void AllocateFromCharacters_RoundTripsWithCorrectByteLength(string value)
    {
        var characters = value.ToCharArray();
        var pointer = BStr.Allocate(characters.AsSpan());
        try
        {
            Assert.Equal(value, BStr.Read(pointer));

            var expectedBytes = OperatingSystem.IsWindows()
                ? Encoding.Unicode.GetByteCount(value)
                : Encoding.UTF32.GetByteCount(value);
            Assert.Equal(expectedBytes, Marshal.ReadInt32(pointer, -sizeof(uint)));
        }
        finally
        {
            BStr.Free(pointer);
            Array.Clear(characters);
        }
    }
}
