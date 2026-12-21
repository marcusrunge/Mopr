using MarcusRunge.Base;
using MarcusRunge.Mopr.Workbench.Contracts.Application.Security.Services;
using MarcusRunge.Mopr.Workbench.Contracts.Enums;
using MarcusRunge.Mopr.Workbench.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Contracts.Models;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Geometry;
using MarcusRunge.Mopr.Workbench.Contracts.Models.Measurements;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Application.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Application.Implementations.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Core.Contracts.Imaging;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Contracts;
using MarcusRunge.Mopr.Workbench.Services.Persistence.Models.Imaging;
using Moq;

namespace MarcusRunge.Mopr.Workbench.Services.Application.Test.Imaging;

public sealed class ImagingSessionSelectiveSaveTests
{
    [Theory]
    [InlineData(MeasurementType.Length)]
    [InlineData(MeasurementType.Angle)]
    [InlineData(MeasurementType.Ellipse)]
    [InlineData(MeasurementType.Rectangle)]
    [InlineData(MeasurementType.Polygon)]
    [InlineData(MeasurementType.Freehand)]
    [InlineData(MeasurementType.Annotation)]
    public async Task SaveMeasurementAsync_Should_Preserve_Type_Identity_And_Isolate_Other_Changes(MeasurementType measurementType)
    {
        var context = new TestScenario();
        var selected = context.AddChange(measurementType);
        var unrelated = context.AddChange();
        CancellationToken token = TestContext.Current.CancellationToken;

        var result = await context.Service.SaveMeasurementAsync(selected.Identity.EntityId, token);

        Assert.Equal(1, result.SnapshotChangeCount);
        Assert.Equal(1, result.AcknowledgedChangeCount);
        ImagingMeasurementPersistenceChange persisted = Assert.Single(context.SavedRequest!.MeasurementChanges);
        Assert.Equal(selected.Identity.EntityId, persisted.EntityId);
        Assert.Equal(measurementType, persisted.MeasurementType);
        Assert.Equal(unrelated.Identity.EntityId, Assert.Single(context.Pending).Identity.EntityId);
    }

    [Fact]
    public async Task SaveMeasurementAsync_Should_Save_Only_Selected_Change()
    {
        var context = new TestScenario();
        var selected = context.AddChange();
        var unrelated = context.AddChange();
        CancellationToken token = TestContext.Current.CancellationToken;

        var result = await context.Service.SaveMeasurementAsync(selected.Identity.EntityId, token);

        Assert.Equal(1, result.SnapshotChangeCount);
        Assert.Equal(1, result.AcknowledgedChangeCount);
        Assert.Equal(selected.Identity.EntityId, Assert.Single(context.SavedRequest!.MeasurementChanges).EntityId);
        Assert.Equal(unrelated.Identity.EntityId, Assert.Single(context.Pending).Identity.EntityId);
    }

