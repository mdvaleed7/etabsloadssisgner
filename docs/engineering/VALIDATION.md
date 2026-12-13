# Validation | 2026-12-13

`dotnet run --project src/EtabsWindAutomation.SmokeTests` passed five existing workbook comparisons after removing the test dependency on ETABS 23. Non-finite outputs now fail. X terrace along, X story 4 along, X terrace cross, Y terrace along and cross: 1098.884, 779.119, 654.307, 254.922, 103.599 kN; tolerance 0.75 kN. Root build passed with `dotnet build csietabsplugin.csproj "-p:EtabsApiPath=C:/Program Files/Computers and Structures/ETABS 24/ETABSv1.dll"`. Two CS0219 warnings in EquivalentStaticSeismicBuilder.cs.

## Limits

**Slab identity.** Both plugins failed the same overwrite fixture before the change. Both now pass SlabChecks.cs and all five existing wind comparisons; both root builds passed against ETABS 24. The smoke project links the production updater to a simulated case-insensitive CSI property table, not a live model. Seed two existing M40 sections at 180 and 190 mm. Four panels (200/M25, 200/M30, 200.4/M25, 200/M25) must create exactly three new definitions, preserve both originals and reuse the first assignment. Check changed cached definitions, list/write failures, retry, absent material, invalid thickness and unknown units. Independently, 304.8 mm = 30.48 cm = 0.3048 m = 12 in = 1 ft (absolute tolerance 1e-10 in display units).

Interface invariant only; no load case, code edition or amendment involved. No live round trip, concurrency, rollback, analysis or design approval tested. Wind comparisons are not independent standard validation.
