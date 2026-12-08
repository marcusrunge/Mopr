# MOPR

<p align="left">
  <img src="Wpf/MarcusRunge.Mopr.Workbench/Desktop/Assets/mopr.png" alt="MOPR Logo" width="300">
</p>

**Medical Observation & Projection Renderer**

MOPR is a local-first Windows workbench for importing, validating, organizing, and viewing DICOM CT and MRI data. The solution separates presentation, application orchestration, imaging coordination, DICOM processing, persistence, repository operations, and integrity assurance so that each responsibility has one clear owner.

> **Project status:** Active development  
> **Documentation snapshot:** 2026-12-08  
> **Safety notice:** MOPR is currently intended for visualization, research, prototyping, and education. It is not approved for diagnostic use, treatment planning, clinical reporting, or medical decision-making.

## 1. Overview

MOPR provides a guided desktop workflow for physicians and clinical staff who should not need infrastructure knowledge to import and reopen image data. The current application combines a Prism-based WPF shell, feature-specific Prism modules, reusable service assemblies, Entity Framework Core persistence, managed DICOM repositories, and MIRAS integrity assurance.

The principal capabilities are:

- local DICOM import from folders, ready drives, mounted media, mapped drives, and UNC paths
- persistent study, series, instance, user, repository, and measurement data
- reopening imported studies and loading their series into the imaging workspace
- grayscale DICOM display with multi-viewport assignment
- window/level presets and interactive windowing
- slice navigation, zoom, pan, rotation, horizontal and vertical mirroring, pixel hover, and synchronized viewports
- single-frame and multi-frame DICOM navigation with frame-aware measurement isolation
- persistent length, inner-angle, and reflex-angle measurements with localized editing and overlays
- persistent measurement changes with save, discard, close, study-switch, and exit protection
- persistent annotation measurements with localized editing, frame-aware hydration, and review navigation
- a dedicated review workspace with participants, assignment, comments, state transitions, and a typed audit timeline
- centralized Persistence exception boundaries with exactly-once reporting, cancellation handling, and transaction rollback diagnostics
- durable local MIRAS consistency incidents that are re-evaluated at startup and resolved only after a clean integrity verification
- global application status routing from feature modules into the desktop footer without module-to-shell coupling
- protected initial setup and a separate administrative mode
- MIRAS checks, issue classification, user-oriented messages, and controlled recovery actions
- English default resources and German localization

All medical-image processing and all planned machine-learning work are local. Cloud AI is outside the intended architecture. DICOM content, identities, audit information, configuration, and derived data remain under the control of the deployment.

## 2. Current Status

The following areas are implemented in the 2026-12-08 snapshot:

- startup routing, Windows identity resolution, initial user provisioning, and single-instance handling
- protected setup administration, DICOM import, study catalog, and imported-series loading
- MIRAS integration, integrity classification, release policy, and explicit recovery
- canonical image placement for hover, measurements, zoom, pan, rotation, and mirroring
- slice and frame navigation with bounded caching and render throttling
- compatible viewport synchronization without copying measurements between viewports
- single-frame and multi-frame DICOM presentation with SOP-instance and frame-index-aware measurement binding
- persistent length, inner-angle, reflex-angle, rectangle, ellipse, polygon, and freehand measurements
- ROI creation, selection, move, vertex editing, frame binding, persistence, hydration, statistics, and session change tracking
- minimum, maximum, and mean Feret diameters plus equivalent circular diameter for area-based ROIs
- multi-resolution professional ROI cursors shared by rectangle, ellipse, polygon, and freehand interactions
- centralized session change tracking with save, discard, close, study-switch, and exit protection
- persistent annotation editing and hydration through the existing measurement/session-change path
- review creation from imaging subjects, participant opt-in, assignment, comments, state management, and persisted audit events
- review timeline synchronization with comment selection and direct navigation back to the referenced study, series, SOP instance, frame, and measurement
- hardened Persistence aggregate updates, stable operation boundaries, exactly-once exception reporting, and transaction rollback classification
- durable local MIRAS incidents for unconfirmed database consistency, including startup routing and verified resolution
- application-wide status publication through `GlobalStatusChangedEvent` into the desktop footer
- responsive imaging command bar and a responsive properties panel with localized measurement details

Annotation and the first complete review workflow are implemented. The current hardened baseline includes frame-aware annotation persistence, review assignment and comments, a typed audit timeline, centralized Persistence exception boundaries, durable local MIRAS consistency incidents, startup re-evaluation, and safe incident resolution after a clean MIRAS integrity verification. DICOM patient-coordinate mapping and dynamic application localization remain planned follow-up work. Contract presence alone is not treated as an implemented user-facing feature.

## 3. Architecture Principles

### Local First

Medical-image processing, persistence, identity handling, and future machine-learning workflows remain local. This reduces data exposure, avoids cloud availability as a runtime dependency, and keeps deployment-specific security controls authoritative.

### One Responsibility, One Owner

A capability is implemented in one architectural owner. DICOM parsing belongs to `Services.Dicom`; durable relational state belongs to `Services.Persistence`; managed file placement belongs to `Services.Repository`; application workflows belong to `Services.Application`; imaging state coordination belongs to `Services.Core`; and feature presentation belongs to the corresponding Prism module.

### Separation of Concerns

Views and view models do not perform persistence, repository repair, DICOM parsing, Windows identity access, or administrative authorization. They call application or core facades. This keeps UI tests isolated and prevents infrastructure details from leaking into presentation code.

### Ring Dependency Prevention

Dependencies point inward toward stable contracts and services. Lower layers never reference feature modules or the desktop shell. This prevents circular project references, hidden runtime coupling, and service implementations that depend on presentation behavior.

### Reuse Before Duplication

Existing contracts, geometry, coordination services, dialogs, localization infrastructure, and test fixtures are reused before a new implementation is introduced. Parallel implementations of coordinate conversion, session state, import validation, or integrity classification are prohibited because they create inconsistent behavior.

### Shared Services Before New Implementations

Cross-cutting state is centralized in shared services. Examples include the current user, the imaging session, viewport selection, tool selection, window/level, MIRAS flow state, application lifetime, and repository operation coordination. Central ownership gives all consumers the same state and makes lifecycle behavior testable.

## 4. Dependency Direction

The conceptual direction is:

```text
Contracts
    ↓
Core and reusable domain services
    ↓
Application and infrastructure services
    ↓
Prism feature modules
    ↓
Desktop composition root
```

In the concrete solution, `Contracts` is the stable cross-project vocabulary. `Services.Core` and `Services.Dicom` target `.NET Standard 2.1`; Windows and infrastructure-oriented projects target .NET 11. Modules consume facades and shared infrastructure, while `Desktop` composes the complete process.

Allowed dependencies point from a composition or presentation layer to a more stable contract or service layer. `Services.Application` may coordinate DICOM, persistence, repository, and MIRAS services because workflow orchestration is its responsibility. `Desktop` may reference all modules and service factories because it is the composition root.

Forbidden directions include:

- contracts referencing services, modules, or WPF
- service assemblies referencing Prism modules or `Desktop`
- persistence or repository services referencing views or view models
- feature modules bypassing the application facade to write persistence or repository data
- one Prism module directly controlling another module's view model
- a second image-coordinate or transformation implementation beside the canonical imaging geometry system

## 5. Factory and Facade Architecture

Service groups are exposed through factories and facades:

```text
ApplicationFactory  → IApplication
CoreFactory         → ICore
DicomFactory        → IDicom
PersistenceFactory  → IPersistence
RepositoryFactory   → IRepository
MirasFactory        → IMiras
```

Each factory creates and retains the service-group implementation used by the desktop composition root. The facade is the supported entry point for consumers and prevents callers from constructing partial graphs or depending on implementation types.

- `IApplication` exposes desktop workflows such as identity, dialogs, import, studies, imaging-session persistence, administration, recovery, and system checks.
- `ICore` exposes coordinated imaging services and their shared state.
- `IDicom` owns DICOM metadata, image frames, grayscale rendering data, scanning, and low-level import results.
- `IPersistence` owns database initialization, repositories, integrity inspection, imported metadata, and imaging-session persistence.
- `IRepository` owns managed DICOM file placement, verification, repair, validation, and serialized repository operations.
- `IMiras` owns integrity-flow execution, result classification, user messages, recovery coordination, and imaging release decisions.

This model narrows dependencies, gives each assembly a deliberate public surface, and allows tests to replace a facade or one of its contracts without reproducing the production composition root.

## 6. Solution Structure

Generated output and machine-specific state are intentionally omitted from the tree below. This includes `.vs`, `bin`, `obj`, `Debug`, `Release`, `ref`, `refint`, `TestResults`, build caches, generated resource designer files, and `*.csproj.user` files.

