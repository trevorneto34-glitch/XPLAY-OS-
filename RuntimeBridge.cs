using System;
using System.Runtime.InteropServices;
using System.Text;

namespace XPLAY_OS
{
    internal static class RuntimeBridge
    {
        private const uint ErrorInvalidParameter = 87;

        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_GetAbiVersion",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        private static extern int GetAbiVersionNative();

        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_GetBuildInfo",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall,
            CharSet = CharSet.Unicode)]
        private static extern int GetBuildInfoNative(StringBuilder buffer, int capacity);

        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_ProbeTiramisuBackend",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        private static extern int ProbeTiramisuBackendNative(out uint win32Error);

        [DllImport("XPlayRuntime.dll", EntryPoint = "XPlayRuntime_ProbePeLoader",
            ExactSpelling = true, CallingConvention = CallingConvention.StdCall)]
        private static extern int ProbePeLoaderNative(
            IntPtr file, UIntPtr fileSize, out uint loaderError);

        internal static string GetDiagnostic()
        {
            int abi = GetAbiVersionNative();
            var info = new StringBuilder(256);
            int result = GetBuildInfoNative(info, info.Capacity);
            if (result < 0)
                throw new InvalidOperationException("Native runtime bridge returned an invalid diagnostic result.");

            uint win32Error;
            int backendProbe = ProbeTiramisuBackendNative(out win32Error);
            string backendStatus = backendProbe == 0
                ? "UWP Tiramisu memory callbacks passed (RW -> RX; RWX rejected; no guest execution)."
                : "UWP memory backend probe failed at stage " + backendProbe
                    + " (Win32=" + win32Error + ").";

            // Call the loader export with deliberately empty input. This verifies
            // the managed/native ABI and its argument guard without mapping a PE.
            uint loaderError;
            int loaderProbe = ProbePeLoaderNative(
                IntPtr.Zero, UIntPtr.Zero, out loaderError);
            string loaderStatus = loaderProbe == 1 && loaderError == ErrorInvalidParameter
                ? "TRT PE loader export reachable; empty input rejected safely (no PE mapped)."
                : "TRT PE loader ABI probe unexpected result " + loaderProbe
                    + " (error=" + loaderError + ").";

            return "Native bridge loaded. ABI=" + abi + "; " + info.ToString()
                + "; " + backendStatus + "; " + loaderStatus;
        }
    }
}
