using System;

namespace XPLAY_OS.Runtime.PE
{
    // Read-only PE preflight. This does not map sections, resolve imports,
    // apply relocations, or execute guest code; those remain Tiramisu duties.
    public sealed class PeImageInfo
    {
        public bool IsValid { get; internal set; }
        public string Error { get; internal set; }
        public string Architecture { get; internal set; }
        public bool Is64Bit { get; internal set; }
        public bool IsDll { get; internal set; }
        public uint EntryPointRva { get; internal set; }
        public ulong ImageBase { get; internal set; }
        public uint SizeOfImage { get; internal set; }
        public uint SizeOfHeaders { get; internal set; }
        public ushort SectionCount { get; internal set; }
    }

    public static class PeHeaderReader
    {
        private static ushort ReadUInt16(byte[] data, int offset)
        {
            return (ushort)(data[offset] | (data[offset + 1] << 8));
        }

        private static uint ReadUInt32(byte[] data, int offset)
        {
            return (uint)(data[offset]
                | (data[offset + 1] << 8)
                | (data[offset + 2] << 16)
                | (data[offset + 3] << 24));
        }

        private static ulong ReadUInt64(byte[] data, int offset)
        {
            return ReadUInt32(data, offset) |
                ((ulong)ReadUInt32(data, offset + 4) << 32);
        }

        private static bool HasRange(byte[] data, long offset, long length)
        {
            return offset >= 0 && length >= 0 &&
                offset <= data.Length && length <= data.Length - offset;
        }

        private static bool IsPowerOfTwo(uint value)
        {
            return value != 0 && (value & (value - 1)) == 0;
        }

