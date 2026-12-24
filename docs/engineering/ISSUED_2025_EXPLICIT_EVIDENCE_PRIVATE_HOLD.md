# Issued-2025 explicit applicability and spectrum evidence (private hold)

Parent exact source f7bff643cd7e4855db5a532b9d32e475538429e2. The previous JSON boundary gave omitted Boolean flags the value false; a nominally mandatory three-direction review could still return recipes without evidence of the flags. Omitted first spectral point period or ordinate silently became numeric zero, even though zero can legitimately occur. Unknown JSON fields were silently ignored.

This increment requires explicit true/false for each reviewed plan/elevation regularity, resisting-element orientation, and stiffness-eccentricity flag. A template uses null for unreviewed values; explicit null yields NOT_CHECKED, no combinations. Missing flags, omitted period or ordinate and omitted case completion are rejected at the JSON boundary. Unknown fields at any depth are rejected rather than treating a spelling mistake as evidence. Existing duplicate-field and explicit case-role/type restrictions remain. Legitimate zero-valued and complete signed/dynamic records still parse.

No IS 1893 engineering coefficient, eligibility reference, signed recipe formula or applicability rule has changed. This is a stricter evidence boundary supporting the same narrow issued 2025 review described in ISSUED_2025_SEISMIC_REVIEW_PRIVATE_HOLD.md and ISSUED_2025_ROLE_GUARD_PRIVATE_HOLD.md. Text evidence remains supplied/reviewed evidence, not actual native readback.

## Actual verification (2026-12-24)

- Full existing offline smoke suite and 30 issued-seismic grouped tests pass, including omission and explicit-null adverse tests for each of four flags, top-level and nested unknown-property rejection, missing spectral period/ordinate and completion flag, programmatic unknown hold, complete signed and response-spectrum roundtrip; existing 12/24/72/48 recipe and force scale tests pass.
- .NET 8.0.422, Release WPF compile against installed ETABS 24 interop: 0 warnings, 0 errors.
- No ETABS/SAFE process opened or accessed, no assignments or project data changed, no public Git operation. No installer qualification for this increment. Native spectrum setup/combination/assignment, engineering sign-off and full code qualification remain NOT CHECKED; write routes remain held.
