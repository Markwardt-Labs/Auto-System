// Draws the Auto System logo (a white "A" on a blue rounded square) as a 256x256 PNG with a transparent background.
// The compositor's boot splash and the Plymouth theme both use this file.
// Run from the repository root: dotnet run Scripts/Logo.cs
using System.IO.Compression;

int size = 256;
int samples = 4;
string[] targets =
[
    Path.Combine("Image", "rootfs", "usr", "share", "auto-system", "logo.png"),
    Path.Combine("Image", "rootfs", "usr", "share", "plymouth", "themes", "auto-system", "logo.png"),
];

(double X, double Y)[][] strokes =
[
    [(128, 56), (74, 202)],
    [(128, 56), (182, 202)],
    [(98, 150), (158, 150)],
];

double Distance(double px, double py, (double X, double Y) a, (double X, double Y) b)
{
    double dx = b.X - a.X, dy = b.Y - a.Y;
    double t = Math.Clamp(((px - a.X) * dx + (py - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
    double cx = a.X + t * dx, cy = a.Y + t * dy;
    return Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
}

bool InsideBadge(double x, double y)
{
    double margin = 12, radius = 58;
    double qx = Math.Abs(x - size / 2.0) - (size / 2.0 - margin - radius);
    double qy = Math.Abs(y - size / 2.0) - (size / 2.0 - margin - radius);
    double outside = Math.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0));
    return outside + Math.Min(Math.Max(qx, qy), 0) <= radius;
}

bool InsideGlyph(double x, double y)
    => strokes.Any(s => Distance(x, y, s[0], s[1]) <= 13);

byte[] raw = new byte[size * (size * 4 + 1)];
for (int y = 0; y < size; y++)
{
    raw[y * (size * 4 + 1)] = 0;
    for (int x = 0; x < size; x++)
    {
        double badge = 0, glyph = 0;
        for (int sy = 0; sy < samples; sy++)
        {
            for (int sx = 0; sx < samples; sx++)
            {
                double px = x + (sx + 0.5) / samples, py = y + (sy + 0.5) / samples;
                if (InsideBadge(px, py))
                {
                    badge++;
                    if (InsideGlyph(px, py))
                    {
                        glyph++;
                    }
                }
            }
        }

        double total = samples * samples;
        double alpha = badge / total, white = badge == 0 ? 0 : glyph / badge;
        int o = y * (size * 4 + 1) + 1 + x * 4;
        raw[o] = (byte)(0x00 + (255 - 0x00) * white);
        raw[o + 1] = (byte)(0x7A + (255 - 0x7A) * white);
        raw[o + 2] = (byte)(0xCC + (255 - 0xCC) * white);
        raw[o + 3] = (byte)Math.Round(alpha * 255);
    }
}

uint[] table = Enumerable.Range(0, 256).Select(n =>
{
    uint c = (uint)n;
    for (int k = 0; k < 8; k++)
    {
        c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
    }

    return c;
}).ToArray();

uint Crc(byte[] data)
{
    uint c = 0xFFFFFFFF;
    foreach (byte b in data)
    {
        c = table[(c ^ b) & 0xFF] ^ (c >> 8);
    }

    return c ^ 0xFFFFFFFF;
}

void Chunk(Stream output, string type, byte[] data)
{
    byte[] body = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
    byte[] length = BitConverter.GetBytes((uint)data.Length);
    Array.Reverse(length);
    byte[] crc = BitConverter.GetBytes(Crc(body));
    Array.Reverse(crc);
    output.Write(length);
    output.Write(body);
    output.Write(crc);
}

using MemoryStream png = new();
png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
byte[] header = new byte[13];
header[3] = (byte)(size >> 0 & 0xFF);
header[2] = (byte)(size >> 8 & 0xFF);
header[7] = (byte)(size >> 0 & 0xFF);
header[6] = (byte)(size >> 8 & 0xFF);
header[8] = 8;
header[9] = 6;
Chunk(png, "IHDR", header);
using (MemoryStream compressed = new())
{
    using (ZLibStream z = new(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
    {
        z.Write(raw);
    }

    Chunk(png, "IDAT", compressed.ToArray());
}

Chunk(png, "IEND", []);
foreach (string target in targets)
{
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    File.WriteAllBytes(target, png.ToArray());
    Console.WriteLine(target);
}
