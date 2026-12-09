namespace Markwardt.AutoSystem.Tests;

/// <summary>A minimal PNG reader for checking screenshots.</summary>
public sealed class PngImage
{
    /// <summary>Loads a PNG file of 8-bit RGB or RGBA data.</summary>
    /// <param name="path">The file.</param>
    public static PngImage Load(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        int width = 0;
        int height = 0;
        int colorType = 2;
        using MemoryStream compressed = new();
        int position = 8;
        while (position < data.Length)
        {
            int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position));
            string type = Encoding.ASCII.GetString(data, position + 4, 4);
            if (type == "IHDR")
            {
                width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position + 8));
                height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(position + 12));
                colorType = data[position + 17];
            }
            else if (type == "IDAT")
            {
                compressed.Write(data, position + 8, length);
            }

            position += 12 + length;
        }

        compressed.Position = 0;
        using ZLibStream zlib = new(compressed, CompressionMode.Decompress);
        using MemoryStream raw = new();
        zlib.CopyTo(raw);
        byte[] bytes = raw.ToArray();
        int bpp = colorType == 6 ? 4 : 3;
        byte[][] rows = new byte[height][];
        byte[] previous = new byte[width * bpp];
        int offset = 0;
        for (int y = 0; y < height; y++)
        {
            byte filter = bytes[offset++];
            byte[] line = new byte[width * bpp];
            Array.Copy(bytes, offset, line, 0, line.Length);
            offset += line.Length;
            for (int x = 0; x < line.Length; x++)
            {
                int a = x >= bpp ? line[x - bpp] : 0;
                int b = previous[x];
                int c = x >= bpp ? previous[x - bpp] : 0;
                line[x] = (byte)(line[x] + filter switch
                {
                    1 => a,
                    2 => b,
                    3 => (a + b) >> 1,
                    4 => Paeth(a, b, c),
                    _ => 0,
                });
            }

            rows[y] = line;
            previous = line;
        }

        return new PngImage(width, height, bpp, rows);
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a);
        int pb = Math.Abs(p - b);
        int pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private PngImage(int width, int height, int bytesPerPixel, byte[][] rows)
    {
        Width = width;
        Height = height;
        this.bytesPerPixel = bytesPerPixel;
        this.rows = rows;
    }

    private readonly byte[][] rows;
    private readonly int bytesPerPixel;

    /// <summary>Gets the width.</summary>
    public int Width { get; }

    /// <summary>Gets the height.</summary>
    public int Height { get; }

    /// <summary>Reads the colour of a pixel as RRGGBB.</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public string Pixel(int x, int y)
    {
        byte[] row = rows[y];
        int i = x * bytesPerPixel;
        return $"{row[i]:X2}{row[i + 1]:X2}{row[i + 2]:X2}";
    }

    /// <summary>Counts the pixels of an area that are not the given colour.</summary>
    /// <param name="colour">The colour as RRGGBB.</param>
    public int CountOtherThan(string colour)
    {
        int count = 0;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (Pixel(x, y) != colour)
                {
                    count++;
                }
            }
        }

        return count;
    }
}
