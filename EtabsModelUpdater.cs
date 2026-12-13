using System;
using System.Collections.Generic;
using ETABSv1;
using System.Windows.Forms;

namespace AdvatechEtabsPlugin
{
    /// <summary>
    /// Writes optimised slab thicknesses back into ETABS as new shell-section
    /// properties and re-assigns the panels.
    ///
    /// PATCH NOTES (v2):
    ///  • New PushOptimizedThicknessSilent(slab) — no popup, returns a status
    ///    code.  Used by "Push ALL" so the user gets one summary popup at the
    ///    end instead of N message boxes.
    ///  • PushOptimizedThickness still exists for the single-slab button.
    ///  • RefreshView() is called once at the end of any batch so the model
    ///    redraws with the new thicknesses.
    ///  • Only reuse verified sections created by this updater in this batch.
    /// </summary>
    public class EtabsModelUpdater
    {
        private readonly cSapModel _sapModel;
        private readonly Dictionary<(string Material, double Mm), string> _created = new();

        public EtabsModelUpdater(cSapModel sapModel)
        {
            _sapModel = sapModel;
        }

        internal static double MillimetresPerUnit(string units) => units.Split('_') switch
        {
            [_, "mm", _] => 1,
            [_, "cm", _] => 10,
            [_, "m", _] => 1000,
            [_, "in", _] => 25.4,
            [_, "ft", _] => 304.8,
            _ => throw new ArgumentException($"Unsupported ETABS units: {units}")
        };

        /// <summary>Single-slab push with popup feedback.</summary>
        public void PushOptimizedThickness(SlabData slab)
        {
            var (ok, msg) = PushOptimizedThicknessSilent(slab);
            MessageBox.Show(msg,
                ok ? "Success" : "Error",
                MessageBoxButtons.OK,
                ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);

            if (ok) TryRefreshView();
        }

        /// <summary>
        /// Batch push: no popup per slab. Caller is expected to summarise.
        /// </summary>
        public (bool ok, string message) PushOptimizedThicknessSilent(SlabData slab)
        {
            try
            {
                if (!slab.CanPush || _sapModel.GetModelIsLocked())
                    return (false, "Only reviewed thickness increases on an unlocked model can be applied.");
                if (string.IsNullOrWhiteSpace(slab.Name) || !double.IsFinite(slab.Thickness) || slab.Thickness <= 0)
                    return (false, "A panel name and a positive finite thickness are required.");

                string matProp = slab.MaterialName;
                eMatType type = default;
                int sym = 0;
                if (string.IsNullOrWhiteSpace(matProp) ||
                    _sapModel.PropMaterial.GetTypeOAPI(matProp, ref type, ref sym) != 0 || type != eMatType.Concrete)
                    return (false, $"Cannot verify the concrete material for '{slab.Name}'.");

                double scale = MillimetresPerUnit(_sapModel.GetPresentUnits().ToString());
                string source = "";
                if (_sapModel.AreaObj.GetProperty(slab.Name, ref source) != 0 ||
                    source != slab.SourceProperty || !Matches(source, matProp, slab.ModelThickness / scale))
                    return (false, $"Source section for '{slab.Name}' changed or unavailable. Extract again.");
                double thickness = slab.Thickness / scale;
                var key = (matProp, slab.Thickness);
                if (!_created.TryGetValue(key, out var newPropName))
                {
                    // SetSlab modifies an existing name. Reserve fresh names across ALL area types.
                    int count = 0;
                    string[] names = Array.Empty<string>();
                    if (_sapModel.PropArea.GetNameList(ref count, ref names) != 0 ||
                        names == null || names.Length != count || Array.Exists(names, string.IsNullOrWhiteSpace))
                        return (false, "Cannot verify existing area property names.");

                    var taken = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
                    taken.UnionWith(_created.Values);
                    string stem = FormattableString.Invariant($"SLAB_{slab.Thickness:R}mm");
                    newPropName = stem;
                    for (int suffix = 1; taken.Contains(newPropName); suffix++)
                        newPropName = $"{stem}_{suffix}";

                    int ret = _sapModel.PropArea.SetSlab(newPropName, eSlabType.Slab,
                        eShellType.ShellThin, matProp, thickness);
                    if (ret != 0)
                        return (false, $"SetSlab failed for '{newPropName}' (ret={ret}).");
                }

                if (!Matches(newPropName, matProp, thickness))
                    return (false, $"Section '{newPropName}' could not be verified. Panel not assigned.");
                _created[key] = newPropName;

                // A failed or interrupted assignment may still have changed the live model.
                slab.DesignStatus = "REVIEW";
                slab.Notes = $"Assignment to '{slab.Name}' unconfirmed. Check ETABS and re-extract.";
                int retAssign = _sapModel.AreaObj.SetProperty(slab.Name, newPropName);
                if (retAssign != 0)
                    return (false, $"SetProperty returned {retAssign}. {slab.Notes}");

                string assigned = "";
                if (_sapModel.AreaObj.GetProperty(slab.Name, ref assigned) != 0 ||
                    assigned != newPropName || !Matches(assigned, matProp, thickness))
                    return (false, slab.Notes);

                slab.SourceProperty = assigned;
                slab.ModelThickness = slab.Thickness;
                slab.DesignStatus = "APPLIED";
                slab.Notes = $"Verified '{assigned}', {matProp}, {slab.Thickness:R} mm. " +
                    "Check modifiers and reanalyse before using results.";
                return (true, $"Slab '{slab.Name}': {slab.Notes}");
            }
            catch (Exception ex)
            {
                return (false, $"Unexpected error: {ex.Message}");
            }
        }

        /// <summary>Force ETABS to redraw the active view after the batch.</summary>
        public void TryRefreshView()
        {
            try { _sapModel.View.RefreshView(0, false); }
            catch { /* non-critical */ }
        }

        private bool Matches(string name, string expectedMaterial, double expectedThickness)
        {
            eSlabType slab = default;
            eShellType shell = default;
            string material = "", notes = "", guid = "";
            double thickness = 0;
            int color = 0;
            return _sapModel.PropArea.GetSlab(name, ref slab, ref shell, ref material,
                       ref thickness, ref color, ref notes, ref guid) == 0 &&
                   slab == eSlabType.Slab && shell == eShellType.ShellThin &&
                   material == expectedMaterial && thickness > 0 &&
                   Math.Abs(thickness - expectedThickness) <= 1e-10 * expectedThickness;
        }
    }
}