        public static PeImageInfo Analyze(byte[] data)
        {
            PeImageInfo info = new PeImageInfo();
            info.Error = "Arquivo PE inválido.";

            if (data == null || data.Length < 64)
            {
                info.Error = "Arquivo menor que o cabeçalho DOS.";
                return info;
            }

            if (data[0] != 0x4D || data[1] != 0x5A)
            {
                info.Error = "Assinatura DOS MZ ausente.";
                return info;
            }

            uint peOffsetValue = ReadUInt32(data, 0x3C);
            if (peOffsetValue > int.MaxValue)
            {
                info.Error = "Offset do cabeçalho PE fora do limite.";
                return info;
            }

            int peOffset = (int)peOffsetValue;
            if (!HasRange(data, peOffset, 24) ||
                data[peOffset] != 0x50 || data[peOffset + 1] != 0x45 ||
                data[peOffset + 2] != 0 || data[peOffset + 3] != 0)
            {
                info.Error = "Assinatura PE\0\0 ausente ou truncada.";
                return info;
            }

            int coff = peOffset + 4;
            ushort machine = ReadUInt16(data, coff);
            ushort sections = ReadUInt16(data, coff + 2);
            ushort optionalSize = ReadUInt16(data, coff + 16);
            ushort characteristics = ReadUInt16(data, coff + 18);
            int optional = coff + 20;

            if (sections == 0 || sections > 96)
            {
                info.Error = "Quantidade de seções PE inválida.";
                return info;
            }

            if (!HasRange(data, optional, optionalSize) || optionalSize < 2)
            {
                info.Error = "Cabeçalho opcional PE truncado.";
                return info;
            }

            ushort magic = ReadUInt16(data, optional);
            bool is64 = magic == 0x20B;
            if (!is64 && magic != 0x10B)
            {
                info.Error = "Formato opcional PE32/PE32+ não suportado.";
                return info;
            }

            string architecture;
            if (machine == 0x014C) architecture = "x86";
            else if (machine == 0x8664) architecture = "x64";
            else if (machine == 0xAA64) architecture = "ARM64";
            else
            {
                info.Error = "Arquitetura PE desconhecida.";
                return info;
            }

            if ((machine == 0x8664 || machine == 0xAA64) && !is64 ||
                machine == 0x014C && is64)
            {
                info.Error = "Machine e formato PE32/PE32+ incompatíveis.";
                return info;
            }

            int minimumOptional = is64 ? 112 : 96;
            if (optionalSize < minimumOptional)
            {
                info.Error = "Cabeçalho opcional incompleto.";
                return info;
            }

            uint entryPoint = ReadUInt32(data, optional + 16);
            ulong imageBase = is64
                ? ReadUInt64(data, optional + 24)
                : ReadUInt32(data, optional + 28);
            uint sectionAlignment = ReadUInt32(data, optional + 32);
            uint fileAlignment = ReadUInt32(data, optional + 36);
            uint sizeOfImage = ReadUInt32(data, optional + 56);
            uint sizeOfHeaders = ReadUInt32(data, optional + 60);

            bool validAlignment = IsPowerOfTwo(sectionAlignment) &&
                IsPowerOfTwo(fileAlignment) &&
                sectionAlignment >= fileAlignment;

            // PE images using sub-page alignment must use the same value for
            // file and section alignment. Standard images use 512..65536 bytes.
            if (sectionAlignment < 4096)
                validAlignment = validAlignment && sectionAlignment == fileAlignment;
            else
                validAlignment = validAlignment &&
                    fileAlignment >= 512 && fileAlignment <= 65536;

            if (sizeOfImage == 0 || sizeOfHeaders == 0 ||
                sizeOfHeaders > data.Length || sizeOfHeaders > sizeOfImage ||
                !validAlignment || sizeOfHeaders % fileAlignment != 0)
            {
                info.Error = "Alinhamento ou tamanhos de imagem inválidos.";
                return info;
            }

            if (entryPoint != 0 && entryPoint >= sizeOfImage)
            {
                info.Error = "Entry point fora da imagem.";
                return info;
            }

            long sectionTable = (long)optional + optionalSize;
            long sectionTableSize = (long)sections * 40;
            if (!HasRange(data, sectionTable, sectionTableSize) ||
                sectionTable + sectionTableSize > sizeOfHeaders)
            {
                info.Error = "Tabela de seções truncada ou fora dos headers.";
                return info;
            }

            for (int i = 0; i < sections; i++)
            {
                int section = (int)sectionTable + i * 40;
                uint virtualSize = ReadUInt32(data, section + 8);
                uint virtualAddress = ReadUInt32(data, section + 12);
                uint rawSize = ReadUInt32(data, section + 16);
                uint rawPointer = ReadUInt32(data, section + 20);
                uint mappedSize = Math.Max(virtualSize, rawSize);

                if (rawSize != 0 &&
                    (rawPointer < sizeOfHeaders ||
                     rawPointer % fileAlignment != 0 ||
                     !HasRange(data, rawPointer, rawSize)))
                {
                    info.Error = "Dados brutos de uma seção são inválidos ou ultrapassam o arquivo.";
                    return info;
                }

                if (mappedSize != 0 &&
                    (virtualAddress % sectionAlignment != 0 ||
                     (ulong)virtualAddress + mappedSize > sizeOfImage ||
                     virtualAddress < sizeOfHeaders))
                {
                    info.Error = "Uma seção ultrapassa SizeOfImage ou invade os headers.";
                    return info;
                }
            }

            info.IsValid = true;
            info.Error = String.Empty;
            info.Architecture = architecture;
            info.Is64Bit = is64;
            info.IsDll = (characteristics & 0x2000) != 0;
            info.EntryPointRva = entryPoint;
            info.ImageBase = imageBase;
            info.SizeOfImage = sizeOfImage;
            info.SizeOfHeaders = sizeOfHeaders;
            info.SectionCount = sections;
            return info;
        }

        public static bool IsValidExecutable(byte[] data)
        {
            return Analyze(data).IsValid;
        }

        public static string GetArchitecture(byte[] data)
        {
            PeImageInfo info = Analyze(data);
            return info.IsValid ? info.Architecture : "Arquivo inválido";
        }
    }
}
