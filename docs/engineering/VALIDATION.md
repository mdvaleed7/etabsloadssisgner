# Validation | 2026-12-13

`dotnet run --project src/EtabsWindAutomation.SmokeTests` passed five existing workbook comparisons after removing the test dependency on ETABS 23. Non-finite outputs now fail. X terrace along, X story 4 along, X terrace cross, Y terrace along and cross: 1098.884, 779.119, 654.307, 254.922, 103.599 kN; tolerance 0.75 kN. Root build passed with `dotnet build csietabsplugin.csproj "-p:EtabsApiPath=C:/Program Files/Computers and Structures/ETABS 24/ETABSv1.dll"`. Two CS0219 warnings in EquivalentStaticSeismicBuilder.cs.

## Gravity regression checks

The smoke executable links the actual gravity writer, reader, geometry, slab and wind story routines to in-memory CSI fixtures. No CSI binary is required. Run the commands above in each repository.

- Simply supported 1 m strip: E = 25,000 N/mm2, D = 200 mm, I = 666,666,667 mm4, L = 4,000 mm, M = 8 kNm. Subtract the zero-load shrinkage baseline: 5ML^2/(48EI) = 0.800 mm, previously 0.160 mm. Tolerance 1e-8 mm.
- 3 x 7 m roof with 200 mm supports, 150 mm M25 slab, Fe500, cover 20 mm and 10 mm X bars: d = 125 mm, effective span 2.925 m. 1.5(0.150 x 25 + 1.5 + 3) = 12.375 kPa. Simply supported M = wL^2/8 = 13.23448 kNm/m. Annex G expression gives 253.8226 mm2/m (tolerance 0.01). No thickness change.
- In N-mm, 1.5 and 3 kPa give 0.0015 and 0.003 N/mm2. Four perimeter beams receive 8 N/mm. No wall, opening, diagonal or column assignment. Repeat, simulate a failed write, reverse global Z, remove loads and check kip-ft conversions. In kN-m the wind reader includes the 6 m roof above the 3 m floor.
- Fe550, M25, b = 1000 mm, d = 100 mm: limiting strain ratio 0.0035/(0.0055 + 0.87 x 550/200000) gives 32.48 kNm/m. Reject 33. At 13 m, the live-only uncracked strip with M = 20 kNm exceeds the 20 mm post-finish limit but not the 52 mm total limit. The equal-support square regression checks 180 mm2/m gross minimum steel on each axis, not the full Table 26 dataset.
- Invalid Table 26 case, unavailable bar arrangement, rejected thickness trials, locked model and changed source section cannot justify a write. The failed 150 mm trial series ends at 340 mm and retains 150 mm, not an untested 350 mm.
- End-to-end increase: use the same roof with a selected 20 mm X bar. Existing 150 mm is below 8 x 20; next trial 160 mm gives d = 130, Leff = 2.930 m, wu = 12.75 kPa, M = 13.68218 kNm/m, Ast = 251.826 mm2/m. Verify the assigned section and its material/thickness by readback. A simulated successful API return with no change must not count as applied. No live write or engineering acceptance implied.

## Seismic checks (India, IS 1893 Part 1:2016)

