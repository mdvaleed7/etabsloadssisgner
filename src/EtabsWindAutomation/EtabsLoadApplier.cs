using System.Text;
using ETABSv1;

namespace EtabsWindAutomation;

public sealed class EtabsLoadApplier
{
    private readonly cSapModel _sapModel;
    private readonly StringBuilder _log;

    public EtabsLoadApplier(cSapModel sapModel, StringBuilder log)
    {
        _sapModel = sapModel;
        _log = log;
    }

    public void EnsureWindPatternsAndCases(WindSettings settings)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("EnsureWindPatternsAndCases");
        var names = WindPatternNames(settings.LoadNaming).ToArray();
        if (names.Any(string.IsNullOrWhiteSpace) ||
            names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length ||
            !string.Equals(settings.LoadApplication.CoordinateSystem, "Global", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Use distinct wind patterns and global coordinates.");
        foreach (var name in names)
        {
            EnsureLoadPattern(name, eLoadPatternType.Wind);
            EnsureStaticLinearCase(name, name);
        }
    }

    public void ApplyWindStoryForces(WindSettings settings, WindCalculationResult result)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("ApplyWindStoryForces");
        if (_sapModel.GetPresentUnits() != eUnits.kN_m_C)
            throw new InvalidOperationException("ApplyWindStoryForces requires ETABS present units to be kN_m_C to prevent unit scaling errors.");
        ApplyDirection(result.X.Stories, settings.LoadNaming.WindXPlus, globalXSign: 1.0, globalYSign: 0.0, settings);
        ApplyDirection(result.X.Stories, settings.LoadNaming.WindXMinus, globalXSign: -1.0, globalYSign: 0.0, settings);
        ApplyCrossDirection(result.X.Stories, settings.LoadNaming.CrossWindXPlus, globalXSign: 0.0, globalYSign: 1.0, settings);
        ApplyCrossDirection(result.X.Stories, settings.LoadNaming.CrossWindXMinus, globalXSign: 0.0, globalYSign: -1.0, settings);

        ApplyDirection(result.Y.Stories, settings.LoadNaming.WindYPlus, globalXSign: 0.0, globalYSign: 1.0, settings);
        ApplyDirection(result.Y.Stories, settings.LoadNaming.WindYMinus, globalXSign: 0.0, globalYSign: -1.0, settings);
        ApplyCrossDirection(result.Y.Stories, settings.LoadNaming.CrossWindYPlus, globalXSign: 1.0, globalYSign: 0.0, settings);
        ApplyCrossDirection(result.Y.Stories, settings.LoadNaming.CrossWindYMinus, globalXSign: -1.0, globalYSign: 0.0, settings);
    }

    public void ApplyConfiguredBeamAndSlabLoads(WindSettings settings)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("ApplyConfiguredBeamAndSlabLoads");
        foreach (var rule in settings.BeamDistributedLoadRules.Where(r => !string.IsNullOrWhiteSpace(r.GroupName)))
        {
            EnsureLoadPattern(rule.LoadPattern, eLoadPatternType.Other);
            var ret = _sapModel.FrameObj.SetLoadDistributed(
                rule.GroupName,
                rule.LoadPattern,
                rule.LoadType,
                rule.Direction,
                rule.RelativeStart,
                rule.RelativeEnd,
                rule.ValueStart,
                rule.ValueEnd,
                rule.CoordinateSystem,
                RelDist: true,
                Replace: rule.ReplaceExisting,
                ItemType: eItemType.Group);
            EtabsApi.WarnOnFailure(_log, ret, $"FrameObj.SetLoadDistributed group={rule.GroupName} pattern={rule.LoadPattern}");
        }

