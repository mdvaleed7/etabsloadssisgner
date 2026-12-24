using ETABSv1;

namespace OptiStruct.LoadsDesigner;

public class LoadCaseCreator(cSapModel model)
{
    // The installed ETABS 24 interface can read the user curve but cannot set it.
    public void VerifySpectrum(BuildingConfig cfg)
    {
        if (cfg.DampingRatio != .05)
            throw new InvalidOperationException("Automatic setup supports 5% damping only.");
        int count = 0, type = 0, subtype = 0;
        double[] periods = [], values = [];
        string name = cfg.RSFunctionName;
        if (model.Func.GetTypeOAPI(name, ref type, ref subtype) != 0 || type != 1 ||
            model.Func.GetValues(name, ref count, ref periods, ref values) != 0 ||
            periods?.Length != count || values?.Length != count ||
            !SeismicHelper.MatchesSpectrum(cfg.SoilType, periods, values))
            throw new InvalidOperationException($"Define and verify '{name}' in ETABS: 5% damping, " +
                $"dimensionless Sa/g for {cfg.SoilType}, 0 to at least 4 seconds. Check units and curve spacing.");
    }

    public string CreateAllCases(BuildingConfig cfg)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("CreateAllCases");
        if (model.GetModelIsLocked()) throw new InvalidOperationException("Unlock manually before editing cases.");
        VerifySpectrum(cfg);
        var units = model.GetPresentUnits();
        double scale = SeismicHelper.GetRS_ScaleFactor(cfg, GravityUnits.From(units).Metres);
        string[] targets = [cfg.CaseModal, cfg.CaseEQX, cfg.CaseEQY];
        if (targets.Any(string.IsNullOrWhiteSpace) || targets.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 3)
            throw new InvalidOperationException("Specify distinct modal, X and Y case names.");

        int count = 0;
        string[] names = [];
        Check(model.LoadCases.GetNameList(ref count, ref names), "list load cases");
        if ((names?.Length ?? 0) != count) throw new InvalidOperationException("Incomplete load case list.");
        var existing = new HashSet<string>(names ?? [], StringComparer.OrdinalIgnoreCase);
        if (existing.Contains(cfg.CaseEQX) || existing.Contains(cfg.CaseEQY))
            throw new InvalidOperationException("Spectrum case already exists. Review it or choose unused case names.");

        var modal = model.LoadCases.ModalEigen;
        if (!existing.Contains(cfg.CaseModal)) Check(modal.SetCase(cfg.CaseModal), "create modal case");
        Check(modal.SetNumberModes(cfg.CaseModal, cfg.NumberOfModes, 1), "configure eigenmodes");
        CreateRSCase(cfg.CaseEQX, "U1", cfg, scale);
        CreateRSCase(cfg.CaseEQY, "U2", cfg, scale);

        return $"{SeismicHelper.GetSummary(cfg)}\n" +
            $"Global X/Y: {cfg.CaseEQX} U1, {cfg.CaseEQY} U2, 0 degrees. Scale={scale:G8} ({units}, length/s²).\n" +
            "Mass source unchanged. Verify seismic weight, modal participation, damping, modal/directional " +
            "combination, eccentricity and base shear separately.";
    }

    private void CreateRSCase(string name, string direction, BuildingConfig cfg, double scale)
    {
        var rs = model.LoadCases.ResponseSpectrum;
        string[] directions = [direction], functions = [cfg.RSFunctionName], systems = ["Global"];
        double[] factors = [scale], angles = [0];
        Check(rs.SetCase(name), $"create {name}");
        Check(rs.SetModalCase(name, cfg.CaseModal), $"set modal case for {name}");
        Check(rs.SetLoads(name, 1, ref directions, ref functions, ref factors, ref systems, ref angles),
            $"assign {direction} to {name}");
        double damping = 0;
        Check(rs.GetDampConstant(name, ref damping), $"verify damping for {name}");
        if (!double.IsFinite(damping) || Math.Abs(damping - cfg.DampingRatio) > 1e-8)
            throw new InvalidOperationException($"Check damping for {name}. Review partial case assignments.");
    }

    private static void Check(int result, string operation)
    {
        if (result != 0)
            throw new InvalidOperationException($"Cannot {operation} (ETABS {result}). Review partial case changes.");
    }
}
