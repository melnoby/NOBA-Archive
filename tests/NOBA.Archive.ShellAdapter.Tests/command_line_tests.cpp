// Regression tests for the native adapter's CreateProcessW argument serialisation.
// Build and run by scripts/build-shell-payload.ps1 on Windows against CommandLineToArgvW.

#include "../../src/NOBA.Archive.ShellAdapter/CommandLine.h"

#include <windows.h>
#include <shellapi.h>

#include <cstdio>
#include <string>
#include <vector>

namespace {

int failures = 0;

void RoundTrips(const std::wstring& input, const char* label) {
    const std::wstring commandLine = L"noba-test.exe " + noba::QuoteArgument(input);
    int count = 0;
    LPWSTR* parsed = ::CommandLineToArgvW(commandLine.c_str(), &count);
    const bool passed = parsed != nullptr && count == 2 && input == parsed[1];
    if (!passed) {
        ++failures;
        std::printf("FAIL %s (argc=%d)\n", label, count);
    }
    if (parsed != nullptr) {
        ::LocalFree(parsed);
    }
}

}  // namespace

int main() {
    RoundTrips(L"", "empty argument");
    RoundTrips(L"plain", "plain argument");
    RoundTrips(L"C:\\folder with spaces\\archive.zip", "spaces");
    RoundTrips(L"C:\\folder\\", "trailing backslash");
    RoundTrips(L"C:\\folder with spaces\\", "trailing backslash after space");
    RoundTrips(L"a\\\"b", "embedded quote after backslash");
    RoundTrips(L"many \\\\\" quotes", "multiple backslashes before quote");
    RoundTrips(L"عينة عربية\u65e5\u672c語", "Arabic and CJK Unicode");
    RoundTrips(L"a&b|c<d>e^f", "shell metacharacters remain opaque");

    if (failures == 0) {
        std::puts("9 Windows argument round-trip checks passed.");
    }
    return failures == 0 ? 0 : 1;
}
