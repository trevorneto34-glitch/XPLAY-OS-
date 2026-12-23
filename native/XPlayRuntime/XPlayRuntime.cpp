#define WIN32_LEAN_AND_MEAN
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
