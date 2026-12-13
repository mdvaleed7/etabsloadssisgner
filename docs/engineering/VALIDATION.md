# Validation | 2026-12-13

`dotnet run --project src/EtabsWindAutomation.SmokeTests` passed five existing workbook comparisons after removing the test dependency on ETABS 23. Non-finite outputs now fail. X terrace along, X story 4 along, X terrace cross, Y terrace along and cross: 1098.884, 779.119, 654.307, 254.922, 103.599 kN; tolerance 0.75 kN. Root build passed with `dotnet build csietabsplugin.csproj "-p:EtabsApiPath=C:/Program Files/Computers and Structures/ETABS 24/ETABSv1.dll"`. Two CS0219 warnings in EquivalentStaticSeismicBuilder.cs.

## Limits

P0 HOLD: PushOptimizedThicknessSilent derives the ETABS property name only from rounded thickness but the local cache distinguishes materials. Two 200 mm panels with different grades may target one section. Review against a disposable model before writeback. No live model or code validation; wind fixtures are not an independent standard check.
