namespace Markwardt.AutoSystem.Voice;

/// <summary>Reads what a recorder wrote: 16 bit mono samples, bare or in a WAV or AU file.</summary>
internal interface IRecording
{
    /// <summary>Turns recorded bytes into samples from -1 to 1.</summary>
    /// <param name="data">What the recorder wrote.</param>
    /// <returns>The samples, empty when nothing was recorded.</returns>
    float[] Samples(ReadOnlySpan<byte> data);
}

/// <inheritdoc />
internal sealed class Recording : IRecording
{
    /// <inheritdoc />
    public float[] Samples(ReadOnlySpan<byte> data)
    {
        bool bigEndian = false;
        if (data.StartsWith(".snd"u8) && data.Length >= 24)
        {
            // AU stores its samples big endian and says where they start.
            bigEndian = true;
            data = data[(int)Math.Min(System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data[4..]), (uint)data.Length)..];
        }
        else if (data.StartsWith("RIFF"u8))
        {
            int start = data.IndexOf("data"u8);
            data = start < 0 || start + 8 > data.Length ? [] : data[(start + 8)..];
        }

        float[] samples = new float[data.Length / 2];
        for (int index = 0; index < samples.Length; index++)
        {
            ReadOnlySpan<byte> pair = data.Slice(index * 2, 2);
            short value = bigEndian ? System.Buffers.Binary.BinaryPrimitives.ReadInt16BigEndian(pair) : System.Buffers.Binary.BinaryPrimitives.ReadInt16LittleEndian(pair);
            samples[index] = value / 32768f;
        }

        return samples;
    }
}
