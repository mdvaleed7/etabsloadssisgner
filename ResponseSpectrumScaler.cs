using System;
using System.Collections.Generic;
using System.Text;
using ETABSv1;

namespace OptiStruct.LoadsDesigner
{
    /// <summary>Outcome of one RS-scaling run, surfaced to the UI / report.</summary>
    public class RsScalingResult
    {
        public bool Success;
        public double StaticBaseShear;       // V_B (equivalent static), kN
        public double SpectrumBaseShearInit; // V_spec before scaling, kN
        public double SpectrumBaseShearFinal;// V_spec after scaling, kN
        public double InitialScaleFactor;
        public double FinalScaleFactor;
        public int Iterations;
        public string Log = "";
    }

    /// <summary>Read-only advisory checks based on independently verified case shears.</summary>
    public class ResponseSpectrumScaler
    {
        public double Tolerance { get; set; } = 0.01;
        public int MaxIterations { get; set; } = 8;

        // Retained for compatibility, but deliberately never queries or mutates the host.
        public ResponseSpectrumScaler(cSapModel sapModel) { }

        public RsScalingResult ScaleViaCase(string staticCase, string rsCase, bool alongX) =>
            new() { Log = "NOT CHECKED: automatic spectrum mutation is disabled; no model changes were made. " +
                "Requires verified per-excitation scale ratios, recovery and readback on a reviewed model copy." };

        public RsScalingResult ScaleViaCombination(string staticCase, string rsCase, bool alongX) =>
            new() { Log = "NOT CHECKED: automated analysis and output re-selection are disabled. " +
                "Use reviewed case-specific shears with PreviewFromVerifiedShears." };

        public static RsScalingResult PreviewFromVerifiedShears(double staticShearKn, double dynamicShearKn)
        {
            if (!double.IsFinite(staticShearKn) || !double.IsFinite(dynamicShearKn) ||
                staticShearKn <= 0 || dynamicShearKn <= 0)
                return new() { Log = "NOT CHECKED: both reviewed shear magnitudes must be finite and positive." };

            double multiplier = Math.Max(1, staticShearKn / dynamicShearKn);
            double projected = dynamicShearKn * multiplier;
            if (!double.IsFinite(multiplier) || !double.IsFinite(projected))
                return new() { Log = "NOT CHECKED: calculation overflow." };

            return new()
            {
                StaticBaseShear = staticShearKn, SpectrumBaseShearInit = dynamicShearKn,
                SpectrumBaseShearFinal = projected, InitialScaleFactor = 1,
                FinalScaleFactor = multiplier, Success = true,
                Log = "ADVISORY ONLY: illustrative 100% static reference, not a general code rule. Verify adopted code target and case definitions; no model operation or design approval."
            };
        }
    }
}
