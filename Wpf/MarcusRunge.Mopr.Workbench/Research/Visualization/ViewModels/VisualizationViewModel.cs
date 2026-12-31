using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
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
    private string vertexCountText = string.Format(CultureInfo.CurrentCulture, Resources.VertexCountFormat, 0);
    private string triangleCountText = string.Format(CultureInfo.CurrentCulture, Resources.TriangleCountFormat, 0);
    private string boundsText = string.Format(CultureInfo.CurrentCulture, Resources.BoundsFormat, 0d, 0d, 0d);
    private CameraBounds currentBounds;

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

    public VisualizationViewModel() : this(null) { }

    public VisualizationViewModel(Func<string, CancellationToken, Task<ReferenceMesh>>? createReferenceAsync)
    {
        this.createReferenceAsync = createReferenceAsync ?? new ReferenceModelFactory().CreateAsync;
        SelectedModel = ModelChoices[0];
        LoadCommand = new AsyncCommand(LoadAsync, () => !shutdownStarted && SelectedModel is not null, ReportCommandError);
        CancelCommand = new RelayCommand(CancelLoad, () => !shutdownStarted && activeLoad is not null);
        FitToModelCommand = new RelayCommand(FitToModel, () => !shutdownStarted && currentBounds.HasBounds);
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
        StatusText = Resources.Loading;
        (CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();

        try
        {
            var reference = await createReferenceAsync(requestedModel.Key, cancellation.Token);
            var prepared = await Task.Run(() => meshAdapter.Convert(reference.Mesh, cancellation.Token), cancellation.Token);
            var geometry = await Task.Run(() => HelixMeshAdapter.CreateGeometry(prepared, cancellation.Token), cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (shutdownStarted || requestVersion != Volatile.Read(ref loadVersion)) return;

            DisplayGeometry = geometry;
            currentBounds = new CameraBounds(prepared.HasBounds, prepared.BoundsMinimum, prepared.BoundsMaximum, prepared.RenderingOrigin);
            DisplayedModelName = requestedModel.DisplayName;
            VertexCountText = string.Format(CultureInfo.CurrentCulture, Resources.VertexCountFormat, reference.Mesh.VertexCount);
            TriangleCountText = string.Format(CultureInfo.CurrentCulture, Resources.TriangleCountFormat, reference.Mesh.TriangleCount);
            var size = prepared.BoundsSize;
            BoundsText = string.Format(CultureInfo.CurrentCulture, Resources.BoundsFormat, size.X, size.Y, size.Z);
            StatusText = Resources.Ready;
            ErrorMessage = string.Empty;
            FitToModel();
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
                ErrorMessage = exception.Message;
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
        DisplayGeometry = null;
        currentBounds = default;
        IsLoading = false;
        (LoadCommand as AsyncCommand)?.NotifyCanExecuteChanged();
        (CancelCommand as RelayCommand)?.NotifyCanExecuteChanged();
        (FitToModelCommand as RelayCommand)?.NotifyCanExecuteChanged();
    }

    public void FitToModel()
    {
        if (shutdownStarted || !currentBounds.HasBounds) return;
        var fit = CameraFitCalculator.Fit(currentBounds.Minimum, currentBounds.Maximum, currentBounds.Origin, ViewportAspectRatio);
        if (fit is not { } pose) return;
        Camera.Position = new(pose.Position.X, pose.Position.Y, pose.Position.Z);
        Camera.LookDirection = new(pose.LookDirection.X, pose.LookDirection.Y, pose.LookDirection.Z);
        Camera.UpDirection = new(pose.UpDirection.X, pose.UpDirection.Y, pose.UpDirection.Z);
        Camera.NearPlaneDistance = pose.NearPlaneDistance;
        Camera.FarPlaneDistance = pose.FarPlaneDistance;
        (FitToModelCommand as RelayCommand)?.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        if (disposed) return;
        BeginShutdown();
        disposed = true;
        EffectsManager.Dispose();
    }

    private void ReportCommandError(Exception exception)
    {
        if (shutdownStarted) return;
        StatusText = Resources.FailedPrefix;
        ErrorMessage = exception.Message;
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
