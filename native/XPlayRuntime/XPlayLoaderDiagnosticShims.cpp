// Narrow callbacks required by the map-only UWP loader diagnostic DLL.
// These are deliberately not a replacement for the full Tiramisu host bridges.
#include <windows.h>
#include <stdio.h>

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
