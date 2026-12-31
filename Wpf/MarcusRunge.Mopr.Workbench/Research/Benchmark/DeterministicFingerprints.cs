using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

public static class DeterministicFingerprints
{
    public static string ForVolume(ScalarVolume volume)
    {
        ArgumentNullException.ThrowIfNull(volume);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendInt32(hash, volume.Width);
        AppendInt32(hash, volume.Height);
        AppendInt32(hash, volume.Depth);
        Span<byte> bytes = stackalloc byte[8192];
        var voxels = volume.Voxels;
        int offset = 0;
        for (int i = 0; i < voxels.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes[offset..], voxels[i]);
            offset += sizeof(short);
            if (offset == bytes.Length)
            {
                hash.AppendData(bytes);
                offset = 0;
            }
        }
        if (offset != 0) hash.AppendData(bytes[..offset]);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    public static string ForImage(MprImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendInt32(hash, image.Width);
        AppendInt32(hash, image.Height);
        Span<byte> bytes = stackalloc byte[8192];
        var pixels = image.Pixels.Span;
        int offset = 0;
        foreach (double pixel in pixels)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes[offset..], BitConverter.DoubleToInt64Bits(pixel));
            offset += sizeof(double);
            if (offset == bytes.Length)
            {
                hash.AppendData(bytes);
                offset = 0;
            }
        }
        if (offset != 0) hash.AppendData(bytes[..offset]);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    public static string ForMesh(TriangleMesh mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendInt32(hash, mesh.VertexCount);
        AppendInt32(hash, mesh.TriangleCount);
        Span<byte> bytes = stackalloc byte[8192];
        int offset = 0;
        foreach (var position in mesh.Positions.Span)
        {
            AppendDouble(hash, bytes, ref offset, position.X);
            AppendDouble(hash, bytes, ref offset, position.Y);
            AppendDouble(hash, bytes, ref offset, position.Z);
        }
        foreach (var normal in mesh.Normals.Span)
        {
            AppendDouble(hash, bytes, ref offset, normal.X);
            AppendDouble(hash, bytes, ref offset, normal.Y);
            AppendDouble(hash, bytes, ref offset, normal.Z);
        }
        foreach (int index in mesh.TriangleIndices.Span)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes[offset..], index);
            offset += sizeof(int);
            FlushIfFull(hash, bytes, ref offset);
        }
        if (offset != 0) hash.AppendData(bytes[..offset]);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static void AppendDouble(IncrementalHash hash, Span<byte> bytes, ref int offset, double value)
    {
        BinaryPrimitives.WriteInt64LittleEndian(bytes[offset..], BitConverter.DoubleToInt64Bits(value));
        offset += sizeof(double);
        FlushIfFull(hash, bytes, ref offset);
    }

    private static void FlushIfFull(IncrementalHash hash, Span<byte> bytes, ref int offset)
    {
        if (offset != bytes.Length) return;
        hash.AppendData(bytes);
        offset = 0;
    }

    private static void AppendInt32(IncrementalHash hash, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        hash.AppendData(bytes);
    }
}

internal sealed class OutputDeterminismTracker
{
    private string? expectedFingerprint;

    public BenchmarkOutput Validate(BenchmarkOutput output, string fingerprint, IReadOnlyList<double> selectedSamples)
    {
        bool consistent = expectedFingerprint is null || string.Equals(expectedFingerprint, fingerprint, StringComparison.Ordinal);
        expectedFingerprint ??= fingerprint;
        return output with
        {
            FingerprintAlgorithm = "sha256-little-endian-v1",
            ContentFingerprint = fingerprint,
            SelectedSamples = selectedSamples,
            ValidationPassed = consistent,
            ValidationMessage = consistent ? null : "Output fingerprint differs from the first measured iteration."
        };
    }
}
