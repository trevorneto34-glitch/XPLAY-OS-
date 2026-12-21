
using System;
using System.IO;

namespace CloudPlayX.Runtime
{
    public enum PeArchitecture
    {
        Unknown,
        X86,
        X64,
        Arm,
        Arm64
    }

    public sealed class PeHeaderInfo
    {
        public PeArchitecture Architecture { get; set; }
        public ushort Machine { get; set; }
        public ushort OptionalHeaderMagic { get; set; }
        public ushort Subsystem { get; set; }
        public ushort Characteristics { get; set; }
        public bool IsDll { get; set; }
        public bool Is64Bit { get; set; }
    }

    public static class PeHeaderReader
    {
        public static PeHeaderInfo Read(Stream stream)
        {
            if (stream == null)
                throw new ArgumentNullException("stream");

            if (!stream.CanRead || !stream.CanSeek)
                throw new ArgumentException(
                    "Stream must be readable and seekable.");

            using (var reader = new BinaryReader(
                stream, System.Text.Encoding.UTF8, true))
            {
                if (stream.Length < 64)
                    throw new InvalidDataException("Invalid DOS header.");

                stream.Position = 0;

                if (reader.ReadUInt16() != 0x5A4D)
                    throw new InvalidDataException("Missing MZ signature.");

                stream.Position = 0x3C;
                int peOffset = reader.ReadInt32();

                if (peOffset < 64 || peOffset > stream.Length - 26)
                    throw new InvalidDataException("Invalid PE offset.");

                stream.Position = peOffset;

                if (reader.ReadUInt32() != 0x00004550)
                    throw new InvalidDataException("Missing PE signature.");

                ushort machine = reader.ReadUInt16();

                reader.ReadUInt16();
                reader.ReadUInt32();
                reader.ReadUInt32();
                reader.ReadUInt32();

                ushort optionalSize = reader.ReadUInt16();
                ushort characteristics = reader.ReadUInt16();

                long optionalStart = stream.Position;

                if (optionalSize < 70 ||
                    optionalStart + optionalSize > stream.Length)
                    throw new InvalidDataException("Invalid optional header.");

                ushort magic = reader.ReadUInt16();

                if (magic != 0x010B && magic != 0x020B)
                    throw new InvalidDataException("Unknown PE format.");

                stream.Position = optionalStart + 68;
                ushort subsystem = reader.ReadUInt16();

                PeArchitecture architecture;

                switch (machine)
                {
                    case 0x014C:
                        architecture = PeArchitecture.X86;
                        break;
                    case 0x8664:
                        architecture = PeArchitecture.X64;
                        break;
                    case 0x01C0:
                    case 0x01C4:
                        architecture = PeArchitecture.Arm;
                        break;
                    case 0xAA64:
                        architecture = PeArchitecture.Arm64;
                        break;
                    default:
                        architecture = PeArchitecture.Unknown;
                        break;
                }

                return new PeHeaderInfo
                {
                    Architecture = architecture,
                    Machine = machine,
                    OptionalHeaderMagic = magic,
                    Subsystem = subsystem,
                    Characteristics = characteristics,
                    IsDll = (characteristics & 0x2000) != 0,
                    Is64Bit = magic == 0x020B
                };
            }
        }
    }
}
