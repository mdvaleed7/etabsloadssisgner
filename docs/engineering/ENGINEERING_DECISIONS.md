# Decisions | 2026-12-13

Smoke tests link the actual Models.cs and Is875WindCalculator.cs so pure checks need no CSI installation. The root project accepts an explicit EtabsApiPath before local References and its ETABS 22 fallback; the standalone wind project still targets 23. No default host version changed.

[CSI SetSlab](https://docs.csiamerica.com/help-files/etabs-api-2016/html/5dc4e0d8-87be-b466-fd29-ac59f5b2bffe.htm) can modify existing properties. Allocate a fresh name from the current all-area list; never adopt pre-existing definitions by name. Only reuse the exact material and thickness within this batch, with readback before assignment. Require verified concrete, not a guessed grade. Length extraction and writeback share the same display unit factors. A failed assignment may leave an unused section; do not delete automatically.

## Gravity and slab screening

India, preliminary IS 456:2000 gravity screening only. Adopted amendments, exposure, project loads and applicability of the coefficient methods require engineer approval. No release or deployment approval. Read direct uniform loads by pattern type, using [CSI shell](https://docs.csiamerica.com/help-files/etabs/Menus/Assign/Shell_Loads/Uniform.htm) and [frame](https://docs.csiamerica.com/help-files/etabs/Menus/Assign/Frame_Loads/Distributed_Load.htm) direction conventions: positive gravity is down; negative global Z is down. Replace assignments in the specified patterns, not additive. Back up first: CSI writes are not transactional.

Only rectangular horizontal solid thin shells with full-edge rectangular beam supports can receive sizing candidates. Shared joints are a continuity assumption, not a stiffness check. Do not infer cantilevers, drops, punching capacity or flat slab design. Read material unit weight and strength (verify cube-strength basis); add gross self-weight once. Assume all explicit dead loads concurrent, one live pattern, live load after finishes. Verify support rigidity, corner restraint, loads outside uniform assignments, cracking, long-term response, shear and detailing separately. A thickness increase creates a new section without copying modifiers. Re-extract after any edits, review properties and reanalyse.

Wind assumes global coordinates, kN and m, ground at zero elevation and equal joint shares. Check story extents, diaphragm connectivity, eccentricity, pattern ownership, auto wind and case definitions before applying. Only the active tower is considered. Do not auto-unlock or deploy either DLL.