```text
./
├── .mcp.json
├── Clean-BuildArtifacts.ps1
├── Export-MoprSourceArchive.ps1
├── Export-MoprSourceCode.ps1
├── global.json
├── MarcusRunge.Mopr.Workbench.slnx
├── README.md
└── MarcusRunge.Mopr.Workbench/
    ├── Contracts/
    │   ├── Application/
    │   │   ├── Administration/
    │   │   │   └── Services/
    │   │   │       └── IAdministrativeAuthorizationService.cs
    │   │   ├── Configuration/
    │   │   │   ├── Models/
    │   │   │   │   ├── IApplicationConfiguration.cs
    │   │   │   │   ├── IDatabaseConfiguration.cs
    │   │   │   │   ├── IRepositoryConfiguration.cs
    │   │   │   │   ├── ISecurityConfiguration.cs
    │   │   │   │   ├── MachineConfigurationValidationException.cs
    │   │   │   │   ├── MachineConfigurationValidationResult.cs
    │   │   │   │   ├── SetupCompletionRequest.cs
    │   │   │   │   └── SetupCompletionResult.cs
    │   │   │   └── Services/
    │   │   │       ├── IApplicationConfigurationStore.cs
    │   │   │       ├── IMachineConfigurationService.cs
    │   │   │       └── ISetupCompletionService.cs
    │   │   ├── Identity/
    │   │   │   ├── Models/
    │   │   │   │   ├── CurrentUser.cs
    │   │   │   │   ├── OperatingSystemIdentity.cs
    │   │   │   │   ├── UserProvisioningRequest.cs
    │   │   │   │   ├── UserProvisioningResult.cs
    │   │   │   │   └── UserSignInResult.cs
    │   │   │   ├── Services/
    │   │   │   │   ├── ICurrentUserContext.cs
    │   │   │   │   └── IOperatingSystemIdentityProvider.cs
    │   │   │   └── WellKnownUserLoginNames.cs
    │   │   ├── Lifetime/
    │   │   │   └── Services/
    │   │   │       └── ILifetimeService.cs
    │   │   └── Security/
    │   │       └── Services/
    │   │           ├── IAuditIdentityProvider.cs
    │   │           └── ISystemAuditIdentityProvider.cs
    │   ├── Compatibility/
    │   │   └── IsExternalInit.cs
    │   ├── Enums/
    │   │   ├── AngleMeasurementMode.cs
    │   │   ├── DatabaseConfigurationUpdateStatus.cs
    │   │   ├── ImagingLayout.cs
    │   │   ├── ImagingSessionChangeState.cs
    │   │   ├── ImagingTool.cs
    │   │   ├── MachineConfigurationIssue.cs
    │   │   ├── MeasurementType.cs
    │   │   ├── ReviewEventType.cs
    │   │   ├── ReviewParticipantRole.cs
    │   │   ├── ReviewPriority.cs
    │   │   ├── ReviewState.cs
    │   │   ├── ReviewSubjectType.cs
    │   │   ├── SecurityConfigurationUpdateStatus.cs
    │   │   ├── SetupCompletionStatus.cs
    │   │   ├── UnrealObjectType.cs
    │   │   ├── UserProvisioningStatus.cs
    │   │   ├── UserProvisioningValidationIssue.cs
    │   │   ├── UserSignInStatus.cs
    │   │   └── ViewportOrientation.cs
    │   ├── Imaging/
    │   │   ├── IImagingSessionChange.cs
    │   │   ├── ImagingFolderScanSummary.cs
    │   │   ├── ImagingMeasurementChangeData.cs
    │   │   ├── ImagingSeriesLoadRequest.cs
    │   │   ├── ImagingSessionChange.cs
    │   │   ├── ImagingSessionChangeIdentity.cs
    │   │   └── ImagingStudyLoadProgress.cs
    │   ├── Models/
    │   │   ├── Configuration/
    │   │   │   ├── DatabaseConfigurationUpdateRequest.cs
    │   │   │   ├── DatabaseConfigurationUpdateResult.cs
    │   │   │   ├── SecurityConfigurationUpdateRequest.cs
    │   │   │   └── SecurityConfigurationUpdateResult.cs
    │   │   ├── Geometry/
    │   │   │   ├── Point2D.cs
    │   │   │   └── Point3D.cs
    │   │   ├── Measurements/
    │   │   │   ├── AngleMeasurementData.cs
    │   │   │   ├── AnnotationMeasurementData.cs
    │   │   │   ├── AreaMeasurementData.cs
    │   │   │   ├── EllipseMeasurementData.cs
    │   │   │   ├── FreehandMeasurementData.cs
    │   │   │   ├── LengthMeasurementData.cs
    │   │   │   ├── MeasurementData.cs
    │   │   │   ├── PointMeasurementData.cs
    │   │   │   ├── PolygonMeasurementData.cs
    │   │   │   ├── RectangleMeasurementData.cs
    │   │   │   ├── Roi3DMeasurementData.cs
    │   │   │   ├── SegmentationMeasurementData.cs
    │   │   │   └── VolumeMeasurementData.cs
    │   │   ├── Review/
    │   │   │   ├── ReviewComment.cs
    │   │   │   ├── ReviewData.cs
    │   │   │   ├── ReviewEvent.cs
    │   │   │   ├── ReviewParticipant.cs
    │   │   │   ├── ReviewRequests.cs
    │   │   │   ├── ReviewRequestsData.cs
    │   │   │   ├── ReviewSubjectReference.cs
    │   │   │   ├── ReviewThread.cs
    │   │   │   ├── ReviewUserOption.cs
    │   │   │   └── ReviewWorkspace.cs
    │   │   ├── Unreal/
    │   │   │   ├── MeshObjectData.cs
    │   │   │   └── UnrealObjectData.cs
    │   │   ├── DicomTagInfo.cs
    │   │   ├── ImagingViewportState.cs
    │   │   ├── SeriesInfo.cs
    │   │   ├── StudyInfo.cs
    │   │   └── ViewportDescriptor.cs
    │   ├── Properties/
    │   │   ├── Resources.de.resx
    │   │   └── Resources.resx
    │   └── MarcusRunge.Mopr.Workbench.Contracts.csproj
    ├── Core/
    │   ├── Behaviors/
    │   │   ├── MaximizedWindowContentOffsetBehavior.cs
    │   │   └── WindowGeometryDiagnosticsBehavior.cs
    │   ├── Events/
    │   │   ├── GlobalStatusChangedEvent.cs
    │   │   ├── InitialUserProvisioningCompletedEvent.cs
    │   │   ├── MachineSetupCompletedEvent.cs
    │   │   └── MirasSessionReleaseRequestedEvent.cs
    │   ├── Mvvm/
    │   │   ├── ConfirmNavigationViewModelBase.cs
    │   │   ├── RegionNavigationViewModelBase.cs
    │   │   ├── RegionViewModelBase.cs
    │   │   └── ViewModelBase.cs
    │   ├── Themes/
    │   │   └── WorkbenchTheme.xaml
    │   ├── MarcusRunge.Mopr.Workbench.Core.csproj
    │   ├── NavigationNames.cs
    │   ├── NavigationParameterNames.cs
    │   ├── RegionNames.cs
    │   └── SetupNavigation.cs
    ├── Desktop/
    │   ├── Application/
    │   │   ├── Administration/
    │   │   │   ├── IWindowsAdministratorRoleEvaluator.cs
    │   │   │   ├── WindowsAdministrativeAuthorizationService.cs
    │   │   │   └── WindowsAdministratorRoleEvaluator.cs
    │   │   ├── Configuration/
    │   │   │   ├── ApplicationConfiguration.cs
    │   │   │   ├── ApplicationConfigurationStore.cs
    │   │   │   ├── DatabaseConfiguration.cs
    │   │   │   ├── IMachineConfigurationPathProvider.cs
    │   │   │   ├── IMachineConfigurationProtectionService.cs
    │   │   │   ├── MachineConfigurationPathProvider.cs
    │   │   │   ├── MachineConfigurationProtectionService.cs
    │   │   │   ├── MachineConfigurationService.cs
    │   │   │   ├── RepositoryConfiguration.cs
    │   │   │   ├── SecurityConfiguration.cs
    │   │   │   ├── SetupCompletionService.cs
    │   │   │   └── SystemAuditIdentityProvider.cs
    │   │   ├── Diagnostics/
    │   │   │   ├── IStartupDiagnostics.cs
    │   │   │   └── StartupDiagnostics.cs
    │   │   ├── Identity/
    │   │   │   ├── IWindowsIdentityAccessor.cs
    │   │   │   ├── OperatingSystemIdentityProvider.cs
    │   │   │   ├── WindowsIdentityAccessor.cs
    │   │   │   └── WindowsIdentityInfo.cs
    │   │   ├── Lifetime/
    │   │   │   └── LifetimeService.cs
    │   │   ├── SingleInstance/
    │   │   │   ├── ForegroundPermission.cs
    │   │   │   ├── SingleInstanceCoordinator.cs
    │   │   │   ├── SingleInstanceOptions.cs
    │   │   │   ├── SingleInstanceProtocol.cs
    │   │   │   ├── SingleInstanceRequest.cs
    │   │   │   └── SingleInstanceStartResult.cs
    │   │   └── Startup/
    │   │       ├── ApplicationStartupRouteService.cs
    │   │       ├── IApplicationStartupRouteService.cs
    │   │       ├── IUserStartupRouteService.cs
    │   │       └── UserStartupRouteService.cs
    │   ├── Assets/
    │   │   ├── mopr.ico
    │   │   └── mopr.png
    │   ├── Behaviors/
    │   │   └── WindowClosingGuardBehavior.cs
    │   ├── Contracts/
    │   │   └── IWindowClosingGuard.cs
    │   ├── Diagnostics/
    │   │   ├── PersistenceConsistencyIncidentJournal.cs
    │   │   ├── PersistenceConsistencyIncidentRecorder.cs
    │   │   ├── PersistenceExceptionClassifier.cs
    │   │   ├── PersistenceIncidentResolutionService.cs
    │   │   └── PersistenceIncidentStartupPolicy.cs
    │   ├── Properties/
    │   │   ├── AssemblyInfo.cs
    │   │   ├── Resources.de.resx
    │   │   └── Resources.resx
    │   ├── ViewModels/
    │   │   └── MainWindowViewModel.cs
    │   ├── Views/
    │   │   ├── MainWindow.xaml
    │   │   └── MainWindow.xaml.cs
    │   ├── App.xaml
    │   ├── App.xaml.cs
    │   └── MarcusRunge.Mopr.Workbench.csproj
    ├── Modules/
    │   ├── Identity/
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── Themes/
    │   │   │   └── IdentityControls.xaml
    │   │   ├── ViewModels/
    │   │   │   ├── IdentityUnavailableViewModel.cs
    │   │   │   ├── UserBlockedViewModel.cs
    │   │   │   └── UserProvisioningViewModel.cs
    │   │   ├── Views/
    │   │   │   ├── IdentityUnavailableView.xaml
    │   │   │   ├── IdentityUnavailableView.xaml.cs
    │   │   │   ├── UserBlockedView.xaml
    │   │   │   ├── UserBlockedView.xaml.cs
    │   │   │   ├── UserProvisioningView.xaml
    │   │   │   └── UserProvisioningView.xaml.cs
    │   │   ├── IdentityModule.cs
    │   │   └── MarcusRunge.Mopr.Workbench.Modules.Identity.csproj
    │   ├── Imaging/
    │   │   ├── Assets/
    │   │   │   └── Cursors/
    │   │   │       ├── PolygonVertex.cur
    │   │   │       ├── PolygonVertex.png
    │   │   │       ├── RectangleMove.cur
    │   │   │       ├── RectangleResizeHorizontal.cur
    │   │   │       ├── RectangleResizeNesw.cur
    │   │   │       ├── RectangleResizeNwse.cur
    │   │   │       ├── RectangleResizeVertical.cur
    │   │   │       └── RectangleRotate.cur
    │   │   ├── Behaviors/
    │   │   │   ├── FocusOnMouseDownBehavior.cs
    │   │   │   ├── ListBoxRightClickSelectionBehavior.cs
    │   │   │   ├── ViewportImagePlacementBehavior.cs
    │   │   │   ├── ViewportInteractionBehavior.cs
    │   │   │   └── ViewportSliceNavigation.cs
    │   │   ├── Converters/
    │   │   │   └── ViewportSynchronizationGroupAssignmentRequestConverter.cs
    │   │   ├── Enums/
    │   │   │   ├── ViewportStateChangeOrigin.cs
    │   │   │   └── ViewportSynchronizationFlags.cs
    │   │   ├── Events/
    │   │   │   ├── ViewportSliceNavigationRequestedEventArgs.cs
    │   │   │   ├── ViewportStateChangedEventArgs.cs
    │   │   │   └── ViewportTransformCommandRequestedEvent.cs
    │   │   ├── Infrastructure/
    │   │   │   └── Viewports/
    │   │   │       ├── AngleOverlayGeometry.cs
    │   │   │       ├── AnnotationInteractionCursorResolver.cs
    │   │   │       ├── AnnotationOverlayGeometry.cs
    │   │   │       ├── EllipseInteractionCursorResolver.cs
    │   │   │       ├── EllipseOverlayGeometry.cs
    │   │   │       ├── EllipseRoiStatisticsCalculator.cs
    │   │   │       ├── FreehandInteractionCursorResolver.cs
    │   │   │       ├── FreehandOverlayGeometry.cs
    │   │   │       ├── FreehandPointReducer.cs
    │   │   │       ├── FreehandRoiStatisticsCalculator.cs
    │   │   │       ├── PolygonInteractionCursorResolver.cs
    │   │   │       ├── PolygonOverlayGeometry.cs
    │   │   │       ├── PolygonRoiStatisticsCalculator.cs
    │   │   │       ├── RectangleInteractionCursorResolver.cs
    │   │   │       ├── RectangleOverlayGeometry.cs
    │   │   │       ├── RectangleRoiStatisticsCalculator.cs
    │   │   │       ├── RoiDiameterCalculator.cs
    │   │   │       ├── RoiInteractionCursorResolverBase.cs
    │   │   │       ├── ViewportImageGeometry.cs
    │   │   │       ├── ViewportImageGeometryCalculator.cs
    │   │   │       ├── ViewportImagePlacement.cs
    │   │   │       └── ViewportRotation.cs
    │   │   ├── Models/
    │   │   │   ├── DicomFrameCacheKey.cs
    │   │   │   ├── UnsavedChangesDecision.cs
    │   │   │   ├── ViewportSliceSynchronizationContext.cs
    │   │   │   ├── ViewportStateChange.cs
    │   │   │   ├── ViewportSynchronizationGroup.cs
    │   │   │   ├── ViewportSynchronizationGroupAssignmentRequest.cs
    │   │   │   └── ViewportSynchronizationRoute.cs
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── Services/
    │   │   │   ├── IImagingMeasurementChangeService.cs
    │   │   │   ├── IImagingMeasurementContext.cs
    │   │   │   ├── IImagingMeasurementHydrationService.cs
    │   │   │   ├── IImagingMeasurementInstanceResolver.cs
    │   │   │   ├── IImagingMeasurementSessionStore.cs
    │   │   │   ├── IImagingMeasurementTypeSelectionService.cs
    │   │   │   ├── ImagingMeasurementChangeService.cs
    │   │   │   ├── ImagingMeasurementContext.cs
    │   │   │   ├── ImagingMeasurementHydrationService.cs
    │   │   │   ├── ImagingMeasurementInstanceKey.cs
    │   │   │   ├── ImagingMeasurementInstanceResolver.cs
    │   │   │   ├── ImagingMeasurementSessionStore.cs
    │   │   │   ├── ImagingMeasurementTypeSelectionService.cs
    │   │   │   ├── IViewportSliceSynchronizationCompatibilityService.cs
    │   │   │   ├── IViewportSynchronizationService.cs
    │   │   │   ├── ReviewSubjectNavigationService.cs
    │   │   │   ├── ViewportSliceSynchronizationCompatibilityService.cs
    │   │   │   └── ViewportSynchronizationService.cs
    │   │   ├── ViewModels/
    │   │   │   ├── AnnotationEditorDialogViewModel.cs
    │   │   │   ├── ImageViewerViewModel.cs
    │   │   │   ├── ImagingCommandBarViewModel.cs
    │   │   │   ├── ImagingWorkbenchViewModel.cs
    │   │   │   ├── PropertiesPanelViewModel.cs
    │   │   │   ├── PropertyItemViewModel.cs
    │   │   │   ├── ReviewCreateDialogViewModel.cs
    │   │   │   ├── SeriesPanelViewModel.cs
    │   │   │   ├── UnsavedChangesDialogViewModel.cs
    │   │   │   ├── ViewportMeasurementPointInfo.cs
    │   │   │   ├── ViewportMeasurementState.cs
    │   │   │   ├── ViewportMeasurementViewModel.Annotation.cs
    │   │   │   ├── ViewportMeasurementViewModel.cs
    │   │   │   ├── ViewportMeasurementViewModel.Diameters.cs
    │   │   │   ├── ViewportMeasurementViewModel.Freehand.cs
    │   │   │   ├── ViewportPixelHoverInfo.cs
    │   │   │   ├── ViewportSynchronizationGroupItemViewModel.cs
    │   │   │   ├── ViewportSynchronizationSettingsViewModel.cs
    │   │   │   ├── ViewportTileViewModel.cs
    │   │   │   ├── ViewportTileViewModel.Freehand.cs
    │   │   │   ├── ViewportTransformState.cs
    │   │   │   └── ViewportWindowLevelDragInfo.cs
    │   │   ├── Views/
    │   │   │   ├── Viewports/
    │   │   │   │   ├── MeasurementOverlayControl.cs
    │   │   │   │   ├── ViewportLayoutHost.xaml
    │   │   │   │   ├── ViewportLayoutHost.xaml.cs
    │   │   │   │   ├── ViewportTile.xaml
    │   │   │   │   └── ViewportTile.xaml.cs
    │   │   │   ├── AnnotationEditorDialogView.xaml
    │   │   │   ├── AnnotationEditorDialogView.xaml.cs
    │   │   │   ├── ImageViewerView.xaml
    │   │   │   ├── ImageViewerView.xaml.cs
    │   │   │   ├── ImagingCommandBarView.xaml
    │   │   │   ├── ImagingCommandBarView.xaml.cs
    │   │   │   ├── ImagingWorkbenchView.xaml
    │   │   │   ├── ImagingWorkbenchView.xaml.cs
    │   │   │   ├── PropertiesPanelView.xaml
    │   │   │   ├── PropertiesPanelView.xaml.cs
    │   │   │   ├── ReviewCreateDialogView.xaml
    │   │   │   ├── ReviewCreateDialogView.xaml.cs
    │   │   │   ├── SeriesPanelView.xaml
    │   │   │   ├── SeriesPanelView.xaml.cs
    │   │   │   ├── UnsavedChangesDialogView.xaml
    │   │   │   └── UnsavedChangesDialogView.xaml.cs
    │   │   ├── ImagingModule.cs
    │   │   └── MarcusRunge.Mopr.Workbench.Modules.Imaging.csproj
    │   ├── Import/
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── ViewModels/
    │   │   │   ├── ImportDriveItemViewModel.cs
    │   │   │   ├── ImportResultViewModel.cs
    │   │   │   ├── ImportSourceViewModel.cs
    │   │   │   └── ImportViewModel.cs
    │   │   ├── Views/
    │   │   │   ├── ImportView.xaml
    │   │   │   └── ImportView.xaml.cs
    │   │   ├── ImportModule.cs
    │   │   └── MarcusRunge.Mopr.Workbench.Modules.Import.csproj
    │   ├── Miras/
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── ViewModels/
    │   │   │   ├── MirasActionRequiredViewModel.cs
    │   │   │   └── MirasIssueItemViewModel.cs
    │   │   ├── Views/
    │   │   │   ├── MirasActionRequiredView.xaml
    │   │   │   └── MirasActionRequiredView.xaml.cs
    │   │   ├── MarcusRunge.Mopr.Workbench.Modules.Miras.csproj
    │   │   └── MirasModule.cs
    │   ├── Review/
    │   │   ├── Behaviors/
    │   │   │   └── ListBoxScrollSelectionIntoViewBehavior.cs
    │   │   ├── Contracts/
    │   │   │   ├── IReviewSubjectNavigationService.cs
    │   │   │   └── IReviewWindowService.cs
    │   │   ├── Converters/
    │   │   │   └── LocalizedEnumConverter.cs
    │   │   ├── Models/
    │   │   │   └── ReviewTimelineItem.cs
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── Services/
    │   │   │   └── ReviewWindowService.cs
    │   │   ├── ViewModels/
    │   │   │   └── ReviewCenterViewModel.cs
    │   │   ├── Views/
    │   │   │   ├── ReviewCenterView.xaml
    │   │   │   ├── ReviewCenterView.xaml.cs
    │   │   │   ├── ReviewCenterWindow.xaml
    │   │   │   └── ReviewCenterWindow.xaml.cs
    │   │   ├── MarcusRunge.Mopr.Workbench.Modules.Review.csproj
    │   │   └── ReviewModule.cs
    │   ├── Setup/
    │   │   ├── Converters/
    │   │   │   └── InverseBooleanToVisibilityConverter.cs
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── Themes/
    │   │   │   └── SetupControls.xaml
    │   │   ├── ViewModels/
    │   │   │   ├── AdministrationOverviewViewModel.cs
    │   │   │   ├── DatabaseAdministrationViewModel.cs
    │   │   │   ├── RepositoryAdministrationViewModel.cs
    │   │   │   ├── RepositoryLocationItemViewModel.cs
    │   │   │   ├── SecurityAdministrationViewModel.cs
    │   │   │   ├── SetupViewModel.cs
    │   │   │   ├── SystemCheckSectionViewModel.cs
    │   │   │   ├── SystemCheckViewModel.cs
    │   │   │   ├── UserAdministrationItemViewModel.cs
    │   │   │   └── UserAdministrationViewModel.cs
    │   │   ├── Views/
    │   │   │   ├── AdministrationOverviewView.xaml
    │   │   │   ├── AdministrationOverviewView.xaml.cs
    │   │   │   ├── CompletionSetupStepView.xaml
    │   │   │   ├── CompletionSetupStepView.xaml.cs
    │   │   │   ├── DatabaseAdministrationView.xaml
    │   │   │   ├── DatabaseAdministrationView.xaml.cs
    │   │   │   ├── DatabaseSetupStepView.xaml
    │   │   │   ├── DatabaseSetupStepView.xaml.cs
    │   │   │   ├── RepositoryAdministrationView.xaml
    │   │   │   ├── RepositoryAdministrationView.xaml.cs
    │   │   │   ├── RepositorySetupStepView.xaml
    │   │   │   ├── RepositorySetupStepView.xaml.cs
    │   │   │   ├── SecurityAdministrationView.xaml
    │   │   │   ├── SecurityAdministrationView.xaml.cs
    │   │   │   ├── SetupView.xaml
    │   │   │   ├── SetupView.xaml.cs
    │   │   │   ├── SystemCheckView.xaml
    │   │   │   ├── SystemCheckView.xaml.cs
    │   │   │   ├── UserAdministrationView.xaml
    │   │   │   ├── UserAdministrationView.xaml.cs
    │   │   │   ├── VerificationSetupStepView.xaml
    │   │   │   └── VerificationSetupStepView.xaml.cs
    │   │   ├── MarcusRunge.Mopr.Workbench.Modules.Setup.csproj
    │   │   └── SetupModule.cs
    │   └── Studies/
    │       ├── Properties/
    │       │   ├── Resources.de.resx
    │       │   └── Resources.resx
    │       ├── ViewModels/
    │       │   ├── SeriesItemViewModel.cs
    │       │   ├── StudyItemViewModel.cs
    │       │   └── StudySelectionViewModel.cs
    │       ├── Views/
    │       │   ├── StudySelectionView.xaml
    │       │   └── StudySelectionView.xaml.cs
    │       ├── MarcusRunge.Mopr.Workbench.Modules.Studies.csproj
    │       └── StudiesModule.cs
    ├── Services/
    │   ├── Application/
    │   │   ├── Bases/
    │   │   │   ├── ApplicationBase.cs
    │   │   │   ├── DialogServiceBase.cs
    │   │   │   ├── IdentityServiceBase.cs
    │   │   │   ├── ImportServiceBase.cs
    │   │   │   ├── MediaServiceBase.cs
    │   │   │   └── StudiesServiceBase.cs
    │   │   ├── Contracts/
    │   │   │   ├── Dialog/
    │   │   │   │   ├── IDialogService.cs
    │   │   │   │   ├── IDialogServiceBase.cs
    │   │   │   │   └── IFileDialogService.cs
    │   │   │   ├── Identity/
    │   │   │   │   ├── ICurrentUserContextManager.cs
    │   │   │   │   ├── IIdentityService.cs
    │   │   │   │   ├── IIdentityServiceBase.cs
    │   │   │   │   ├── IUserProvisioningService.cs
    │   │   │   │   └── IUserSignInService.cs
    │   │   │   ├── Imaging/
    │   │   │   │   └── IImagingSessionApplicationService.cs
    │   │   │   ├── Import/
    │   │   │   │   ├── IDicomImportDriveProvider.cs
    │   │   │   │   ├── IDicomImportService.cs
    │   │   │   │   ├── IDicomImportSourceResolver.cs
    │   │   │   │   ├── IImportService.cs
    │   │   │   │   └── IImportServiceBase.cs
    │   │   │   ├── Media/
    │   │   │   │   ├── IImageSourceService.cs
    │   │   │   │   ├── IMediaService.cs
    │   │   │   │   └── IMediaServiceBase.cs
    │   │   │   ├── RepositoryAdministration/
    │   │   │   │   └── IRepositoryLocationAdministrationService.cs
    │   │   │   ├── RepositoryRecovery/
    │   │   │   │   └── IRepositoryRecoveryActionService.cs
    │   │   │   ├── Studies/
    │   │   │   │   ├── IImportedSeriesLoadService.cs
    │   │   │   │   ├── IStudiesService.cs
    │   │   │   │   ├── IStudiesServiceBase.cs
    │   │   │   │   └── IStudyCatalogService.cs
    │   │   │   ├── SystemCheck/
    │   │   │   │   └── ISystemCheckService.cs
    │   │   │   ├── UserAdministration/
    │   │   │   │   └── IUserAdministrationService.cs
    │   │   │   ├── IApplication.cs
    │   │   │   ├── IApplicationBase.cs
    │   │   │   └── IServiceBase.cs
    │   │   ├── Enums/
    │   │   │   ├── DicomImportSourceType.cs
    │   │   │   ├── DicomImportStatus.cs
    │   │   │   ├── SystemCheckSectionStatus.cs
    │   │   │   ├── UserAdministrationCreateStatus.cs
    │   │   │   ├── UserAdministrationDeleteStatus.cs
    │   │   │   └── UserAdministrationUpdateStatus.cs
    │   │   ├── Implementations/
    │   │   │   ├── Dialog/
    │   │   │   │   ├── DialogService.cs
    │   │   │   │   └── FileDialogService.cs
    │   │   │   ├── Identity/
    │   │   │   │   ├── CurrentUserAuditIdentityProvider.cs
    │   │   │   │   ├── CurrentUserContextManager.cs
    │   │   │   │   ├── CurrentUserMapper.cs
    │   │   │   │   ├── IdentityService.cs
    │   │   │   │   ├── IdentityValueNormalizer.cs
    │   │   │   │   ├── UserProvisioningService.cs
    │   │   │   │   ├── UserProvisioningValidator.cs
    │   │   │   │   └── UserSignInService.cs
    │   │   │   ├── Imaging/
    │   │   │   │   └── ImagingSessionApplicationService.cs
    │   │   │   ├── Import/
    │   │   │   │   ├── DicomImportDriveProvider.cs
    │   │   │   │   ├── DicomImportService.cs
    │   │   │   │   ├── DicomImportSourceResolver.cs
    │   │   │   │   └── ImportService.cs
    │   │   │   ├── Media/
    │   │   │   │   ├── ImageSourceService.cs
    │   │   │   │   └── MediaService.cs
    │   │   │   ├── RepositoryAdministration/
    │   │   │   │   └── RepositoryLocationAdministrationService.cs
    │   │   │   ├── RepositoryRecovery/
    │   │   │   │   └── RepositoryRecoveryActionService.cs
    │   │   │   ├── Studies/
    │   │   │   │   ├── ImportedSeriesLoadService.cs
    │   │   │   │   ├── StudiesService.cs
    │   │   │   │   └── StudyCatalogService.cs
    │   │   │   ├── SystemCheck/
    │   │   │   │   └── SystemCheckService.cs
    │   │   │   ├── UserAdministration/
    │   │   │   │   └── UserAdministrationService.cs
    │   │   │   └── Application.cs
    │   │   ├── Models/
    │   │   │   ├── Imaging/
    │   │   │   │   ├── ImagingSessionSaveResult.cs
    │   │   │   │   └── LoadedImagingMeasurement.cs
    │   │   │   ├── Import/
    │   │   │   │   ├── DicomImportDriveInfo.cs
    │   │   │   │   ├── DicomImportProgress.cs
    │   │   │   │   ├── DicomImportRequest.cs
    │   │   │   │   ├── DicomImportResult.cs
    │   │   │   │   └── DicomImportSourceResolution.cs
    │   │   │   ├── RepositoryAdministration/
    │   │   │   │   ├── RepositoryLocationCreateRequest.cs
    │   │   │   │   ├── RepositoryLocationCreateResult.cs
    │   │   │   │   ├── RepositoryLocationDeleteRequest.cs
    │   │   │   │   ├── RepositoryLocationDeleteResult.cs
    │   │   │   │   ├── RepositoryLocationSummary.cs
    │   │   │   │   ├── RepositoryLocationUpdateRequest.cs
    │   │   │   │   └── RepositoryLocationUpdateResult.cs
    │   │   │   ├── RepositoryRecovery/
    │   │   │   │   ├── RepositoryRecoveryActionResult.cs
    │   │   │   │   └── RepositoryRecoveryActionStatus.cs
    │   │   │   ├── Studies/
    │   │   │   │   ├── ImportedSeriesLoadRequest.cs
    │   │   │   │   ├── ImportedSeriesLoadResult.cs
    │   │   │   │   ├── ImportedStudyLoadResult.cs
    │   │   │   │   ├── SeriesCatalogItem.cs
    │   │   │   │   └── StudyCatalogItem.cs
    │   │   │   ├── SystemCheck/
    │   │   │   │   ├── SystemCheckResult.cs
    │   │   │   │   └── SystemCheckSectionResult.cs
    │   │   │   └── UserAdministration/
    │   │   │       ├── UserAdministrationCreateRequest.cs
    │   │   │       ├── UserAdministrationCreateResult.cs
    │   │   │       ├── UserAdministrationDeleteRequest.cs
    │   │   │       ├── UserAdministrationDeleteResult.cs
    │   │   │       ├── UserAdministrationSummary.cs
    │   │   │       ├── UserAdministrationUpdateRequest.cs
    │   │   │       └── UserAdministrationUpdateResult.cs
    │   │   ├── Properties/
    │   │   │   ├── AssemblyInfo.cs
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── ApplicationFactory.cs
    │   │   └── MarcusRunge.Mopr.Workbench.Services.Application.csproj
    │   ├── Core/
    │   │   ├── Bases/
    │   │   │   ├── CoreBase.cs
    │   │   │   └── ImagingServiceBase.cs
    │   │   ├── Contracts/
    │   │   │   ├── Imaging/
    │   │   │   │   ├── IImagingLayoutService.cs
    │   │   │   │   ├── IImagingSelectionService.cs
    │   │   │   │   ├── IImagingSessionChangeTracker.cs
    │   │   │   │   ├── IImagingSessionService.cs
    │   │   │   │   ├── IImagingStudyService.cs
    │   │   │   │   ├── IImagingToolService.cs
    │   │   │   │   ├── IImagingViewportSelectionService.cs
    │   │   │   │   ├── IImagingViewportService.cs
    │   │   │   │   ├── IImagingWindowLevelService.cs
    │   │   │   │   ├── ImagingLayoutChangedEventArgs.cs
    │   │   │   │   ├── ImagingStudyLoadedEventArgs.cs
    │   │   │   │   ├── ImagingToolChangedEventArgs.cs
    │   │   │   │   ├── ImagingViewportSelectionChangedEventArgs.cs
    │   │   │   │   ├── ImagingViewportStateChangedEventArgs.cs
    │   │   │   │   ├── ImagingWindowLevelChangedEventArgs.cs
    │   │   │   │   └── SeriesSelectionChangedEventArgs.cs
    │   │   │   ├── ICore.cs
    │   │   │   ├── ICoreBase.cs
    │   │   │   ├── IImagingService.cs
    │   │   │   └── IImagingServiceBase.cs
    │   │   ├── Implementations/
    │   │   │   ├── Imaging/
    │   │   │   │   ├── ImagingLayoutService.cs
    │   │   │   │   ├── ImagingSelectionService.cs
    │   │   │   │   ├── ImagingSessionChangeTracker.cs
    │   │   │   │   ├── ImagingSessionService.cs
    │   │   │   │   ├── ImagingStudyService.cs
    │   │   │   │   ├── ImagingToolService.cs
    │   │   │   │   ├── ImagingViewportSelectionService.cs
    │   │   │   │   ├── ImagingViewportService.cs
    │   │   │   │   └── ImagingWindowLevelService.cs
    │   │   │   ├── Core.cs
    │   │   │   └── ImagingService.cs
    │   │   ├── Properties/
    │   │   │   ├── AssemblyInfo.cs
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── CoreFactory.cs
    │   │   └── MarcusRunge.Mopr.Workbench.Services.Core.csproj
    │   ├── Dicom/
    │   │   ├── Bases/
    │   │   │   └── DicomBase.cs
    │   │   ├── Contracts/
    │   │   │   ├── IDicom.cs
    │   │   │   ├── IDicomBase.cs
    │   │   │   ├── IDicomImageService.cs
    │   │   │   ├── IDicomImportService.cs
    │   │   │   └── IDicomMetadataService.cs
    │   │   ├── Implementations/
    │   │   │   ├── Dicom.cs
    │   │   │   ├── DicomImageService.cs
    │   │   │   ├── DicomImportService.cs
    │   │   │   └── DicomMetadataService.cs
    │   │   ├── Models/
    │   │   │   ├── DicomFileMetadata.cs
    │   │   │   ├── DicomGrayscaleImage.cs
    │   │   │   ├── DicomImageFrame.cs
    │   │   │   ├── DicomImagePosition.cs
    │   │   │   ├── DicomImportResult.cs
    │   │   │   └── DicomSeriesImportResult.cs
    │   │   ├── Properties/
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── DicomFactory.cs
    │   │   └── MarcusRunge.Mopr.Workbench.Services.Dicom.csproj
    │   ├── Miras/
    │   │   ├── Bases/
    │   │   │   └── MirasBase.cs
    │   │   ├── Contracts/
    │   │   │   ├── IFlow.cs
    │   │   │   ├── IMiras.cs
    │   │   │   ├── IMirasBase.cs
    │   │   │   ├── IOperations.cs
    │   │   │   └── IRepositoryInfrastructureRecoveryService.cs
    │   │   ├── Enums/
    │   │   │   ├── MirasAlertLevel.cs
    │   │   │   ├── MirasFlowState.cs
    │   │   │   ├── MirasIssueState.cs
    │   │   │   ├── MirasIssueType.cs
    │   │   │   ├── MirasOperationStatus.cs
    │   │   │   ├── MirasRecommendedAction.cs
    │   │   │   └── RepositoryInfrastructureRecoveryStatus.cs
    │   │   ├── Implementations/
    │   │   │   ├── Flow.cs
    │   │   │   ├── Miras.cs
    │   │   │   ├── Operations.cs
    │   │   │   └── RepositoryInfrastructureRecoveryService.cs
    │   │   ├── Models/
    │   │   │   ├── MirasIssue.cs
    │   │   │   ├── MirasOperationResult.cs
    │   │   │   ├── MirasUserMessage.cs
    │   │   │   ├── RepositoryInfrastructureRecoveryRequest.cs
    │   │   │   └── RepositoryInfrastructureRecoveryResult.cs
    │   │   ├── Properties/
    │   │   │   ├── AssemblyInfo.cs
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── MarcusRunge.Mopr.Workbench.Services.Miras.csproj
    │   │   ├── MirasFactory.cs
    │   │   └── MirasImagingReleasePolicy.cs
    │   ├── Persistence/
    │   │   ├── Bases/
    │   │   │   └── PersistenceBase.cs
    │   │   ├── Configurations/
    │   │   │   ├── AuditableEntityConfigurationBase.cs
    │   │   │   ├── InstanceConfiguration.cs
    │   │   │   ├── MeasurementConfiguration.cs
    │   │   │   ├── RepositoryLocationConfiguration.cs
    │   │   │   ├── ReviewCommentConfiguration.cs
    │   │   │   ├── ReviewEventConfiguration.cs
    │   │   │   ├── ReviewParticipantConfiguration.cs
    │   │   │   ├── ReviewThreadConfiguration.cs
    │   │   │   ├── SeriesConfiguration.cs
    │   │   │   ├── StudyConfiguration.cs
    │   │   │   ├── UnrealObjectConfiguration.cs
    │   │   │   └── UserConfiguration.cs
    │   │   ├── Contexts/
    │   │   │   └── PersistenceDbContext.cs
    │   │   ├── Contracts/
    │   │   │   ├── IDicomImportPersistenceService.cs
    │   │   │   ├── IImagingSessionPersistenceService.cs
    │   │   │   ├── IImportedSeriesRepository.cs
    │   │   │   ├── IInstanceRepository.cs
    │   │   │   ├── IMeasurementRepository.cs
    │   │   │   ├── IPersistence.cs
    │   │   │   ├── IPersistenceBase.cs
    │   │   │   ├── IPersistenceDbContextFactory.cs
    │   │   │   ├── IPersistenceIntegrityService.cs
    │   │   │   ├── IRepository.cs
    │   │   │   ├── IRepositoryLocationRepository.cs
    │   │   │   ├── IReviewRepository.cs
    │   │   │   ├── ISeriesRepository.cs
    │   │   │   ├── IStudyCatalogRepository.cs
    │   │   │   ├── IStudyRepository.cs
    │   │   │   ├── IUnrealObjectRepository.cs
    │   │   │   ├── IUserRepository.cs
    │   │   │   ├── PersistenceConfiguration.cs
    │   │   │   ├── PersistenceConnectionTestResult.cs
    │   │   │   └── PersistenceMode.cs
    │   │   ├── Entities/
    │   │   │   ├── AuditableEntityBase.cs
    │   │   │   ├── Instance.cs
    │   │   │   ├── Measurement.cs
    │   │   │   ├── RepositoryLocation.cs
    │   │   │   ├── ReviewCommentEntity.cs
    │   │   │   ├── ReviewEventEntity.cs
    │   │   │   ├── ReviewParticipantEntity.cs
    │   │   │   ├── ReviewThreadEntity.cs
    │   │   │   ├── Series.cs
    │   │   │   ├── Study.cs
    │   │   │   ├── UnrealObject.cs
    │   │   │   └── User.cs
    │   │   ├── Enums/
    │   │   │   ├── PersistenceIntegrityEntityType.cs
    │   │   │   └── PersistenceIntegrityIssueType.cs
    │   │   ├── Implementations/
    │   │   │   ├── DicomImportPersistenceService.cs
    │   │   │   ├── ImagingSessionPersistenceService.cs
    │   │   │   ├── ImportedSeriesRepository.cs
    │   │   │   ├── InstanceRepository.cs
    │   │   │   ├── MeasurementRepository.cs
    │   │   │   ├── Persistence.cs
    │   │   │   ├── PersistenceDbContextFactory.cs
    │   │   │   ├── PersistenceIntegrityService.cs
    │   │   │   ├── RepositoryLocationRepository.cs
    │   │   │   ├── ReviewRepository.cs
    │   │   │   ├── SeriesRepository.cs
    │   │   │   ├── StudyCatalogRepository.cs
    │   │   │   ├── StudyRepository.cs
    │   │   │   ├── UnrealObjectRepository.cs
    │   │   │   └── UserRepository.cs
    │   │   ├── Migrations/
    │   │   │   ├── 20260903135102_InitialCreate.cs
    │   │   │   ├── 20260903135102_InitialCreate.Designer.cs
    │   │   │   ├── 20260916163148_AddUserActivationStatus.cs
    │   │   │   ├── 20260916163148_AddUserActivationStatus.Designer.cs
    │   │   │   ├── 20261003213804_AddUserOrganizationalIdentity.cs
    │   │   │   ├── 20261003213804_AddUserOrganizationalIdentity.Designer.cs
    │   │   │   ├── 20261101105405_AddDicomStudyAndSeriesMetadata.cs
    │   │   │   ├── 20261101105405_AddDicomStudyAndSeriesMetadata.Designer.cs
    │   │   │   ├── 20261117151209_AddMeasurementEntityId.cs
    │   │   │   ├── 20261117151209_AddMeasurementEntityId.Designer.cs
    │   │   │   ├── 20261128162712_AddMeasurementFrameIndex.cs
    │   │   │   ├── 20261128162712_AddMeasurementFrameIndex.Designer.cs
    │   │   │   ├── 20261204222942_AddReviewPersistence.cs
    │   │   │   ├── 20261204222942_AddReviewPersistence.Designer.cs
    │   │   │   ├── 20261205165031_AddReviewParticipants.cs
    │   │   │   ├── 20261205165031_AddReviewParticipants.Designer.cs
    │   │   │   └── PersistenceDbContextModelSnapshot.cs
    │   │   ├── Models/
    │   │   │   ├── Imaging/
    │   │   │   │   ├── ImagingMeasurementPersistenceChange.cs
    │   │   │   │   ├── ImagingSessionPersistenceSaveRequest.cs
    │   │   │   │   ├── ImagingSessionPersistenceSaveResult.cs
    │   │   │   │   └── PersistedImagingMeasurement.cs
    │   │   │   ├── Studies/
    │   │   │   │   ├── PersistedImportedSeries.cs
    │   │   │   │   ├── PersistedImportedSeriesInstance.cs
    │   │   │   │   ├── PersistedSeriesCatalogItem.cs
    │   │   │   │   └── PersistedStudyCatalogItem.cs
    │   │   │   ├── DicomImportPersistenceRequest.cs
    │   │   │   ├── PersistenceIntegrityIssue.cs
    │   │   │   ├── PersistenceIntegrityRequest.cs
    │   │   │   └── PersistenceIntegrityResult.cs
    │   │   ├── Properties/
    │   │   │   ├── AssemblyInfo.cs
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── Serialization/
    │   │   │   └── MeasurementDataSerializer.cs
    │   │   ├── MarcusRunge.Mopr.Workbench.Services.Persistence.csproj
    │   │   ├── PersistenceDbContextFactory.cs
    │   │   └── PersistenceFactory.cs
    │   ├── Repository/
    │   │   ├── Bases/
    │   │   │   └── RepositoryBase.cs
    │   │   ├── Contracts/
    │   │   │   ├── IDicomImportService.cs
    │   │   │   ├── IDicomRepositoryRepairService.cs
    │   │   │   ├── IDicomRepositoryService.cs
    │   │   │   ├── IRepository.cs
    │   │   │   ├── IRepositoryBase.cs
    │   │   │   ├── IRepositoryLocationValidationService.cs
    │   │   │   └── IRepositoryOperationsCoordinator.cs
    │   │   ├── Enums/
    │   │   │   ├── DicomImportFileSystemState.cs
    │   │   │   ├── DicomRepositoryIssueType.cs
    │   │   │   ├── ImportSourceType.cs
    │   │   │   └── RepositoryLocationValidationFailureKind.cs
    │   │   ├── Implementations/
    │   │   │   ├── DicomImportService.cs
    │   │   │   ├── DicomRepositoryRepairService.cs
    │   │   │   ├── DicomRepositoryService.cs
    │   │   │   ├── Repository.cs
    │   │   │   ├── RepositoryLocationValidationService.cs
    │   │   │   └── RepositoryOperationsCoordinator.cs
    │   │   ├── Models/
    │   │   │   ├── DicomImportFileInfo.cs
    │   │   │   ├── DicomImportFileSystemContext.cs
    │   │   │   ├── DicomImportProgress.cs
    │   │   │   ├── DicomImportRequest.cs
    │   │   │   ├── DicomImportResult.cs
    │   │   │   ├── DicomRepositoryFileIdentity.cs
    │   │   │   ├── DicomRepositoryFileIndexEntry.cs
    │   │   │   ├── DicomRepositoryIssue.cs
    │   │   │   ├── DicomRepositoryLocationRepairContext.cs
    │   │   │   ├── DicomRepositoryPathInfo.cs
    │   │   │   ├── DicomRepositoryRepairRequest.cs
    │   │   │   ├── DicomRepositoryRepairResult.cs
    │   │   │   └── RepositoryLocationValidationResult.cs
    │   │   ├── Properties/
    │   │   │   ├── AssemblyInfo.cs
    │   │   │   ├── Resources.de.resx
    │   │   │   └── Resources.resx
    │   │   ├── MarcusRunge.Mopr.Workbench.Services.Repository.csproj
    │   │   └── RepositoryFactory.cs
    │   └── Review/
    │       ├── Bases/
    │       │   └── ReviewBase.cs
    │       ├── Contracts/
    │       │   ├── IReview.cs
    │       │   ├── IReviewBase.cs
    │       │   ├── IReviewService.cs
    │       │   ├── IReviewWorkspaceService.cs
    │       │   └── IServiceI.cs
    │       ├── Implementations/
    │       │   ├── Review.cs
    │       │   ├── ReviewService.cs
    │       │   ├── ReviewWorkspaceService.cs
    │       │   └── ServiceI.cs
    │       ├── Properties/
    │       │   └── AssemblyInfo.cs
    │       ├── MarcusRunge.Mopr.Workbench.Services.Review.csproj
    │       └── ReviewFactory.cs
    └── Tests/
        ├── Contracts.Test/
        │   └── Models/
        │       └── Review/
        │           └── ReviewAuditContractTests.cs
        ├── Desktop.Test/
        │   ├── Application/
        │   │   ├── Administration/
        │   │   │   └── WindowsAdministrativeAuthorizationServiceTests.cs
        │   │   ├── Configuration/
        │   │   │   ├── ApplicationConfigurationStoreTests.cs
        │   │   │   ├── ApplicationConfigurationTests.cs
        │   │   │   ├── MachineConfigurationPathProviderTests.cs
        │   │   │   ├── MachineConfigurationProtectionServiceTests.cs
        │   │   │   ├── MachineConfigurationServiceTests.cs
        │   │   │   ├── SetupCompletionServiceTests.cs
        │   │   │   └── SystemAuditIdentityProviderTests.cs
        │   │   ├── Identity/
        │   │   │   └── OperatingSystemIdentityProviderTests.cs
        │   │   └── Startup/
        │   │       ├── ApplicationStartupRouteServiceTests.cs
        │   │       └── UserStartupRouteServiceTests.cs
        │   ├── ViewModels/
        │   │   └── MainWindowClosingGuardTests.cs
        │   ├── Views/
        │   │   └── MainWindowStatusLayoutTests.cs
        │   ├── MarcusRunge.Mopr.Workbench.Test.csproj
        │   ├── PersistenceConsistencyIncidentJournalTests.cs
        │   ├── PersistenceConsistencyIncidentRecorderTests.cs
        │   ├── PersistenceExceptionClassifierTests.cs
        │   ├── PersistenceIncidentResolutionServiceTests.cs
        │   ├── PersistenceIncidentStartupPolicyTests.cs
        │   ├── SingleInstanceCoordinatorTests.cs
        │   └── TestStartupDiagnostics.cs
        ├── Modules.Identity.Test/
        │   ├── ViewModels/
        │   │   └── UserProvisioningViewModelTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Modules.Identity.Test.csproj
        ├── Modules.Imaging.Test/
        │   ├── Behaviors/
        │   │   └── ViewportSliceNavigationTests.cs
        │   ├── Converters/
        │   │   └── EnumDescriptionValueConverterTests.cs
        │   ├── Infrastructure/
        │   │   └── Viewports/
        │   │       ├── AnnotationEditSessionTests.cs
        │   │       ├── AnnotationMeasurementDataTests.cs
        │   │       ├── AnnotationOverlayGeometryTests.cs
        │   │       ├── EllipseEditSessionTests.cs
        │   │       ├── EllipseInteractionCursorResolverTests.cs
        │   │       ├── EllipseMeasurementDataTests.cs
        │   │       ├── EllipseOverlayGeometryTests.cs
        │   │       ├── EllipseRoiStatisticsCalculatorTests.cs
        │   │       ├── FreehandMeasurementDataTests.cs
        │   │       ├── FreehandPointReducerTests.cs
        │   │       ├── PolygonEditSessionTests.cs
        │   │       ├── PolygonMeasurementDataTests.cs
        │   │       ├── PolygonOverlayGeometryTests.cs
        │   │       ├── PolygonRoiStatisticsCalculatorTests.cs
        │   │       ├── RectangleEditSessionTests.cs
        │   │       ├── RectangleInteractionCursorResolverTests.cs
        │   │       ├── RectangleOverlayGeometryTests.cs
        │   │       ├── RectangleRoiStatisticsCalculatorTests.cs
        │   │       ├── RoiDiameterCalculatorTests.cs
        │   │       └── ViewportImageGeometryTests.cs
        │   ├── Services/
        │   │   ├── AnnotationMeasurementFrameIsolationTests.cs
        │   │   ├── ImagingMeasurementChangeServiceTests.cs
        │   │   ├── ImagingMeasurementFrameIsolationTests.cs
        │   │   ├── ImagingMeasurementHydrationServiceTests.cs
        │   │   ├── ImagingMeasurementInstanceResolverTests.cs
        │   │   ├── ImagingMeasurementSessionStoreTests.cs
        │   │   ├── ImagingMeasurementTypeSelectionServiceTests.cs
        │   │   ├── PolygonMeasurementFrameIsolationTests.cs
        │   │   ├── PolygonMeasurementHydrationTests.cs
        │   │   ├── ViewportSliceSynchronizationCompatibilityServiceTests.cs
        │   │   └── ViewportSynchronizationServiceTests.cs
        │   ├── ViewModels/
        │   │   ├── AngleMeasurementBindingTests.cs
        │   │   ├── AnnotationEditorDialogViewModelTests.cs
        │   │   ├── AnnotationMeasurementDisplayTests.cs
        │   │   ├── AnnotationMeasurementViewModelTests.cs
        │   │   ├── EllipseMeasurementBindingTests.cs
        │   │   ├── EllipseMeasurementDisplayTests.cs
        │   │   ├── ImagingCommandBarCloseStudyTests.cs
        │   │   ├── ImagingCommandBarOpenUnsavedChangesTests.cs
        │   │   ├── ImagingCommandBarSaveGuardTests.cs
        │   │   ├── ImagingCommandBarSaveTests.cs
        │   │   ├── ImagingCommandBarViewModelTestContext.cs
        │   │   ├── ImagingCommandBarViewModelTests.cs
        │   │   ├── ImagingWorkbenchViewModelFixture.cs
        │   │   ├── MeasurementOverlayControlTests.cs
        │   │   ├── MultiFrameIntegrationRegressionTests.cs
        │   │   ├── PolygonIntegrationRegressionTests.cs
        │   │   ├── PolygonMeasurementCreationTests.cs
        │   │   ├── RectangleMeasurementBindingTests.cs
        │   │   ├── SeriesPanelViewModelTests.cs
        │   │   ├── UnsavedChangesDialogViewModelTests.cs
        │   │   ├── ViewportMeasurementInputTests.cs
        │   │   ├── ViewportMeasurementStateTests.cs
        │   │   ├── ViewportMeasurementViewModelTests.cs
        │   │   ├── ViewportSynchronizationContextMenuTests.cs
        │   │   ├── ViewportSynchronizationIntegrationTests.cs
        │   │   ├── ViewportSynchronizationSettingsViewModelTests.cs
        │   │   ├── ViewportTileMeasurementBindingTests.cs
        │   │   ├── ViewportTileMultiFrameTests.cs
        │   │   ├── ViewportTileStateChangeTests.cs
        │   │   ├── ViewportTileToolStateTests.cs
        │   │   ├── ViewportTileTransformTests.cs
        │   │   └── ViewportTransformStateTests.cs
        │   ├── Views/
        │   │   └── ImagingCommandBarLayoutTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Modules.Imaging.Test.csproj
        ├── Modules.Import.Test/
        │   ├── ViewModels/
        │   │   ├── ImportViewModelDriveSelectionTests.cs
        │   │   ├── ImportViewModelNetworkPathTests.cs
        │   │   └── ImportViewModelTestContext.cs
        │   └── MarcusRunge.Mopr.Workbench.Modules.Import.Test.csproj
        ├── Modules.Miras.Test/
        │   ├── ViewModels/
        │   │   ├── MirasActionRequiredViewModelTestContext.cs
        │   │   └── MirasActionRequiredViewModelTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Modules.Miras.Test.csproj
        ├── Modules.Review.Test/
        │   └── MarcusRunge.Mopr.Workbench.Modules.Review.Test.csproj
        ├── Modules.Setup.Test/
        │   ├── ViewModels/
        │   │   ├── AdministrationOverviewViewModelTests.cs
        │   │   ├── DatabaseAdministrationViewModelTests.cs
        │   │   ├── RepositoryAdministrationViewModelTests.cs
        │   │   ├── SecurityAdministrationViewModelTests.cs
        │   │   ├── SetupViewModelTests.cs
        │   │   ├── SystemCheckViewModelTests.cs
        │   │   └── UserAdministrationViewModelTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Modules.Setup.Test.csproj
        ├── Modules.Studies.Test/
        │   ├── ViewModels/
        │   │   ├── StudySelectionViewModelTestContext.cs
        │   │   └── StudySelectionViewModelTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Modules.Studies.Test.csproj
        ├── Services.Application.Test/
        │   ├── Identity/
        │   │   ├── CurrentUserAuditIdentityProviderTests.cs
        │   │   ├── UserProvisioningServiceTests.cs
        │   │   └── UserSignInServiceTests.cs
        │   ├── Import/
        │   │   ├── DicomImportServiceTestContext.cs
        │   │   ├── DicomImportServiceTests.cs
        │   │   ├── DicomImportSourceIntegrationTests.cs
        │   │   └── DicomImportSourceResolverTests.cs
        │   ├── RepositoryAdministration/
        │   │   └── RepositoryLocationAdministrationServiceTests.cs
        │   ├── RepositoryRecovery/
        │   │   └── RepositoryRecoveryActionServiceTests.cs
        │   ├── Studies/
        │   │   ├── ImportedSeriesLoadServiceTestContext.cs
        │   │   ├── ImportedSeriesLoadServiceTests.cs
        │   │   └── ImportedStudyLoadServiceTests.cs
        │   ├── SystemCheck/
        │   │   └── SystemCheckServiceTests.cs
        │   ├── UserAdministration/
        │   │   └── UserAdministrationServiceTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Services.Application.Test.csproj
        ├── Services.Core.Test/
        │   ├── ImagingSessionChangeTrackerTests.cs
        │   ├── ImagingSessionServiceTestContext.cs
        │   ├── ImagingSessionServiceTests.cs
        │   ├── ImagingStudyMultiSeriesTests.cs
        │   ├── ImagingStudyServiceTests.cs
        │   └── MarcusRunge.Mopr.Workbench.Services.Core.Test.csproj
        ├── Services.Miras.Test/
        │   ├── MarcusRunge.Mopr.Workbench.Services.Miras.Test.csproj
        │   ├── MirasFlowServiceTestContext.cs
        │   ├── MirasFlowServiceTests.cs
        │   ├── MirasImagingReleasePolicyTests.cs
        │   ├── MirasIssueMappingTests.cs
        │   ├── MirasLocalizationTests.cs
        │   ├── MirasServiceEdgeCaseTests.cs
        │   ├── MirasServiceTestContext.cs
        │   ├── MirasServiceTests.cs
        │   ├── RepositoryInfrastructureRecoveryServiceTestContext.cs
        │   └── RepositoryInfrastructureRecoveryServiceTests.cs
        ├── Services.Persistence.Test/
        │   ├── AngleMeasurementPersistenceTests.cs
        │   ├── AnnotationMeasurementPersistenceTests.cs
        │   ├── EllipseMeasurementPersistenceTests.cs
        │   ├── MarcusRunge.Mopr.Workbench.Services.Persistence.Test.csproj
        │   ├── MeasurementEntityIdentityTests.cs
        │   ├── PersistenceBaseTests.cs
        │   ├── PersistenceFixture.cs
        │   ├── PersistenceIntegrationTests.Angle.cs
        │   ├── PersistenceIntegrationTests.cs
        │   ├── PersistenceIntegrationTests.Helpers.cs
        │   ├── PersistenceIntegrationTests.ImportedSeries.cs
        │   ├── PersistenceIntegrationTests.UserSecurityIdentifier.cs
        │   ├── PolygonMeasurementPersistenceTests.cs
        │   ├── PriorityAttributes.cs
        │   ├── PriorityOrderer.cs
        │   ├── RectangleMeasurementPersistenceTests.cs
        │   └── ReviewRepositoryIntegrationTests.cs
        ├── Services.Repository.Test/
        │   ├── MarcusRunge.Mopr.Workbench.Services.Repository.Test.csproj
        │   ├── PriorityAttributes.cs
        │   ├── PriorityOrderer.cs
        │   ├── RepositoryFixture.cs
        │   ├── RepositoryIntegrationTests.Coordinator.cs
        │   ├── RepositoryIntegrationTests.cs
        │   ├── RepositoryIntegrationTests.Helpers.cs
        │   ├── RepositoryLocationValidationServiceTests.cs
        │   ├── RepositoryOperationsCoordinatorTests.cs
        │   ├── TestApplicationConfiguration.cs
        │   ├── TestRepositoryConfiguration.cs
        │   └── TestSecurityConfiguration.cs
        ├── Services.Review.Test/
        │   ├── MarcusRunge.Mopr.Workbench.Services.Review.Test.csproj
        │   ├── ReviewServiceTests.cs
        │   └── ReviewWorkspaceServiceTests.cs
        └── Test.Shared/
            ├── Application/
            │   └── TestApplicationLifetime.cs
            └── MarcusRunge.Mopr.Workbench.Test.Shared.csproj
```

