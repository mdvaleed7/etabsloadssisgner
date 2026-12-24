namespace ETABSv1;

public enum eLoadPatternType { Dead, SuperDead, Live, ReduceLive, Rooflive }
public enum eItemType { Objects }

// One 3 x 7 m roof, a wall and an opening. Coordinates and loads in N, mm.
public partial class cSapModel
{
    public readonly SpectrumCases LoadCases = new();
    public SpectrumCases Func => LoadCases;
    public cSapModel PointObj => this;
    public cSapModel LoadPatterns => this;
    public cSapModel Story => this;
    public readonly Frames FrameObj = new();
    public Frames PropFrame => FrameObj;
    public bool Fixture, MissingLive, FailWrite, Uplift;
    public readonly Dictionary<(string, string), double> Pressures = new();

    public int GetStories_2(ref double b, ref int n, ref string[] names, ref double[] z,
        ref double[] h, ref bool[] masters, ref string[] similar, ref bool[] splice,
        ref double[] sp, ref int[] colors)
    {
        n = 2;
        names = ["Floor", "Roof"];
        z = Units == eUnits.kN_m_C ? [3, 6] : [3000, 6000];
        h = [z[0], z[1] - z[0]];
        return 0;
    }
    public int GetNameListOnStory(string name, ref int count, ref string[] ids)
    {
        count = 4;
        ids = ["A", "B", "C", "D"];
        return 0;
    }
    public int GetCoordCartesian(string id, ref double x, ref double y, ref double z, string system = "Global")
    {
        x = id is "B" or "C" ? 3000 : 0;
        y = id is "C" or "D" ? 7000 : 0;
        z = id == "E" ? 3000 : 6000;
        if (Units == eUnits.kN_m_C) { x /= 1000; y /= 1000; z /= 1000; }
        return 0;
    }
    public int GetPoints(string area, ref int n, ref string[] ids)
    {
        n = 4;
        ids = ["A","B","C",area == "Wall" ? "E" : "D"];
        return 0;
    }
    public int GetOpening(string name, ref bool opening) { opening = name == "Void"; return 0; }
    public int GetLoadType(string p, ref eLoadPatternType t)
    {
        t = p == "Office" ? eLoadPatternType.Live : eLoadPatternType.SuperDead;
        return 0;
    }
    public int GetSelfWTMultiplier(string p, ref double sw) { sw = 0; return 0; }
    public int SetLoadUniform(string name, string p, double q, int dir, bool replace, string system, eItemType type)
    {
        if (dir != 10 || !replace || FailWrite) return 1;
        Pressures[(name, p)] = q;
        return 0;
    }
    public int GetLoadUniform(string name, ref int n, ref string[] areas, ref string[] patterns,
        ref string[] systems, ref int[] dirs, ref double[] values)
    {
        if (MissingLive) return 1;
        n = 2;
        areas = [name, name];
        patterns = ["SELF_FINISH", "Office"];
        systems = ["Global","Global"];
        dirs = [10,6];
        values = [Pressures[(name,patterns[0])], (Uplift ? 1 : -1) * Pressures[(name,patterns[1])]];
        return 0;
    }
    public int GetWeightAndMass(string name, ref double w, ref double m) { w = 0.000025; return 0; }
    public int GetOConcrete_1(string name, ref double fc, ref bool light, ref double f, ref int a,
        ref int b, ref double c, ref double d, ref double e, ref double g, ref double h)
    { fc = 25; return 0; }
}

public class SpectrumCases
{
    public SpectrumCases ModalEigen => this;
    public SpectrumCases ResponseSpectrum => this;
    public readonly Dictionary<string, string> Loads = new();
    public int GetTypeOAPI(string name, ref int type, ref int subtype) { type = 1; return 0; }
    public int GetValues(string name, ref int count, ref double[] periods, ref double[] values)
    {
        (periods, values) = OptiStruct.LoadsDesigner.SeismicHelper.GetIS1893_2016_Spectrum(OptiStruct.LoadsDesigner.SiteClass.Type_II_Medium);
        count = periods.Length;
        return 0;
    }
    public int GetNameList(ref int count, ref string[] names)
    {
        names = Loads.Keys.ToArray();
        count = names.Length;
        return 0;
    }
    public int SetCase(string name) => 0;
    public int SetModalCase(string name, string modal) => 0;
    public int SetNumberModes(string name, int max, int min) => 0;
    public int GetDampConstant(string name, ref double damping) { damping = .05; return 0; }
    public int SetLoads(string name, int count, ref string[] direction, ref string[] func,
        ref double[] scale, ref string[] system, ref double[] angle)
    {
        if (count != 1 || angle[0] != 0 || system[0] != "Global" || Math.Abs(scale[0] - 156.9064) > 1e-9)
            return 1;
        Loads.Add(name, direction[0]);
        return 0;
    }
}

public class Frames
{
    public readonly Dictionary<string, double> Lines = new();
    public int GetNameList(ref int n, ref string[] names)
    {
        names = ["AB", "BC", "CD", "DA", "AC", "AE"];
        n = names.Length;
        return 0;
    }
    public int GetPoints(string name, ref string a, ref string b)
    { a = name[..1]; b = name[1..]; return 0; }
    public int GetSection(string name, ref string section, ref string auto) => 0;
    public int GetRectangle(string section, ref string file, ref string mat, ref double depth,
        ref double width, ref int color, ref string notes, ref string guid)
    { width = 200; return 0; }
    public int SetLoadDistributed(string name, string pattern, int kind, int dir, double a, double b,
        double q1, double q2, string system, bool relative, bool replace, eItemType type)
    {
        if (kind != 1 || dir != 10 || !relative || !replace || q1 != q2 || a != 0 || b != 1) return 1;
        Lines[name] = q1;
        return 0;
    }
}
