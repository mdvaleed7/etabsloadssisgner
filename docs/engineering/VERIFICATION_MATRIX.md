# Engineering Verification Matrix — `etabsloadssisgner`

**Last Verified:** 2026-12-21 (`audit/optistruct-master-qa`)

| ID | Calculation / Check | Authoritative Source | Implementation | Independent Benchmark & Expected | Tolerance | Status |
|---|---|---|---|---|---|---|
| EL-01 | IS 875 Part 3 wind forces, cross-wind `Mc` & Cat-4 clamp | IS 875 (Part 3):2015 Cl. 6.3, 10.2–10.3, Table 33 | `src/EtabsWindAutomation/Is875WindCalculator.cs` | 22-storey workbook (`1098.884`, `779.119`, `654.307`, `254.922`, `103.599 kN`); `sum(z*Fc)` vs `Mc` = `0.11%`; Cat-4 `z=2 m` finite > 0 | `<= 0.75 kN`, `<= 1%` | **PASS (Offline/CI)** (`SmokeTests`) |
| EL-02 | Masonry wall line load (with plaster & opening deduction) | IS 875 (Part 1):1987 Table 1 | `WallLoadGenerator.cs` | 230 mm brick (`19`), `H_clear = 2.55 m`, `2×12 mm` plaster (`20`): `12.3675 kN/m`; 20% opening: `9.8940 kN/m` | `1e-6 kN/m` | **PASS (Offline/CI)** (`LoadAssistChecks`) |
| EL-03 | Superimposed dead load layer + allowance build-up | IS 875 (Part 1):1987 Table 1 | `DeadLoadAssistant.cs` | 50 mm screed (`20 kN/m³`) + `1.0 kN/m²` partition = `2.000 kN/m²` | `1e-6 kN/m²` | **PASS (Offline/CI)** (`LoadAssistChecks`) |
| EL-04 | Occupancy imposed (live) load lookup | IS 875 (Part 2):1987 Table 1 & Cl. 4.1 | `Is875LiveLoad.cs` | Residential `2.0`, Office `2.5`, Accessible roof `1.5 kN/m²` | Exact | **PASS (Offline/CI)** (`LoadAssistChecks`) |
| EL-05 | Empirical fundamental period `Ta` & RC wall floor | IS 1893 (Part 1):2016 Cl. 7.6.2(a)–(c) | `TimePeriodCalculator.cs` | Bare RC MRF `h=30 m` → `0.961414 s`; RC wall `h=30 m, d=20 m, Aw=5.0` → floor `0.603738 s` governs | `1e-6 s` | **PASS (Offline/CI)** (`LoadAssistChecks`) |
| EL-06 | IS 456 slab flexure, deflection, Table 26 & flat slab DDM/punching | IS 456:2000 Cl. 22.2(b), 23.2, 31.4, 31.6, 40.2.1.1, Table 26, Annex C/G | `SlabDesignEngine.cs`, `Is456DeflectionEngine.cs`, `FlatSlabEngine.cs`, `Is456Table26.cs` | SS deflection `0.800 mm`, cont `0.480 mm`, roof `Ast = 253.8226 mm²/m`, flat slab drop-panel 2nd perimeter | `1e-8 mm` / `0.01 mm²/m` | **PASS (Offline/CI)** (`DesignChecks`, `SlabChecks`) |
| EL-07 | Equivalent static seismic builder, RS scaler & combinations | IS 1893:2016 Cl. 7.6, 7.7.3; IS 456 Table 18; `ETABSv1.dll` v24 | `EquivalentStaticSeismicBuilder.cs`, `ResponseSpectrumScaler.cs`, `LoadCombinationCreator.cs`, `EtabsApi.cs` | Compiled (`0 warnings / 0 errors`) against ETABS 24 `ETABSv1.dll` | N/A | **PASS (Compile Only)** / **NOT CHECKED (Live ETABS 24 Runtime)** |

- Issued-2025 calculation-only evidence preview: 12/24/72/48 signed directional recipes, static 80% reference, independent force-scaling and missing-mass gate, explicit spectrum curve/units/CQC evidence; offline verified only. Native case/combination/scale writes and design compliance NOT CHECKED. See [private evidence](ISSUED_2025_SEISMIC_REVIEW_PRIVATE_HOLD.md).

- Explicit regularity/orientation/eccentricity and curve field presence checks: 30 issued-2025 grouped offline tests, native NOT CHECKED. See [private evidence](ISSUED_2025_EXPLICIT_EVIDENCE_PRIVATE_HOLD.md).
