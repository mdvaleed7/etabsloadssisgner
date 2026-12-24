namespace OptiStruct.LoadsDesigner;

internal static class BaseShearRows
{
    internal static bool TryReadSingle(string exactCaseName, int count, string[] cases, string[] stepTypes,
        double[] stepNumbers, double[] x, double[] y, out double vx, out double vy)
    {
        vx = vy = double.NaN;
        if (string.IsNullOrWhiteSpace(exactCaseName) || count <= 0 ||
            cases?.Length != count || stepTypes?.Length != count ||
            stepNumbers?.Length != count || x?.Length != count || y?.Length != count)
            return false;
        int match = -1;
        for (int i = 0; i < count; i++)
        {
            if (!string.Equals(cases[i], exactCaseName, StringComparison.Ordinal)) continue;
            if (match != -1) return false;
            match = i;
        }
        if (match < 0 || stepNumbers[match] != 0 ||
            !(string.IsNullOrWhiteSpace(stepTypes[match]) || stepTypes[match] == "Single Value") ||
            !double.IsFinite(x[match]) || !double.IsFinite(y[match]))
            return false;
        vx = x[match]; vy = y[match];
        return true;
    }
}