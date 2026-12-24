using ETABSv1;

namespace OptiStruct.LoadsDesigner;

internal readonly record struct GravityUnits(double Metres, double Kilonewtons)
{
    internal static GravityUnits From(eUnits units)
    {
        string name = units.ToString();
        double kN = name.Split('_')[0] switch
        {
            "kN" => 1, "N" => 0.001, "kip" => 4.4482216152605, "lb" => 0.0044482216152605,
            "kgf" => 0.00980665, "Ton" or "tonf" => 9.80665,
            _ => throw new ArgumentException($"Unsupported ETABS units: {units}")
        };
        return new(EtabsModelUpdater.MillimetresPerUnit(name) / 1000, kN);
    }

    private static double Checked(double load) => double.IsFinite(load) && load >= 0
        ? load : throw new ArgumentOutOfRangeException(nameof(load), "Expected finite nonnegative gravity load.");

    internal double Area(double kPa) => Checked(kPa * Metres * Metres / Kilonewtons);
    internal double Line(double kNPerM) => Checked(kNPerM * Metres / Kilonewtons);
    internal double Pressure(double value) => value * Kilonewtons / (Metres * Metres);

    internal double Downward(double value, int dir, string system) => dir switch
    {
        10 => Pressure(value),
        6 when string.Equals(system, "Global", StringComparison.OrdinalIgnoreCase) => -Pressure(value),
        _ => double.NaN
    };
}
