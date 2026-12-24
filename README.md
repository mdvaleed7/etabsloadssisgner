# OptiStruct Loads Designer

> **Development source preview — not a production release or construction/design approval.** The current source is intended for engineering review and reproducible offline verification. No installer or CSI binary is distributed by this update. Most model-changing routes are intentionally held; do not use the code to change project models.

The source can build a Windows ETABS plugin assembly:

```text
bin/Release/net8.0-windows/OptiStruct.LoadsDesigner.dll
```

The development UI includes building configuration, load definition, wind automation, slab screening, a narrow Uniform Load QA pilot and an issued-2025 seismic review. Legacy previews and preliminary arithmetic are not equivalent to qualified assignments.

- **Issued IS 1893:2025:** review-only input evidence and signed combination recipes; explicit model digest and case-role/type binding, explicit applicability flags, curve data, CQC and force-scale evidence required. Unknown or incomplete input is held. See [review scope](docs/engineering/ISSUED_2025_SEISMIC_REVIEW_PRIVATE_HOLD.md), [role binding](docs/engineering/ISSUED_2025_ROLE_GUARD_PRIVATE_HOLD.md) and [explicit evidence checks](docs/engineering/ISSUED_2025_EXPLICIT_EVIDENCE_PRIVATE_HOLD.md).
- **Engineering verification:** Windows offline regression suite and WPF compile verified with .NET 8 and ETABS 24 interop. Historical native witnesses apply only to their exact tested builds and synthetic models; the latest source's native installer, GUI, seismic case/combination assignment, complete code coverage and production use are NOT CHECKED.
- **Model safety:** see [held write routes](PRIVATE-ENGINEERING-WRITE-SAFETY.md) and [disposable uniform-load pilot](PRIVATE-UNIFORM-LOAD-PILOT.md). Do not infer enabled production operations from controls or earlier tests.
## Build

Build the consolidated plugin from the root project:

```powershell
dotnet build .\csietabsplugin.csproj -c Release
```

The project references `ETABSv1.dll` from:

```text
C:\Program Files\Computers and Structures\ETABS 22\ETABSv1.dll
```

The build resolves an explicit EtabsApiPath first, then the local References folder, then installed ETABS versions 24 through 21 in descending order. To use a local DLL, place it at:

```text
References\ETABSv1.dll
```

The project targets `net8.0-windows`, stock Windows WPF controls with Light/Dark themes, and x64.

## ETABS Loading

If inspecting a locally compiled DLL, use only a disposable engineering QA model with appropriate licensing and the normal plugin manager workflow. This is not a supported production installation:

```text
bin/Release/net8.0-windows/OptiStruct.LoadsDesigner.dll
```

Keep `wind-settings.json` beside the DLL. The build copies the default settings file automatically.

## Wind Regression Test

The wind calculator still has a smoke test against cached workbook values:

```powershell
dotnet run --project .\src\EtabsWindAutomation.SmokeTests\EtabsWindAutomation.SmokeTests.csproj
```

## Engineering Note

This plugin automates model operations and design checks, but final load paths, force distribution assumptions, ETABS units, load combinations, and slab design results must be reviewed by the responsible structural engineer before production use.

### Model-change safety gates

Slab candidates are preliminary uniform-gravity sizing suggestions. The updater will not assign a replacement section unless it can read the ten source section modifiers, copy them and verify exact readback on the replacement. A failed write can leave an unused section; inspect the reviewed model copy before retrying. Inspect all other section/object settings and reanalyse before relying on results.
Automatic response-spectrum scaling and analysis through the legacy scaler are disabled. Its separate advisory method accepts two reviewed, case-specific shear magnitudes and does not connect to or update the model.
### Engineering scope of the slab screening UI
Concrete grade is read from the assigned ETABS slab section; missing or invalid material data does not qualify. Steel grade, bar sizes and clear cover are explicit trial inputs, not the reinforcement in the model. The IS 456:2000 trial screening derives its own bounded gravity load and section assumptions; it does not import user-selected concurrent ULS/SLS envelopes, issue design approval, or verify numerical crack widths. Verify support classification, extracted units, independently selected strength and serviceability combinations, verified section capacities, long-term deflection, cracking and detailing separately before any application. A successful build verifies neither actual Tools-menu loading nor model operations.
### Separate no-registration installer candidate
Build the single Windows x64 plugin installer with `scripts/Build-PluginFileInstaller.ps1` and a supported .NET 10 SDK. Its only write is a new versioned directory under an explicitly chosen existing local user folder. See [manual ETABS registration and rollback](src/PluginFileInstaller/REGISTER-PLUGIN.txt). The plugin itself remains a separate .NET 8 Windows host DLL; an installer verification is not a live ETABS host load.

## Rights and external dependencies
Public source visibility does not grant an open-source license. No licensing grant is asserted by this development update; obtain applicable permissions from the rights holder before reuse or redistribution. ETABS/CSI interop assemblies must come from your authorized installation and are not distributed here. Consult independently obtained applicable standard editions and amendments; no standards PDF, dataset, or protected edition is included in this update.
