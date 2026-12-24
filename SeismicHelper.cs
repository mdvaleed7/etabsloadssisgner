using System;
using System.Collections.Generic;

namespace OptiStruct.LoadsDesigner
{
    /// <summary>
    /// IS 1893 (Part 1):2016 seismic design parameter helper.
    ///
    /// Key references:
    ///   • Zone factor Z       — Table 3 (Cl. 6.4.1)
    ///   • Importance factor I — Table 8
    ///   • Response reduction R — Table 9
    ///   • Design acceleration  — Cl. 6.4.2: Ah = Z/2 × I/R × Sa/g
    ///   • Response spectrum Sa/g for 5% damping — Cl. 6.4.2
    ///
    /// The design horizontal seismic coefficient:
    ///   Ah = (Z / 2) × (I / R) × (Sa / g)
    ///
    /// In ETABS Response Spectrum load cases, the user-defined spectrum provides
    /// the Sa/g (dimensionless) curve.  The ETABS scale factor is set to:
    ///   Scale = g × Z × I / (2 × R), using g in model length units/s².
    /// </summary>
    public static class SeismicHelper
    {
        // ── Zone Factor Z (IS 1893:2016 Table 3) ──────────────────────────────
        public static double GetZoneFactor(SeismicZone zone)
        {
            switch (zone)
            {
                case SeismicZone.II:  return 0.10;
                case SeismicZone.III: return 0.16;
                case SeismicZone.IV:  return 0.24;
                case SeismicZone.V:   return 0.36;
                default:              return 0.16;
            }
        }

        // ── Importance Factor I (IS 1893:2016 Table 8) ────────────────────────
        public static double GetImportanceFactor(ImportanceFactor imp)
        {
            switch (imp)
            {
                case ImportanceFactor.Cat_I_Critical:    return 1.5;
                case ImportanceFactor.Cat_II_Important:  return 1.2;
                case ImportanceFactor.Cat_III_Normal:
                default:                                 return 1.0;
            }
        }

        // ── Response Reduction Factor R (IS 1893:2016 Table 9) ───────────────
        public static double GetR(StructuralSystem sys)
        {
            switch (sys)
            {
                case StructuralSystem.RC_OMRF:             return 3.0;
                case StructuralSystem.RC_SMRF:             return 5.0;
                case StructuralSystem.RC_ShearWall_OMRF:   return 4.0;
                case StructuralSystem.RC_ShearWall_SMRF:   return 5.0;
                case StructuralSystem.Steel_OMRF:          return 3.0;
                case StructuralSystem.Steel_SMRF:          return 5.0;
                case StructuralSystem.Steel_CBF:           return 4.0;
                case StructuralSystem.UnreinforcedMasonry: return 1.5;
                default:                                   return 3.0;
            }
        }

        // ── IS 875 Part 2 Live Load by Occupancy ──────────────────────────────
        public static double GetLiveLoad(OccupancyType occ)
        {
            switch (occ)
            {
                case OccupancyType.Residential:        return 2.0;
                case OccupancyType.Office_General:     return 4.0;
                case OccupancyType.Office_Lobby:       return 4.0;
                case OccupancyType.Commercial_Retail:  return 4.0;
                case OccupancyType.Assembly_Hall:      return 5.0;
                case OccupancyType.Storage_Light:      return 7.5;
                case OccupancyType.Storage_Heavy:      return 12.0;
                case OccupancyType.Corridor:           return 4.0;
                case OccupancyType.Stairs:             return 5.0;
                case OccupancyType.Roof_Accessible:    return 1.5;
                case OccupancyType.Roof_Inaccessible:  return 0.75;
                default:                               return 4.0;
            }
        }
        // IS 1893 (Part 1):2016, Table 7. Fraction of seismic weight, not percent.
        public static double MinimumBaseShearRatio(SeismicZone zone) => zone switch
        {
            SeismicZone.II => .007, SeismicZone.III => .011,
            SeismicZone.IV => .016, SeismicZone.V => .024,
            _ => throw new ArgumentOutOfRangeException(nameof(zone))
        };

