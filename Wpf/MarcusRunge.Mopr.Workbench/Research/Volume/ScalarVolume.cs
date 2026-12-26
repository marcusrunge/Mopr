namespace MarcusRunge.Mopr.Workbench.Research.Volume;

/// <summary>Dense signed 16-bit volume with X fastest, then Y, then Z: (k * Height + j) * Width + i.</summary>
public sealed class ScalarVolume
{
    private readonly short[] data;
    public int Width { get; }
    public int Height { get; }
    public int Depth { get; }
    public VolumeGeometry Geometry { get; }
    public int Length => data.Length;
    public ScalarVolume(int width, int height, int depth, VolumeGeometry geometry)
    {
        if (width <= 0 || height <= 0 || depth <= 0) throw new ArgumentOutOfRangeException(nameof(width), "All volume dimensions must be positive.");
        Geometry = geometry ?? throw new ArgumentNullException(nameof(geometry));
        // Fail before allocation when the managed array cannot be indexed by Int32.
        long plane = (long)width * height;
        if (plane > Array.MaxLength || depth > Array.MaxLength / plane) throw new ArgumentOutOfRangeException(nameof(depth), "Voxel count exceeds the supported array length.");
        long count = plane * depth;
        if (count > Array.MaxLength) throw new ArgumentOutOfRangeException(nameof(depth), "Voxel count exceeds the supported array length.");
        Width = width; Height = height; Depth = depth; data = new short[(int)count];
    }
    public int IndexOf(int i, int j, int k)
    {
        if ((uint)i >= (uint)Width || (uint)j >= (uint)Height || (uint)k >= (uint)Depth) throw new ArgumentOutOfRangeException(nameof(i), "Voxel index is outside the volume.");
        return (k * Height + j) * Width + i;
    }
    public short this[int i, int j, int k] { get => data[IndexOf(i, j, k)]; set => data[IndexOf(i, j, k)] = value; }
    public ReadOnlySpan<short> Voxels => data;
    public Vector3D PatientPosition(int i, int j, int k) { IndexOf(i, j, k); return Geometry.ToPatient(new(i, j, k)); }
}
