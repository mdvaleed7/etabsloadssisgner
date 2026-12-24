using System.Globalization;

namespace OptiStruct.LoadsDesigner;

internal sealed class PluginCompletion(Action<int>? callback)
{
    private int _finished;

    // A window close, host-startup failure, or reentrant callback must not finish twice.
    internal void Complete(int code)
    {
        if (Interlocked.Exchange(ref _finished, 1) != 0) return;
        try { callback?.Invoke(code); }
        catch { /* Never let a host callback exception escape the window. */ }
    }
}

internal static class SlabScreeningInputs
{
    internal static bool TryParse(string? grade, string? main, string? distribution, double cover,
        out double fy, out int mainDiameter, out int distributionDiameter)
    {
        fy = grade?.Trim() switch
        {
            "Fe250 (250)" => 250, "Fe415 (415)" => 415, "Fe500 (500)" => 500, "Fe550 (550)" => 550, _ => 0
        };
        mainDiameter = distributionDiameter = 0;
        return double.IsFinite(cover) && cover is >= 20 and <= 75 && fy > 0 &&
            int.TryParse(main, NumberStyles.None, CultureInfo.InvariantCulture, out mainDiameter) &&
            int.TryParse(distribution, NumberStyles.None, CultureInfo.InvariantCulture, out distributionDiameter) &&
            mainDiameter is >= 6 and <= 40 && distributionDiameter is >= 6 and <= 40;
    }
}