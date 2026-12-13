using System;

namespace AdvatechEtabsPlugin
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
                // Equal centre spans and supports: keep the larger effective span for both axes.
                if (slab.Lx == slab.Ly && slab.SupportWidthX1 == slab.SupportWidthY1 &&
                    slab.SupportWidthX2 == slab.SupportWidthY2 &&
                    !slab.IsContinuousX1 && !slab.IsContinuousX2 &&
                    !slab.IsContinuousY1 && !slab.IsContinuousY2)
                    Ly_eff = Math.Max(Ly_eff, Lx_eff);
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
                double ax_pos_use = 0;    // coefficient used for deflection moment lookup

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
                    ax_pos_use = ax_pos;
                }
                else if (slab.Type == SlabType.OneWay)
                {
                    // PATCH v3: distinguish simply-supported vs continuous.
                    // For a one-way slab the spanning direction is the SHORT span (X).
                    bool isContinuous = slab.IsContinuousX1 || slab.IsContinuousX2;

                    double ax_pos, ax_neg;
                    if (isContinuous)
                    {
                        // IS 456 Cl. 22.5 simplified coefficients
                        ax_pos = 1.0 / 12.0;
                        ax_neg = 1.0 / 10.0;
                    }
                    else
                    {
                        // Simply-supported one-way slab
                        ax_pos = 1.0 / 8.0;
                        ax_neg = 0.0;
                    }

                    Mx_pos = ax_pos * wFactored * Lx_m * Lx_m;
                    Mx_neg = ax_neg * wFactored * Lx_m * Lx_m;
                    ax_pos_use = ax_pos;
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

                double M_service = ax_pos_use * totalService * Lx_m * Lx_m;
                double M_perm    = ax_pos_use * totalDL      * Lx_m * Lx_m;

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
                slab.Notes = $"Preliminary only. Case {slab.BoundaryCase}, Lx={Lx_eff:F0} mm, " +
                    $"wu={wFactored:F3} kN/m², Mx=+{Mx_pos:F2}/-{Mx_neg:F2}, " +
                    $"My=+{My_pos:F2}/-{My_neg:F2} kNm/m, deflection ratio={slab.DeflectionRatio:F2}. " +
                    "Verify supports, forces, shear, serviceability and detailing separately.";
                return;
            }

            slab.Thickness = original;
            slab.ClearDesign();
            slab.DesignStatus = "REVISE";
            slab.Notes = $"Last trial {original + 10 * (MAX_ITER - 1):F1} mm: {lastFailure}. " +
                $"No acceptable trial. Original {original:F1} mm retained.";
        }
    }
}