### Main projects

- **Contracts:** technology-independent application, identity, imaging, geometry, measurement, and Unreal transfer contracts.
- **Core:** WPF and Prism infrastructure, shared events, base view models, and themes.
- **Desktop:** composition root, startup, Windows integration, single-instance coordination, global status presentation, and the main window.
- **Modules.Imaging:** viewport interaction, canonical geometry, transforms, synchronization, frame-aware measurements, overlays, command bar, and properties/series panels.
- **Modules.Identity, Import, Miras, Setup, and Studies:** feature-specific Prism presentation with isolated responsibilities.
- **Services.Application, Core, Dicom, Miras, Persistence, and Repository:** workflow orchestration, imaging state, DICOM processing, integrity assurance, durable state, and managed storage.
- **Test.Shared:** reusable test infrastructure.

## 7. Contracts Project

`MarcusRunge.Mopr.Workbench.Contracts` targets `.NET Standard 2.1` and defines the stable language shared across different runtime targets. It contains common models rather than WPF, SQL Server, Prism, or repository implementations.

The imaging change contracts are:

- `IImagingSessionChange`: common representation of a persistable change.
- `ImagingSessionChange`: immutable change record combining identity, state, and typed payload.
- `ImagingSessionChangeIdentity`: identifies entity type, `EntityId`, study, optional series, and optional SOP instance.
- `ImagingMeasurementChangeData`: measurement-specific payload used by the generic session-change pipeline.
- `ImagingSessionChangeState`: `Created`, `Modified`, or `Deleted`.

