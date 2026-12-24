using OptiStruct.LoadsDesigner;

// In-memory CSI surface for the linked production updater. Never loads COM.
namespace ETABSv1;

public enum eUnits { N_mm_C, kN_mm_C, kN_cm_C, kN_m_C, kip_in_F, kip_ft_F, Unknown }
public enum eMatType { Concrete }
public enum eSlabType { Slab }
public enum eShellType { ShellThin }

public partial class cSapModel
{
    public cSapModel PropArea => this;
    public cSapModel PropMaterial => this;
    public cSapModel AreaObj => this;
    public cSapModel View => this;
    public void RefreshView(int window, bool zoom) { }
    public eUnits Units = eUnits.kN_mm_C;
    public eUnits GetPresentUnits() => Units;
    public bool Locked, IgnoreAssignment;
    public bool GetModelIsLocked() => Locked;
    public int GetProperty(string panel, ref string name)
    {
        name = Panels.GetValueOrDefault(panel, panel == "B" ? "Source_M30" : "Source_M25");
        return 0;
    }
    public int GetTypeOAPI(string material, ref eMatType type, ref int sym) => material is "M25" or "M30" ? 0 : 1;
    public readonly Dictionary<string, (string Material, double Thickness)> Sections = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, string> Panels = new();
    public int ListError, WriteError, Writes;
    public bool ModifierReadError, IgnoreModifierWrite;
    public readonly Dictionary<string, double[]> Modifiers = new(StringComparer.OrdinalIgnoreCase);
    public int GetModifiers(string name, ref double[] values)
    {
        values = Modifiers.GetValueOrDefault(name, Enumerable.Repeat(1.0, 10).ToArray()).ToArray();
        return ModifierReadError ? 1 : 0;
    }
    public int SetModifiers(string name, ref double[] values)
    {
        if (!IgnoreModifierWrite) Modifiers[name] = values.ToArray();
        return 0;
    }
    public int GetNameList(ref int count, ref string[] names)
    {
        names = Fixture ? ["Roof", "Wall", "Void"] : Sections.Keys.ToArray();
        count = names.Length;
        return ListError;
    }
    public int SetSlab(string name, eSlabType slab, eShellType shell, string material, double thickness)
    {
        Writes++;
        if (WriteError == 0) Sections[name] = (material, thickness);
        return WriteError;
    }
    public int GetSlab(string name, ref eSlabType slab, ref eShellType shell, ref string material,
                       ref double thickness, ref int color, ref string notes, ref string guid)
    {
        (material, thickness) = Sections[name];
        return 0;
    }
    public int SetProperty(string panel, string name)
    {
        if (!IgnoreAssignment) Panels[panel] = name;
        return 0;
    }
}

internal static class SlabChecks
{
    public static void Run()
    {
        var model = new cSapModel();
        model.Sections["Source_M25"] = ("M25", 100);
        model.Sections["Source_M30"] = ("M30", 100);
        model.Modifiers["Source_M25"] = [1, 1, 1, .25, .25, .25, 1, 1, 1, 1];
        model.Sections["slab_200mm"] = ("M40", 180);
        model.Sections["SLAB_200mm_1"] = ("M40", 190);
        var updater = new EtabsModelUpdater(model);
        void Push(string name, string material, double mm, bool expected = true)
        {
            var result = updater.PushOptimizedThicknessSilent(new SlabData
                { Name = name, MaterialName = material, Thickness = mm, ModelThickness = 100,
                  SourceProperty = "Source_" + material, DesignStatus = "CANDIDATE", Type = SlabType.OneWay });
            if (result.ok != expected || model.Panels.ContainsKey(name) != expected)
                throw new Exception($"{name}: unexpected write result: {result.message}");
        }

        Push("A", "M25", 200);
        Push("B", "M30", 200);
        Push("C", "M25", 200.4);
        Push("D", "M25", 200);
        if (model.Sections["slab_200mm"] != ("M40", 180) || model.Sections["SLAB_200mm_1"] != ("M40", 190) ||
            model.Sections[model.Panels["A"]] != ("M25", 200) || model.Sections[model.Panels["B"]] != ("M30", 200) ||
            model.Sections[model.Panels["C"]] != ("M25", 200.4) || model.Panels["A"] != model.Panels["D"] ||
            model.Writes != 3) throw new Exception("Slab section collision or incorrect batch reuse");

        model.Locked = true;
        Push("Locked", "M25", 220, false);
        model.Locked = false;
        model.Sections["Source_M25"] = ("M25", 120);
        Push("Stale", "M25", 220, false);
        model.Sections["Source_M25"] = ("M25", 100);
        model.Sections[model.Panels["A"]] = ("M30", 200);
        Push("Changed", "M25", 200, false);
        model.ListError = 1;
        Push("NoList", "M25", 220, false);
        model.ListError = 0;
        Push("NoMat", "", 220, false);
        Push("Invalid", "M25", double.NaN, false);
        model.Units = eUnits.Unknown;
        Push("BadUnit", "M25", 220, false);
        if (model.Writes != 3) throw new Exception("Invalid write reached SetSlab");
        model.Units = eUnits.kN_mm_C;
        model.WriteError = 1;
        Push("Failure", "M25", 220, false);
        model.WriteError = 0;
        Push("Retry", "M25", 220);

        foreach (var (unit, value) in new[] { (eUnits.kN_m_C, .3048), (eUnits.kN_cm_C, 30.48),
                     (eUnits.kip_in_F, 12d), (eUnits.kip_ft_F, 1d) })
        {
            var test = new cSapModel { Units = unit };
            test.Sections["Source_M25"] = ("M25", value / 2);
            var push = new EtabsModelUpdater(test).PushOptimizedThicknessSilent(
                new SlabData { Name = "U", MaterialName = "M25", Thickness = 304.8, ModelThickness = 152.4,
                    SourceProperty = "Source_M25", DesignStatus = "CANDIDATE", Type = SlabType.OneWay });
            if (!push.ok || Math.Abs(test.Sections[test.Panels["U"]].Thickness - value) > 1e-10)
                throw new Exception($"Wrong thickness for {unit}");
        }
        if (!model.Modifiers[model.Panels["Retry"]].SequenceEqual(model.Modifiers["Source_M25"]))
            throw new Exception("Source section modifiers were not preserved");
        model.ModifierReadError = true;
        int before = model.Writes;
        Push("UnknownModifiers", "M25", 225, false);
        if (model.Writes != before) throw new Exception("Created section before confirming source modifiers");
        model.ModifierReadError = false;
        model.IgnoreModifierWrite = true;
        Push("UnconfirmedModifiers", "M25", 230, false);
        Console.WriteLine("Slab identity, units, modifier preservation and fail-closed readback OK");
    }
}
