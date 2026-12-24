using ETABSv1;

namespace OptiStruct.LoadsDesigner;

public class LoadAssigner(cSapModel model)
{
    public string AssignAllLoads(BuildingConfig cfg)
    {
        OptiStruct.LoadsDesigner.ModelWriteQualification.Deny("Assign gravity loads");
        if (model.GetModelIsLocked())
            throw new InvalidOperationException("Review results and unlock the model manually.");
        var units = GravityUnits.From(model.GetPresentUnits());
        double sdl = units.Area(cfg.SDL), live = units.Area(cfg.LiveLoad), roofLive = units.Area(cfg.RoofLiveLoad);
        double wall = units.Line(cfg.CladdingLoad_kNm), parapet = units.Line(cfg.ParapetLoad_kNm);
        eLoadPatternType deadType = default, liveType = default;
        double sw = 0;
        if (model.LoadPatterns.GetLoadType(cfg.PatternSDL, ref deadType) != 0 ||
            deadType is not (eLoadPatternType.SuperDead or eLoadPatternType.Dead) ||
            model.LoadPatterns.GetSelfWTMultiplier(cfg.PatternSDL, ref sw) != 0 || sw != 0 ||
            model.LoadPatterns.GetLoadType(cfg.PatternLive, ref liveType) != 0 ||
            liveType is not (eLoadPatternType.Live or eLoadPatternType.ReduceLive) ||
            model.LoadPatterns.GetSelfWTMultiplier(cfg.PatternLive, ref sw) != 0 || sw != 0)
            throw new InvalidOperationException("Verify SDL and live pattern types and zero self-weight multipliers.");

        double baseZ = 0;
        int count = 0;
        string[] stories = [], similar = [];
        double[] z = [], heights = [], spliceHt = [];
        bool[] master = [], splice = [];
        int[] colors = [];
        if (model.Story.GetStories_2(ref baseZ, ref count, ref stories, ref z, ref heights,
                ref master, ref similar, ref splice, ref spliceHt, ref colors) != 0 ||
            count < 1 || z?.Length != count || !z.All(double.IsFinite))
            throw new InvalidOperationException("Cannot verify story elevations.");
        var levels = z.Select(v => v * units.Metres).ToArray();
        double roof = levels.Max();

        string[] names = [];
        if (model.AreaObj.GetNameList(ref count, ref names) != 0 || count < 1 || names?.Length != count)
            throw new InvalidOperationException("No verifiable slab list.");

        var geometry = new GeometricTopologyAnalyzer(model, units);
        var floors = new List<(string Name, bool Roof)>();
        var extents = new Dictionary<double, List<GeometricTopologyAnalyzer.Point>>();
        var edges = new Dictionary<(string, string), (bool Roof, int Count)>();
        var openingEdges = new HashSet<(string, string)>();
        foreach (string name in names)
        {
            bool isOpening = false;
            if (model.AreaObj.GetOpening(name, ref isOpening) == 0 && isOpening)
            {
                int np = 0;
                string[] pids = [];
                if (model.AreaObj.GetPoints(name, ref np, ref pids) == 0 && np >= 3 && pids?.Length == np)
                {
                    var op = Array.ConvertAll(pids, geometry.ReadPoint);
                    for (int i = 0; i < op.Length; i++)
                        openingEdges.Add(GeometricTopologyAnalyzer.Edge(op[i], op[(i + 1) % op.Length]));
                }
                continue;
            }
            var p = geometry.Floor(name);
            if (!GeometricTopologyAnalyzer.Rectangle(p) ||
                !levels.Any(h => Math.Abs(h - p[0].Z) < 0.001) ||
                !EtabsDataExtractor.ReadSlab(model, name, out _, out _, out double depth, out _) ||
                !(depth > 0)) continue;
            double level = levels.First(h => Math.Abs(h - p[0].Z) < 0.001);
            bool top = roof == level;
            if (!extents.ContainsKey(level)) extents[level] = [];
            extents[level].AddRange(p);
            floors.Add((name, top));
            for (int i = 0; i < p.Length; i++)
            {
                var key = GeometricTopologyAnalyzer.Edge(p[i], p[(i + 1) % p.Length]);
                edges[key] = (top, edges.GetValueOrDefault(key).Count + 1);
            }
        }
        if (floors.Count == 0) throw new InvalidOperationException("No eligible horizontal floor slabs.");
        var bounds = extents.ToDictionary(k => k.Key, k => (
            Xmin: k.Value.Min(p => p.X), Xmax: k.Value.Max(p => p.X),
            Ymin: k.Value.Min(p => p.Y), Ymax: k.Value.Max(p => p.Y)));
        var perimeter = new List<(string Name, double Load)>();
        // Full joint-to-joint exposed exterior edges (includes recessed L/U/T/H perimeter beams; excludes interior opening edges).
        foreach (var (name, a, b) in geometry.Beams())
        {
            var edgeKey = GeometricTopologyAnalyzer.Edge(a, b);
            var edge = edges.GetValueOrDefault(edgeKey);
            if (edge.Count != 1) continue;
            var box = bounds[levels.First(h => Math.Abs(h - a.Z) < 0.001)];
            static bool On(double a, double b, double limit) =>
                Math.Abs(a - limit) < 0.001 && Math.Abs(b - limit) < 0.001;
            bool onOuterBox = On(a.X, b.X, box.Xmin) || On(a.X, b.X, box.Xmax) ||
                              On(a.Y, b.Y, box.Ymin) || On(a.Y, b.Y, box.Ymax);
            if (onOuterBox || !openingEdges.Contains(edgeKey))
                perimeter.Add((name, edge.Roof ? parapet : wall));
        }

        var errors = new List<string>();
        foreach (var (name, top) in floors)
        {
            if (model.AreaObj.SetLoadUniform(name, cfg.PatternSDL, sdl, 10, true, "Global", eItemType.Objects) != 0)
                errors.Add($"{name} SDL");
            if (model.AreaObj.SetLoadUniform(name, cfg.PatternLive, top ? roofLive : live, 10, true, "Global", eItemType.Objects) != 0)
                errors.Add($"{name} live");
        }
        foreach (var (name, load) in perimeter)
            if (model.FrameObj.SetLoadDistributed(name, cfg.PatternSDL, 1, 10, 0, 1, load, load,
                    "Global", true, true, eItemType.Objects) != 0) errors.Add($"{name} line");
        if (errors.Count > 0)
            throw new InvalidOperationException("Partial assignment; verify model. Failed: " + string.Join(", ", errors));
        return $"Gravity applied: {floors.Count} slabs ({floors.Count(x => x.Roof)} roof), " +
            $"{names.Length - floors.Count} areas skipped, {perimeter.Count} exposed-edge beams. " +
            "Verify perimeter, openings, skipped areas and unmatched edges manually.";
    }
}
