# `etabsloadssisgner` — Permanent Engineering & Development Standards

Read [`PROJECT_CONTEXT.md`](docs/engineering/PROJECT_CONTEXT.md), [`ENGINEERING_DECISIONS.md`](docs/engineering/ENGINEERING_DECISIONS.md), [`VALIDATION.md`](docs/engineering/VALIDATION.md), [`VERIFICATION_MATRIX.md`](docs/engineering/VERIFICATION_MATRIX.md), and [`ROADMAP.md`](docs/engineering/ROADMAP.md) before editing.

## 1. Repository Role & Overlap Boundary
- **Role:** C# / .NET 8 (`net8.0-windows`) **WPF-UI 4.3.0** (`lepoco/wpfui` Windows 11 Fluent Design) CSI ETABS plugin (`FluentMainWindow.xaml` + window-scoped `FluentThemeHelper`) focused on gravity/wall/live-load assignment, IS 1893:2016 equivalent-static & response-spectrum scaling, IS 875:2015 wind loading, IS 456:2000 slab/flat-slab design, and pre-flight ETABS model validation.
- **Unique Modules (Not Yet Consolidated into `etabs-plugin`):** `DeadLoadAssistant.cs`, `WallLoadGenerator.cs`, `Is875LiveLoad.cs`, `TimePeriodCalculator.cs`, `SeismicData.cs`, `EquivalentStaticSeismicBuilder.cs`, `ResponseSpectrumScaler.cs`, `SelectionLoadService.cs`, `LoadPatternManager.cs`, `ModelValidator.cs`, `EtabsModelGuard.cs`, `EtabsApi.cs` (version-tolerant reflective adapter).
- **Duplicated Core:** 44 files are shared with `etabs-plugin` (9 byte-identical wind files + 13 functionally identical slab/gravity files). Track convergence in `docs/engineering/ROADMAP.md` — avoid introducing divergent fixes to duplicated slab/wind files without syncing `etabs-plugin`.

## 2. Governing Design Codes & Units
- **Standards:** IS 875 (Part 1, Part 2, Part 3:2015, Part 5), IS 456:2000, IS 1893 (Part 1):2016.
- **Units:** Pure calculators use `kN`, `m`, `mm`, `kN/m`, `kN/m²`, `kN/m³`, `MPa`, `s`. ETABS COM writes convert explicitly via `GravityUnits.From(sapModel.GetPresentUnits())`.
- **Mandatory Code Invariants:**
  - `Is875WindCalculator`: cross-wind base moment equilibrium `sum(z_i * Fc_i) == Mc` within 1%, Table 33 lower clamps (`z_min = 30 m` Cat 4, `10 m` Cat 1–3).
  - `TimePeriodCalculator`: enforce IS 1893 Cl. 7.6.2(b) lower floor `Ta >= 0.09*h/sqrt(d)` when `Aw` is supplied.
  - `LoadCombinationCreator`: include all three IS 456 Table 18 ULS lateral families (`1.2(DL+SDL+LL±L)`, `1.5(DL+SDL±L)`, `0.9(DL+SDL)±1.5L`) and verify case existence before adding terms.

## 3. Mandatory Build & Test Verification
- **CI / Offline Verification (no `ETABSv1.dll` required):**
  ```powershell
  dotnet run --project src/EtabsWindAutomation.SmokeTests/EtabsWindAutomation.SmokeTests.csproj -c Release
  ```
- **Local Windows + ETABS 24 Build (0 warnings, 0 errors required):**
  ```powershell
  dotnet build csietabsplugin.csproj -c Release
  ```
- Never report COM-independent smoke checks as live ETABS 24 runtime validation.

## 4. Safety & Model Protection
- Preserve `EtabsModelGuard.EnsureUnlocked` (throws rather than silently unlocking locked models).
- Any operation that unlocks a model (`ResponseSpectrumScaler.ScaleViaCase`) MUST be explicitly initiated by the user on a reviewed model copy.
- Never auto-deploy `OptiStruct.LoadsDesigner.dll` and never commit CSI DLLs or `.edb` models.

## 5. Git & Change Management
- Default branch: `main`. Work on dedicated feature branches, maintain 0 compiler warnings, and update `docs/engineering/VALIDATION.md` & `VERIFICATION_MATRIX.md` with actual executed evidence.