Measurement models include length, angle, annotation, area, ellipse, freehand, point, polygon, rectangle, 3D ROI, segmentation, and volume data. Their presence defines a durable contract vocabulary, not a claim that every corresponding UI tool is implemented.

Geometry contracts such as `Point2D` and `Point3D` are presentation-independent. Shared models also include `StudyInfo`, `SeriesInfo`, `ImagingViewportState`, `ViewportDescriptor`, and DICOM tag information.

## 8. Core Architecture

The core imaging services provide one coordinated state model:

- `IImagingSessionChangeTracker` records typed changes, merges successive changes for the same identity, exposes dirty state, and clears accepted or discarded work.
- `IImagingSessionService` is the central session facade. It owns the active session boundary and exposes pending changes to save/discard workflows.
- `IImagingStudyService` loads and releases the active study and coordinates study-level state.
- `IImagingViewportService` owns viewport descriptors and mutable viewport state.
- `IImagingViewportSelectionService` owns the active viewport independently of the visible view.
- `IImagingToolService` owns the selected imaging interaction tool.
- `IImagingWindowLevelService` owns window/level values and presets.
- `IImagingLayoutService` owns the current viewport layout.
- `IImagingSelectionService` owns series selection used by the imaging workflow.

These services avoid view-model-to-view-model communication and provide deterministic lifecycle points for opening, saving, discarding, switching, and closing an examination.

