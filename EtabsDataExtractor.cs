using ETABSv1;

namespace OptiStruct.LoadsDesigner;

public class EtabsDataExtractor(cSapModel model)
{
    public double UserFy { get; set; } = 500;
    public double UserCover { get; set; } = 20;
    public double UserBarDiaMain { get; set; } = 10;
    public double UserBarDiaDist { get; set; } = 8;

    internal static bool ReadSlab(cSapModel model, string name, out string section,
        out string material, out double depth, out eShellType shell)
    {
        section = material = "";
        shell = default;
        depth = 0;
        eSlabType type = default;
        int color = 0;
        string notes = "", guid = "";
        return model.AreaObj.GetProperty(name, ref section) == 0 && !string.IsNullOrWhiteSpace(section)
            && model.PropArea.GetSlab(section, ref type, ref shell, ref material, ref depth,
                ref color, ref notes, ref guid) == 0 && type == eSlabType.Slab;
    }

    public List<SlabData> ExtractSlabs()
    {
        var units = GravityUnits.From(model.GetPresentUnits());
        var geometry = new GeometricTopologyAnalyzer(model, units);
        var panels = new Dictionary<SlabData, GeometricTopologyAnalyzer.Point[]>();
        var materials = new Dictionary<string, (double Strength, double Weight)>();
        int count = 0;
        string[] names = [];
        if (model.AreaObj.GetNameList(ref count, ref names) != 0 || (names?.Length ?? 0) != count)
            throw new InvalidOperationException("Cannot verify area object list.");

        foreach (string name in names ?? [])
        {
            var corners = geometry.Floor(name);
            if (corners.Length == 0) continue;
            var slab = new SlabData { Name = name, Fy = UserFy, Cover = UserCover,
                BarDiaMain = UserBarDiaMain, BarDiaDist = UserBarDiaDist, Fck = 0, UnitWeight = 0 };
            panels[slab] = corners;
            if (!ReadSlab(model, name, out string section, out string mat, out double depth, out var shell)
                || shell != eShellType.ShellThin || string.IsNullOrWhiteSpace(mat) || !(depth > 0))
            {
                slab.ReviewReason = "Cannot verify a solid thin-shell slab section.";
                continue;
            }
            slab.ModelThickness = slab.Thickness = depth * units.Metres * 1000;
            slab.MaterialName = mat;
            slab.SourceProperty = section;
            if (!materials.TryGetValue(mat, out var info))
                materials[mat] = info = ReadConcrete(mat, units);
            (slab.Fck, slab.UnitWeight) = info;

            if (!(info.Strength > 0 && info.Weight > 0))
                slab.ReviewReason = "Cannot verify normal-weight concrete strength and density.";
            else if (!ReadLoads(slab, units))
                slab.ReviewReason = "Check uniform gravity loads: require one live pattern, no uplift or other directions.";
        }
        geometry.AnalyzeSlabs(panels);
        return panels.Keys.ToList();
    }

    private (double, double) ReadConcrete(string matName, GravityUnits units)
    {
        eMatType matType = eMatType.Concrete;
        int symType = 0;
        int ret = model.PropMaterial.GetTypeOAPI(matName, ref matType, ref symType);
        if (ret != 0 || matType != eMatType.Concrete) return default;

        double fc=0;
        bool isLightweight = false;
        double lightWeightFactor = 0;
        int sstype = 0, sshyster = 0;
        double strainAtPeakStress = 0, strainAtUltStress = 0, finalSlope = 0;
        double frictionAngle = 0, dilationalAngle = 0;

        int r2 = model.PropMaterial.GetOConcrete_1(
            matName, ref fc, ref isLightweight, ref lightWeightFactor,
            ref sstype, ref sshyster, ref strainAtPeakStress,
            ref strainAtUltStress, ref finalSlope, ref frictionAngle, ref dilationalAngle);
        double weight = 0, mass = 0;
        if (r2 != 0 || isLightweight ||
            model.PropMaterial.GetWeightAndMass(matName, ref weight, ref mass) != 0) return default;
        return (units.Pressure(fc) / 1000, units.Pressure(weight) / units.Metres);
    }

    private bool ReadLoads(SlabData slab, GravityUnits units)
    {
        int n = 0;
        string[] areas = [], patterns = [], systems = [];
        int[] directions = [];
        double[] values = [];
        if (model.AreaObj.GetLoadUniform(slab.Name, ref n, ref areas, ref patterns,
                ref systems, ref directions, ref values) != 0 || n < 1 || areas?.Length != n ||
            patterns?.Length != n || systems?.Length != n || directions?.Length != n || values?.Length != n)
            return false;

        // Sum all uniform Dead, SuperDead, and Live patterns (supports models with multiple live patterns such as LL<=3 and LL>3 per IS 1893 Table 10).
        for (int i = 0; i < n; i++)
        {
            double q = units.Downward(values[i], directions[i], systems[i]);
            eLoadPatternType type = default;
            if (areas[i] != slab.Name || !double.IsFinite(q) || q < 0 ||
                model.LoadPatterns.GetLoadType(patterns[i], ref type) != 0) return false;
            switch (type)
            {
                case eLoadPatternType.Dead: slab.DeadLoad += q; break;
                case eLoadPatternType.SuperDead: slab.SuperimposedDeadLoad += q; break;
                case eLoadPatternType.Live:
                case eLoadPatternType.ReduceLive:
                case eLoadPatternType.Rooflive:
                    slab.LiveLoad += q;
                    break;
                default: return false;
            }
        }
        return (slab.DeadLoad + slab.SuperimposedDeadLoad + slab.LiveLoad) > 0;
    }
}
