using System.Numerics;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Properties;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Services;
using Xunit;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.Test;

public sealed class ReferenceModelFactoryTests
{
    [Theory]
    [InlineData(ReferenceModelFactory.Sphere)]
    [InlineData(ReferenceModelFactory.Cube)]
    [InlineData(ReferenceModelFactory.Cylinder)]
    [InlineData(ReferenceModelFactory.Asymmetric)]
    public async Task ExistingSyntheticGeneratorsProduceRenderableMeshes(string key)
    {
        var result = await new ReferenceModelFactory().CreateAsync(key, TestContext.Current.CancellationToken);
        var converted = new TriangleMeshAdapter().Convert(result.Mesh, TestContext.Current.CancellationToken);
        Assert.Equal(key, result.Key);
        Assert.True(result.Mesh.VertexCount > 0);
        Assert.True(result.Mesh.TriangleCount > 0);
        Assert.True(converted.HasBounds);
        Assert.Equal(result.Mesh.VertexCount, converted.VertexCount);
        Assert.Equal(result.Mesh.TriangleCount, converted.TriangleCount);
        Assert.True(converted.BoundsSize.X > 0);
        Assert.True(converted.BoundsSize.Y > 0);
        Assert.True(converted.BoundsSize.Z > 0);
    }

    [Fact]
    public async Task AsymmetricReferencePreservesTranslatedRotatedAnisotropicPatientSpace()
    {
        var result = await new ReferenceModelFactory().CreateAsync(ReferenceModelFactory.Asymmetric, TestContext.Current.CancellationToken);
        var converted = new TriangleMeshAdapter().Convert(result.Mesh, TestContext.Current.CancellationToken);

        Assert.NotEqual(default, converted.RenderingOrigin);
        Assert.NotEqual(converted.BoundsSize.X, converted.BoundsSize.Y);
        Assert.NotEqual(converted.BoundsSize.Y, converted.BoundsSize.Z);
        Assert.True(converted.MaximumPositionErrorMillimetres < 0.001);

        var sourcePositions = result.Mesh.Positions.Span;
        var renderPositions = converted.Positions.Span;
        for (int i = 0; i < sourcePositions.Length; i++)
        {
            var expected = LpsRasTransform.TransformPoint(sourcePositions[i]);
            var actual = new MarcusRunge.Mopr.Workbench.Research.Volume.Vector3D(
                renderPositions[i].X + converted.RenderingOrigin.X,
                renderPositions[i].Y + converted.RenderingOrigin.Y,
                renderPositions[i].Z + converted.RenderingOrigin.Z);
            Assert.True((actual - expected).Length <= 0.001);
        }
    }

    [Theory]
    [InlineData(ReferenceModelFactory.Sphere)]
    [InlineData(ReferenceModelFactory.Cube)]
    [InlineData(ReferenceModelFactory.Cylinder)]
    [InlineData(ReferenceModelFactory.Asymmetric)]
    public async Task ExtractedWindingAndNormalsFaceTheHighValuedInterior(string key)
    {
        var result = await new ReferenceModelFactory().CreateAsync(key, TestContext.Current.CancellationToken);
        var converted = new TriangleMeshAdapter().Convert(result.Mesh, TestContext.Current.CancellationToken);
        var positions = converted.Positions.Span;
        var normals = converted.Normals.Span;
        var indices = converted.TriangleIndices.Span;

        for (int i = 0; i < indices.Length; i += 3)
        {
            var faceNormal = Vector3.Cross(positions[indices[i + 1]] - positions[indices[i]], positions[indices[i + 2]] - positions[indices[i]]);
            var averagedNormal = normals[indices[i]] + normals[indices[i + 1]] + normals[indices[i + 2]];
            Assert.True(Vector3.Dot(faceNormal, averagedNormal) > 0, $"Triangle {i / 3} winding disagrees with its vertex normals.");
        }

        for (int i = 0; i < positions.Length; i++)
            Assert.True(Vector3.Dot(normals[i], positions[i]) < 0, $"{key} vertex {i} normal does not face toward its known center.");
    }

    [Fact]
    public async Task CancellationIsPropagatedAndGermanResourcesAreAvailable()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new ReferenceModelFactory().CreateAsync(ReferenceModelFactory.Sphere, cancellation.Token));

        var previousCulture = Resources.Culture;
        try
        {
            Resources.Culture = new System.Globalization.CultureInfo("de");
            Assert.Equal("Kugel", Resources.Sphere);
            Assert.Equal("Ansicht zurücksetzen", Resources.ResetView);
            Assert.Equal("Kamerasteuerung", Resources.CameraControls);
            Assert.Contains("Mittlere Taste", Resources.CameraNavigationHelp);
            Assert.Contains("vorherige Modell", Resources.LoadFailureMessage);
        }
        finally
        {
            Resources.Culture = previousCulture;
        }
    }
}
