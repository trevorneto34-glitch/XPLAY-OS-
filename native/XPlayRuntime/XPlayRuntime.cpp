#include <windows.h>
#include <cstdint>
#include <cwchar>

// Minimal in-process ABI probe. This is deliberately not the Tiramisu runtime
// yet; it proves that the XPLAY OS UWP package can load a native engine module.
extern "C" __declspec(dllexport) int __stdcall XPlayRuntime_GetAbiVersion() noexcept
{
    return 1;
}

extern "C" __declspec(dllexport) int __stdcall XPlayRuntime_GetBuildInfo(
    wchar_t* buffer, int capacity) noexcept
{
    constexpr wchar_t info[] = L"XPLAY OS Native Runtime Bridge | ABI 1 | Tiramisu integration pending";
    if (!buffer || capacity <= 0) return -1;
    const size_t required = (sizeof(info) / sizeof(info[0]));
    if (static_cast<size_t>(capacity) < required) return static_cast<int>(required);
    std::wmemcpy(buffer, info, required);
    return static_cast<int>(required - 1);
}

// Exercise the same fundamental W^X transition required by the Tiramisu PE
// loader: allocate writable memory, then make it executable/read-only.
// The probe never executes the page and never creates an RWX mapping.
extern "C" __declspec(dllexport) int __stdcall
XPlayRuntime_ProbeMemoryBackend(unsigned long* win32_error) noexcept
{
    if (win32_error) *win32_error = ERROR_SUCCESS;

    SYSTEM_INFO system_info{};
    GetSystemInfo(&system_info);
    const SIZE_T page_size = system_info.dwPageSize;
    if (page_size == 0) {
        if (win32_error) *win32_error = ERROR_INVALID_DATA;
        return 1;
    }

    void* page = VirtualAllocFromApp(
        nullptr, page_size, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    if (!page) {
        if (win32_error) *win32_error = GetLastError();
        return 2;
    }

    // Touch the page while it is writable, then transition directly to RX.
    *static_cast<volatile unsigned char*>(page) = 0x58;
    DWORD old_protection = 0;
    if (!VirtualProtectFromApp(page, page_size, PAGE_EXECUTE_READ,
                               &old_protection)) {
        const DWORD error = GetLastError();
        VirtualFree(page, 0, MEM_RELEASE);
        if (win32_error) *win32_error = error;
        return 3;
    }

    if (!VirtualFree(page, 0, MEM_RELEASE)) {
        if (win32_error) *win32_error = GetLastError();
        return 4;
    }

    return 0;
}