## 9. Prism Modules

### Identity

**Purpose:** establish a valid local MOPR user after machine setup.  
**Views:** `UserProvisioningView`, `UserBlockedView`, `IdentityUnavailableView`.  
**View models:** matching provisioning, blocked-user, and unavailable-identity view models.  
**Boundary:** consumes application identity services; does not call Windows identity APIs or persistence directly.

### Setup

**Purpose:** initial workstation setup and later protected administration.  
**Views:** setup steps plus administration overview, database, repository, security, user, and system-check views.  
**View models:** `SetupViewModel` and dedicated administration view models.  
**Boundary:** owns presentation and navigation; privileged application services repeat authorization at write boundaries.

### Import

**Purpose:** choose an import source, start import, show progress, cancellation, and result classification.  
**Views:** `ImportView`.  
**View models:** `ImportViewModel`, `ImportSourceViewModel`, `ImportDriveItemViewModel`, and `ImportResultViewModel`.  
**Boundary:** uses `IApplication → IImportService`; it does not parse DICOM, mount media, write repository files, or persist records.

### Studies

**Purpose:** reopen imported examinations.  
**Views:** `StudySelectionView`.  
**View models:** `StudySelectionViewModel`, `StudyItemViewModel`, and `SeriesItemViewModel`.  
**Boundary:** consumes study-catalog and imported-series application services.