        foreach (var rule in settings.SlabUniformLoadRules.Where(r => !string.IsNullOrWhiteSpace(r.GroupName)))
        {
            EnsureLoadPattern(rule.LoadPattern, eLoadPatternType.Other);
            var ret = _sapModel.AreaObj.SetLoadUniform(
                rule.GroupName,
                rule.LoadPattern,
                rule.Value,
                rule.Direction,
                rule.ReplaceExisting,
                rule.CoordinateSystem,
                eItemType.Group);
            EtabsApi.WarnOnFailure(_log, ret, $"AreaObj.SetLoadUniform group={rule.GroupName} pattern={rule.LoadPattern}");
        }
    }

    public void ApplyConfiguredModifiers(WindSettings settings)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("ApplyConfiguredModifiers");
        foreach (var rule in settings.FrameModifierRules.Where(r => !string.IsNullOrWhiteSpace(r.Target)))
        {
            var values = rule.Values.ToArray();
            var ret = rule.TargetKind.Equals("Property", StringComparison.OrdinalIgnoreCase)
                ? _sapModel.PropFrame.SetModifiers(rule.Target, ref values)
                : _sapModel.FrameObj.SetModifiers(rule.Target, ref values, ToItemType(rule.TargetKind));
            EtabsApi.WarnOnFailure(_log, ret, $"Frame modifier target={rule.Target} kind={rule.TargetKind}");
        }

        foreach (var rule in settings.AreaModifierRules.Where(r => !string.IsNullOrWhiteSpace(r.Target)))
        {
            var values = rule.Values.ToArray();
            var ret = rule.TargetKind.Equals("Property", StringComparison.OrdinalIgnoreCase)
                ? _sapModel.PropArea.SetModifiers(rule.Target, ref values)
                : _sapModel.AreaObj.SetModifiers(rule.Target, ref values, ToItemType(rule.TargetKind));
            EtabsApi.WarnOnFailure(_log, ret, $"Area modifier target={rule.Target} kind={rule.TargetKind}");
        }
    }

    public void CreateConfiguredCombinations(WindSettings settings)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("Create configured combinations");
        int existingCount = 0;
        string[] existingNames = Array.Empty<string>();
        _sapModel.RespCombo.GetNameList(ref existingCount, ref existingNames);
        var existing = new HashSet<string>(existingNames ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

        foreach (var combo in settings.CombinationRules.Where(c => !string.IsNullOrWhiteSpace(c.Name)))
        {
            if (existing.Contains(combo.Name))
            {
                if (!combo.ReplaceExisting)
                {
                    _log.AppendLine($"SKIP existing combination '{combo.Name}' (set ReplaceExisting=true to overwrite).");
                    continue;
                }
                _sapModel.RespCombo.Delete(combo.Name);
            }
            var ret = _sapModel.RespCombo.Add(combo.Name, ComboType: 0);
            EtabsApi.WarnOnFailure(_log, ret, $"RespCombo.Add {combo.Name}");
            if (ret == 0) existing.Add(combo.Name);

            foreach (var term in combo.Terms)
            {
                var nameType = eCNameType.LoadCase;
                ret = _sapModel.RespCombo.SetCaseList(combo.Name, ref nameType, term.CaseName, term.ScaleFactor);
                EtabsApi.WarnOnFailure(_log, ret, $"RespCombo.SetCaseList combo={combo.Name} case={term.CaseName}");
            }
        }
    }

    private static IEnumerable<string> WindPatternNames(LoadNamingSettings names)
    {
        yield return names.WindXPlus;
        yield return names.WindXMinus;
        yield return names.WindYPlus;
        yield return names.WindYMinus;
        yield return names.CrossWindXPlus;
        yield return names.CrossWindXMinus;
        yield return names.CrossWindYPlus;
        yield return names.CrossWindYMinus;
    }

    private void ApplyDirection(
        IReadOnlyList<WindStoryResult> rows,
        string loadPattern,
        double globalXSign,
        double globalYSign,
        WindSettings settings)
    {
        ApplyPointLoadsByStory(rows, loadPattern, row => row.AlongStoryForceKn, globalXSign, globalYSign, settings);
    }

    private void ApplyCrossDirection(
        IReadOnlyList<WindStoryResult> rows,
        string loadPattern,
        double globalXSign,
        double globalYSign,
        WindSettings settings)
    {
        ApplyPointLoadsByStory(rows, loadPattern, row => row.CrossWindStoryForceKn, globalXSign, globalYSign, settings);
    }

    private void ApplyPointLoadsByStory(
        IReadOnlyList<WindStoryResult> rows,
        string loadPattern,
        Func<WindStoryResult, double> forceSelector,
        double globalXSign,
        double globalYSign,
        WindSettings settings)
    {
        foreach (var row in rows)
        {
            var pointCount = 0;
            string[] pointNames = Array.Empty<string>();
            var ret = _sapModel.PointObj.GetNameListOnStory(row.StoryName, ref pointCount, ref pointNames);
            if (ret != 0 || pointCount < 1 || pointNames?.Length != pointCount ||
                pointNames.Distinct().Count() != pointCount)
                throw new InvalidOperationException($"Cannot distribute {loadPattern} on {row.StoryName}; check partial writes.");
            var forcePerPoint = forceSelector(row) / pointCount;
            if (!double.IsFinite(forcePerPoint))
                throw new InvalidOperationException($"Invalid force on {row.StoryName}.");
            foreach (var pointName in pointNames)
            {
                var values = new[]
                {
                    globalXSign * forcePerPoint,
                    globalYSign * forcePerPoint,
                    0.0,
                    0.0,
                    0.0,
                    0.0
                };

                ret = _sapModel.PointObj.SetLoadForce(
                    pointName,
                    loadPattern,
                    ref values,
                    Replace: settings.LoadApplication.ReplaceExistingWindPointLoads,
                    CSys: settings.LoadApplication.CoordinateSystem,
                    ItemType: eItemType.Objects);
                EtabsApi.Check(ret, $"PointObj.SetLoadForce point={pointName} pattern={loadPattern}");
            }
        }
    }

    private void EnsureLoadPattern(string name, eLoadPatternType type)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var count = 0;
        string[] names = Array.Empty<string>();
        EtabsApi.Check(_sapModel.LoadPatterns.GetNameList(ref count, ref names), "LoadPatterns.GetNameList");
        if (names.Any(existing => existing.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            if (type == eLoadPatternType.Wind)
            {
                eLoadPatternType existingType = default;
                double sw = 0;
                if (_sapModel.LoadPatterns.GetLoadType(name, ref existingType) != 0 || existingType != type ||
                    _sapModel.LoadPatterns.GetSelfWTMultiplier(name, ref sw) != 0 || sw != 0)
                    throw new InvalidOperationException($"Check wind pattern {name}: type or self-weight mismatch.");
            }
            return;
        }

        EtabsApi.Check(_sapModel.LoadPatterns.Add(name, type, SelfWTMultiplier: 0.0, AddAnalysisCase: false), $"LoadPatterns.Add {name}");
        _log.AppendLine($"Created load pattern {name}.");
    }

    private void EnsureStaticLinearCase(string caseName, string loadPatternName)
    {
        EtabsApi.Check(_sapModel.LoadCases.StaticLinear.SetCase(caseName), $"StaticLinear.SetCase {caseName}");
        string[] loadTypes = { "Load" };
        string[] loadNames = { loadPatternName };
        double[] scaleFactors = { 1.0 };
        EtabsApi.Check(
            _sapModel.LoadCases.StaticLinear.SetLoads(caseName, 1, ref loadTypes, ref loadNames, ref scaleFactors),
            $"StaticLinear.SetLoads {caseName}");
    }

    private static eItemType ToItemType(string targetKind)
    {
        return targetKind.Equals("SelectedObjects", StringComparison.OrdinalIgnoreCase)
            ? eItemType.SelectedObjects
            : targetKind.Equals("Object", StringComparison.OrdinalIgnoreCase)
                ? eItemType.Objects
                : eItemType.Group;
    }
}
