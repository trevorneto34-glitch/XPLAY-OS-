// Narrow callbacks required by the map-only UWP loader diagnostic DLL.
// These are deliberately not a replacement for the full Tiramisu host bridges.
#include <windows.h>
#include <stdio.h>
#include "trt.h"

extern "C" void trt_bridge_post_quit(int code) {
  char line[128];
  sprintf_s(line, sizeof(line),
            "XPLAY OS diagnostic runtime: guest exit request (%d) is not dispatched.\n",
            code);
  OutputDebugStringA(line);
}

extern "C" void trt_ntdll_reset_ldr_trace(void) {
  // The diagnostic DLL does not initialize the guest ntdll loader trace.
  // Keep reset safe until the full ntdll bridge and host lifecycle are integrated.
}

extern "C" void TRT_GUEST_ABI trt_SetLastError(unsigned long error) {
  static thread_local unsigned long last_error = 0;
  last_error = error;
}

extern "C" void* TRT_GUEST_ABI trt_LocalAlloc(unsigned long flags, unsigned long long bytes) {
  if (bytes == 0) bytes = 1;
  if (bytes > static_cast<unsigned long long>(static_cast<SIZE_T>(-1))) return nullptr;
  const DWORD heap_flags = (flags & 0x40u) ? HEAP_ZERO_MEMORY : 0;
  return HeapAlloc(GetProcessHeap(), heap_flags, static_cast<SIZE_T>(bytes));
}

extern "C" void* TRT_GUEST_ABI trt_LocalFree(void* memory) {
  if (!memory) return nullptr;
  return HeapFree(GetProcessHeap(), 0, memory) ? nullptr : memory;
}

extern "C" void trt_crt_forget_all(void) {
  // The map-only diagnostic DLL never initializes the guest CRT bridge.
}

extern "C" void trt_va_forget_all(void) {
  // The map-only diagnostic DLL never creates guest kernel32 VA records.
}
