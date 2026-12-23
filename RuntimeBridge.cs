using System;
using System.Runtime.InteropServices;
using System.Text;

namespace XPLAY_OS
{
    internal static class RuntimeBridge
    {
        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_GetAbiVersion",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        private static extern int GetAbiVersionNative();

        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_GetBuildInfo",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall,
            CharSet = CharSet.Unicode)]
        private static extern int GetBuildInfoNative(StringBuilder buffer, int capacity);

        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_ProbeMemoryBackend",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        private static extern int ProbeMemoryBackendNative(out uint win32Error);

        internal static string GetDiagnostic()
        {
            int abi = GetAbiVersionNative();
            var info = new StringBuilder(256);
            int result = GetBuildInfoNative(info, info.Capacity);
            if (result < 0)
                throw new InvalidOperationException("Native runtime bridge returned an invalid diagnostic result.");

            uint win32Error;
            int memoryProbe = ProbeMemoryBackendNative(out win32Error);
            string memoryStatus = memoryProbe == 0
                ? "UWP memory backend W^X probe passed (RW -> RX; no execution)."
                : "UWP memory backend W^X probe failed at stage " + memoryProbe
                    + " (Win32=" + win32Error + ").";

            return "Native bridge loaded. ABI=" + abi + "; " + info.ToString()
                + "; " + memoryStatus;
        }
    }
}
