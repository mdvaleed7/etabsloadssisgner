# OptiStruct golden fixtures v1

The ETABS fixture contract is copied across the two existing smoke executables. No new runtime dependency, project reference, or writer consolidation.

| ID | Inputs and basis | Gold and tolerance | Offline observation |
|---|---|---|---|
| SLAB-01 | 1 m strip, 3 × 7 m panel, 200 mm supports; 150/125 mm total/effective depth; M25/Fe500, concrete 25 kN/m³, SDL 1.5 kPa, LL 3 kPa. IS 456:2000 simply supported uniform-gravity reference. | min(3,3−0.2+0.125)=2.925 m, factored line load 12.375 kN/m, M=wL²/8=13.234482421875 kN·m/m (1e−9). Full precision stress-block steel 253.858509 mm²/m (0.05 vs Annex G approximation). | Both ≈253.8226 mm²/m from prior fixtures; shared independent equilibrium gate passes. |
| GRAV-01 | Fake CSI roof; N-mm; SDL 1.5 kPa, roof LL 3 kPa, parapet 8 kN/m; signed down-positive payload. | Two loads at 0.0015 and 0.003 N/mm² (1e−12), 4 perimeter frames at 8 N/mm (1e−10), repeat doesn't duplicate. | Both pass; this is not a slab pressure to 2D UDL conversion or a live test. |
| WIND-01 | 22-row fixture in Program.cs, IS 875 Part 3:2015 implementation; Vb=50 m/s, k1/k3/k4=1, terrain 3, frequency 0.21 Hz, damping 0.02, mode exponent 1, Cfs=.0008, CfX=1.2, CfY=1.4, plan 19 ×120 m. | Workbook values: X terrace along 1098.884, X story 4 along 779.119, X terrace cross 654.307, Y terrace along 254.922, Y terrace cross 103.599 kN (0.75 kN). Pressure .0006V² kPa; normal widths 120/19 m, tributary height and Cf×pd×area×G recomputed (geometry/pressure 1e−10, force 1e−8 kN). X sum(zFc)/Mc within 2%. | Both match five displayed values and wind identities. X 748344.6 vs 747506.0 kN·m (0.11%). Gust/speed are inputs to reconstruction; this is not an independent dynamic coefficient review. |
| FOUND-01 | Rigid 3 × 3 m footing, 450 kN compression, centered, depth 1.5 m, densities 25/18 kN/m³; estimated average-density overburden; gross allowable 80 kPa. | 450/9+1.5(25+18)/2=82.25 kPa (1e−10), so fails even if structure-only 50 kPa would pass. | Offline test passes; net SBC conversion, partial-contact bearing and geotechnical capacity derivation remain unsupported. |
| FOUND-02 | 3 × 2 m, 600 kN, Mx=240 kN·m, no overburden; Zx=2 m³. | Average 100 and extrema −20/+220 kPa (1e−8), flag tensile elastic edge, no approval. | Offline tests pass, not a nonlinear soil-contact solution. |
| TALL-01 | EtabsHelper Indian-profile story: P=180000 kN, drift=.002, V=4000 kN. | θ=.09 dimensionless (1e−10); missing/invalid demand input is NOT_CHECKED, not PASS. | EtabsHelper offline passes; does not certify selected combinations. |

| Gating case | Required outcome |
|---|---|
| Missing shear, adjacent stiffness, edge response or Indian modal period | NOT_CHECKED in applicable EtabsHelper row, not REGULAR or no-scaling-needed. |
| Unresolved type, unconfirmed gross basis, invalid geometry or nonfinite force vector | Foundation must not pass; no guessed conversion or inference from case name. |
| Source modifiers unavailable or replacement readback differs | Block slab assignment; cleanup/rollback not demonstrated. |
| This suite is green | Live CSI host behavior, API mutation recovery, model-derived loading, project editions/amendments, and structural certification remain NOT CHECKED. |