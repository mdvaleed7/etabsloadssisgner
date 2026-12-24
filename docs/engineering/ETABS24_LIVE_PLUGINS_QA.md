# ETABS 24 controlled plugin API QA

These checks use the real ETABS Ultimate v24.0.0 model API and the built plugin assemblies; they do not represent opening the CSI Tools menu or exercising the GUI in-process. The exact EtabsHelper P2 source was bc91757b98f27131114959e2985d7573f92c5de4. Native plugin WPF compilation succeeded. Real GUI insertion and interaction remain unverified.

## Lateral and gravity reaction readback

The QA cantilever copy was fixed at joint 1, free at joint 2, 3 m long along global X. The scratch linear case applies +5 kN in global Y, independently requiring support Fy=−5 kN and Mz=−15 kN·m. Concurrent output selection included the known 10 kN vertical Dead case to exercise exact case filtering. Native ETABS produced both reaction/moment values and Dead Fz=+10 kN.

Baseline Loads Designer RCW reflection could not access Results and returned "Results not available" for both real and absent cases. This update uses the typed BaseReact call, requires locked kN-m-C state, exact case and one finite concurrent step-zero row, and does not change output selection. Live replay produced Fx=0, Fy=−5 kN and rejected the absent case with status −13/NaN. Offline fixtures reject ambiguous envelopes, bad shape, nonfinite or nonzero-step values. Automatic spectrum resizing remains disabled.

EtabsHelper reported NOT_CHECKED for missing dynamic, torsional and story shear data in the static-only QA scenario. No dynamic benchmark is claimed by that refusal check.

## Positive wind input and assignment

A separate ETABS scratch model had two 3 m storeys, elevations 3 / 6 m, a 12 × 8 m outline on both levels, and four corner joints at each level. Both exact wind implementations read matching live story elevations, heights and widths. Pressure × projected area × Cf × returned gust factor independently reconciled the computed along-wind forces. This identity does not independently revalidate IS 875 dynamic coefficients.

| Story | X wind (kN) | Y wind (kN) |
|---|---:|---:|
| Story 2 (6 m) | 36.194172654 | 61.031140036 |
| Story 1 (3 m) | 62.765705523 | 106.198486681 |

Both production writer adapters applied all eight signed along/cross patterns into separate scratch pattern namespaces. Direct PointObj.GetLoadForce readback confirmed each expected one-quarter story vector, zero other components, and Global coordinate system at all four corner joints on each floor: 128 independent joint-pattern records across both engines. This is an assignment readback benchmark, not a structural wind-response analysis or a general load-distribution endorsement.

The harness selected only exact disposable test paths, including a CSI temporary .$et alias corroborated by its exact saved .EDB basename, API directory and saved file existence. The original synthetic session, solver options, units, lock and captured case run/selection settings were restored with readback. Original synthetic file SHA-256 0ddec09fcb145452b43957ff6d451a8a02538fd0e83a2e3fa580677ebe23b150 was unchanged. No private model, SAFE session, or licensing changes.

Original P2 parity and amended Loads Designer smoke suites passed. The exact engineering QA logs and guarded harness are retained privately.