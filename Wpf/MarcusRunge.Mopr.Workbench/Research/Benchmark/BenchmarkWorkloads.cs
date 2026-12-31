using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Benchmark;

internal static class BenchmarkWorkloads
{
    public static ValueTask<BenchmarkSession> SetupAsync(BenchmarkScenario scenario, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var geometry = new VolumeGeometry(scenario.Origin, scenario.Spacing,
            new VolumeOrientation(scenario.OrientationX, scenario.OrientationY, scenario.OrientationZ));
        return scenario.Workload switch
        {
            BenchmarkWorkloadKind.DicomReconstruction => ValueTask.FromResult(SetupDicom(scenario, geometry, cancellationToken)),
            BenchmarkWorkloadKind.MprReconstruction => ValueTask.FromResult(SetupMpr(scenario, geometry, cancellationToken)),
            BenchmarkWorkloadKind.Mc33Extraction => ValueTask.FromResult(SetupMc33(scenario, geometry, cancellationToken)),
            _ => throw new ArgumentException($"Workload {scenario.Workload} is not available in the headless CPU runner.", nameof(scenario))
        };
    }

    private static BenchmarkSession SetupDicom(BenchmarkScenario scenario, VolumeGeometry geometry, CancellationToken cancellationToken)
    {
        var stack = new ValidatedDicomStack(geometry, scenario.Width, scenario.Height, Enumerable.Range(0, scenario.Depth).ToArray());
        var frames = new ReadOnlyMemory<short>[scenario.Depth];
        int samplesPerFrame = checked(scenario.Width * scenario.Height);
        for (int z = 0; z < frames.Length; z++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var samples = new short[samplesPerFrame];
            for (int i = 0; i < samples.Length; i++) samples[i] = (short)((i + 17 * z) % 2048 - 1024);
            frames[z] = samples;
        }
        var determinism = new OutputDeterminismTracker();
        ScalarVolume? measuredVolume = null;
        return new(token =>
        {
            measuredVolume = null;
            measuredVolume = DicomVolumeReconstructor.Reconstruct(stack, (index, _) => frames[index], scenario.MaximumVoxelBytes, token);
            return ValueTask.FromResult<BenchmarkOutput?>(new(measuredVolume.Width, measuredVolume.Height, VoxelCount: measuredVolume.Length));
        }, validateOutputAsync: (output, token) =>
        {
            token.ThrowIfCancellationRequested();
            var result = measuredVolume ?? throw new InvalidOperationException("Reconstruction result was not retained for verification.");
            if (result.Width != scenario.Width || result.Height != scenario.Height || result.Depth != scenario.Depth || result.Length != scenario.VoxelCount)
                throw new InvalidDataException("Reconstructed volume dimensions or voxel count differ from the scenario.");
            var locations = new (int X, int Y, int Z)[]
            {
                (0, 0, 0), (scenario.Width / 2, scenario.Height / 2, scenario.Depth / 2),
                (scenario.Width - 1, scenario.Height - 1, scenario.Depth - 1)
            };
            var samples = locations.Select(point => (double)result[point.X, point.Y, point.Z]).ToArray();
            for (int i = 0; i < locations.Length; i++)
            {
                var point = locations[i];
                short expected = (short)((point.Y * scenario.Width + point.X + 17 * point.Z) % 2048 - 1024);
                if (samples[i] != expected) throw new InvalidDataException("Reconstructed voxel sample differs from deterministic input data.");
            }
            var validated = determinism.Validate(output!, DeterministicFingerprints.ForVolume(result), samples);
            measuredVolume = null;
            return ValueTask.FromResult<BenchmarkOutput?>(validated);
        }, cleanupAsync: () =>
        {
            measuredVolume = null;
            return ValueTask.CompletedTask;
        });
    }

    private static BenchmarkSession SetupMpr(BenchmarkScenario scenario, VolumeGeometry geometry, CancellationToken cancellationToken)
    {
        var volume = new ScalarVolume(scenario.Width, scenario.Height, scenario.Depth, geometry);
        var centre = geometry.ToPatient(new((scenario.Width - 1) / 2d, (scenario.Height - 1) / 2d, (scenario.Depth - 1) / 2d));
        double radius = Math.Min(scenario.Width * scenario.Spacing.X, Math.Min(scenario.Height * scenario.Spacing.Y, scenario.Depth * scenario.Spacing.Z)) / 4;
        SyntheticVolumes.Sphere(volume, centre, radius, 100, -100);
        MprPlane plane = scenario.Plane switch
        {
            "axial" => MprStandardPlanes.Axial(centre, scenario.PlanePixelSpacingX!.Value, scenario.PlanePixelSpacingY!.Value, scenario.OutputWidth, scenario.OutputHeight),
            "coronal" => MprStandardPlanes.Coronal(centre, scenario.PlanePixelSpacingX!.Value, scenario.PlanePixelSpacingY!.Value, scenario.OutputWidth, scenario.OutputHeight),
            "sagittal" => MprStandardPlanes.Sagittal(centre, scenario.PlanePixelSpacingX!.Value, scenario.PlanePixelSpacingY!.Value, scenario.OutputWidth, scenario.OutputHeight),
            _ => throw new ArgumentException($"Unsupported MPR plane '{scenario.Plane}'.", nameof(scenario))
        };
        bool nearest = string.Equals(scenario.Interpolation, "nearest", StringComparison.Ordinal);
        var determinism = new OutputDeterminismTracker();
        MprImage? measuredImage = null;
        return new(token =>
        {
            measuredImage = null;
            measuredImage = nearest
                ? MprReconstructor.Nearest(volume, plane, cancellationToken: token)
                : MprReconstructor.Trilinear(volume, plane, cancellationToken: token);
            return ValueTask.FromResult<BenchmarkOutput?>(new(measuredImage.Width, measuredImage.Height, PixelCount: (long)measuredImage.Width * measuredImage.Height));
        }, validateOutputAsync: (output, token) =>
        {
            token.ThrowIfCancellationRequested();
            var image = measuredImage ?? throw new InvalidOperationException("MPR result was not retained for verification.");
            if (image.Width != scenario.OutputWidth || image.Height != scenario.OutputHeight || image.Pixels.Length != (long)scenario.OutputWidth * scenario.OutputHeight)
                throw new InvalidDataException("MPR output dimensions or pixel count differ from the scenario.");
            var pixels = image.Pixels.Span;
            for (int i = 0; i < pixels.Length; i++)
                if (!double.IsFinite(pixels[i])) throw new InvalidDataException("MPR output contains a non-finite pixel.");
            int centreX = image.Width / 2;
            int centreY = image.Height / 2;
            var samples = new[] { image[0, 0], image[centreX, centreY], image[image.Width - 1, image.Height - 1] };
            if (samples[1] < 50)
                throw new InvalidDataException("MPR central sample does not intersect the synthetic source object.");
            var validated = determinism.Validate(output!, DeterministicFingerprints.ForImage(image), samples);
            measuredImage = null;
            return ValueTask.FromResult<BenchmarkOutput?>(validated);
        }, cleanupAsync: () =>
        {
            measuredImage = null;
            return ValueTask.CompletedTask;
        });
    }

