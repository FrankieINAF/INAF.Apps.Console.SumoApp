# Technical Report — `SumoApp`

**Version:** 1.0 
**Date**: 2024
**Target Framework**: .NET 10.0
**Project Type:** Console App
**Author**: Francesco Carraro

## 1. Scope
This report documents the current solution opened in `G:\Projects\INAF\Apps\Console\INAF.Apps.Console.SumoApp\`.

The solution is centered on a .NET 10 console application, `SumoApp`, which orchestrates a two-phase processing workflow for spectral/qube data:
- **Phase 1**: histogram and scatter-plot generation, density analysis, clustering, and merged visual outputs.
- **Phase 2**: raster generation from phase-1 cluster information and optional average-profile extraction from a secondary data qube.

## 2. Solution inventory
All projects target `net10.0`, have nullable reference types enabled, and use implicit global usings.

| Project | Type | Role |
|---|---|---|
| `SumoApp\SumoApp.csproj` | Console app | Entry point, CLI parsing, configuration loading, dependency injection, workflow orchestration |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Sumo\INAF.Libraries.Net.Sumo\INAF.Libraries.Net.Sumo.csproj` | Class library | Core Sumo domain logic for phase 1 and phase 2 |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.ConsoleAppsCommon\INAF.Libraries.Net.ConsoleAppsCommon\INAF.Libraries.Net.ConsoleAppsCommon.csproj` | Class library | Shared models and settings-validation helpers for console apps |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Data.Readers\INAF.Libraries.Net.Data.Readers\INAF.Libraries.Net.Data.Readers.csproj` | Class library | ENVI/header/data readers and file access helpers |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Log\INAF.Libraries.Net.Log\INAF.Libraries.Net.Log.csproj` | Class library | Logging abstraction used by the app and libraries |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Data\INAF.Libraries.Net.Data\INAF.Libraries.Net.Data.csproj` | Class library | Core data abstractions |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Math\INAF.Libraries.Net.Math\INAF.Libraries.Net.Math.csproj` | Class library | Clustering, statistics, and math helpers |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Extensions\INAF.Libraries.Net.Extensions\INAF.Libraries.Net.Extensions.csproj` | Class library | General extensions |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Data.Extensions\INAF.Libraries.Net.Data.Extensions\INAF.Libraries.Net.Data.Extensions.csproj` | Class library | Data-oriented extensions |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.Parallelization\INAF.Libraries.Net.Parallelization\INAF.Libraries.Net.Parallelization.csproj` | Class library | Parallelization helpers |
| `..\..\..\Libraries\Net\INAF.Libraries.Net.ResourcesManager\INAF.Libraries.Net.ResourcesManager\INAF.Libraries.Net.ResourcesManager.csproj` | Class library | Resource/text localization support |

## 3. Main application architecture
### 3.1 Entry point
`SumoApp\Program.cs` is the composition root.

Main responsibilities:
- parses command-line arguments with `CommandLineParser`
- loads the JSON settings file passed through `--settingspath`
- builds a `GenericHost`
- registers services for DI
- validates configuration through `SumoApp.Helpers.AppSettingsCheckHelper`
- starts logging and workload execution concurrently

Registered services include:
- `LogHelper`
- `PhasesCommonItems`
- `Worker`
- `AppSettingsCheckHelper`
- `DatFileReader`
- `DbscanHelper`
- `EnviHeaderReader`
- `Phase1Manager`
- `Phase2Manager`
- `ReadersHelper`

### 3.2 Runtime coordinator
`SumoApp\Worker.cs` is the runtime orchestrator.

Responsibilities:
- validates the resolved runtime inputs
- loads the input qube/header data
- extracts band metadata and 2D float arrays into `ParameterInfoModel`
- stores shared band state in `PhasesCommonItems`
- dispatches to phase-specific managers
- optionally chains phase 1 into phase 2

### 3.3 Shared state
`INAF.Libraries.Net.Sumo\PhasesCommonItems.cs` is used as a shared in-memory container across both phases. From the code paths inspected, it stores at least:
- parameter metadata and values (`ParametersInfo`)
- scatter plot models/clusters reused by phase 2

This makes the solution operate as an in-process pipeline rather than a fully isolated step-by-step batch chain.