    [Fact]
    public async Task SaveMeasurementAsync_Should_Preserve_Changes_When_Persistence_Fails()
    {
        var context = new TestScenario();
        var selected = context.AddChange();
        context.SaveFailure = new InvalidOperationException("Simulated persistence failure");
        CancellationToken token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<InvalidOperationException>(() => context.Service.SaveMeasurementAsync(selected.Identity.EntityId, token));

        Assert.Single(context.Pending);
        context.Tracker.Verify(value => value.MarkSaved(It.IsAny<ImagingSessionChangeIdentity>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task SaveMeasurementAsync_Should_Not_Acknowledge_A_Newer_Version()
    {
        var context = new TestScenario();
        var selected = context.AddChange();
        context.OnPersist = () => context.ReplaceWithNewVersion(selected);
        CancellationToken token = TestContext.Current.CancellationToken;

        var result = await context.Service.SaveMeasurementAsync(selected.Identity.EntityId, token);

        Assert.Equal(1, result.SnapshotChangeCount);
        Assert.Equal(0, result.AcknowledgedChangeCount);
        Assert.Equal(selected.Version + 1, Assert.Single(context.Pending).Version);
    }

    [Fact]
    public async Task SaveMeasurementAsync_Should_Not_Change_Tracker_When_Cancelled()
    {
        var context = new TestScenario();
        var selected = context.AddChange();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Service.SaveMeasurementAsync(selected.Identity.EntityId, cancellation.Token));

        Assert.Single(context.Pending);
        context.Persistence.Verify(value => value.SaveAsync(It.IsAny<ImagingSessionPersistenceSaveRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveMeasurementAsync_Should_Not_Save_Unrelated_Changes_When_Target_Is_Absent()
    {
        var context = new TestScenario();
        context.AddChange();

        var result = await context.Service.SaveMeasurementAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.Equal(0, result.SnapshotChangeCount);
        Assert.Single(context.Pending);
        context.Persistence.Verify(value => value.SaveAsync(It.IsAny<ImagingSessionPersistenceSaveRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class TestScenario
    {
        internal const string StudyUid = "1.2.3";
        internal readonly List<IImagingSessionChange> Pending = [];
        internal Mock<IImagingSessionChangeTracker> Tracker { get; } = new();
        internal Mock<IImagingSessionPersistenceService> Persistence { get; } = new();
        internal IImagingSessionApplicationService Service { get; }
        internal ImagingSessionPersistenceSaveRequest? SavedRequest { get; private set; }
        internal Exception? SaveFailure { get; set; }
        internal Action? OnPersist { get; set; }

        internal TestScenario()
        {
            Tracker.SetupGet(value => value.UnsavedChanges).Returns(() => [.. Pending]);
            Tracker.Setup(value => value.MarkSaved(It.IsAny<ImagingSessionChangeIdentity>(), It.IsAny<long>())).Returns((ImagingSessionChangeIdentity identity, long version) =>
            {
                IImagingSessionChange? matching = Pending.SingleOrDefault(value => value.Identity == identity);
                if (matching is null || matching.Version != version) return false;
                Pending.Remove(matching);
                return true;
            });
            Persistence.Setup(value => value.SaveAsync(It.IsAny<ImagingSessionPersistenceSaveRequest>(), It.IsAny<CancellationToken>())).Returns((ImagingSessionPersistenceSaveRequest request, CancellationToken _) =>
            {
                SavedRequest = request;
                if (SaveFailure is not null) throw SaveFailure;
                OnPersist?.Invoke();
                return Task.FromResult(new ImagingSessionPersistenceSaveResult([.. request.MeasurementChanges.Select(change => change.EntityId)]));
            });
            var study = new Mock<IImagingStudyService>();
            study.SetupGet(value => value.CurrentStudy).Returns(new StudyInfo(StudyUid, "Study", "Test"));
            var imaging = new Mock<IImagingService>();
            imaging.SetupGet(value => value.ImagingSessionChangeTracker).Returns(Tracker.Object);
            imaging.SetupGet(value => value.ImagingStudyService).Returns(study.Object);
            var audit = new Mock<IAuditIdentityProvider>();
            audit.Setup(value => value.GetCurrentUserIdAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
            var persistence = new Mock<IPersistence>();
            persistence.SetupGet(value => value.ImagingSession).Returns(Persistence.Object);
            var applicationBase = new Mock<IApplicationBase>();
            applicationBase.SetupGet(value => value.ImagingService).Returns(imaging.Object);
            applicationBase.SetupGet(value => value.AuditIdentityProvider).Returns(audit.Object);
            applicationBase.SetupGet(value => value.Persistence).Returns(persistence.Object);
            Service = ImagingSessionApplicationService.Create(applicationBase.Object, CreationLifetime.Scoped) ?? throw new InvalidOperationException("The imaging session application service could not be created.");
        }

        internal ImagingSessionChange<ImagingMeasurementChangeData> AddChange(MeasurementType measurementType = MeasurementType.Annotation)
        {
            var identity = new ImagingSessionChangeIdentity("Measurement", Guid.NewGuid(), StudyUid, "1.2.3.4", "1.2.3.4.5");
            var data = new ImagingMeasurementChangeData(measurementType, CreateMeasurementData(measurementType));
            var change = new ImagingSessionChange<ImagingMeasurementChangeData>(identity, ImagingSessionChangeState.Created, null, data, 1);
            Pending.Add(change);
            return change;
        }

        private static MeasurementData CreateMeasurementData(MeasurementType type)
        {
            Point2D p1 = new() { X = 1, Y = 1 };
            Point2D p2 = new() { X = 5, Y = 1 };
            Point2D p3 = new() { X = 3, Y = 5 };
            return type switch
            {
                MeasurementType.Length => new LengthMeasurementData { StartPoint = p1, EndPoint = p2 },
                MeasurementType.Angle => new AngleMeasurementData { Vertex = p1, Point1 = p2, Point2 = p3 },
                MeasurementType.Ellipse => new EllipseMeasurementData { Center = p1, Width = 4, Height = 3 },
                MeasurementType.Rectangle => new RectangleMeasurementData { Center = p1, Width = 4, Height = 3 },
                MeasurementType.Polygon => new PolygonMeasurementData { Points = [p1, p2, p3] },
                MeasurementType.Freehand => new FreehandMeasurementData { Points = [p1, p2, p3] },
                MeasurementType.Annotation => new AnnotationMeasurementData { Location = p1, Text = "Review candidate" },
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported measurement type.")
            };
        }

        internal void ReplaceWithNewVersion(ImagingSessionChange<ImagingMeasurementChangeData> change)
        {
            Pending.Remove(change);
            Pending.Add(new ImagingSessionChange<ImagingMeasurementChangeData>(change.Identity, ImagingSessionChangeState.Created, null, change.CurrentValue, change.Version + 1));
        }
    }
}
