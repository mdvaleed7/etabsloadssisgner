using ETABSv1;

namespace AdvatechEtabsPlugin;

internal static class EtabsModelGuard
{
    public static void EnsureUnlocked(cSapModel sapModel, System.Text.StringBuilder? log)
    {
        if (sapModel.GetModelIsLocked())
            throw new InvalidOperationException("ETABS model locked. Review analysis results and unlock manually.");
    }
}
