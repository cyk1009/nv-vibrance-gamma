using System.Buffers.Binary;

namespace VibranceStudio.Core.Gamma;

/// <summary>
/// A display gamma ramp: three channels of 256 16-bit entries, matching
/// <c>SetDeviceGammaRamp</c>. Immutable and cheap to compare/serialize.
/// </summary>
public sealed class GammaRamp
{
    public const int Channels = 3;
    public const int Entries = 256;
    public const int ValueCount = Channels * Entries;

    private readonly ushort[] _values;

    private GammaRamp(ushort[] values)
    {
        if (values.Length != ValueCount)
        {
            throw new ArgumentException($"Expected {ValueCount} entries, got {values.Length}.", nameof(values));
        }

        _values = values;
    }

    public static GammaRamp Identity()
    {
        var values = new ushort[ValueCount];
        for (int channel = 0; channel < Channels; channel++)
        {
            int offset = channel * Entries;
            for (int index = 0; index < Entries; index++)
            {
                values[offset + index] = (ushort)(index * 257);
            }
        }

        return new GammaRamp(values);
    }

    public static GammaRamp FromValues(ushort[] values) => new((ushort[])values.Clone());

    public ushort this[int channel, int index] => Get(channel, index);

    public ushort Get(int channel, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(channel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(channel, Channels);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Entries);
        return _values[channel * Entries + index];
    }

    public ushort[] ToArray() => (ushort[])_values.Clone();

    /// <summary>Resamples this 256-entry ramp into the 3x1024 float layout NVAPI expects.</summary>
    public float[] ToNvidia()
    {
        var values = new float[Channels * 1024];
        for (int channel = 0; channel < Channels; channel++)
        {
            int offset = channel * 1024;
            for (int index = 0; index < 1024; index++)
            {
                double position = index * (Entries - 1) / 1023.0;
                int low = (int)Math.Floor(position);
                int high = Math.Min(Entries - 1, low + 1);
                double fraction = position - low;
                double value = Get(channel, low) * (1.0 - fraction) + Get(channel, high) * fraction;
                values[offset + index] = (float)(value / ushort.MaxValue);
            }
        }

        return values;
    }

    public bool IsIdentity()
    {
        for (int channel = 0; channel < Channels; channel++)
        {
            int offset = channel * Entries;
            for (int index = 0; index < Entries; index++)
            {
                if (_values[offset + index] != index * 257)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Largest absolute difference between two ramps; useful for read-back verification.</summary>
    public int MaxDelta(GammaRamp other)
    {
        ArgumentNullException.ThrowIfNull(other);
        int max = 0;
        for (int i = 0; i < ValueCount; i++)
        {
            int delta = Math.Abs(_values[i] - other._values[i]);
            if (delta > max)
            {
                max = delta;
            }
        }

        return max;
    }

    public bool ContentEquals(GammaRamp other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return _values.AsSpan().SequenceEqual(other._values);
    }

    /// <summary>Little-endian base64 encoding used by the baseline cache.</summary>
    public string ToBase64()
    {
        var bytes = new byte[ValueCount * sizeof(ushort)];
        for (int i = 0; i < ValueCount; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * sizeof(ushort)), _values[i]);
        }

        return Convert.ToBase64String(bytes);
    }

    public static GammaRamp FromBase64(string base64)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(base64);
        byte[] bytes = Convert.FromBase64String(base64);
        if (bytes.Length != ValueCount * sizeof(ushort))
        {
            throw new FormatException($"Unexpected gamma ramp payload length {bytes.Length}.");
        }

        var values = new ushort[ValueCount];
        for (int i = 0; i < ValueCount; i++)
        {
            values[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * sizeof(ushort)));
        }

        return new GammaRamp(values);
    }

    public override string ToString() => $"GammaRamp({_values[128]:x4}/{_values[Entries + 128]:x4}/{_values[2 * Entries + 128]:x4})";
}
