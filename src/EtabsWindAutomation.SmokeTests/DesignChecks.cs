using OptiStruct.LoadsDesigner;

internal static class DesignChecks
{
    internal static void Run()
    {
        var errors = new List<string>();
        void Check(bool ok, string message)
        {
            if (!ok) errors.Add(message);
        }

        var invalid = new SlabData { Type = SlabType.TwoWay, Lx = 3000, Ly = 4000, Thickness = 150,
            BoundaryCase = 0, LiveLoad = 3 };
        SlabDesignEngine.DesignSlab(invalid);
        Check(invalid.DesignStatus == "REVIEW", "Missing Table 26 case must not produce a design");

        var failed = new SlabData { Type = SlabType.OneWay, Lx = 10000, Ly = 22000,
            Thickness = 150, LiveLoad = 1000, BoundaryCase = 9 };
        SlabDesignEngine.DesignSlab(failed);
        Check(failed.DesignStatus == "REVISE" && failed.Thickness == 150 &&
            failed.Notes.Contains("flexural capacity exceeded"),
            $"Failed search changed input to {failed.Thickness} mm");
        var model = new ETABSv1.cSapModel();
        failed.Name = "Rejected";
        failed.MaterialName = "M25";
        Check(!new EtabsModelUpdater(model).PushOptimizedThicknessSilent(failed).ok && model.Writes == 0,
            "Rejected trial reached ETABS");

        // Simply supported one-way strip, X ends discontinuous, both Y edges continuous.
        // Live-only elastic movement at 8 kNm/m: 5*M*L^2/(48*E*I) = 0.8 mm.
        var strip = new SlabData { Type = SlabType.OneWay, Thickness = 200, BoundaryCase = 3 };
        var def = Is456DeflectionEngine.CheckThickness(strip, 8, 0, 400, 25, 500, 4000);
        var zero = Is456DeflectionEngine.CheckThickness(strip, 0, 0, 400, 25, 500, 4000);
        Check(Math.Abs(def.CalculatedDeflection - zero.CalculatedDeflection - 0.8) < 1e-8,
            $"Wrong one-way movement: {def.CalculatedDeflection - zero.CalculatedDeflection}");

        var fixture = new ETABSv1.cSapModel { Fixture = true, Units = ETABSv1.eUnits.N_mm_C };
        fixture.Sections["Source_M25"] = ("M25", 150);
        var config = new BuildingConfig { PatternSDL = "SELF_FINISH", PatternLive = "Office",
            SDL = 1.5, RoofLiveLoad = 3, LiveLoad = 5, CladdingLoad_kNm = 12, ParapetLoad_kNm = 8 };
        var assign = new LoadAssigner(fixture);
        assign.AssignAllLoads(config);
        assign.AssignAllLoads(config);
        Check(fixture.Pressures.Count == 2 &&
            Math.Abs(fixture.Pressures[("Roof", "Office")] - .003) < 1e-12 &&
            Math.Abs(fixture.Pressures[("Roof", "SELF_FINISH")] - .0015) < 1e-12,
            "Expected only 3 and 1.5 kPa roof loads in N/mm2");
        Check(fixture.FrameObj.Lines.Count == 4 && fixture.FrameObj.Lines.Values.All(q => Math.Abs(q - 8) < 1e-10),
            "Expected 8 N/mm on four perimeter beams only");

        var reader = new EtabsDataExtractor(fixture);
        var roof = reader.ExtractSlabs().Single();
        Check(roof.Type == SlabType.OneWay && roof.BoundaryCase == 9 && roof.Lx == 3000 &&
            roof.Ly == 7000 && Math.Abs(roof.Fck - 25) < 1e-9 && Math.Abs(roof.UnitWeight - 25) < 1e-9 &&
            Math.Abs(roof.SuperimposedDeadLoad - 1.5) < 1e-9 && Math.Abs(roof.LiveLoad - 3) < 1e-9,
            "Incorrect span, material or typed gravity load");
        SlabDesignEngine.DesignSlab(roof);
        // D = 150, d = 125, Leff = 2925, wu = 12.375. Mu = 13.234 kNm/m.
        Check(roof.DesignStatus == "CANDIDATE" && roof.Thickness == 150 && !roof.CanPush &&
            Math.Abs(roof.Ast_x_bot - 253.8226) < 0.01, $"Unexpected strip design: {roof.Notes}, {roof.Ast_x_bot}");
        // Independent equilibrium fixture, identical across both plugins.
        // 1 m wide simply-supported strip with kPa numerically equal to kN/m and N-mm solver.
        double factoredLineLoad = 1.5 * (0.150 * 25 + 1.5 + 3);
        double spanM = Math.Min(3.0, 3.0 - 0.20 + 0.125);
        double momentNmm = factoredLineLoad * Math.Pow(spanM, 2) / 8 * 1e6;
        double forcePerSteelArea = 0.87 * 500;
        double a = 0.42 * Math.Pow(forcePerSteelArea, 2) / (0.36 * 25 * 1000);
        double b = forcePerSteelArea * 125;
        double referenceSteel = 2 * momentNmm / (b + Math.Sqrt(b * b - 4 * a * momentNmm));
        // Full-precision stress-block equilibrium vs implementation's Annex G constants.
        Check(Math.Abs(momentNmm / 1e6 - 13.234482421875) < 1e-9 &&
            Math.Abs(roof.Ast_x_bot - referenceSteel) < 0.05,
            $"Shared independent strip equilibrium mismatch: expected close to {referenceSteel:F6} mm²/m");
        reader.UserBarDiaMain = 20;
        var increase = reader.ExtractSlabs().Single();
        SlabDesignEngine.DesignSlab(increase);
        Check(increase.CanPush && increase.Thickness == 160 && Math.Abs(increase.Ast_x_bot - 251.826) < .01,
            $"Expected 160 mm trial: {increase.Notes}");
        var updater = new EtabsModelUpdater(fixture);
        var ignored = reader.ExtractSlabs().Single();
        SlabDesignEngine.DesignSlab(ignored);
        fixture.IgnoreAssignment = true;
        Check(!updater.PushOptimizedThicknessSilent(ignored).ok && !ignored.CanPush,
            "Unconfirmed assignment reported as success or still eligible");
        fixture.IgnoreAssignment = false;
        var applied = updater.PushOptimizedThicknessSilent(increase);
        Check(applied.ok && increase.DesignStatus == "APPLIED" && !increase.CanPush && increase.ModelThickness == 160 &&
            fixture.Sections[fixture.Panels["Roof"]] == ("M25", 160) &&
            fixture.Sections["Source_M25"] == ("M25", 150), $"Unverified slab increase: {applied.message}");
        Check(!updater.PushOptimizedThicknessSilent(increase).ok, "Reapplied completed candidate");
        fixture.Uplift = true;
        Check(reader.ExtractSlabs().Single().ReviewReason != "", "Uplift counted as gravity");
        fixture.MissingLive = true;
        Check(reader.ExtractSlabs().Single().ReviewReason != "", "Missing assignments replaced by defaults");
        fixture.FailWrite = true;
        try { assign.AssignAllLoads(config); errors.Add("Failed write not reported"); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("Partial assignment")) { }

        var us = GravityUnits.From(ETABSv1.eUnits.kip_ft_F);
        Check(Math.Abs(us.Line(14.59390294) - 1) < 1e-7 &&
            Math.Abs(us.Area(47.88025898) - 1) < 1e-7, "kip-ft conversion");
        Check(double.IsNaN(us.Downward(5, 3, "Local")), "Local load accepted as gravity");
        Check(ReinforcementDesignEngine.Detail(1000, 100, 8, true).Area == 0, "Undersupplied bars accepted");
        // Fe550 strain limit: xu/d = 0.0035 / 0.0078925. At d=100 the limit is 32.48 kNm/m.
        ReinforcementDesignEngine.CalculateAst(33, 100, 125, 25, 550, out bool over550);
        Check(over550, "Fe550 incorrectly used Fe500 limiting neutral axis");
        var post = Is456DeflectionEngine.CheckThickness(strip, 20, 0, 400, 25, 500, 13000);
        Check(post.Status == "FAIL" && post.CalculatedDeflection < 52 && strip.DeflectionRatio > 1,
            "Post-finish live deflection must govern independently of total movement");
        var square = new SlabData { Lx = 3000, Ly = 3000, Thickness = 150, LiveLoad = 3,
            SupportWidthX1 = 200, SupportWidthX2 = 200, SupportWidthY1 = 200, SupportWidthY2 = 200,
            Type = SlabType.TwoWay, BoundaryCase = 9 };
        SlabDesignEngine.DesignSlab(square);
        Check(square.DesignStatus == "CANDIDATE" && square.Ast_x_bot == 180 && square.Ast_y_bot == 180,
            "Square panel: expected 0.12 percent of 150000 mm2 on both axes");

        fixture.Units = ETABSv1.eUnits.kN_m_C;
        var stories = EtabsWindAutomation.EtabsModelExtractor.ReadStories(fixture,
            new EtabsWindAutomation.WindSettings(), new System.Text.StringBuilder());
        Check(stories.Count == 2 && stories[0].Name == "Roof" && stories[0].HeightAboveGroundM == 6 &&
            stories[0].WidthXM == 3 && stories[0].WidthYM == 7, "Roof missing or plan dimensions incorrect");

        var seismic = new BuildingConfig { Zone = SeismicZone.III, R = 5 };
        Check(Math.Abs(SeismicHelper.GetRS_ScaleFactor(seismic, 1) - .1569064) < 1e-10 &&
            Math.Abs(SeismicHelper.GetRS_ScaleFactor(seismic, .001) - 156.9064) < 1e-9, "RS acceleration units");
        foreach (var (zone, minimum) in new[] { (SeismicZone.II, 70), (SeismicZone.III, 110),
            (SeismicZone.IV, 160), (SeismicZone.V, 240) })
            Check(Math.Abs(10000 * SeismicHelper.MinimumBaseShearRatio(zone) - minimum) < 1e-8, "Table 7");
        Check(SeismicHelper.GetSpectralAcceleration(SiteClass.Type_I_Hard, .05) == 2.5 &&
            SeismicHelper.ResponseOrdinate(SiteClass.Type_I_Hard, .05) == 1.75 &&
            SeismicHelper.ResponseOrdinate(SiteClass.Type_II_Medium, 2) == .68 &&
            SeismicHelper.GetSpectralAcceleration(SiteClass.Type_I_Hard, 6) == .25 &&
            SeismicHelper.GetSpectralAcceleration(SiteClass.Type_II_Medium, 6) == .34 &&
            SeismicHelper.GetSpectralAcceleration(SiteClass.Type_III_Soft, 6) == .42, "Spectrum branches");
        Check(!SeismicHelper.MatchesSpectrum(SiteClass.Type_II_Medium, [0, .1, 4], [1, 2.5, .34]),
            "Sparse spectrum accepted");
        var (t, ordinates) = SeismicHelper.GetIS1893_2016_Spectrum(SiteClass.Type_II_Medium);
        Check(SeismicHelper.MatchesSpectrum(SiteClass.Type_II_Medium, t, ordinates), "Reference spectrum rejected");
        Check(!SeismicHelper.MatchesSpectrum(SiteClass.Type_II_Medium, t, ordinates.Select(v => 9.81 * v).ToArray()),
            "Acceleration-valued spectrum accepted");
        var writer = new LoadCaseCreator(fixture);
        fixture.Units = ETABSv1.eUnits.N_mm_C;
        writer.CreateAllCases(seismic);
        var cases = fixture.LoadCases;
        Check(cases.Loads[seismic.CaseEQX] == "U1" && cases.Loads[seismic.CaseEQY] == "U2",
            "Incorrect seismic directions");
        try { writer.CreateAllCases(seismic); errors.Add("Existing seismic case overwritten"); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already exists")) { }

        // Regression checks for 2026-12-20 audit fixes:
        // 1) IS 456 Table 26 Case 5 at Ly/Lx=1.4 must be 0.044 (not 0.045)
        Check(Math.Abs(Is456Table26.GetAlphaXPos(5, 1.4) - 0.044) < 1e-9,
            $"Table 26 Case 5 (1.4) expected 0.044, got {Is456Table26.GetAlphaXPos(5, 1.4)}");
        // 2) EffectiveSpanCalculator Cl. 22.2(b) 600 mm support threshold cap (clearSpan=9000, supports=700 > 600 -> clear span)
        double effSpan = EffectiveSpanCalculator.CalculateEffectiveSpan(9700, 700, 700, true, true, 150, SlabType.OneWay);
        Check(Math.Abs(effSpan - 9000) < 1e-6, $"Cl. 22.2(b) 600mm cap failed: expected 9000, got {effSpan}");
        // 3) FlatSlabEngine designs both orthogonal directions and populates punching check
        var flat = new SlabData { Type = SlabType.FlatSlab, Lx = 6000, Ly = 7500, Thickness = 225,
            c1 = 500, c2 = 500, DeadLoad = 1.5, LiveLoad = 3.0, Fck = 30, Fy = 500 };
        FlatSlabEngine.DesignFlatSlab(flat);
        Check(flat.Ast_x_bot > 0 && flat.Ast_y_bot > 0 && flat.Ast_y_top > flat.Ast_x_top,
            $"FlatSlabEngine orthogonal Y-span design failed: Ast_x_top={flat.Ast_x_top}, Ast_y_top={flat.Ast_y_top}");
        // 4) TimePeriodCalculator Cl. 7.6.2(b) RC wall Aw lower bound >= 0.09*h/sqrt(d)
        var sdWall = new SeismicData { PeriodFrame = PeriodFrameType.Other, BuildingHeight_m = 45, BaseDimension_m = 25, InfillAreaFactor_AW = 4.0 };
        TimePeriodCalculator.Calculate(sdWall);
        double expectedTaFloor = 0.09 * 45.0 / Math.Sqrt(25.0); // 0.81 s > 0.075*45^0.75/2 = 0.651 s
        Check(Math.Abs(sdWall.CalculatedPeriod_s - expectedTaFloor) < 1e-6,
            $"Cl. 7.6.2(b) RC wall lower bound failed: expected {expectedTaFloor:F4}, got {sdWall.CalculatedPeriod_s:F4}");

        if (errors.Count > 0) throw new Exception(string.Join("; ", errors));
        Console.WriteLine("Slab, gravity, spectrum, case assignment and rejection checks OK");
    }
}