        // Cl. 6.4.2(a): equivalent static, 5% damping.
        public static double GetSpectralAcceleration(SiteClass soil, double T)
        {
            if (!double.IsFinite(T) || T <= 0) throw new ArgumentOutOfRangeException(nameof(T));
            return soil switch
            {
                SiteClass.Type_I_Hard => T <= .40 ? 2.5 : T < 4 ? 1 / T : .25,
                SiteClass.Type_II_Medium => T <= .55 ? 2.5 : T < 4 ? 1.36 / T : .34,
                SiteClass.Type_III_Soft => T <= .67 ? 2.5 : T < 4 ? 1.67 / T : .42,
                _ => throw new ArgumentOutOfRangeException(nameof(soil))
            };
        }

        // Cl. 6.4.2(b): only the response spectrum has a rising short-period branch.
        public static double ResponseOrdinate(SiteClass soil, double t) =>
            t >= 0 && t < .1 ? 1 + 15 * t : GetSpectralAcceleration(soil, t);

        public static (double[] Periods, double[] SaOverG) GetIS1893_2016_Spectrum(SiteClass soil)
        {
            // 0.01 s grid includes all knee periods. Extend the constant tail to 6 s.
            double[] t = Enumerable.Range(0, 401).Select(i => i / 100.0).Append(6.0).ToArray();
            return (t, Array.ConvertAll(t, period => ResponseOrdinate(soil, period)));
        }

        internal static bool MatchesSpectrum(SiteClass soil, double[] periods, double[] values)
        {
            if (periods.Length < 2 || periods.Length != values.Length ||
                periods[0] != 0 || periods[^1] < 4) return false;
            bool Matches(double t, double y) => Math.Abs(y - ResponseOrdinate(soil, t)) <= .0051;
            for (int i = 0; i < periods.Length; i++)
                if (!double.IsFinite(periods[i]) || (i > 0 && periods[i] <= periods[i-1]) ||
                    !Matches(periods[i], values[i])) return false;

            // Check interpolated ordinates too: sparse knots can overstate the 1/T branch.
            int j = 1;
            for (int i = 0; i <= 400; i++)
            {
                double t = i / 100.0;
                while (periods[j] < t) j++;
                double f = (t - periods[j-1]) / (periods[j] - periods[j-1]);
                if (!Matches(t, values[j-1] + f * (values[j] - values[j-1]))) return false;
            }
            return true;
        }

        // ETABS SetLoads requires acceleration in present length units per second squared.
        public static double GetRS_ScaleFactor(BuildingConfig cfg, double metresPerUnit)
        {
            if (!double.IsFinite(cfg.R) || cfg.R <= 0 || !double.IsFinite(metresPerUnit) || metresPerUnit <= 0)
                throw new ArgumentException("Check response reduction factor and length units.");
            return 9.80665 / metresPerUnit * cfg.ZoneFactor * cfg.ImportanceFactorValue / (2 * cfg.R);
        }

        /// <summary>
        /// Returns a human-readable summary of the seismic parameters for logging.
        /// </summary>
        public static string GetSummary(BuildingConfig cfg)
        {
            double Ah_max = cfg.ZoneFactor * cfg.ImportanceFactorValue / (2.0 * cfg.R) * 2.5;
            return
                $"Zone {cfg.Zone} → Z = {cfg.ZoneFactor:F2} | " +
                $"I = {cfg.ImportanceFactorValue:F1} | R = {cfg.R:F1} | " +
                $"Soil {cfg.SoilType} | Damping = {cfg.DampingRatio * 100:F0}% | " +
                $"Ah,max = {Ah_max:F4} (peak Sa/g = 2.5); Table 7 minimum VB/W = {MinimumBaseShearRatio(cfg.Zone):F3} (verify separately).";
        }
    }
}
