namespace OptiStruct.LoadsDesigner;

// This class exists ONLY in the existing offline mock benchmark project and cannot be built into the plugin.
// It preserves historical writer-contract fixture coverage; actual candidate DLL gates are tested separately.
internal static class ModelWriteQualification
{
    internal static void Deny(string operation) { }
}
