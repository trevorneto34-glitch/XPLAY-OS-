using System;

namespace XPLAY_OS.Runtime.PE
{
    public static class PeHeaderReader
    {
        public static bool IsValidExecutable(byte[] data)
        {
            if (data == null || data.Length < 64)
                return false;

            // Verifica assinatura MZ
            if (data[0] != 0x4D || data[1] != 0x5A)
                return false;

            // Localiza o cabeçalho PE
            int peOffset =
                data[0x3C] |
                (data[0x3D] << 8) |
                (data[0x3E] << 16) |
                (data[0x3F] << 24);

            if (peOffset < 0 || peOffset > data.Length - 4)
                return false;

            // Verifica assinatura PE
            return data[peOffset] == 0x50 &&
                   data[peOffset + 1] == 0x45 &&
                   data[peOffset + 2] == 0x00 &&
                   data[peOffset + 3] == 0x00;
        }

        public static string GetArchitecture(byte[] data)
        {
            if (!IsValidExecutable(data))
                return "Arquivo inválido";

            int peOffset =
                data[0x3C] |
                (data[0x3D] << 8) |
                (data[0x3E] << 16) |
                (data[0x3F] << 24);

            int machine =
                data[peOffset + 4] |
                (data[peOffset + 5] << 8);

            switch (machine)
            {
                case 0x014C:
                    return "x86";

                case 0x8664:
                    return "x64";

                case 0xAA64:
                    return "ARM64";

                default:
                    return "Arquitetura desconhecida";
            }
        }
    }
}
