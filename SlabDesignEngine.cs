using System;

namespace OptiStruct.LoadsDesigner
{
    // Preliminary uniform-gravity strip sizing only, not an ETABS force design.
    public class SlabDesignEngine
    {
        public static void DesignSlab(SlabData slab)
        {
            if (slab.ModelThickness > 0) slab.Thickness = slab.ModelThickness;
            double original = slab.Thickness;
            slab.ClearDesign();
            if (!string.IsNullOrEmpty(slab.ReviewReason)) return;
            double[] inputs = { slab.Lx, slab.Ly, original, slab.Fck, slab.Fy, slab.Cover,
                slab.BarDiaMain, slab.BarDiaDist, slab.UnitWeight, slab.DeadLoad, slab.LiveLoad,
                slab.SuperimposedDeadLoad, slab.SupportWidthX1, slab.SupportWidthX2,
                slab.SupportWidthY1, slab.SupportWidthY2 };
            if (Array.Exists(inputs, v => !double.IsFinite(v) || v < 0) ||
                slab.Lx <= (slab.SupportWidthX1 + slab.SupportWidthX2) / 2 ||
                slab.Ly <= (slab.SupportWidthY1 + slab.SupportWidthY2) / 2 ||
                slab.Lx > slab.Ly || original <= 0 || slab.UnitWeight <= 0 || slab.Fck < 20 ||
                slab.Fy is not (250 or 415 or 500 or 550) || slab.Cover < 20 ||
                slab.BarDiaMain <= 0 || slab.BarDiaDist <= 0 ||
                slab.Type is not (SlabType.OneWay or SlabType.TwoWay) ||
                (slab.Type == SlabType.TwoWay && slab.BoundaryCase is < 1 or > 9))
            {
                slab.Notes = "Verify geometry, support case, materials and loads before sizing.";
                return;
            }

            double fck = slab.Fck;
            double fy = slab.Fy;
            double cover  = slab.Cover;
            double dbMain = slab.BarDiaMain;
            double dbDist = slab.BarDiaDist;

            const int MAX_ITER = 20;
            string lastFailure = "minimum thickness or bar diameter";
            for (int trial = 0; trial < MAX_ITER; trial++)
            {
                slab.Thickness = original + 10 * trial;
                if (slab.Thickness < Math.Max(100, 8 * Math.Max(dbMain, dbDist))) continue;
                double d  = slab.Thickness - cover - dbMain / 2.0;
                double dy = slab.Thickness - cover - dbMain - dbDist / 2.0;
                if (d <= 0 || dy <= 0)
                {
                    lastFailure = "insufficient effective depth";
                    continue;
                }
                // ── Effective spans (IS 456 Cl. 22.2) ─────────────────────
                double Lx_eff = EffectiveSpanCalculator.CalculateEffectiveSpan(
                    slab.Lx, slab.SupportWidthX1, slab.SupportWidthX2,
                    slab.IsContinuousX1, slab.IsContinuousX2, d, slab.Type);

                double Ly_eff = EffectiveSpanCalculator.CalculateEffectiveSpan(
                    slab.Ly, slab.SupportWidthY1, slab.SupportWidthY2,
                    slab.IsContinuousY1, slab.IsContinuousY2, dy, slab.Type);
                // Square panels with equal support widths and equal continuity (continuous or SS):
                // inner-layer dy < d would otherwise make Ly_eff < Lx_eff and falsely abort design.
                if (slab.Lx == slab.Ly && slab.SupportWidthX1 == slab.SupportWidthY1 &&
                    slab.SupportWidthX2 == slab.SupportWidthY2 &&
                    slab.IsContinuousX1 == slab.IsContinuousY1 &&
                    slab.IsContinuousX2 == slab.IsContinuousY2)
                    Ly_eff = Math.Max(Ly_eff, Lx_eff);
                else if (slab.Lx == slab.Ly && Ly_eff < Lx_eff && (Lx_eff - Ly_eff) <= (dbMain + dbDist))
                    Ly_eff = Lx_eff;
                if (slab.Type == SlabType.TwoWay && (Ly_eff < Lx_eff || Ly_eff > 2 * Lx_eff))
                {
                    slab.Thickness = original;
                    slab.ClearDesign();
                    slab.Notes = "Review effective span ratio and support directions.";
                    return;
                }

                double selfWeight = slab.Thickness / 1000 * slab.UnitWeight;
                double totalDL      = selfWeight + slab.DeadLoad + slab.SuperimposedDeadLoad;
                double totalService = totalDL + slab.LiveLoad;
                double wFactored    = 1.5 * totalService;                       // IS 875 Pt 5

                double Lx_m  = Lx_eff / 1000.0;

                // ── Bending moments per metre (kN·m/m) ────────────────────
                double Mx_pos = 0, My_pos = 0, Mx_neg = 0, My_neg = 0;
                double M_service = 0, M_perm = 0;

                if (slab.Type == SlabType.TwoWay)
                {
                    double lyLx = Ly_eff / Lx_eff;
                    double ax_pos = Is456Table26.GetAlphaXPos(slab.BoundaryCase, lyLx);
                    double ax_neg = Is456Table26.GetAlphaXNeg(slab.BoundaryCase, lyLx);
                    double ay_pos = Is456Table26.GetAlphaYPos(slab.BoundaryCase);
                    double ay_neg = Is456Table26.GetAlphaYNeg(slab.BoundaryCase);

                    // IS 456 Cl. 24.4: M = α · w · Lx² (short span) for BOTH directions
                    Mx_pos = ax_pos * wFactored * Lx_m * Lx_m;
                    Mx_neg = ax_neg * wFactored * Lx_m * Lx_m;
                    My_pos = ay_pos * wFactored * Lx_m * Lx_m;
                    My_neg = ay_neg * wFactored * Lx_m * Lx_m;
                    M_service = ax_pos * totalService * Lx_m * Lx_m;
                    M_perm    = ax_pos * totalDL      * Lx_m * Lx_m;
                }
                else if (slab.Type == SlabType.OneWay)
                {
                    // IS 456:2000 Table 12 — separate Dead & Live coefficients for continuous spans
                    bool bothCont = slab.IsContinuousX1 && slab.IsContinuousX2;
                    bool oneCont  = slab.IsContinuousX1 ^ slab.IsContinuousX2;
                    double wDL_u = 1.5 * totalDL;
                    double wLL_u = 1.5 * slab.LiveLoad;

                    if (bothCont)
                    {
                        // Interior span: +DL/16 + LL/12; interior support: -DL/12 - LL/9
                        Mx_pos    = (wDL_u / 16.0 + wLL_u / 12.0) * Lx_m * Lx_m;
                        Mx_neg    = (wDL_u / 12.0 + wLL_u / 9.0)  * Lx_m * Lx_m;
                        M_service = (totalDL / 16.0 + slab.LiveLoad / 12.0) * Lx_m * Lx_m;
                        M_perm    = (totalDL / 16.0) * Lx_m * Lx_m;
                    }
                    else if (oneCont)
                    {
                        // End span (near middle of end span & support next to end): +DL/12 + LL/10; -DL/10 - LL/9
                        Mx_pos    = (wDL_u / 12.0 + wLL_u / 10.0) * Lx_m * Lx_m;
                        Mx_neg    = (wDL_u / 10.0 + wLL_u / 9.0)  * Lx_m * Lx_m;
                        M_service = (totalDL / 12.0 + slab.LiveLoad / 10.0) * Lx_m * Lx_m;
                        M_perm    = (totalDL / 12.0) * Lx_m * Lx_m;
                    }
                    else
                    {
                        // Simply-supported one-way slab
                        Mx_pos    = (wFactored / 8.0) * Lx_m * Lx_m;
                        Mx_neg    = 0.0;
                        M_service = (totalService / 8.0) * Lx_m * Lx_m;
                        M_perm    = (totalDL / 8.0)      * Lx_m * Lx_m;
                    }
                }
                // ── Required steel & over-reinforcement check ─────────────
                slab.Ast_x_bot = ReinforcementDesignEngine.CalculateAst(
                    Mx_pos, d,  slab.Thickness, fck, fy, out bool over1);
                slab.Ast_y_bot = ReinforcementDesignEngine.CalculateAst(
                    My_pos, dy, slab.Thickness, fck, fy, out bool over2);
                slab.Ast_x_top = ReinforcementDesignEngine.CalculateAst(
                    Mx_neg, d,  slab.Thickness, fck, fy, out bool over3);
                slab.Ast_y_top = ReinforcementDesignEngine.CalculateAst(
                    My_neg, dy, slab.Thickness, fck, fy, out bool over4);

                // IS 456:2000 Annex D-1.6: negative steel at restrained discontinuous edges >= 50% of midspan positive steel
                if (slab.Type == SlabType.TwoWay)
                {
                    if (Mx_neg <= 0) slab.Ast_x_top = Math.Max(slab.Ast_x_top, 0.5 * slab.Ast_x_bot);
                    if (My_neg <= 0) slab.Ast_y_top = Math.Max(slab.Ast_y_top, 0.5 * slab.Ast_y_bot);
                }

                if (over1 || over2 || over3 || over4)
                {
                    lastFailure = "flexural capacity exceeded";
                    continue;
                }

                bool twoWay = slab.Type == SlabType.TwoWay;
                var xb = ReinforcementDesignEngine.Detail(slab.Ast_x_bot, d, dbMain, true);
                var xt = ReinforcementDesignEngine.Detail(slab.Ast_x_top, d, dbMain, true);
                var yb = ReinforcementDesignEngine.Detail(slab.Ast_y_bot, dy, dbDist, twoWay);
                var yt = ReinforcementDesignEngine.Detail(slab.Ast_y_top, dy, dbDist, twoWay);
                if (xb.Area < slab.Ast_x_bot || xt.Area < slab.Ast_x_top ||
                    yb.Area < slab.Ast_y_bot || yt.Area < slab.Ast_y_top)
                {
                    lastFailure = "selected bars cannot provide the required steel";
                    continue;
                }

                // ── IS 456:2000 Cl. 40.2.1.1 & Table 19/20 One-Way Shear Check ──
                double shearCoeff = (slab.Type == SlabType.OneWay && (slab.IsContinuousX1 || slab.IsContinuousX2)) ? 0.60 : 0.50;
                double vuKNPerM = shearCoeff * wFactored * Lx_m;
                double tauV = vuKNPerM / d; // (Vu * 1000 N) / (1000 mm * d mm) = Vu / d MPa
                double ptPct = Math.Clamp(100.0 * xb.Area / (1000.0 * d), 0.15, 3.0);
                double betaShear = Math.Max(1.0, 0.80 * fck / (6.89 * ptPct));
                double tauC = 0.85 * Math.Sqrt(0.80 * fck) * (Math.Sqrt(1.0 + 5.0 * betaShear) - 1.0) / (6.0 * betaShear);
                double kDepth = SlabShearDepthFactor(slab.Thickness);
                double tauCMax = Math.Min(0.628 * Math.Sqrt(fck), 4.0);
                double tauCap = Math.Min(kDepth * tauC, tauCMax);
                if (tauV > tauCap)
                {
                    lastFailure = $"one-way shear τv={tauV:F2} MPa exceeds k·τc={tauCap:F2} MPa";
                    continue;
                }

                var defl = Is456DeflectionEngine.CheckThickness(
                    slab, M_service, M_perm, xb.Area, fck, fy, Lx_eff);
                if (defl.Status != "SAFE")
                {
                    lastFailure = $"deflection ratio {slab.DeflectionRatio:F2} exceeds 1";
                    continue;
                }

                slab.Bars_x_bot = xb.Text;
                slab.Bars_x_top = xt.Text;
                slab.Bars_y_bot = yb.Text;
                slab.Bars_y_top = yt.Text;
                slab.DesignStatus = "CANDIDATE";
                string torsionNote = (twoWay && slab.BoundaryCase >= 2)
                    ? $" Corner torsion mesh (IS 456 Annex D-1.8 over {Lx_eff / 5.0:F0} mm): 0.75·Ast={0.75 * slab.Ast_x_bot:F0} mm²/m (2-disc) / 0.375·Ast={0.375 * slab.Ast_x_bot:F0} mm²/m (1-disc)."
                    : "";
                slab.Notes = $"Preliminary only. Case {slab.BoundaryCase}, Lx={Lx_eff:F0} mm, " +
                    $"wu={wFactored:F3} kN/m², Mx=+{Mx_pos:F2}/-{Mx_neg:F2}, " +
                    $"My=+{My_pos:F2}/-{My_neg:F2} kNm/m, shear τv={tauV:F2}≤{tauCap:F2} MPa, deflection ratio={slab.DeflectionRatio:F2}.{torsionNote} " +
                    "Verify supports, forces, serviceability and detailing separately.";
                return;
            }

            slab.Thickness = original;
            slab.ClearDesign();
            slab.DesignStatus = "REVISE";
            slab.Notes = $"Last trial {original + 10 * (MAX_ITER - 1):F1} mm: {lastFailure}. " +
                $"No acceptable trial. Original {original:F1} mm retained.";
        }

        // IS 456:2000 Cl. 40.2.1.1 solid-slab depth factor k
        private static double SlabShearDepthFactor(double thicknessMm)
        {
            if (thicknessMm >= 300.0) return 1.00;
            if (thicknessMm <= 150.0) return 1.30;
            return 1.30 - 0.30 * (thicknessMm - 150.0) / 150.0;
        }
    }
}
