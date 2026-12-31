using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Point3D = System.Windows.Media.Media3D.Point3D;
using HelixToolkit.SharpDX;
using HelixToolkit.Wpf.SharpDX;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Geometry;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Properties;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Rendering;
using MarcusRunge.Mopr.Workbench.Research.Visualization.Services;
using MarcusRunge.Mopr.Workbench.Research.Volume;

namespace MarcusRunge.Mopr.Workbench.Research.Visualization.ViewModels;

public sealed record ModelChoice(string Key, string DisplayName);

public sealed class VisualizationViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly Func<string, CancellationToken, Task<ReferenceMesh>> createReferenceAsync;
    private readonly TriangleMeshAdapter meshAdapter = new();
    private readonly SemaphoreSlim renderingPreparationGate = new(1, 1);
    private CancellationTokenSource? activeLoad;
    private long loadVersion;
    private bool shutdownStarted;
    private bool disposed;
    private ModelChoice? selectedModel;
    private MeshGeometry3D? displayGeometry;
    private bool isLoading;
    private bool isWireframeEnabled;
    private double viewportAspectRatio = 1.5;
    private string displayedModelName = Resources.NoModelLoaded;
    private string statusText = Resources.Ready;
    private string errorMessage = string.Empty;
    private string technicalErrorDetails = string.Empty;
    private string vertexCountText = string.Format(CultureInfo.CurrentCulture, Resources.VertexCountFormat, 0);
    private string triangleCountText = string.Format(CultureInfo.CurrentCulture, Resources.TriangleCountFormat, 0);
    private string boundsText = string.Format(CultureInfo.CurrentCulture, Resources.BoundsFormat, 0d, 0d, 0d);
    private CameraBounds currentBounds;
    private CameraDistanceLimits cameraDistanceLimits = new(0.01, 10_000);

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<ModelChoice> ModelChoices { get; } =
    [
        new(ReferenceModelFactory.Sphere, Resources.Sphere),
        new(ReferenceModelFactory.Cube, Resources.Cube),
        new(ReferenceModelFactory.Cylinder, Resources.Cylinder),
        new(ReferenceModelFactory.Asymmetric, Resources.AsymmetricCylinder)
    ];

    public DefaultEffectsManager EffectsManager { get; } = new();
    public PerspectiveCamera Camera { get; } = new()
    {
        Position = new(0, -80, 28),
        LookDirection = new(0, 80, -28),
        UpDirection = new(0, 0, 1),
        NearPlaneDistance = 0.01,
        FarPlaneDistance = 10_000,
        FieldOfView = 45
    };

    public ICommand LoadCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand FitToModelCommand { get; }
    public ICommand ResetViewCommand { get; }
    public ICommand FitShortcutCommand { get; }
    public ICommand ResetShortcutCommand { get; }
    public ICommand AnteriorViewCommand { get; }
    public ICommand PosteriorViewCommand { get; }
    public ICommand LeftViewCommand { get; }
    public ICommand RightViewCommand { get; }
    public ICommand SuperiorViewCommand { get; }
    public ICommand InferiorViewCommand { get; }

    public Point3D CameraTarget => ToPoint3D(GetLocalModelCenter());
    public double ZoomDistanceLimitNear => cameraDistanceLimits.Minimum;
    public double ZoomDistanceLimitFar => cameraDistanceLimits.Maximum;

    public VisualizationViewModel() : this(null) { }

    public VisualizationViewModel(Func<string, CancellationToken, Task<ReferenceMesh>>? createReferenceAsync)
    {
        this.createReferenceAsync = createReferenceAsync ?? new ReferenceModelFactory().CreateAsync;
        SelectedModel = ModelChoices[0];
        LoadCommand = new AsyncCommand(LoadAsync, () => !shutdownStarted && SelectedModel is not null, ReportCommandError);
        CancelCommand = new RelayCommand(CancelLoad, () => !shutdownStarted && activeLoad is not null);
        FitToModelCommand = new RelayCommand(FitToModel, CanNavigate);
        ResetViewCommand = new RelayCommand(ResetView, CanNavigate);
        FitShortcutCommand = new RelayCommand(FitToModel, () => CanNavigate() && !IsTextInputFocused());
        ResetShortcutCommand = new RelayCommand(ResetView, () => CanNavigate() && !IsTextInputFocused());
        AnteriorViewCommand = new RelayCommand(() => SetStandardView(new(0, 1, 0), CameraNavigationCalculator.WorldUp), CanNavigate);
        PosteriorViewCommand = new RelayCommand(() => SetStandardView(new(0, -1, 0), CameraNavigationCalculator.WorldUp), CanNavigate);
        LeftViewCommand = new RelayCommand(() => SetStandardView(new(-1, 0, 0), CameraNavigationCalculator.WorldUp), CanNavigate);
        RightViewCommand = new RelayCommand(() => SetStandardView(new(1, 0, 0), CameraNavigationCalculator.WorldUp), CanNavigate);
        SuperiorViewCommand = new RelayCommand(() => SetStandardView(new(0, 0, 1), new(0, 1, 0)), CanNavigate);
        InferiorViewCommand = new RelayCommand(() => SetStandardView(new(0, 0, -1), new(0, 1, 0)), CanNavigate);
    }

    public ModelChoice? SelectedModel
    {
        get => selectedModel;
        set
        {
            if (shutdownStarted || ReferenceEquals(selectedModel, value)) return;
            if (activeLoad is not null)
            {
                activeLoad.Cancel();
                activeLoad = null;
                Interlocked.Increment(ref loadVersion);
                IsLoading = false;
                StatusText = Resources.Cancelled;
                (CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();
            }
            selectedModel = value;
            OnPropertyChanged();
            (LoadCommand as AsyncCommand)?.NotifyCanExecuteChanged();
        }
    }

    public MeshGeometry3D? DisplayGeometry { get => displayGeometry; private set => SetProperty(ref displayGeometry, value); }
    public bool IsLoading { get => isLoading; private set => SetProperty(ref isLoading, value); }
    public bool IsWireframeEnabled { get => isWireframeEnabled; set => SetProperty(ref isWireframeEnabled, value); }
    public double ViewportAspectRatio
    {
        get => viewportAspectRatio;
        set
        {
            if (!double.IsFinite(value) || value <= 0) return;
            if (Math.Abs(viewportAspectRatio - value) < 1e-6) return;
            viewportAspectRatio = value;
            OnPropertyChanged();
        }
    }
    public string DisplayedModelName { get => displayedModelName; private set => SetProperty(ref displayedModelName, value); }
    public string StatusText { get => statusText; private set => SetProperty(ref statusText, value); }
    public string ErrorMessage { get => errorMessage; private set => SetProperty(ref errorMessage, value); }
    public string TechnicalErrorDetails { get => technicalErrorDetails; private set => SetProperty(ref technicalErrorDetails, value); }
    public string VertexCountText { get => vertexCountText; private set => SetProperty(ref vertexCountText, value); }
    public string TriangleCountText { get => triangleCountText; private set => SetProperty(ref triangleCountText, value); }
    public string BoundsText { get => boundsText; private set => SetProperty(ref boundsText, value); }

    public async Task LoadAsync()
    {
        if (shutdownStarted || SelectedModel is null) return;
        var requestedModel = SelectedModel;
        activeLoad?.Cancel();
        var cancellation = new CancellationTokenSource();
        activeLoad = cancellation;
        long requestVersion = Interlocked.Increment(ref loadVersion);
        IsLoading = true;
        ErrorMessage = string.Empty;
        TechnicalErrorDetails = string.Empty;
        StatusText = Resources.Loading;
        (CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();

        try
        {
            var reference = await createReferenceAsync(requestedModel.Key, cancellation.Token);
            await renderingPreparationGate.WaitAsync(cancellation.Token);
            RenderingMeshData prepared;
            MeshGeometry3D geometry;
            try
            {
                prepared = await Task.Run(() => meshAdapter.Convert(reference.Mesh, cancellation.Token), cancellation.Token);
                geometry = await Task.Run(() => HelixMeshAdapter.CreateGeometry(prepared, cancellation.Token), cancellation.Token);
            }
            finally
            {
                renderingPreparationGate.Release();
            }
            cancellation.Token.ThrowIfCancellationRequested();
            if (shutdownStarted || requestVersion != Volatile.Read(ref loadVersion)) return;

            var nextBounds = new CameraBounds(prepared.HasBounds, prepared.BoundsMinimum, prepared.BoundsMaximum, prepared.RenderingOrigin);
            var nextDistanceLimits = nextBounds.HasBounds
                ? CameraNavigationCalculator.GetDistanceLimits(CameraNavigationCalculator.GetModelRadius(nextBounds.Minimum, nextBounds.Maximum))
                : new CameraDistanceLimits(0.01, 10_000);
            CameraFit? nextFit = null;
            if (nextBounds.HasBounds)
            {
                var orientation = GetCurrentOrientation();
                nextFit = CameraFitCalculator.Fit(nextBounds.Minimum, nextBounds.Maximum, nextBounds.Origin,
                    ViewportAspectRatio, Camera.FieldOfView, orientation.LookDirection, orientation.UpDirection);
                if (nextFit is { } fit) ValidateCameraFit(fit, nextBounds, nextDistanceLimits);
            }
            var size = prepared.BoundsSize;
            string nextVertexCountText = string.Format(CultureInfo.CurrentCulture, Resources.VertexCountFormat, reference.Mesh.VertexCount);
            string nextTriangleCountText = string.Format(CultureInfo.CurrentCulture, Resources.TriangleCountFormat, reference.Mesh.TriangleCount);
            string nextBoundsText = string.Format(CultureInfo.CurrentCulture, Resources.BoundsFormat, size.X, size.Y, size.Z);

            cancellation.Token.ThrowIfCancellationRequested();
            if (shutdownStarted || requestVersion != Volatile.Read(ref loadVersion)) return;

            if (nextFit is { } cameraFit) ApplyCameraFit(cameraFit, nextBounds, nextDistanceLimits);
            currentBounds = nextBounds;
            cameraDistanceLimits = nextDistanceLimits;
            OnPropertyChanged(nameof(CameraTarget));
            OnPropertyChanged(nameof(ZoomDistanceLimitNear));
            OnPropertyChanged(nameof(ZoomDistanceLimitFar));
            NotifyNavigationCommands();
            DisplayedModelName = requestedModel.DisplayName;
            VertexCountText = nextVertexCountText;
            TriangleCountText = nextTriangleCountText;
            BoundsText = nextBoundsText;
            DisplayGeometry = geometry;
            StatusText = Resources.Ready;
            ErrorMessage = string.Empty;
            TechnicalErrorDetails = string.Empty;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            if (requestVersion == Volatile.Read(ref loadVersion)) StatusText = Resources.Cancelled;
        }
        catch (Exception exception)
        {
            if (requestVersion == Volatile.Read(ref loadVersion))
            {
                StatusText = Resources.FailedPrefix;
                ErrorMessage = Resources.LoadFailureMessage;
                TechnicalErrorDetails = exception.ToString();
            }
        }
        finally
        {
            if (requestVersion == Volatile.Read(ref loadVersion))
            {
                activeLoad = null;
                IsLoading = false;
                (CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();
            }
            cancellation.Dispose();
        }
    }

    public void CancelLoad()
    {
        if (activeLoad is null) return;
        StatusText = Resources.CancelRequested;
        activeLoad.Cancel();
    }

    public void BeginShutdown()
    {
        if (shutdownStarted) return;
        shutdownStarted = true;
        Interlocked.Increment(ref loadVersion);
        activeLoad?.Cancel();
        activeLoad = null;
        StopCameraTransition();
        DisplayGeometry = null;
        currentBounds = default;
        cameraDistanceLimits = new CameraDistanceLimits(0.01, 10_000);
        OnPropertyChanged(nameof(CameraTarget));
        OnPropertyChanged(nameof(ZoomDistanceLimitNear));
        OnPropertyChanged(nameof(ZoomDistanceLimitFar));
        IsLoading = false;
        NotifyNavigationCommands();
        (LoadCommand as AsyncCommand)?.NotifyCanExecuteChanged();
        (CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (FitToModelCommand as RelayCommand)?.NotifyCanExecuteChanged();
    }

    public void FitToModel()
    {
        if (!CanNavigate()) return;
        var orientation = GetCurrentOrientation();
        ApplyFit(orientation.LookDirection, orientation.UpDirection);
    }

    public void ResetView()
    {
        if (!CanNavigate()) return;
        ApplyFit(CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);
    }

    public void Dispose()
    {
        if (disposed) return;
        BeginShutdown();
        disposed = true;
        EffectsManager.Dispose();
    }

    private void SetStandardView(Vector3D cameraPositionDirection, Vector3D screenUpDirection)
    {
        if (!CanNavigate()) return;
        var fit = CameraNavigationCalculator.CreateStandardView(currentBounds.Minimum, currentBounds.Maximum,
            currentBounds.Origin, ViewportAspectRatio, Camera.FieldOfView, cameraPositionDirection, screenUpDirection);
        ApplyCameraFit(fit);
    }

    private void ApplyFit(Vector3D lookDirection, Vector3D upDirection)
    {
        var fit = CameraFitCalculator.Fit(currentBounds.Minimum, currentBounds.Maximum, currentBounds.Origin,
            ViewportAspectRatio, Camera.FieldOfView, lookDirection, upDirection);
        if (fit is { } pose) ApplyCameraFit(pose);
    }

    private void ApplyCameraFit(CameraFit fit) => ApplyCameraFit(fit, currentBounds, cameraDistanceLimits);

    private void ApplyCameraFit(CameraFit fit, CameraBounds bounds, CameraDistanceLimits distanceLimits)
    {
        ValidateCameraFit(fit, bounds, distanceLimits);
        double radius = CameraNavigationCalculator.GetModelRadius(bounds.Minimum, bounds.Maximum);
        Camera.NearPlaneDistance = Math.Max(radius * 0.001, double.Epsilon);
        Camera.FarPlaneDistance = Math.Max(distanceLimits.Maximum + 2 * radius, fit.FarPlaneDistance);
        Camera.AnimateTo(ToPoint3D(fit.Position), ToMedia3DVector(fit.Target - fit.Position),
            ToMedia3DVector(fit.UpDirection), 250);
    }

    private void ValidateCameraFit(CameraFit fit, CameraBounds bounds, CameraDistanceLimits distanceLimits)
    {
        double radius = CameraNavigationCalculator.GetModelRadius(bounds.Minimum, bounds.Maximum);
        double nearPlane = Math.Max(radius * 0.001, double.Epsilon);
        double farPlane = Math.Max(distanceLimits.Maximum + 2 * radius, fit.FarPlaneDistance);
        CameraNavigationCalculator.Validate(new CameraState(fit.Position, fit.Target, fit.UpDirection,
            nearPlane, farPlane, Camera.FieldOfView, ViewportAspectRatio));
    }

    private void StopCameraTransition()
    {
        var position = Camera.Position;
        var lookDirection = Camera.LookDirection;
        var upDirection = Camera.UpDirection;
        Camera.AnimateTo(position, lookDirection, upDirection, 0);
    }

    private (Vector3D LookDirection, Vector3D UpDirection) GetCurrentOrientation()
    {
        var lookDirection = ToVolumeVector(Camera.LookDirection);
        var upDirection = ToVolumeVector(Camera.UpDirection);
        var position = ToVolumeVector(Camera.Position);
        var target = position + lookDirection;
        var current = new CameraState(position, target, upDirection, Camera.NearPlaneDistance,
            Camera.FarPlaneDistance, Camera.FieldOfView, ViewportAspectRatio);
        return CameraNavigationCalculator.IsValid(current)
            ? (lookDirection.Unit(), upDirection.Unit())
            : (CameraNavigationCalculator.CanonicalLookDirection, CameraNavigationCalculator.WorldUp);
    }

    private Vector3D GetLocalModelCenter()
    {
        if (!currentBounds.HasBounds) return default;
        var minimum = currentBounds.Minimum - currentBounds.Origin;
        var maximum = currentBounds.Maximum - currentBounds.Origin;
        return new(minimum.X * 0.5 + maximum.X * 0.5,
            minimum.Y * 0.5 + maximum.Y * 0.5,
            minimum.Z * 0.5 + maximum.Z * 0.5);
    }

    private bool CanNavigate() => !shutdownStarted && currentBounds.HasBounds;

    private bool IsTextInputFocused() => Keyboard.FocusedElement is TextBoxBase or PasswordBox or ComboBox or ComboBoxItem;

    private void NotifyNavigationCommands()
    {
        foreach (var command in new[] { FitToModelCommand, ResetViewCommand, FitShortcutCommand, ResetShortcutCommand,
                     AnteriorViewCommand, PosteriorViewCommand, LeftViewCommand, RightViewCommand, SuperiorViewCommand, InferiorViewCommand })
            (command as RelayCommand)?.NotifyCanExecuteChanged();
    }

    private static Point3D ToPoint3D(Vector3D value) => new(value.X, value.Y, value.Z);
    private static System.Windows.Media.Media3D.Vector3D ToMedia3DVector(Vector3D value) => new(value.X, value.Y, value.Z);
    private static Vector3D ToVolumeVector(Point3D value) => new(value.X, value.Y, value.Z);
    private static Vector3D ToVolumeVector(System.Windows.Media.Media3D.Vector3D value) => new(value.X, value.Y, value.Z);

    internal void ReportRenderingError(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (shutdownStarted) return;
        StatusText = Resources.RenderingFailurePrefix;
        ErrorMessage = Resources.RenderingFailureMessage;
        TechnicalErrorDetails = exception.ToString();
    }

    private void ReportCommandError(Exception exception)
    {
        if (shutdownStarted) return;
        StatusText = Resources.FailedPrefix;
        ErrorMessage = Resources.LoadFailureMessage;
        TechnicalErrorDetails = exception.ToString();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private readonly record struct CameraBounds(bool HasBounds, Vector3D Minimum, Vector3D Maximum, Vector3D Origin);

    private sealed class AsyncCommand(Func<Task> execute, Func<bool> canExecute, Action<Exception> onError) : ICommand
    {
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => canExecute();
        public async void Execute(object? parameter)
        {
            try
            {
                await execute();
            }
            catch (Exception exception)
            {
                onError(exception);
            }
        }
        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class RelayCommand(Action execute, Func<bool> canExecute) : ICommand
    {
        public event EventHandler? CanExecuteChanged;
        public bool CanExecute(object? parameter) => canExecute();
        public void Execute(object? parameter) => execute();
        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