### MIRAS

**Purpose:** explain integrity findings and required action without exposing unnecessary technical details.  
**Views:** `MirasActionRequiredView`.  
**View models:** `MirasActionRequiredViewModel` and `MirasIssueItemViewModel`.  
**Boundary:** presents MIRAS results and release decisions; technical checking and recovery remain in services.

### Review

**Purpose:** coordinate multidisciplinary review of persisted imaging subjects without exposing Persistence or DICOM infrastructure to presentation code.

**Views:** `ReviewCenterView`, `ReviewCenterWindow`, and the imaging-side review creation dialog.

**View models:** `ReviewCenterViewModel` plus the imaging review entry and creation view models.

**Boundary:** consumes `Services.Review`, application study loading, and `IReviewSubjectNavigationService`. Review comments, participants, assignment, state changes, and typed audit events are persisted atomically. Timeline selection and comment selection stay synchronized, while subject navigation reopens the referenced study and selects the correct series, SOP instance, frame, and measurement.

### Imaging

**Purpose:** present the imaging workbench and all viewport interaction.  
**Views:** workbench, command bar, image viewer, series panel, properties panel, unsaved-changes dialog, layout host, and viewport tile.  
**View models:** workbench, command bar, series/properties, viewport tile, transforms, measurements, pixel hover, and unsaved-change decisions.  
**Boundary:** UI interaction is translated into core and application services. Durable measurement changes pass through the centralized session-change pipeline.