    private static BenchmarkSession SetupMc33(BenchmarkScenario scenario, VolumeGeometry geometry, CancellationToken cancellationToken)
    {
        var volume = new ScalarVolume(scenario.Width, scenario.Height, scenario.Depth, geometry);
        var centre = geometry.ToPatient(new((scenario.Width - 1) / 2d, (scenario.Height - 1) / 2d, (scenario.Depth - 1) / 2d));
        double radius = Math.Min(scenario.Width * scenario.Spacing.X, Math.Min(scenario.Height * scenario.Spacing.Y, scenario.Depth * scenario.Spacing.Z)) / 4;
        var shape = scenario.Dataset.Split('/')[1].Split('-')[1];
        switch (shape)
        {
            case "sphere": SyntheticVolumes.Sphere(volume, centre, radius, 100, -100); break;
            case "cube": SyntheticVolumes.Cube(volume, centre, radius * 2, 100, -100); break;
            case "cylinder": SyntheticVolumes.Cylinder(volume, centre, radius, radius * 2, new(0, 0, 1), 100, -100); break;
            case "complex": FillComplexField(volume, cancellationToken); break;
            default: throw new InvalidOperationException($"Unknown synthetic MC33 shape '{shape}'.");
        }
        var determinism = new OutputDeterminismTracker();
        TriangleMesh? measuredMesh = null;
        var budget = new MeshResourceBudget(scenario.MaximumVertices, scenario.MaximumTriangles);
        return new(token =>
        {
            measuredMesh = null;
            measuredMesh = MarchingCubesExtractor.Extract(volume, scenario.IsoValue!.Value, budget, token);
            long meshBytes = checked((long)measuredMesh.VertexCount * 6 * sizeof(double) + (long)measuredMesh.TriangleCount * 3 * sizeof(int));
            return ValueTask.FromResult<BenchmarkOutput?>(new(null, null, measuredMesh.VertexCount, measuredMesh.TriangleCount, meshBytes));
        }, validateOutputAsync: (output, token) =>
        {
            token.ThrowIfCancellationRequested();
            var mesh = measuredMesh ?? throw new InvalidOperationException("MC33 result was not retained for verification.");
            if (mesh.VertexCount == 0 || mesh.TriangleCount == 0)
                throw new InvalidDataException("MC33 extraction produced no surface geometry for the selected isovalue.");
            var positions = mesh.Positions.Span;
            var normals = mesh.Normals.Span;
            var indices = mesh.TriangleIndices.Span;
            if (positions.Length != mesh.VertexCount || normals.Length != mesh.VertexCount || indices.Length != mesh.TriangleCount * 3)
                throw new InvalidDataException("MC33 mesh buffers do not match their reported counts.");
            for (int i = 0; i < positions.Length; i++)
                if (!positions[i].IsFinite || !normals[i].IsFinite) throw new InvalidDataException("MC33 output contains non-finite vertex data.");
            for (int i = 0; i < indices.Length; i++)
                if ((uint)indices[i] >= (uint)mesh.VertexCount) throw new InvalidDataException("MC33 output contains an out-of-range triangle index.");
            double[] samples = [positions[0].X, positions[0].Y, positions[0].Z, normals[0].X, normals[0].Y, normals[0].Z];
            var validated = determinism.Validate(output!, DeterministicFingerprints.ForMesh(mesh), samples);
            measuredMesh = null;
            return ValueTask.FromResult<BenchmarkOutput?>(validated);
        }, cleanupAsync: () =>
        {
            measuredMesh = null;
            return ValueTask.CompletedTask;
        });
    }

    private static void FillComplexField(ScalarVolume volume, CancellationToken cancellationToken)
    {
        for (int z = 0; z < volume.Depth; z++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int y = 0; y < volume.Height; y++)
            for (int x = 0; x < volume.Width; x++)
            {
                double value = 35 * Math.Sin(x * 0.17) + 30 * Math.Cos(y * 0.13) + 25 * Math.Sin(z * 0.11) + 10 * Math.Sin((x + y + z) * 0.07);
                volume[x, y, z] = (short)Math.Round(value, MidpointRounding.ToEven);
            }
        }
    }
}
