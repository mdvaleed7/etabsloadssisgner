using System;
using OptiStruct.LoadsDesigner;

internal static class LoadAssistChecks
{
    public static void Run()
    {
        // 1. WallLoadGenerator (IS 875 Part 1): 230mm brick (19 kN/m3), H_clear = 3000 - 450 = 2550mm, 12mm plaster both faces (20 kN/m3)
        // Expected: masonry = 0.23 * 2.55 * 19 = 11.1435 kN/m; plaster = 2 * 0.012 * 2.55 * 20 = 1.224 kN/m; total = 12.3675 kN/m
        var wall = WallLoadGenerator.Compute(new WallLoadInput
        {
            Material = WallMaterial.BrickMasonry,
            Thickness_mm = 230,
            StoreyHeight_mm = 3000,
            BeamDepth_mm = 450,
            PlasterThickness_mm = 12,
            PlasterDensity_kNm3 = 20.0,
            OpeningPercent = 0
        });
        RequireClose("Brick wall total line load", 12.3675, wall.TotalLineLoad_kNm, 1e-6);

        // 20% opening reduces masonry + plaster by 0.80 -> 9.894 kN/m
        var wallOpen = WallLoadGenerator.Compute(new WallLoadInput
        {
            Material = WallMaterial.BrickMasonry,
            Thickness_mm = 230,
            StoreyHeight_mm = 3000,
            BeamDepth_mm = 450,
            PlasterThickness_mm = 12,
            PlasterDensity_kNm3 = 20.0,
            OpeningPercent = 20
        });
        RequireClose("Brick wall 20% opening", 12.3675 * 0.80, wallOpen.TotalLineLoad_kNm, 1e-6);

        // 2. DeadLoadAssistant (IS 875 Part 1): 50mm screed (20) + 1.0 light partition = 2.00 kN/m2
        var sdl = DeadLoadAssistant.Build(
            new[] { new DeadLoadAssistant.Layer { Name = "Screed", Thickness_mm = 50, Density_kNm3 = 20.0 } },
            new[] { new DeadLoadAssistant.Allowance { Name = "Light Partition", Pressure_kNm2 = 1.0 } });
        RequireClose("SDL build-up", 2.00, sdl.Total_kNm2, 1e-6);

        // 3. Is875LiveLoad (IS 875 Part 2 Table 1 & Cl. 4.1)
        RequireClose("Residential live load", 2.0, Is875LiveLoad.Find("Residential Room / Bedroom")!.UDL_kNm2, 1e-6);
        RequireClose("Office general live load", 2.5, Is875LiveLoad.Find("Office (general, above ground)")!.UDL_kNm2, 1e-6);
        RequireClose("Accessible roof live load", 1.5, Is875LiveLoad.Find("Roof — Accessible (terrace, flat)")!.UDL_kNm2, 1e-6);

        // 4. TimePeriodCalculator (IS 1893:2016 Cl. 7.6.2)
        // Bare RC MRF h = 30 m -> Ta = 0.075 * 30^0.75 = 0.961414 s
        var sMrf = new SeismicData { PeriodFrame = PeriodFrameType.RC_MRF, BuildingHeight_m = 30.0 };
        TimePeriodCalculator.Calculate(sMrf);
        RequireClose("RC MRF Ta (30m)", 0.075 * Math.Pow(30.0, 0.75), sMrf.CalculatedPeriod_s, 1e-6);

        // RC Structural wall with large Aw=0.50, h=30m, d=20m:
        // taWall = 0.075*30^0.75/sqrt(0.5) = 1.3596s vs floor 0.09*30/sqrt(20) = 0.6037s -> 1.3596s
        // With very large Aw=5.0: taWall = 0.42996s < floor 0.60374s -> floor 0.60374s MUST govern!
        var sWall = new SeismicData
        {
            PeriodFrame = PeriodFrameType.Other,
            BuildingHeight_m = 30.0,
            BaseDimension_m = 20.0,
            InfillAreaFactor_AW = 5.0
        };
        TimePeriodCalculator.Calculate(sWall);
        RequireClose("RC wall Ta Cl.7.6.2(b) floor", 0.09 * 30.0 / Math.Sqrt(20.0), sWall.CalculatedPeriod_s, 1e-6);

        Console.WriteLine("Wall, SDL, IS 875 Part 2 live load, and IS 1893 Cl. 7.6.2 period checks OK");
    }

    private static void RequireClose(string label, double expected, double actual, double tol)
    {
        if (!double.IsFinite(actual) || Math.Abs(expected - actual) > tol)
            throw new InvalidOperationException($"{label}: expected {expected:F6}, actual {actual:F6}");
    }
}
