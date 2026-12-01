#pragma once

#include <string>

namespace noba {

// Serialise one opaque argument using the inverse of the Windows argv parsing rules used by
// CommandLineToArgvW and the .NET/C runtimes. CreateProcessW accepts only a command-line string,
// so the shell adapter must preserve every UTF-16 code unit while crossing that boundary.
inline std::wstring QuoteArgument(const std::wstring& argument) {
    if (!argument.empty() &&
        argument.find_first_of(L" \t\n\v\"") == std::wstring::npos) {
        return argument;
    }

    std::wstring quoted;
    quoted.push_back(L'\"');
    for (auto it = argument.begin();; ++it) {
        size_t backslashes = 0;
        while (it != argument.end() && *it == L'\\') {
            ++it;
            ++backslashes;
        }

        if (it == argument.end()) {
            // Backslashes before the closing quote must be doubled or they escape that quote.
            quoted.append(backslashes * 2, L'\\');
            break;
        }

        if (*it == L'\"') {
            quoted.append(backslashes * 2 + 1, L'\\');
        } else {
            quoted.append(backslashes, L'\\');
        }
        quoted.push_back(*it);
    }
    quoted.push_back(L'\"');
    return quoted;
}

}  // namespace noba