- [Clause 6.4.2](https://www.cracindia.in/admin/uploads/IS-1893---part-1.pdf#page=12): separate 5% static and response spectrum ordinates at 0.05 s (2.5 vs 1.75); medium at 2 s = 0.68; hard, medium, soft after 4 s = 0.25, 0.34, 0.42. [Table 7](https://nfrlyconstruction.org/uploads/File/Codes/17072023-30_147_IS_1893-part-1-2016-1.pdf_504314034.pdf#page=21): for W = 10,000 kN check 70, 110, 160, 240 kN by zone II to V. Audit only, no automatic base shear scaling.
- [CSI response spectrum case](https://docs.csiamerica.com/help-files/etabs/Menus/Define/Load_Cases/Response_Spectrum.htm): for a dimensionless Sa/g function, III, I = 1, R = 5, scale = 9.80665 x 0.16 / 10 = 0.1569064 m/s2 = 156.9064 mm/s2. Global U1 and U2 both at zero degrees. Do not apply g twice.
- ETABS 24 local interface inspection found GetValues but no cFunctionRS.SetUser. Verify the existing 5% dimensionless spectrum before configuring cases. No mass-source replacement: review mass source including roof live load, mode participation, damping, combinations, eccentricity and dynamic base shear against applicable edition and amendments. No live model test; qualified review required.

## Limits

**Slab identity.** Both plugins failed the same overwrite fixture before the change. Both now pass SlabChecks.cs and all five existing wind comparisons; both root builds passed against ETABS 24. The smoke project links the production updater to a simulated case-insensitive CSI property table, not a live model. Seed two existing M40 sections at 180 and 190 mm. Four panels (200/M25, 200/M30, 200.4/M25, 200/M25) must create exactly three new definitions, preserve both originals and reuse the first assignment. Check changed cached definitions, list/write failures, retry, absent material, invalid thickness and unknown units. Independently, 304.8 mm = 30.48 cm = 0.3048 m = 12 in = 1 ft (absolute tolerance 1e-10 in display units).

Interface invariant only; no load case, code edition or amendment involved. No live round trip, concurrency, rollback, analysis or design approval tested. Wind comparisons are not independent standard validation.

## Engineering & API Audit Fixes (2026-12-20)

- **Build compatibility:** `csietabsplugin.csproj` and `EtabsWindAutomation.csproj` now probe `ETABS 24`, `23`, `22`, `21` (in addition to `EtabsApiPath` and `References\ETABSv1.dll`), resolving all 70 compile errors on ETABS 24 and removing stray tracked `.FullName`.
- **IS 875 (Part 3):2015 Wind:** Fixed `Is875WindCalculator.cs` cross-wind base moment $M_c$ to evaluate at roof height $h^2$ with tributary integration so $\sum z_i F_{c,i} = M_c$ within 0.11%, added Table 33 lower height clamps ($z_{\min} = 10\text{ m}$ Cat 1–3, $30\text{ m}$ Cat 4), directional $n_0$/$C_{fs}$ overrides, and `EtabsLoadApplier` `kN_m_C` unit & `ReplaceExisting` guards.
- **IS 456:2000 Slabs & Deflection:** Fixed Table 26 Case 5 ($\alpha_x^+(1.4)=0.044$), Cl. 22.2(b) $600\text{ mm}$ support width cap, Annex C continuous deflection $\alpha$/$k_3$/creep $I_{\text{eff}}$, `SlabDesignEngine` Cl. 40.2.1.1 one-way shear + corner torsion guidance, and `FlatSlabEngine` orthogonal two-way DDM + two-perimeter punching shear.
- **IS 1893:2016 Seismic & Combinations:** Fixed `ResponseSpectrumScaler.SetRsScale` to unlock the analyzed model prior to `SetLoads`, added `LoadCase` row filtering in `EtabsApi.GetBaseShear`, enforced Cl. 7.6.2(b) $T_a \ge 0.09 h / \sqrt{d}$ floor for RC shear walls, added `PointObj` fallback in `EquivalentStaticSeismicBuilder.DetectBaseDimension`, and added mandatory IS 456 Table 18 $1.5(\text{DL}+\text{SDL}\pm\text{WL})$ and SLS $1.0(\text{DL}+\text{SDL})+0.8(\text{LL}+\text{EQ})$ combos with pre-verified case existence.

## Master QA CI Workflow & Expanded Smoke Coverage (`audit/optistruct-master-qa`, 2026-12-21)

- Added `.github/workflows/ci.yml` running the COM-independent `EtabsWindAutomation.SmokeTests` suite on `windows-latest` (.NET 8) on every push and pull request.
- Linked previously untested unique engineering helpers (`WallLoadGenerator`, `DeadLoadAssistant`, `Is875LiveLoad`, `TimePeriodCalculator`) into `EtabsWindAutomation.SmokeTests` via `LoadAssistChecks.cs` and resolved CS8603 nullable warning in `Is875LiveLoad.Find`.
- Re-verified `dotnet build csietabsplugin.csproj -c Release` (`0 warnings, 0 errors`) and `dotnet run --project src/EtabsWindAutomation.SmokeTests/EtabsWindAutomation.SmokeTests.csproj -c Release` (`0 warnings, ExitCode = 0`).

## 2026-12-23 private issued seismic review
See [private review evidence](ISSUED_2025_SEISMIC_REVIEW_PRIVATE_HOLD.md): 17 offline grouped tests, exact ETABS24 API build, 15 held write routes plus both spectrum methods with zero simulated CSI accesses. No native write or release qualified.

## 2026-12-24 explicit reviewed evidence boundary
See [private evidence](ISSUED_2025_EXPLICIT_EVIDENCE_PRIVATE_HOLD.md): 30 grouped issued-seismic offline tests and clean ETABS24 WPF build. Unreviewed flags and missing/unknown JSON fields held; no native qualification.
