#include <windows.h>
#include <cstdint>
#include <cstddef>
#include <cwchar>
#include <limits>
#include "trt.h"

// UWP memory backend for the in-process Tiramisu PE loader.
// It is diagnostic-only: mapped guest images are never started.
namespace
{
    constexpr unsigned kTrtProtRead = 1u;
    constexpr unsigned kTrtProtWrite = 2u;
    constexpr unsigned kTrtProtExecute = 4u;

    SIZE_T page_size() noexcept
    {
        SYSTEM_INFO info{};
        GetSystemInfo(&info);
        return static_cast<SIZE_T>(info.dwPageSize);
    }

    bool round_to_pages(std::size_t bytes, SIZE_T* rounded) noexcept
    {
        if (!rounded || bytes == 0) return false;
        const SIZE_T page = page_size();
        if (page == 0) return false;

        const SIZE_T requested = static_cast<SIZE_T>(bytes);
        if (requested > (std::numeric_limits<SIZE_T>::max)() - (page - 1))
            return false;

        *rounded = ((requested + page - 1) / page) * page;
        return true;
    }

    void* trt_uwp_alloc(std::size_t bytes, std::uint64_t preferred_base) noexcept
    {
        SIZE_T rounded = 0;
        if (!round_to_pages(bytes, &rounded)) return nullptr;

        void* requested = preferred_base
            ? reinterpret_cast<void*>(static_cast<std::uintptr_t>(preferred_base))
            : nullptr;

        return VirtualAllocFromApp(
            requested, rounded, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    }

    int trt_uwp_protect(void* base, std::size_t bytes, unsigned prot) noexcept
    {
        if (!base || bytes == 0) return -1;

        const SIZE_T page = page_size();
        if (page == 0) return -1;
        const auto address = reinterpret_cast<std::uintptr_t>(base);
        if ((address % page) != 0 || (bytes % page) != 0) return -1;

        const bool read = (prot & kTrtProtRead) != 0;
        const bool write = (prot & kTrtProtWrite) != 0;
        const bool execute = (prot & kTrtProtExecute) != 0;
        if ((prot & ~(kTrtProtRead | kTrtProtWrite | kTrtProtExecute)) != 0)
            return -1;
        if (write && execute) return -1;

        DWORD protection = PAGE_NOACCESS;
        if (execute)
            protection = read ? PAGE_EXECUTE_READ : PAGE_EXECUTE;
        else if (write)
            protection = PAGE_READWRITE;
        else if (read)
            protection = PAGE_READONLY;

        DWORD old_protection = 0;
        return VirtualProtectFromApp(
            base, static_cast<SIZE_T>(bytes), protection, &old_protection) ? 0 : -1;
    }

    void trt_uwp_release(void* base, std::size_t /*bytes*/) noexcept
    {
        if (base && !VirtualFree(base, 0, MEM_RELEASE))
        {
            const DWORD error = GetLastError();
            char message[128]{};
            sprintf_s(message, "XPlayRuntime: VirtualFree failed (Win32=%lu)\\n",
                      static_cast<unsigned long>(error));
            OutputDebugStringA(message);
        }
    }

    int trt_uwp_register_unwind(void* image_base, const void* pdata, u32 count) noexcept
    {
        if (!image_base || !pdata || count == 0) return -1;
        return RtlAddFunctionTable(
            reinterpret_cast<PRUNTIME_FUNCTION>(const_cast<void*>(pdata)),
            static_cast<DWORD>(count),
            static_cast<DWORD64>(reinterpret_cast<std::uintptr_t>(image_base))) ? 0 : -1;
    }

    int trt_uwp_unregister_unwind(const void* pdata) noexcept
    {
        if (!pdata) return -1;
        return RtlDeleteFunctionTable(
            reinterpret_cast<PRUNTIME_FUNCTION>(const_cast<void*>(pdata))) ? 0 : -1;
    }

    void trt_uwp_log(const char* line) noexcept
    {
        if (!line) return;
        OutputDebugStringA("XPlayRuntime/Tiramisu: ");
        OutputDebugStringA(line);
        OutputDebugStringA("\\n");
    }

    // Resolve only package-graph modules. Never accept a caller-supplied path:
    // guest imports are DLL basenames, not filesystem paths.
    bool trt_uwp_module_name(const char* module, wchar_t* wide, int capacity) noexcept
    {
        if (!module || !wide || capacity < 2) return false;
        const size_t length = strnlen(module, 128);
        if (length == 0 || length >= 128) return false;
        for (size_t i = 0; i < length; ++i)
        {
            const unsigned char ch = static_cast<unsigned char>(module[i]);
            if (ch < 0x21 || ch > 0x7e || ch == '/' || ch == '\\' || ch == ':')
                return false;
        }
        return MultiByteToWideChar(CP_ACP, MB_ERR_INVALID_CHARS, module, -1,
                                   wide, capacity) > 0;
    }

    HMODULE trt_uwp_get_system_module(const char* module, bool allow_load) noexcept
    {
        wchar_t wide[128]{};
        if (!trt_uwp_module_name(module, wide,
                                 static_cast<int>(sizeof(wide) / sizeof(wide[0]))))
            return nullptr;

        // UWP can load modules only from the process package dependency graph.
        // LoadPackagedLibrary also returns an already-loaded packaged module.
        if (!allow_load) return nullptr;
        return LoadPackagedLibrary(wide, 0);
    }

    void* trt_uwp_system_export(const char* module, const char* symbol) noexcept
    {
        if (!symbol || !symbol[0]) return nullptr;
        HMODULE handle = trt_uwp_get_system_module(module, true);
        if (!handle) return nullptr;

        // Tiramisu encodes ordinal imports as "#<decimal>" for its
        // two-argument system-loader callback. GetProcAddress accepts an
        // ordinal in the low word of LPCSTR; validate before constructing it.
        if (symbol[0] == '#') {
            unsigned long ordinal = 0;
            for (const char* p = symbol + 1; *p; ++p) {
                if (*p < '0' || *p > '9') return nullptr;
                const unsigned long digit = static_cast<unsigned long>(*p - '0');
                if (ordinal > (0xfffful - digit) / 10ul) return nullptr;
                ordinal = ordinal * 10ul + digit;
            }
            if (ordinal == 0) return nullptr;
            const auto ordinal_name = reinterpret_cast<LPCSTR>(
                static_cast<ULONG_PTR>(ordinal));
            return reinterpret_cast<void*>(GetProcAddress(handle, ordinal_name));
        }
        return reinterpret_cast<void*>(GetProcAddress(handle, symbol));
    }

    bool trt_uwp_system_module(const char* module, bool allow_load) noexcept
    {
        return trt_uwp_get_system_module(module, allow_load) != nullptr;
    }

    const trt_backend g_trt_backend = {
        &trt_uwp_alloc,
        &trt_uwp_protect,
        &trt_uwp_release,
        &trt_uwp_log,
        &trt_uwp_register_unwind,
        &trt_uwp_unregister_unwind
    };
}

// Map/seal/unmap a caller-supplied PE image through Tiramisu.
// This diagnostic never invokes the guest entry point or TLS callbacks.
extern "C" __declspec(dllexport) int __stdcall XPlayRuntime_ProbePeLoader(
    const unsigned char* file, size_t file_size, unsigned long* loader_error) noexcept
{
    if (loader_error) *loader_error = 0;
    if (!file || file_size == 0) {
        if (loader_error) *loader_error = ERROR_INVALID_PARAMETER;
        return 1;
    }

    // Install the UWP-safe SYSTEM route before binding imports. The callback
    // rejects paths and searches only System32 or the declared package graph.
    trt_set_system_loader(&trt_uwp_system_export);
    trt_set_system_module_loader(&trt_uwp_system_module);

    // Register Tiramisu's default SYSTEM/BUILTIN/STUB module routes before binding imports.
    trt_modules_register_defaults();

    trt_resolver resolver{};
    trt_resolver_default(&resolver);
    if (!resolver.resolve) {
        if (loader_error) *loader_error = ERROR_PROC_NOT_FOUND;
        return 2;
    }
    trt_image* image = nullptr;
    const int map_result = trt_map_pe(
        &g_trt_backend, &resolver, reinterpret_cast<const u8*>(file), file_size, &image);
    if (map_result != 0 || !image) {
        if (loader_error) *loader_error = static_cast<unsigned long>(map_result);
        return 2;
    }

    const int seal_result = trt_seal_image(&g_trt_backend, image);
    if (seal_result != 0) {
        if (loader_error) *loader_error = static_cast<unsigned long>(seal_result);
        trt_unmap(&g_trt_backend, image);
        return 3;
    }

    trt_unmap(&g_trt_backend, image);
    return 0;
}

extern "C" __declspec(dllexport) int __stdcall XPlayRuntime_GetAbiVersion() noexcept
{
    return 1;
}

extern "C" __declspec(dllexport) int __stdcall XPlayRuntime_GetBuildInfo(
    wchar_t* buffer, int capacity) noexcept
{
    constexpr wchar_t info[] =
        L"XPLAY OS Native Runtime Bridge | ABI 1 | UWP memory backend | TRT PE map/seal/unmap linked; guest execution disabled";
    if (!buffer || capacity <= 0) return -1;
    const size_t required = (sizeof(info) / sizeof(info[0]));
    if (static_cast<size_t>(capacity) < required) return static_cast<int>(required);
    std::wmemcpy(buffer, info, required);
    return static_cast<int>(required - 1);
}

// Exercise the backend callbacks without executing any guest code.
extern "C" __declspec(dllexport) int __stdcall
XPlayRuntime_ProbeTiramisuBackend(unsigned long* win32_error) noexcept
{
    if (win32_error) *win32_error = ERROR_SUCCESS;

    const SIZE_T page = page_size();
    if (page == 0) {
        if (win32_error) *win32_error = ERROR_INVALID_DATA;
        return 1;
    }

    if (!g_trt_backend.alloc || !g_trt_backend.protect || !g_trt_backend.release ||
        !g_trt_backend.register_unwind || !g_trt_backend.unregister_unwind) {
        if (win32_error) *win32_error = ERROR_INVALID_FUNCTION;
        return 5;
    }

    void* memory = g_trt_backend.alloc(static_cast<std::size_t>(page), 0);
    if (!memory) {
        if (win32_error) *win32_error = GetLastError();
        return 2;
    }

    *static_cast<volatile unsigned char*>(memory) = 0x58;

    if (g_trt_backend.protect(memory, static_cast<std::size_t>(page),
                        kTrtProtRead | kTrtProtExecute) != 0) {
        const DWORD error = GetLastError();
        g_trt_backend.release(memory, static_cast<std::size_t>(page));
        if (win32_error) *win32_error = error;
        return 3;
    }

    if (g_trt_backend.protect(memory, static_cast<std::size_t>(page),
                        kTrtProtRead | kTrtProtWrite | kTrtProtExecute) == 0) {
        g_trt_backend.release(memory, static_cast<std::size_t>(page));
        if (win32_error) *win32_error = ERROR_INVALID_ACCESS;
        return 4;
    }

    g_trt_backend.log("TRT backend callbacks passed RW -> RX; RWX rejected");
    trt_uwp_release(memory, static_cast<std::size_t>(page));
    return 0;
}

extern "C" __declspec(dllexport) int __stdcall
XPlayRuntime_ProbeMemoryBackend(unsigned long* win32_error) noexcept
{
    return XPlayRuntime_ProbeTiramisuBackend(win32_error);
}
