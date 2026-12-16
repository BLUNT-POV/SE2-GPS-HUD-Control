using System.Buffers.Binary;
using System.IO.Compression;

namespace SE2GPSControl;

/// <summary>Turns the game's green antenna icon purple. The HUD draws an icon as it is and tints only the text, so a
/// differently coloured icon has to be another picture. It is made from the game's own file when a world loads;
/// nothing of the game's is changed or shipped with the plugin.</summary>
internal static class PurpleIcon
{
    /// <summary>The icon file (a DDS with plain 8-bit RGBA, whatever its extension) as a purple PNG.</summary>
    public static byte[] Recolor(ReadOnlySpan<byte> dds, int wantedHeight = 120)
    {
        if (dds.Length < 148 || !dds[..4].SequenceEqual("DDS "u8) || !dds.Slice(84, 4).SequenceEqual("DX10"u8))
            throw new InvalidDataException("not a DX10 DDS");
        int format = BinaryPrimitives.ReadInt32LittleEndian(dds[128..]);
        if (format is not (28 or 29))   // R8G8B8A8, linear or sRGB
            throw new InvalidDataException($"pixel format {format}");
        int height = BinaryPrimitives.ReadInt32LittleEndian(dds[12..]), width = BinaryPrimitives.ReadInt32LittleEndian(dds[16..]);
        int levels = Math.Max(1, BinaryPrimitives.ReadInt32LittleEndian(dds[28..])), start = 148;
        // The smaller copies inside the file are already smoothed: take the last one that is still big enough.
        for (; levels > 1 && height / 2 >= wantedHeight; levels--)
        {
            start += width * height * 4;
            width /= 2;
            height /= 2;
        }
        var rows = new byte[(width * 4 + 1) * height];   // PNG: one filter byte (0) before each row
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var from = dds.Slice(start + (y * width + x) * 4, 4);
                var to = rows.AsSpan(y * (width * 4 + 1) + 1 + x * 4, 4);
                // How green it is, above the grey it contains: that part becomes purple, white and grey stay.
                int grey = Math.Min(from[0], from[2]), green = Math.Max(0, from[1] - grey);
                to[0] = (byte)Math.Min(255, grey + green * 1.15);
                to[1] = (byte)Math.Min(255, grey + green * 0.15);
                to[2] = (byte)Math.Min(255, grey + green * 1.6);
                to[3] = from[3];
            }
        return Png(width, height, rows);
    }

    private static byte[] Png(int width, int height, byte[] rows)
    {
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;   // bits
        header[9] = 6;   // RGBA
        Chunk("IHDR"u8, header);
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            zip.Write(rows);
        Chunk("IDAT"u8, packed.ToArray());
        Chunk("IEND"u8, []);
        return png.ToArray();

        void Chunk(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            byte[] body = [.. type, .. data];
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            png.Write(number);
            png.Write(body);
            uint crc = 0xFFFFFFFF;
            foreach (byte b in body)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                    crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
            }
            BinaryPrimitives.WriteUInt32BigEndian(number, ~crc);
            png.Write(number);
        }
    }
}
