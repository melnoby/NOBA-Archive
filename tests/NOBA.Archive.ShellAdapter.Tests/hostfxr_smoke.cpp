#include <windows.h>

#include <iostream>
#include <string>

using char_t = wchar_t;
using hostfxr_handle = void*;

struct hostfxr_initialize_parameters {
    size_t size;
    const char_t* host_path;
    const char_t* dotnet_root;
};

using initialize_fn = int(__cdecl*)(const char_t*, const hostfxr_initialize_parameters*, hostfxr_handle*);
using get_delegate_fn = int(__cdecl*)(hostfxr_handle, int, void**);
using close_fn = int(__cdecl*)(hostfxr_handle);
using load_assembly_fn = int(__cdecl*)(const char_t*, const char_t*, const char_t*, const char_t*, void*, void**);
using query_fn = int (*)(const char*, char**, int*);
using free_fn = void (*)(char*);
using warm_fn = int (*)();

constexpr int kLoadAssemblyAndGetFunctionPointer = 5;
const char_t* const kUnmanagedCallersOnly = reinterpret_cast<const char_t*>(-1);

template <typename T>
T ProcAs(HMODULE module, const char* name) {
    return reinterpret_cast<T>(::GetProcAddress(module, name));
}

int Fail(const char* message, int code = 1) {
    std::cerr << "hostfxr smoke failed: " << message << " (" << code << ")\n";
    return code;
}

int wmain(int argc, wchar_t** argv) {
    if (argc != 2) {
        return Fail("usage: hostfxr_smoke.exe <self-contained-payload>");
    }

    wchar_t rootBuffer[MAX_PATH] = {};
    const DWORD rootLength = ::GetFullPathNameW(argv[1], MAX_PATH, rootBuffer, nullptr);
    if (rootLength == 0 || rootLength >= MAX_PATH) {
        return Fail("payload path is invalid", static_cast<int>(::GetLastError()));
    }
    const std::wstring root(rootBuffer, rootLength);
    const std::wstring hostfxrPath = root + L"\\hostfxr.dll";
    const std::wstring runtimeConfig = root + L"\\NOBA.Archive.ShellBridge.runtimeconfig.json";
    const std::wstring assembly = root + L"\\NOBA.Archive.ShellBridge.dll";

    HMODULE hostfxr = ::LoadLibraryExW(
        hostfxrPath.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
    if (hostfxr == nullptr) {
        return Fail("could not load app-local hostfxr", static_cast<int>(::GetLastError()));
    }

    const auto initialize = ProcAs<initialize_fn>(hostfxr, "hostfxr_initialize_for_runtime_config");
    const auto getDelegate = ProcAs<get_delegate_fn>(hostfxr, "hostfxr_get_runtime_delegate");
    const auto close = ProcAs<close_fn>(hostfxr, "hostfxr_close");
    if (initialize == nullptr || getDelegate == nullptr || close == nullptr) {
        return Fail("required hostfxr exports are missing");
    }

    const hostfxr_initialize_parameters parameters{sizeof(hostfxr_initialize_parameters), nullptr, root.c_str()};
    hostfxr_handle context = nullptr;
    const int initResult = initialize(runtimeConfig.c_str(), &parameters, &context);
    if (initResult != 0 || context == nullptr) {
        return Fail("app-local self-contained runtime initialization failed", initResult);
    }

    void* rawLoadAssembly = nullptr;
    const int delegateResult = getDelegate(context, kLoadAssemblyAndGetFunctionPointer, &rawLoadAssembly);
    close(context);
    if (delegateResult != 0 || rawLoadAssembly == nullptr) {
        return Fail("hostfxr did not provide the assembly-loading delegate", delegateResult);
    }

    const auto loadAssembly = reinterpret_cast<load_assembly_fn>(rawLoadAssembly);
    const char_t* const type = L"NOBA.Archive.ShellBridge.ShellBridgeExports, NOBA.Archive.ShellBridge";
    void* rawWarm = nullptr;
    void* rawQuery = nullptr;
    void* rawFree = nullptr;
    if (loadAssembly(assembly.c_str(), type, L"NobaShellWarm", kUnmanagedCallersOnly, nullptr, &rawWarm) != 0 ||
        loadAssembly(assembly.c_str(), type, L"NobaShellQuery", kUnmanagedCallersOnly, nullptr, &rawQuery) != 0 ||
        loadAssembly(assembly.c_str(), type, L"NobaShellFree", kUnmanagedCallersOnly, nullptr, &rawFree) != 0 ||
        rawWarm == nullptr || rawQuery == nullptr || rawFree == nullptr) {
        return Fail("failed to load the ShellBridge unmanaged exports");
    }

    if (reinterpret_cast<warm_fn>(rawWarm)() != 0) {
        return Fail("ShellBridge warmup failed");
    }

    char* response = nullptr;
    int responseLength = 0;
    constexpr char request[] = R"({"kind":"menu","items":[{"path":"C:\\NOBA-hostfxr-smoke.7z","isDirectory":false}]})";
    if (reinterpret_cast<query_fn>(rawQuery)(request, &response, &responseLength) != 0 ||
        response == nullptr || responseLength <= 0) {
        return Fail("ShellBridge menu query failed");
    }

    const std::string json(response, static_cast<size_t>(responseLength));
    reinterpret_cast<free_fn>(rawFree)(response);
    if (json.find("\"ok\":true") == std::string::npos || json.find("\"entries\"") == std::string::npos) {
        return Fail("ShellBridge returned an invalid menu response");
    }

    ::FreeLibrary(hostfxr);
    std::cout << "app-local hostfxr loaded the bundled shared runtime; ShellBridge warmup and menu query passed.\n";
    return 0;
}
