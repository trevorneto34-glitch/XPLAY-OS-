// Narrow UWP host shims for loader diagnostics.
// This intentionally does not compile the desktop-oriented kernel32 bridge.
// These functions satisfy loader-side references only; guest execution is not enabled.
#include <windows.h>
#include <algorithm>
#include "trt.h"

extern "C" u32 TRT_STDCALL trt_GetCurrentThreadId(void)
{
    return static_cast<u32>(::GetCurrentThreadId());
}

extern "C" void trt_failed_gpa_record(const char* entry)
{
    if (!entry || !*entry) return;
    ::OutputDebugStringA("XPLAY OS/Tiramisu unresolved import: ");
    ::OutputDebugStringA(entry);
    ::OutputDebugStringA("\r\n");
}

extern "C" void TRT_STDCALL trt_RaiseException(u32 code, u32 flags, u32 count, u64* args)
{
    ULONG_PTR parameters[EXCEPTION_MAXIMUM_PARAMETERS]{};
    const ULONG_PTR bounded = static_cast<ULONG_PTR>(
        (std::min)(count, static_cast<u32>(EXCEPTION_MAXIMUM_PARAMETERS)));
    for (ULONG_PTR i = 0; i < bounded; ++i)
        parameters[i] = args ? static_cast<ULONG_PTR>(args[i]) : 0;

    ::RaiseException(code, flags, static_cast<DWORD>(bounded), parameters);
}
