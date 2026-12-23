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

        private static void WriteUInt16(byte[] image, int offset, ushort value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, image, offset, bytes.Length);
        }

        private static void WriteUInt32(byte[] image, int offset, uint value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, image, offset, bytes.Length);
        }

        private static void WriteUInt64(byte[] image, int offset, ulong value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, image, offset, bytes.Length);
        }

        // Minimal PE32+ fixture with one builtin import. It has no entry point
        // or TLS callbacks; the import is bound but never called.
        private static byte[] BuildMinimalPe64Fixture()
        {
            const int ntOffset = 0x80;
            const int optionalOffset = ntOffset + 24;
            const int sectionOffset = optionalOffset + 0xF0;
            byte[] image = new byte[0x800];

            WriteUInt16(image, 0x00, 0x5A4D);
            WriteUInt32(image, 0x3C, ntOffset);
            WriteUInt32(image, ntOffset, 0x00004550);

            WriteUInt16(image, ntOffset + 4, 0x8664);
            WriteUInt16(image, ntOffset + 6, 1);
            WriteUInt16(image, ntOffset + 20, 0xF0);
            WriteUInt16(image, ntOffset + 22, 0x0022);

            WriteUInt16(image, optionalOffset, 0x020B);
            WriteUInt32(image, optionalOffset + 16, 0);
            WriteUInt64(image, optionalOffset + 24, 0x140000000UL);
            WriteUInt32(image, optionalOffset + 32, 0x1000);
            WriteUInt32(image, optionalOffset + 36, 0x200);
            WriteUInt32(image, optionalOffset + 56, 0x2000);
            WriteUInt32(image, optionalOffset + 60, 0x200);
            WriteUInt16(image, optionalOffset + 68, 3);
            WriteUInt16(image, optionalOffset + 70, 0x0040);
            WriteUInt32(image, optionalOffset + 108, 16);
            // Import directory: one mscoree.dll descriptor plus null terminator.
            WriteUInt32(image, optionalOffset + 120, 0x1100);
            WriteUInt32(image, optionalOffset + 124, 60);

            byte[] sectionName = Encoding.ASCII.GetBytes(".rdata");
            Buffer.BlockCopy(sectionName, 0, image, sectionOffset, sectionName.Length);
            WriteUInt32(image, sectionOffset + 8, 0x1000);
            WriteUInt32(image, sectionOffset + 12, 0x1000);
            WriteUInt32(image, sectionOffset + 16, 0x600);
            WriteUInt32(image, sectionOffset + 20, 0x200);
            WriteUInt32(image, sectionOffset + 36, 0x40000040);

            // Two IMAGE_IMPORT_DESCRIPTOR entries at RVA 0x1100 (file offset 0x300).
            WriteUInt32(image, 0x300, 0x1140); // OriginalFirstThunk
            WriteUInt32(image, 0x30C, 0x1180); // Name
            WriteUInt32(image, 0x310, 0x1160); // FirstThunk

            // Second descriptor exercises a fail-visible STUB DLL route.
            WriteUInt32(image, 0x314, 0x11A0); // OriginalFirstThunk
            WriteUInt32(image, 0x320, 0x11E0); // Name
            WriteUInt32(image, 0x324, 0x11C0); // FirstThunk

            // INT and IAT each contain one name thunk and a null terminator.
            WriteUInt64(image, 0x340, 0x1190);
            WriteUInt64(image, 0x360, 0x1190);
            byte[] moduleName = Encoding.ASCII.GetBytes("mscoree.dll");
            Buffer.BlockCopy(moduleName, 0, image, 0x380, moduleName.Length);
            WriteUInt16(image, 0x390, 0); // Hint
            byte[] importName = Encoding.ASCII.GetBytes("_CorExeMain");
            Buffer.BlockCopy(importName, 0, image, 0x392, importName.Length);

            WriteUInt64(image, 0x3A0, 0x11F0);
            WriteUInt64(image, 0x3C0, 0x11F0);
            byte[] stubModuleName = Encoding.ASCII.GetBytes("uiautomationcore.dll");
            Buffer.BlockCopy(stubModuleName, 0, image, 0x3E0, stubModuleName.Length);
            WriteUInt16(image, 0x3F0, 0); // Hint
            byte[] stubImportName = Encoding.ASCII.GetBytes("UiaReturnRawElementProvider");
            Buffer.BlockCopy(stubImportName, 0, image, 0x3F2, stubImportName.Length);

            return image;
        }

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
                ? "TRT PE loader export reachable; empty input rejected safely."
                : "TRT PE loader ABI probe unexpected result " + loaderProbe
                    + " (error=" + loaderError + ").";

            byte[] fixture = BuildMinimalPe64Fixture();
            IntPtr fixtureMemory = Marshal.AllocHGlobal(fixture.Length);
            int fixtureProbe;
            uint fixtureError;
            try
            {
                Marshal.Copy(fixture, 0, fixtureMemory, fixture.Length);
                fixtureProbe = ProbePeLoaderNative(
                    fixtureMemory, new UIntPtr((uint)fixture.Length), out fixtureError);
            }
            finally
            {
                Marshal.FreeHGlobal(fixtureMemory);
            }

            string fixtureStatus = fixtureProbe == 0
                ? "Synthetic PE64 fixture mapped with mscoree builtin + UIAutomation STUB imports bound, sealed and unmapped (guest code not executed)."
                : "Synthetic PE64 multi-DLL import fixture failed at loader stage " + fixtureProbe
                    + " (loader error=" + fixtureError + ").";

            return "Native bridge loaded. ABI=" + abi + "; " + info.ToString()
                + "; " + backendStatus + "; " + loaderStatus + "; " + fixtureStatus;
        }
    }
}
