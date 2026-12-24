namespace OptiStruct.LoadsDesigner;

internal static class ModelWriteQualification
{
    internal const string Notice = "HOLD: ETABS model writing is not qualified for this route in the review build. No model changes were attempted.";
    internal static void Deny(string operation) => throw new InvalidOperationException(operation + ": " + Notice);
}