All WPF views keep code-behind limited to the constructor and `InitializeComponent()` unless a behavior cannot technically provide the required WPF integration.

## 10. Imaging Architecture

### Rendering pipeline

The active study supplies series and instance information. A viewport references the selected series and current slice. `Services.Dicom` loads image-frame data, while the imaging module creates the WPF presentation and overlays. Window/level, slice, and transform state are kept separate so that changing one concern does not recreate unrelated state.

### Window/Level

`IImagingWindowLevelService` centralizes values and presets. Interactive dragging is handled by viewport interaction logic, then propagated through the shared service. Rendering is throttled so rapid pointer input does not force an unbounded sequence of expensive renders.

### Slice navigation

`ViewportSliceNavigation` translates wheel and interaction requests into bounded slice changes. The viewport resolves the corresponding instance/frame, updates hover and measurement context, and schedules rendering. Navigation tests cover direction, bounds, and interaction behavior.

### Zoom and pan

Zoom and pan are stored in `ViewportTransformState`. They affect image placement through the canonical geometry pipeline rather than a second ad-hoc transform. Tests cover transform state and viewport integration.

### Measurement architecture

Length, angle, rectangle, ellipse, polygon, and freehand measurements use canonical image coordinates and the same frame-aware lifecycle. `IImagingMeasurementContext` associates each measurement with the active study, series, SOP instance, and frame index. `IImagingMeasurementInstanceResolver` resolves durable instance identity. `IImagingMeasurementChangeService` converts UI operations into typed session changes. `IImagingMeasurementHydrationService` recreates persisted measurements when a study is loaded.

Angle measurement remains one durable measurement type. `AngleMeasurementData` stores the same three points for both display modes and persists `AngleMeasurementMode.Inner` or `AngleMeasurementMode.Reflex` in the existing JSON payload. The inner angle is canonical; the reflex value is derived as `360° - InnerAngle`, with 180° remaining 180°. `AngleOverlayGeometry` and `MeasurementOverlayControl` draw the matching small or large arc. Inner angles use cyan; reflex angles use amber.

The overlay follows both collection changes and property changes on the currently displayed measurement instances. When a viewport replaces its frame-bound measurement collection, obsolete subscriptions are removed and the new collection is observed. This keeps rendering reactive without cloning measurements or introducing a second overlay path.

### Session store

`IImagingMeasurementSessionStore` keeps hydrated and newly created measurements associated with their instance during the active session. It is not the durable database. Persistence is performed only through the session-save workflow.

### Session Change Management

The generic change tracker is the authoritative dirty-state mechanism. Measurement creation, modification, and deletion are registered by stable identity. The command bar and application closing guard inspect this state before destructive lifecycle transitions.

### Frame cache

The viewport maintains a bounded in-memory DICOM frame cache and an order queue. Repeated slice access can reuse decoded frames instead of reopening the same file. The cache is cleared when its owning viewport/study context is released.

### Render throttling

A dispatcher timer with a 40 ms interval coalesces rapid render requests. This protects the WPF dispatcher during windowing and slice interaction while still providing responsive visual feedback.

### Multi-viewport architecture

Layouts and viewport contents are distinct. A layout determines which viewport descriptors are visible; each viewport owns its series assignment, slice, window/level state, transform, hover, and overlays. Viewport selection is centralized, which lets the command bar target one viewport without direct references to controls.

## 11. Canonical Transformation System

There is exactly one image-placement and coordinate-transformation architecture:

```text
ViewportImageGeometryCalculator
                ↓
      ViewportImageGeometry
                ↓
      ViewportImagePlacement
```

`ViewportImageGeometryCalculator` derives the fitted image geometry from image size and viewport size. `ViewportImageGeometry` represents the canonical mapping data. `ViewportImagePlacement` applies the current zoom and pan to determine the final on-screen placement.

The same system is used for:

- pixel hover and image-coordinate lookup
- zoom centered on the current interaction position
- pan displacement
- measurement endpoint display
- conversion between viewport and image coordinates

This is an invariant, not merely a reuse preference. A second coordinate conversion path would cause overlays, hover values, and the rendered image to drift apart after zoom or pan.

## 12. Session Change Management

Session change management centralizes all persistable imaging edits. A change has a stable identity, a state, and typed data.

```text
Imaging UI operation
        ↓
feature change adapter
        ↓
IImagingSessionChangeTracker
        ↓
IImagingSessionService
        ↓
IImagingSessionApplicationService
        ↓
IImagingSessionPersistenceService
        ↓
Entity Framework Core transaction
```

### Change states

- `Created`: the entity exists only in the current session until saved.
- `Modified`: an already durable entity has changed.
- `Deleted`: a durable entity is removed when the session is saved.

Successive operations for the same identity are merged. A created item that is then modified remains `Created`; a created item that is deleted can disappear from the pending set; a durable item modified and then deleted becomes `Deleted`.

`Measurement.EntityId` is the stable identifier that connects the in-memory measurement, session change, and persistence entity. It is independent of viewport object identity and survives save and reload.

### Lifecycle protection

- **Save:** sends the current change set through the application facade and persistence service; only accepted changes are cleared.
- **Discard:** clears pending changes and restores the session from durable state or closes the affected context.
- **Close protection:** closing an active study prompts when changes are pending.
- **Study-switch protection:** opening another study cannot silently replace a dirty session.
- **Application-exit protection:** `WindowClosingGuardBehavior` delegates to `IWindowClosingGuard`; shutdown continues only after save, discard, or explicit cancellation handling.

The architecture is generic so that later findings, reports, annotations, segmentations, and validated 3D artifacts can use the same lifecycle instead of creating parallel save logic.

## 13. DICOM Import

The import path is:

```text
Modules.Import
      ↓
Services.Application
      ↓
Services.Repository ──→ Services.Persistence
      ↓                       ↑
Services.Dicom ───────────────┘
```

Supported operational sources are local directories, ready removable drives, ready optical drives, mapped drives, direct UNC network shares, and mounted virtual drives. Drive discovery is asynchronous and progressive; each inspected drive can appear without waiting for slow or unavailable media.

UNC paths are validated explicitly as network shares. The selected path is checked again when import begins because availability can change between selection and execution.

ISO files are recognized but are not mounted by MOPR. The user must mount the image in Windows and select the resulting virtual drive.