## 4. Functional workflow
## 4.1 Command line interface
`SumoApp\Options\Options.cs` defines the CLI surface:
- `-s`, `--settingspath`: required full path to the settings file
- `-v`, `--verbosity`: log verbosity (`None`, `Minimal`, `Verbose`)
- `-p`, `--phase`: allowed values `1` or `2`
- `-c`, `--continuewithphase2`: when `true`, phase 2 starts after phase 1

Argument validation is implemented in `Program.CheckArgs()`.

## 4.2 Configuration validation
`SumoApp\Helpers\AppSettingsCheckHelper.cs` extends the shared console-app validation helper.

Validated sections:
- `AppSettings:Input`
- `AppSettings:Output`
- `AppSettings:SumoParams`
  - `Phase1`
  - `Phase2`

Validation behavior:
- checks required JSON sections exist
- binds configuration to strongly typed models
- validates model annotations and FluentValidation rules
- verifies physical existence of header/data/output paths
- applies default image sizes when values are `0` or omitted

## 4.3 Input loading
`Worker.readQubeAsync()` reads the main input ENVI header/data pair via `ReadersHelper.readEnviFileProcedureAsync(...)`.

The method then:
- ensures the qube and ENVI header are valid
- requires non-empty band names
- extracts every band as `float[,]`
- normalizes band names by replacing spaces with `_`
- creates one `ParameterInfoModel` per band
- stores the collection in shared phase state

## 5. Phase 1 technical analysis
Phase 1 is implemented by `INAF.Libraries.Net.Sumo\Phase1Manager.cs`.

Primary outputs:
- one histogram image per band
- one scatter-plot dataset per band pair
- one merged plot image combining histogram/scatter information per band pair
- temporary serialized scatter objects in a hidden folder for possible phase-2 reuse

Key operations observed in `Phase1Manager`:
1. clear previous scatter-plot state
2. generate histograms for each band
3. generate scatter plots for each band pair
4. estimate density regions
5. identify clusters with DBSCAN-based logic
6. persist plot objects and merged visualizations

Important technical details:
- histogram binning uses either explicit `BinWidth` or an automatic mode based on a Sturges-style bin count
- plotting is done with `ScottPlot`
- numeric operations use `MathNet.Numerics` and internal math extensions
- scatter plot intermediate objects are serialized with `MessagePack`

Phase-1 configuration model: `INAF.Libraries.Net.Sumo\RunParams\Phase1Model.cs`
- `BinWidth`
- `NumOfLevelsForDensity`
- `HistogramsDims`
- `ScatterPlotsDims`
- `MergedImagesDims`

## 6. Phase 2 technical analysis
Phase 2 is implemented by `INAF.Libraries.Net.Sumo\Phase2Manager.cs`.

Primary outputs:
- colored raster images derived from cluster levels for selected parameter pairs
- optional average-profile outputs from an additional data qube declared under `Phase2.Input`

Key operations observed in `Phase2Manager`:
1. validate configured raster parameter pairs
2. optionally reload scatter data from temporary `.dat` files
3. optionally reload scatter metadata from JSON files under phase-1 output folders
4. locate matching scatter models for each configured band pair
5. map cluster levels to palette colors
6. save colorized rasters per selected parameter
7. optionally create average profiles from a secondary input cube

Phase-2 configuration model: `INAF.Libraries.Net.Sumo\RunParams\Phase2Model.cs`
- `RastersParametersPairs`
- `Input`
- `AverageProfilesImagesDims`

## 7. Configuration model
The application reads a user-supplied JSON file, exemplified by `SumoApp\appsettings.json`.

Expected structure:
- `AppSettings`
  - `SumoParams`
    - `Phase1`
    - `Phase2`
  - `MaxNumOfProcessors`
  - `Input`
  - `Output`

### 7.1 Main input/output
- `AppSettings:Input:FolderPath`
- `AppSettings:Input:HeaderFilename`
- optional data/error filenames depending on model usage
- `AppSettings:Output:Path`

### 7.2 Phase 1 parameters
- histogram bin width
- number of density levels
- image dimensions for histograms, scatter plots, merged images

### 7.3 Phase 2 parameters
- band-pair definitions in `RastersParametersPairs`
- secondary input header/data pair for average profiles
- average-profile image dimensions

