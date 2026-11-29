# MOPR

<p align="left">
  <img src="Wpf/MarcusRunge.Mopr.Workbench/Desktop/Assets/mopr.png" alt="MOPR Logo" width="300">
</p>

**Medical Observation & Projection Renderer**

MOPR is a local-first Windows workbench for importing, validating, organizing, and viewing DICOM CT and MRI data. The solution separates presentation, application orchestration, imaging coordination, DICOM processing, persistence, repository operations, and integrity assurance so that each responsibility has one clear owner.

> **Project status:** Active development  
> **Documentation snapshot:** 2026-11-29  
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
- global application status routing from feature modules into the desktop footer without module-to-shell coupling
- protected initial setup and a separate administrative mode
- MIRAS checks, issue classification, user-oriented messages, and controlled recovery actions
- English default resources and German localization

All medical-image processing and all planned machine-learning work are local. Cloud AI is outside the intended architecture. DICOM content, identities, audit information, configuration, and derived data remain under the control of the deployment.

## 2. Current Status

The following areas are implemented in the 2026-11-29 snapshot:

- startup routing, Windows identity resolution, initial user provisioning, and single-instance handling
- protected setup administration, DICOM import, study catalog, and imported-series loading
- MIRAS integration, integrity classification, release policy, and explicit recovery
- canonical image placement for hover, measurements, zoom, pan, rotation, and mirroring
- slice and frame navigation with bounded caching and render throttling
- compatible viewport synchronization without copying measurements between viewports
- single-frame and multi-frame DICOM presentation with SOP-instance and frame-index-aware measurement binding
- persistent length, inner-angle, and reflex-angle measurements
- one `MeasurementType.Angle` contract and one JSON persistence path for inner and reflex modes
- cyan inner-angle and amber reflex-angle overlays with mode-consistent arcs, labels, and properties-panel selection
- centralized session change tracking with save, discard, close, study-switch, and exit protection
- application-wide status publication through `GlobalStatusChangedEvent` into the desktop footer
- responsive imaging command bar with synchronization in the common command collection

The next imaging work package is Rectangle ROI. Ellipse ROI, Polygon ROI, Freehand ROI, Annotation, and dynamic application localization remain planned follow-up work. Contract presence alone is not treated as an implemented user-facing feature.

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

Generated output such as `bin`, `obj`, `.vs`, `TestResults`, compiler-generated files, and user-specific project files is intentionally omitted.