Import classification distinguishes newly imported files, already existing files, other skipped files, invalid input, failures, and cancellation. A repeat import with zero new files is reported as no new image data, not as a new successful import.

Repository and persistence operations form one coordinated workflow. If persistence fails after files were placed, compensation removes or rolls back incomplete repository work. Import does not leave a successful UI result while only half of the durable state exists.

## 14. MIRAS

MIRAS is the **Medical Image Recovery and Assurance System**. Its purpose is to verify that persistence and managed DICOM repository state are safe enough for continued use and to present required action in user-oriented language.

The regular flow is:

```text
startup or explicit check
        ↓
MIRAS flow coordination
        ↓
persistence and repository verification
        ↓
issue mapping and operation classification
        ↓
release policy
        ↓
continue, continue with notice, or require action
```

`MirasFlowState` describes execution: `Idle`, `Running`, `Completed`, `Canceled`, or `Failed`. `MirasOperationStatus` describes the result: `Completed`, `CompletedWithIssues`, `Blocked`, `Incomplete`, or `Failed`. The flow may therefore complete normally while the returned operation status is blocked.

Issues have type, state, alert level, recommended action, user message, and separate technical diagnostics. User messages avoid raw paths, exceptions, and database details where these do not help the user decide what to do.

MIRAS checks do not silently repair repository data. Recovery actions are explicit and use dedicated services. Repository problems do not block all work when a safely usable remainder exists. A finding acknowledged only for the current session is shown again on the next start until its cause is actually resolved. Persistence transaction failures that also fail rollback are recorded in a local, database-independent incident journal under the current Windows user profile. The incident stores only a stable key, sanitized operation name, UTC timestamps, and an occurrence count. It is re-evaluated on every startup, routes fail-safe to **MIRAS action required**, and is removed only after MIRAS completes with no issues and no technical errors.

`MirasImagingReleasePolicy` decides whether imaging may continue from the classified result. Unreal artifacts are outside MIRAS integrity processing and may only be created later from fully validated DICOM and persistence data.

## 15. Studies Module

The Studies module is the user-facing entry point for reopening imported examinations.

### Study catalog

`IStudyCatalogService` reads presentation-safe study and series catalog items through persistence repositories. `StudySelectionViewModel` presents studies and their series without exposing EF entities.

### Study loading

The selection view validates the chosen study and selected series. The application service builds an imported-study load result and passes the data into the core imaging study service.

### Imported series loading

`IImportedSeriesLoadService` resolves persisted series and their instances, including managed repository paths required by the imaging pipeline. The selected series must belong to one study. Loading supports multiple series in the same examination and keeps repository/persistence access out of the module.

## 16. Current Imaging Feature Matrix

| Feature | Status | Notes |
|---|---|---|
| DICOM grayscale display | Implemented | Metadata, frame access, grayscale data, and viewport presentation |
| Series grouping | Implemented | Based on `SeriesInstanceUID` |
| Multi-viewport assignment | Implemented | Separate series and display state |
| Window/Level presets and interaction | Implemented | Central service with render throttling |
| Slice navigation | Implemented | Bounded navigation and frame reuse |
| Multi-frame DICOM | Implemented | Frame-aware navigation, caching, hydration, and measurement isolation |
| Zoom and pan | Implemented | Canonical placement and transform state |
| Rotation | Implemented | 90°, 180°, and 270° through the canonical transformation system |
| Horizontal and vertical mirror | Implemented | Shared image and overlay transform pipeline |
| Viewport synchronization | Implemented | Compatible slice/frame, window/level, zoom, pan, rotation, and mirror synchronization |
| Pixel hover | Implemented | Shared coordinate conversion |
| Length measurement | Implemented | Pixel spacing, frame binding, persistence, and hydration |
| Inner- and reflex-angle measurement | Implemented | One `MeasurementType.Angle` contract with persisted mode |
| Rectangle ROI | Implemented | Resize, rotate, move, statistics, persistence, and hydration |
| Ellipse ROI | Implemented | Resize, rotate, move, statistics, persistence, and hydration |
| Polygon ROI | Implemented | Vertex editing, move, statistics, persistence, and hydration |
| Freehand ROI | Implemented | Continuous drawing, point reduction, vertex editing, move, persistence, and hydration |
| ROI diameter metrics | Implemented | Minimum, maximum, and mean Feret diameter plus equivalent circular diameter |
| Professional ROI cursors | Implemented | Central multi-resolution cursor assets for DPI-aware interaction |
| Measurement persistence | Implemented | Stable `EntityId`, frame index, save/discard, reload, and guards |
| Session change tracking | Implemented | `Created`, `Modified`, and `Deleted` merge semantics |
| Close/study-switch/exit protection | Implemented | Unsaved-change decisions protect transitions |
| Responsive command bar | Implemented | Common scrollable command collection |
| Responsive properties panel | Implemented | Localized ROI details with adaptive label/value columns |
| Global application status | Implemented | Prism event routing to the desktop footer |
| Annotation | Implemented | Localized editor, frame-aware binding, persistence, hydration, properties, and review navigation |
| Review workspace | Implemented | Participants, opt-in, assignment, comments, state transitions, typed audit events, and subject navigation |
| Persistence exception hardening | Implemented | Stable operation boundaries, exactly-once reporting, cancellation/concurrency handling, and rollback classification |
| Durable MIRAS consistency incidents | Implemented | Local deduplicated journal, startup re-evaluation, fail-safe routing, and verified resolution |
| DICOM patient-coordinate mapping | Planned | Image-coordinate measurements remain canonical until this package |
| Dynamic application localization | Planned | Current English/German resources remain static at runtime |
| Segmentation | Long-term | Requires a validated workflow |
| 3D/Unreal artifacts | Long-term | Gated by validated source data |

## 17. Testing

The solution uses isolated unit tests and infrastructure-focused integration tests.

- **Desktop.Test:** single-instance coordination, machine configuration, DPAPI protection, setup completion, Windows authorization and identity, startup routing, window-closing protection, global status routing, Persistence exception classification, durable incident recording/startup policy/resolution, and responsive footer layout.
- **Modules.Identity.Test:** provisioning presentation and identity state.
- **Modules.Imaging.Test:** command-bar lifecycle and responsive layout, viewport tools and transforms, synchronization, slice/frame navigation, multi-frame regressions, canonical geometry, length and angle calculations, reflex-arc rendering, overlay subscription lifetimes, hydration, and session-store behavior.
- **Modules.Import.Test:** drive selection, UNC entry, source presentation, and cancellation-sensitive view-model behavior.
- **Modules.Miras.Test:** action-required presentation and issue items.
- **Modules.Setup.Test:** setup mode plus database, repository, security, user, and system-check administration view models.
- **Modules.Studies.Test:** study and series selection behavior.
- **Services.Application.Test:** identity, import resolution and orchestration, repository administration and recovery, study loading, system checks, and user administration.
- **Services.Core.Test:** session-change merge semantics, session service behavior, study loading, and multi-series coordination.
- **Services.Miras.Test:** flow state, concurrency, cancellation, shutdown, issue mapping, localization, release policy, recovery, and edge cases.
- **Services.Persistence.Test:** EF Core integration, identities, measurement `EntityId`, imported metadata, users, review aggregate tracking, participant/update regressions, typed audit persistence, centralized exception boundaries, transactional persistence, angle-mode JSON compatibility, and measurement round-trips.
- **Services.Repository.Test:** import and repair integration, location validation, coordinator serialization, and compensation.
- **Test.Shared:** common fixtures and application lifetime test support.

Unit tests isolate service and view-model behavior. Integration tests exercise actual EF Core mappings, migrations/models, repository file operations, compensation, and cross-service invariants. Tests requiring local infrastructure may have additional environment prerequisites, but ordinary unit suites must remain runnable without production data.

## 18. Build Requirements

Requirements:

- Windows 10 or Windows 11
- .NET 11 SDK selected by `global.json`
- C# `LangVersion` set to `latest` by the projects
- Visual Studio with the **.NET desktop development** workload
- SQL Server LocalDB for the default desktop persistence configuration

Run commands from the `Wpf` directory:

```powershell
dotnet restore .\MarcusRunge.Mopr.Workbench.slnx
dotnet build .\MarcusRunge.Mopr.Workbench.slnx --configuration Debug
dotnet test .\MarcusRunge.Mopr.Workbench.slnx --configuration Debug
```

Run the desktop application:

```powershell
dotnet run --project .\MarcusRunge.Mopr.Workbench\Desktop\MarcusRunge.Mopr.Workbench.csproj --configuration Debug
```

The solution's PowerShell helper scripts are optional. If a local execution policy blocks unsigned scripts, invoke a script explicitly with `powershell -NoProfile -ExecutionPolicy Bypass -File <path>` rather than changing the system-wide execution policy.

## 19. Roadmap

### Next

1. DICOM patient-coordinate mapping
2. Dynamic application localization
3. Setup module administrative-mode follow-up and broader application/database configuration workflows

### Recently Completed

- persistent Annotation editing, frame isolation, hydration, and review navigation
- complete Review workspace with participants, assignment, comments, state transitions, and bidirectional audit timeline selection
- Review subject navigation across study, series, SOP instance, frame, and measurement boundaries
- Persistence aggregate-tracking hardening and exactly-once exception reporting
- transaction rollback classification and durable local MIRAS consistency incidents
- MIRAS startup re-evaluation and safe incident resolution after clean integrity verification
- restored SingleInstanceCoordinator regression coverage
- Rectangle, ellipse, polygon, and freehand ROI tools
- continuous freehand drawing with point-distance filtering and Ramer-Douglas-Peucker reduction
- ROI selection, move, resize, rotation where applicable, and vertex editing
- centralized area statistics and properties-panel presentation
- minimum, maximum, and mean Feret diameters plus equivalent circular diameter
- multi-resolution professional ROI cursor assets
- persisted Freehand ROI hydration through `MeasurementType.Freehand = 10`
- responsive properties-panel label/value layout
- rotation, mirroring, compatible viewport synchronization, and multi-frame DICOM navigation

### Mid-Term

- findings and reporting contracts using the centralized save/discard lifecycle
- richer synchronized comparative viewing and multi-series layouts
- performance profiling for large series and cache policies

### Long-Term

- validated segmentation workflows
- local-only machine learning
- volumetric reconstruction and derived 3D models
- Unreal integration for artifacts created only from fully validated DICOM and persistence data
- deployment hardening, backup/restore procedures, and clinical validation if the product scope changes

Every new persistable imaging feature must include typed change tracking, save/discard behavior, close/study-switch/exit protection, persistence, hydration, frame-aware isolation, synchronization compatibility, and tests. No feature may introduce a second session lifecycle, measurement persistence path, overlay architecture, or image-transformation system.

## Localization

Each project owns English `Properties/Resources.resx` and German `Properties/Resources.de.resx` resources for its responsibility. C# accesses the generated `Properties.Resources` class; XAML uses the generated static resource properties. Localized enums use `EnumDescriptionTypeConverter` and `LocalizedDescription`.

## Privacy and Operational Safety

MOPR processes medical images and identity data locally. Deployments remain responsible for Windows access control, database and repository permissions, encryption and backup policy, retention, recovery testing, and applicable data-protection requirements. Application identity and auditing complement operating-system security; they do not replace it.

Repository inspection and repair are separate operations. MIRAS reports integrity findings and required actions, while repair remains explicit. The application may continue in a safe reduced mode when a finding does not affect the data required for the current task.

## License

See [LICENSE](LICENSE).