## 8. Output structure
From the current code, the output root is `AppSettings:Output:Path`.

Generated folders include:
- `phase1`
  - histograms
  - scatter-plot folders per band pair
  - merged images
- hidden scatter temp folder under the output root
- `phase2`
  - raster images
  - average-profile outputs when configured

Both phase folders are deleted and recreated before execution, so output generation is destructive for previous results in the same target directory.

## 9. Dependencies and technology stack
### 9.1 Application-level packages
`SumoApp` directly references:
- `CommandLineParser`
- `FluentValidation`
- `MathNet.Numerics`
- `Microsoft.Extensions.Configuration*`
- `Microsoft.Extensions.DependencyInjection`
- `Microsoft.Extensions.Hosting`
- `Serilog.Extensions.Hosting`
- `Serilog.Settings.Configuration`
- `Serilog.Sinks.Console`
- `Serilog.Sinks.File`

### 9.2 Core library packages
Important library dependencies across the solution include:
- `Accord.Statistics`
- `ScottPlot`
- `MessagePack`
- `SixLabors.ImageSharp`
- `Dbscan`
- `alglib.net`
- `NetTopologySuite`
- `ProjNET`
- `dotnetdbf`

### 9.3 Logging
Logging is configured in `Program.CreateLogger()` using Serilog.

Characteristics:
- console output enabled
- rolling file output enabled
- log file pattern: `SumoApp_.log`
- retained file count limit: `5`
- file size limit: `2 GB`
- minimum level: `Information`

## 10. Project relationships
The most relevant dependency chain is:

`SumoApp`
→ `INAF.Libraries.Net.Sumo`
→ `INAF.Libraries.Net.ConsoleAppsCommon`
→ `INAF.Libraries.Net.Log`

`INAF.Libraries.Net.Sumo` also depends on:
- `INAF.Libraries.Net.Data`
- `INAF.Libraries.Net.Data.Extensions`
- `INAF.Libraries.Net.Data.Readers`
- `INAF.Libraries.Net.Extensions`
- `INAF.Libraries.Net.Math`

Supporting infrastructure libraries:
- `INAF.Libraries.Net.Parallelization`
- `INAF.Libraries.Net.ResourcesManager`

## 11. Operational observations
### Strengths
- clear separation between orchestration (`SumoApp`) and domain processing (`INAF.Libraries.Net.Sumo`)
- strong use of typed configuration models
- reusable validation layer for console applications
- host-based DI and logging setup aligned with modern .NET conventions
- phase chaining supports both standalone and end-to-end execution

### Risks / maintenance notes
- output folders are removed before each run, so reruns overwrite prior artifacts
- phase 2 depends on artifacts and/or in-memory state produced by phase 1 unless explicitly reloaded
- `SumoApp\Options\OptionsPhaseValidator.cs` is present but appears incomplete and unused; several interface members throw `NotImplementedException`
- `INAF.Libraries.Net.Data.Readers.csproj` references `INAF.Libraries.Net.Data.Helpers`, which is not part of the currently loaded solution list
- `INAF.Libraries.Net.Data.Extensions.csproj` references `LinkDotNet.LinqSIMDExtensions`, also outside the current loaded solution list
- no dedicated test project was detected in the loaded solution inventory

## 12. Typical execution path
1. user starts `SumoApp` with a settings file
2. CLI arguments are parsed and validated
3. host and Serilog logger are created
4. settings are bound and validated
5. main input qube is loaded and split into parameter bands
6. phase 1 or phase 2 is executed
7. outputs are written to the configured directory
8. asynchronous log streaming continues until completion

## 13. Suggested future improvements
- add automated tests for configuration validation and phase orchestration
- formalize output contracts in documentation for downstream consumers
- make destructive output-folder cleanup configurable
- remove or complete unused validator implementations such as `OptionsPhaseValidator`
- consider adding a top-level `README.md` with execution examples and expected folder layout

## 14. Conclusion
The solution is a .NET 10 scientific processing pipeline built around a console host and a reusable domain library. Its architecture is modular, with a thin executable layer and a more substantial `INAF.Libraries.Net.Sumo` processing core. The main functional areas are configuration-driven execution, ENVI/qube data ingestion, statistical visualization, clustering, raster generation, and optional profile extraction.