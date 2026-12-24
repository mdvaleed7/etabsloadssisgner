using ETABSv1;

namespace OptiStruct.LoadsDesigner;

internal static class EtabsModelGuard
{
    public static void EnsureUnlocked(cSapModel sapModel, System.Text.StringBuilder? log)
    {
        if (sapModel.GetModelIsLocked())
            throw new InvalidOperationException("ETABS model locked. Review analysis results and unlock manually.");
    }
}