```text
Wpf/
├── Clean-BuildArtifacts.ps1
├── Export-MoprSourceCode.ps1
├── Repair-GermanResourceEncoding.ps1
├── global.json
├── MarcusRunge.Mopr.Workbench.slnx
└── MarcusRunge.Mopr.Workbench/
    ├── Contracts/
    │   ├── Application/
    │   ├── Enums/
    │   │   ├── AngleMeasurementMode.cs
    │   │   └── MeasurementType.cs
    │   ├── Imaging/
    │   ├── Models/
    │   │   ├── Geometry/
    │   │   └── Measurements/
    │   │       ├── AngleMeasurementData.cs
    │   │       ├── LengthMeasurementData.cs
    │   │       └── RectangleMeasurementData.cs
    │   └── Properties/
    ├── Core/
    │   ├── Events/
    │   │   └── GlobalStatusChangedEvent.cs
    │   ├── Mvvm/
    │   └── Themes/
    │       └── WorkbenchTheme.xaml
    ├── Desktop/
    │   ├── Application/
    │   ├── Assets/
    │   │   ├── mopr.ico
    │   │   └── mopr.png
    │   ├── Behaviors/
    │   ├── ViewModels/
    │   │   └── MainWindowViewModel.cs
    │   └── Views/
    │       └── MainWindow.xaml
    ├── Modules/
    │   ├── Identity/
    │   ├── Imaging/
    │   │   ├── Behaviors/
    │   │   ├── Infrastructure/Viewports/
    │   │   │   ├── AngleOverlayGeometry.cs
    │   │   │   ├── ViewportImageGeometry.cs
    │   │   │   ├── ViewportImageGeometryCalculator.cs
    │   │   │   └── ViewportImagePlacement.cs
    │   │   ├── Services/
    │   │   ├── ViewModels/
    │   │   └── Views/Viewports/
    │   │       └── MeasurementOverlayControl.cs
    │   ├── Import/
    │   ├── Miras/
    │   ├── Setup/
    │   └── Studies/
    ├── Services/
    │   ├── Application/
    │   ├── Core/
    │   ├── Dicom/
    │   ├── Miras/
    │   ├── Persistence/
    │   │   ├── Configurations/
    │   │   ├── Contexts/
    │   │   ├── Entities/
    │   │   ├── Implementations/
    │   │   ├── Migrations/
    │   │   └── Serialization/
    │   │       └── MeasurementDataSerializer.cs
    │   └── Repository/
    └── Tests/
        ├── Desktop.Test/
        │   └── Views/MainWindowStatusLayoutTests.cs
        ├── Modules.Identity.Test/
        ├── Modules.Imaging.Test/
        │   ├── Services/
        │   ├── ViewModels/
        │   │   ├── AngleMeasurementBindingTests.cs
        │   │   ├── MeasurementOverlayControlTests.cs
        │   │   └── MultiFrameIntegrationRegressionTests.cs
        │   └── Views/ImagingCommandBarLayoutTests.cs
        ├── Modules.Import.Test/
        ├── Modules.Miras.Test/
        ├── Modules.Setup.Test/
        ├── Modules.Studies.Test/
        ├── Services.Application.Test/
        ├── Services.Core.Test/
        ├── Services.Miras.Test/
        ├── Services.Persistence.Test/
        │   ├── AngleMeasurementPersistenceTests.cs
        │   └── PersistenceIntegrationTests.Angle.cs
        ├── Services.Repository.Test/
        └── Test.Shared/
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

Length and angle measurements use canonical image coordinates and the same frame-aware lifecycle. `IImagingMeasurementContext` associates each measurement with the active study, series, SOP instance, and frame index. `IImagingMeasurementInstanceResolver` resolves durable instance identity. `IImagingMeasurementChangeService` converts UI operations into typed session changes. `IImagingMeasurementHydrationService` recreates persisted measurements when a study is loaded.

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

MIRAS checks do not silently repair repository data. Recovery actions are explicit and use dedicated services. Repository problems do not block all work when a safely usable remainder exists. A finding acknowledged only for the current session is shown again on the next start until its cause is actually resolved.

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
| Inner-angle measurement | Implemented | Three points, small cyan arc, persistence, and hydration |
| Reflex-angle measurement | Implemented | Same `MeasurementType.Angle`, persisted mode, large amber arc, and reactive overlay |
| Measurement persistence | Implemented | Stable `EntityId`, frame index, save/discard, reload, and guards |
| Session change tracking | Implemented | `Created`, `Modified`, and `Deleted` merge semantics |
| Close/study-switch/exit protection | Implemented | Unsaved-change decisions protect transitions |
| Responsive command bar | Implemented | Common scrollable command collection |
| Global application status | Implemented | Prism event routing to the desktop footer |
| Rectangle ROI | Next work package | Reuses the existing measurement lifecycle and geometry |
| Ellipse, Polygon, and Freehand ROI | Planned | Follow-up ROI tools |
| Annotation | Planned | Must use centralized change tracking and persistence |
| Segmentation | Long-term | Requires a validated workflow |
| 3D/Unreal artifacts | Long-term | Gated by validated source data |

## 17. Testing

The solution uses isolated unit tests and infrastructure-focused integration tests.

- **Desktop.Test:** single-instance coordination, machine configuration, DPAPI protection, setup completion, Windows authorization and identity, startup routing, window-closing protection, global status routing, and responsive footer layout.
- **Modules.Identity.Test:** provisioning presentation and identity state.
- **Modules.Imaging.Test:** command-bar lifecycle and responsive layout, viewport tools and transforms, synchronization, slice/frame navigation, multi-frame regressions, canonical geometry, length and angle calculations, reflex-arc rendering, overlay subscription lifetimes, hydration, and session-store behavior.
- **Modules.Import.Test:** drive selection, UNC entry, source presentation, and cancellation-sensitive view-model behavior.
- **Modules.Miras.Test:** action-required presentation and issue items.
- **Modules.Setup.Test:** setup mode plus database, repository, security, user, and system-check administration view models.
- **Modules.Studies.Test:** study and series selection behavior.
- **Services.Application.Test:** identity, import resolution and orchestration, repository administration and recovery, study loading, system checks, and user administration.
- **Services.Core.Test:** session-change merge semantics, session service behavior, study loading, and multi-series coordination.
- **Services.Miras.Test:** flow state, concurrency, cancellation, shutdown, issue mapping, localization, release policy, recovery, and edge cases.
- **Services.Persistence.Test:** EF Core integration, identities, measurement `EntityId`, imported metadata, users, integrity behavior, angle-mode JSON compatibility, and inner/reflex round-trips.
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

1. Rectangle ROI using the existing measurement, overlay, frame-binding, persistence, hydration, and session-change infrastructure
2. Ellipse ROI
3. Polygon ROI
4. Freehand ROI
5. Annotation
6. Dynamic application localization

### Recently Completed

- rotation and horizontal/vertical mirroring through the canonical transformation system
- compatible viewport synchronization
- multi-frame DICOM navigation and frame identity
- persistent inner-angle and reflex-angle measurement without a second measurement type or persistence path
- responsive command-bar layout and shell-level global status presentation

### Mid-Term

- richer ROI editing and measurement manipulation
- synchronized comparative viewing and richer multi-series layouts
- reporting and findings contracts using the centralized save/discard lifecycle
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
