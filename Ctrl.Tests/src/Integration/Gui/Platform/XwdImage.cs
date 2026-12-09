namespace Markwardt.ControlScript.Tests;

internal sealed class XwdImage
{
    public static XwdImage Capture(uint windowId)
    {
        string path = Path.Combine(Path.GetTempPath(), $"ctrl-xwd-{Environment.ProcessId}-{windowId}.xwd");
        try
        {
            System.Diagnostics.ProcessStartInfo start = new("xwd") { RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add("-id");
            start.ArgumentList.Add(windowId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            start.ArgumentList.Add("-silent");
            start.ArgumentList.Add("-out");
            start.ArgumentList.Add(path);
            using System.Diagnostics.Process process = System.Diagnostics.Process.Start(start)!;
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"xwd failed: {error}");
            }

            return new XwdImage(File.ReadAllBytes(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private XwdImage(byte[] data)
    {
        this.data = data;
        uint headerSize = Field(0);
        Width = (int)Field(4);
        Height = (int)Field(5);
        bigEndian = Field(7) == 1;
        bitsPerPixel = (int)Field(11);
        bytesPerLine = (int)Field(12);
        redMask = Field(14);
        greenMask = Field(15);
        blueMask = Field(16);
        uint colors = Field(19);
        pixelOffset = (int)(headerSize + (colors * 12));
    }

    private readonly byte[] data;

    private readonly int pixelOffset;

    private readonly int bytesPerLine;

    private readonly int bitsPerPixel;

    private readonly bool bigEndian;

    private readonly uint redMask;

    private readonly uint greenMask;

    private readonly uint blueMask;

    public int Width { get; }

    public int Height { get; }

    public SKColor GetPixel(int x, int y)
    {
        int offset = pixelOffset + (y * bytesPerLine) + (x * bitsPerPixel / 8);
        uint pixel = 0;
        for (int index = 0; index < bitsPerPixel / 8; index++)
        {
            uint value = data[offset + index];
            pixel |= bigEndian ? value << (8 * (bitsPerPixel / 8 - 1 - index)) : value << (8 * index);
        }

        return new SKColor(Extract(pixel, redMask), Extract(pixel, greenMask), Extract(pixel, blueMask));
    }

    private byte Extract(uint pixel, uint mask)
    {
        int shift = System.Numerics.BitOperations.TrailingZeroCount(mask);
        return (byte)((pixel & mask) >> shift);
    }

    private uint Field(int index)
        => System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(index * 4, 4));
}
