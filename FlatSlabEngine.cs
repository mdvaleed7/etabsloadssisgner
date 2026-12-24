using System;

namespace OptiStruct.LoadsDesigner
{
    /// <summary>
    /// Direct Design Method for flat slabs (IS 456:2000 Cl. 31) in BOTH orthogonal
    /// directions (L1 = Lx and L2 = Ly), plus two-perimeter punching-shear checks
    /// (Cl. 31.6.1 &amp; Cl. 31.6.2.2) and Annex C deflection on the governing span.
    /// </summary>
    public static class FlatSlabEngine
    {
        public static void DesignFlatSlab(SlabData slab)
        {
            double fck    = slab.Fck > 0 ? slab.Fck : 25;
            double fy     = slab.Fy  > 0 ? slab.Fy  : 500;
            double gamma  = slab.UnitWeight > 0 ? slab.UnitWeight : 25.0;
            double cover  = slab.Cover;
            double dbMain = slab.BarDiaMain;
            double dbDist = slab.BarDiaDist > 0 ? slab.BarDiaDist : dbMain;

            double Lx = slab.Lx;            // mm
            double Ly = slab.Ly;            // mm
            double c1 = slab.c1;            // mm (along Lx)
            double c2 = slab.c2;            // mm (along Ly)
            double original = slab.Thickness;

            if (Lx <= 0 || Ly <= 0 || c1 <= 0 || c2 <= 0 || original <= 0)
            {
                slab.DesignStatus = "REVIEW";
                slab.Notes = "Verify positive flat-slab spans, column sizes and thickness.";
                return;
            }

            bool isSafe       = false;
            bool punchingSafe = false;
            int  iterations   = 0;
            const int MAX_ITER = 20;

            double finalDeflection = 0;
            double limitA          = 0;

            while (!isSafe && iterations < MAX_ITER)
            {
                double D       = slab.Thickness;
                double dx_slab = D - cover - dbMain / 2.0;
                double dy_slab = D - cover - dbMain - dbDist / 2.0;
                double d_drop  = slab.HasDrop && slab.DropDepth > D ? (slab.DropDepth - cover - dbMain / 2.0) : dx_slab;
                double d_avg   = 0.5 * (dx_slab + dy_slab);

                if (dx_slab <= 0 || dy_slab <= 0 || d_drop <= 0)
                {
                    slab.Thickness += 10; iterations++; continue;
                }

                // ── Clear spans in BOTH orthogonal directions (IS 456 Cl. 31.4.2.2: Ln >= 0.65 L) ──
                double Ln_x = Math.Max(Lx - c1, 0.65 * Lx);
                double Ln_y = Math.Max(Ly - c2, 0.65 * Ly);

                // ── Loads ──────────────────────────────────────────────────
                double selfWeight = (D / 1000.0) * gamma;
                double w_service  = selfWeight + slab.DeadLoad + slab.SuperimposedDeadLoad + slab.LiveLoad;
                double w_perm     = selfWeight + slab.DeadLoad + slab.SuperimposedDeadLoad;
                double wu         = 1.5 * w_service;

                double Lx_m = Lx / 1000.0, Ly_m = Ly / 1000.0;
                double Ln_x_m = Ln_x / 1000.0, Ln_y_m = Ln_y / 1000.0;

                // ── DDM static moments in BOTH X and Y directions (Cl. 31.4.2.2) ──
                double M0_x = wu * Ly_m * Ln_x_m * Ln_x_m / 8.0; // spanning X (tributary Ly)
                double M0_y = wu * Lx_m * Ln_y_m * Ln_y_m / 8.0; // spanning Y (tributary Lx)

                // IS 456 Cl. 31.4.3.3: interior (-0.65/+0.35); end panel without edge beam (-0.75 int / +0.63 pos / -0.26 ext)
                double negFrac = slab.IsEndPanel ? 0.75 : 0.65;
                double posFrac = slab.IsEndPanel ? 0.63 : 0.35;

                // Strip widths (IS 456 Cl. 31.5.5): col strip = 0.5 * min(Lx, Ly)
                double colStrip = 0.5 * Math.Min(Lx_m, Ly_m);
                double midStripX = Math.Max(0.1, Ly_m - colStrip); // width for X-spanning middle strip
                double midStripY = Math.Max(0.1, Lx_m - colStrip); // width for Y-spanning middle strip

                // Column strip takes 75% neg / 60% pos; middle strip takes 25% neg / 40% pos (Cl. 31.5.5.3)
                double d_neg_x = slab.HasDrop ? d_drop : dx_slab;
                double d_neg_y = slab.HasDrop ? Math.Max(1.0, d_drop - dbMain) : dy_slab;

                double Ast_x_col_neg = ReinforcementDesignEngine.CalculateAst(0.75 * negFrac * M0_x / colStrip,  d_neg_x, D, fck, fy, out bool o1);
                double Ast_x_col_pos = ReinforcementDesignEngine.CalculateAst(0.60 * posFrac * M0_x / colStrip,  dx_slab, D, fck, fy, out bool o2);
                double Ast_x_mid_neg = ReinforcementDesignEngine.CalculateAst(0.25 * negFrac * M0_x / midStripX, dx_slab, D, fck, fy, out bool o3);
                double Ast_x_mid_pos = ReinforcementDesignEngine.CalculateAst(0.40 * posFrac * M0_x / midStripX, dx_slab, D, fck, fy, out bool o4);

                double Ast_y_col_neg = ReinforcementDesignEngine.CalculateAst(0.75 * negFrac * M0_y / colStrip,  d_neg_y, D, fck, fy, out bool o5);
                double Ast_y_col_pos = ReinforcementDesignEngine.CalculateAst(0.60 * posFrac * M0_y / colStrip,  dy_slab, D, fck, fy, out bool o6);
                double Ast_y_mid_neg = ReinforcementDesignEngine.CalculateAst(0.25 * negFrac * M0_y / midStripY, dy_slab, D, fck, fy, out bool o7);
                double Ast_y_mid_pos = ReinforcementDesignEngine.CalculateAst(0.40 * posFrac * M0_y / midStripY, dy_slab, D, fck, fy, out bool o8);

                slab.IsOverReinforced = o1 || o2 || o3 || o4 || o5 || o6 || o7 || o8;
                if (slab.IsOverReinforced)
                {
                    slab.Thickness += 10; iterations++; continue;
                }

                // Store governing X and Y column-strip demands (middle strip summarized in Notes)
                slab.Ast_x_top = Math.Max(Ast_x_col_neg, Ast_x_mid_neg);
                slab.Ast_x_bot = Math.Max(Ast_x_col_pos, Ast_x_mid_pos);
                slab.Ast_y_top = Math.Max(Ast_y_col_neg, Ast_y_mid_neg);
                slab.Ast_y_bot = Math.Max(Ast_y_col_pos, Ast_y_mid_pos);

                int[] preferredDia = { (int)dbMain, (int)dbDist, 12, 16, 20 };
                slab.Bars_x_top = ReinforcementDesignEngine.SelectBars(slab.Ast_x_top, d_neg_x, true, preferredDia) + " (X Col-)";
                slab.Bars_x_bot = ReinforcementDesignEngine.SelectBars(slab.Ast_x_bot, dx_slab, true, preferredDia) + " (X Col+)";
                slab.Bars_y_top = ReinforcementDesignEngine.SelectBars(slab.Ast_y_top, d_neg_y, true, preferredDia) + " (Y Col-)";
                slab.Bars_y_bot = ReinforcementDesignEngine.SelectBars(slab.Ast_y_bot, dy_slab, true, preferredDia) + " (Y Col+)";

                // ── Punching shear (IS 456 Cl. 31.6.1 & Cl. 31.6.2.2) ──────
                // Unbalanced moment transfer magnification: 1.15 interior, 1.40 edge/end panel
                double momentMag = slab.IsEndPanel ? 1.40 : 1.15;
                double d_punch1 = slab.HasDrop ? d_drop : d_avg;
                double maxC = Math.Max(c1, c2);
                double beta_c = maxC > 0 ? Math.Min(c1, c2) / maxC : 1.0;
                double ks = Math.Min(1.0, 0.5 + beta_c);
                double tau_c = ks * 0.25 * Math.Sqrt(fck);

                double bo1_m = 2.0 * ((c1 + d_punch1) + (c2 + d_punch1)) / 1000.0;
                double area1_m2 = ((c1 + d_punch1) * (c2 + d_punch1)) / 1e6;
                double V1 = momentMag * wu * Math.Max(0.0, Lx_m * Ly_m - area1_m2);
                double tau_v1 = (V1 * 1000.0) / (bo1_m * 1000.0 * d_punch1);
                bool punch1Ok = tau_v1 <= tau_c;

                // Critical section 2 outside drop panel (when drop panel is present)
                double tau_v2 = 0.0;
                bool punch2Ok = true;
                if (slab.HasDrop && slab.DropL1 > c1 && slab.DropL2 > c2)
                {
                    double bo2_m = 2.0 * ((slab.DropL1 + d_avg) + (slab.DropL2 + d_avg)) / 1000.0;
                    double area2_m2 = ((slab.DropL1 + d_avg) * (slab.DropL2 + d_avg)) / 1e6;
                    double V2 = momentMag * wu * Math.Max(0.0, Lx_m * Ly_m - area2_m2);
                    tau_v2 = (V2 * 1000.0) / (bo2_m * 1000.0 * d_avg);
                    punch2Ok = tau_v2 <= 0.25 * Math.Sqrt(fck); // drop perimeter uses ks = 1.0 (or min drop aspect)
                }

                punchingSafe = punch1Ok && punch2Ok;
                double tau_gov = Math.Max(tau_v1, tau_v2);
                slab.PunchingShearStatus = punchingSafe
                    ? $"SAFE (tv_col={tau_v1:F2}{(slab.HasDrop ? $", tv_drop={tau_v2:F2}" : "")} <= tc={tau_c:F2})"
                    : $"FAIL (tv_max={tau_gov:F2} > tc={tau_c:F2})";

                // ── Deflection (Annex C) on GOVERNING longer span ──────────
                bool yGoverns = Ln_y >= Ln_x;
                double Ln_gov = yGoverns ? Ln_y : Ln_x;
                double Ln_gov_m = Ln_gov / 1000.0;
                double trib_gov_m = yGoverns ? Lx_m : Ly_m;
                double Ast_gov = yGoverns ? Ast_y_col_pos : Ast_x_col_pos;

                double M0_srv = w_service * trib_gov_m * Ln_gov_m * Ln_gov_m / 8.0;
                double M0_prm = w_perm    * trib_gov_m * Ln_gov_m * Ln_gov_m / 8.0;
                double M_srv_per_m = posFrac * 0.60 * M0_srv / colStrip;
                double M_prm_per_m = posFrac * 0.60 * M0_prm / colStrip;

                var deflResult = Is456DeflectionEngine.CheckThickness(
                    slab, M_srv_per_m, M_prm_per_m, Ast_gov, fck, fy, Ln_gov);

                if (deflResult.Status == "SAFE" && punchingSafe)
                {
                    isSafe          = true;
                    finalDeflection = deflResult.CalculatedDeflection;
                    limitA          = deflResult.AllowableDeflection;

                    slab.DesignStatus = "SAFE";
                    slab.Notes =
                        $"Flat-slab DDM (both X & Y, mag={momentMag:F2}). D={slab.Thickness:F0}mm" +
                        (slab.HasDrop ? $" (+drop {slab.DropDepth:F0}mm)" : "") +
                        $". {slab.PunchingShearStatus}. " +
                        $"Mid-strip Ast: X(-{Ast_x_mid_neg:F0}/+{Ast_x_mid_pos:F0}), Y(-{Ast_y_mid_neg:F0}/+{Ast_y_mid_pos:F0}) mm²/m. " +
                        $"Defl(L={Ln_gov:F0}mm)={finalDeflection:F1}mm <= {limitA:F1}mm.";
                    break;
                }
                else
                {
                    slab.Thickness += 10;
                    iterations++;
                }
            }

            if (!isSafe)
            {
                slab.Thickness = original;
                slab.DesignStatus = punchingSafe ? "FAIL (Deflection)" : "FAIL (Punching)";
                slab.Notes =
                    $"Flat-slab DDM. {slab.PunchingShearStatus}. " +
                    $"a={finalDeflection:F1}mm, lim={limitA:F1}mm. Original {original:F0}mm retained after {MAX_ITER} trials.";
            }
        }
    }
}
