using ETABSv1;

namespace OptiStruct.LoadsDesigner;

// Use actual ETABS joint identities: coincident disconnected joints are not supports.
internal sealed class GeometricTopologyAnalyzer(cSapModel model, GravityUnits units)
{
    internal readonly record struct Point(string Id, double X, double Y, double Z)
    {
        internal double Distance(Point p) => Math.Sqrt((p.X-X)*(p.X-X) + (p.Y-Y)*(p.Y-Y));
    }

    private readonly Dictionary<string, Point> points = new();

    // A branch at an actual shared joint is a review candidate, not a release instruction.
    internal static HashSet<(string Frame, string End)> SecondaryEnds(
        IEnumerable<(string Name, Point I, Point J)> beams, ISet<string> supported)
    {
        var rays = new Dictionary<string, List<(string Frame, string End, double X, double Y)>>();
        foreach (var beam in beams)
        {
            double length = beam.I.Distance(beam.J);
            if (length <= .001 || Math.Abs(beam.I.Z - beam.J.Z) > .001) continue;
            void Insert(Point a, Point b, string end)
            {
                if (supported.Contains(a.Id)) return;
                if (!rays.TryGetValue(a.Id, out var list)) rays[a.Id] = list = [];
                list.Add((beam.Name, end, (b.X - a.X) / length, (b.Y - a.Y) / length));
            }
            Insert(beam.I, beam.J, "I");
            Insert(beam.J, beam.I, "J");
        }
        var candidates = new HashSet<(string, string)>();
        foreach (var list in rays.Values.Where(items => items.Count >= 3))
        {
            var through = new HashSet<string>();
            foreach (var a in list)
            foreach (var b in list)
                if (a.X * b.X + a.Y * b.Y < -0.99985) through.Add(a.Frame);
            if (through.Count == 0) continue;
            foreach (var ray in list.Where(r => !through.Contains(r.Frame)))
                candidates.Add((ray.Frame, ray.End));
        }
        return candidates;
    }

    internal Point ReadPoint(string id)
    {
        if (points.TryGetValue(id, out var p)) return p;
        double x = 0, y = 0, z = 0;
        if (model.PointObj.GetCoordCartesian(id, ref x, ref y, ref z) != 0 ||
            !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
            throw new InvalidOperationException($"Cannot read joint {id}.");
        return points[id] = new(id, x * units.Metres, y * units.Metres, z * units.Metres);
    }

    internal Point[] Floor(string name)
    {
        bool opening = false;
        int count = 0;
        string[] ids = [];
        if (model.AreaObj.GetOpening(name, ref opening) != 0 || opening ||
            model.AreaObj.GetPoints(name, ref count, ref ids) != 0 ||
            count < 3 || ids?.Length != count) return [];
        var corners = Array.ConvertAll(ids, ReadPoint);
        return corners.All(p => Math.Abs(p.Z - corners[0].Z) < 0.0001) ? corners : [];
    }

    internal IEnumerable<(string Name, Point A, Point B)> Beams()
    {
        int count = 0;
        string[] names = [];
        if (model.FrameObj.GetNameList(ref count, ref names) != 0 || (names?.Length ?? 0) != count)
            throw new InvalidOperationException("Cannot verify frame list.");
        foreach (var name in names ?? [])
        {
            string i = "", j = "";
            if (model.FrameObj.GetPoints(name, ref i, ref j) != 0)
                throw new InvalidOperationException($"Cannot verify endpoints for {name}.");
            var a = ReadPoint(i);
            var b = ReadPoint(j);
            if (Math.Abs(a.Z - b.Z) < 0.0001 && a.Distance(b) > 0.001) yield return (name, a, b);
        }
    }

    internal static (string, string) Edge(Point a, Point b) =>
        string.CompareOrdinal(a.Id, b.Id) < 0 ? (a.Id, b.Id) : (b.Id, a.Id);

    internal void AnalyzeSlabs(Dictionary<SlabData, Point[]> panels)
    {
        var counts = new Dictionary<(string, string), int>();
        foreach (var p in panels.Values)
            for (int i = 0; i < p.Length; i++)
            {
                var edge = Edge(p[i], p[(i + 1) % p.Length]);
                counts[edge] = counts.GetValueOrDefault(edge) + 1;
            }

        var widths = new Dictionary<(string, string), double>();
        foreach (var (name, a, b) in Beams())
        {
            var edge = Edge(a, b);
            if (!counts.ContainsKey(edge)) continue;
            string section = "", auto = "", file = "", mat = "", notes = "", guid = "";
            double depth = 0, width = 0;
            int color = 0;
            if (model.FrameObj.GetSection(name, ref section, ref auto) != 0 ||
                model.PropFrame.GetRectangle(section, ref file, ref mat, ref depth, ref width,
                    ref color, ref notes, ref guid) != 0)
                width = 0;
            double widthMm = width * units.Metres * 1000;
            widths[edge] = widths.TryGetValue(edge, out double existingWidth)
                ? Math.Max(existingWidth, widthMm)
                : widthMm;
        }

        foreach (var (slab, p) in panels)
        {
            if (slab.ReviewReason != "") continue;
            if (!Rectangle(p))
            {
                slab.ReviewReason = "Requires a horizontal rectangular panel.";
                continue;
            }
            var edges = Enumerable.Range(0, 4).Select(i => Edge(p[i], p[(i+1)%4])).ToArray();
            if (edges.Any(e => !(widths.GetValueOrDefault(e) > 0) || counts[e] > 2))
            {
                slab.ReviewReason = "Verify supports manually: four full-edge rectangular beams required.";
                continue;
            }

            double d01 = p[0].Distance(p[1]), d12 = p[1].Distance(p[2]);
            slab.Lx = 1000 * Math.Min(d01, d12);
            slab.Ly = 1000 * Math.Max(d01, d12);
            slab.Type = slab.Ly > 2 * slab.Lx ? SlabType.OneWay : SlabType.TwoWay;

            // Pair opposite edges even when all four sides have the same length.
            int x = d01 <= d12 ? 1 : 0, y = 1 - x;
            slab.SupportWidthX1 = widths[edges[x]];
            slab.SupportWidthX2 = widths[edges[x+2]];
            slab.SupportWidthY1 = widths[edges[y]];
            slab.SupportWidthY2 = widths[edges[y+2]];
            slab.IsContinuousX1 = counts[edges[x]] == 2;
            slab.IsContinuousX2 = counts[edges[x+2]] == 2;
            slab.IsContinuousY1 = counts[edges[y]] == 2;
            slab.IsContinuousY2 = counts[edges[y+2]] == 2;
            int shortDisc = 4 - counts[edges[y]] - counts[edges[y+2]];
            int longDisc = 4 - counts[edges[x]] - counts[edges[x+2]];
            slab.BoundaryCase = (shortDisc, longDisc) switch
            {
                (0,0) => 1, (1,0) => 2, (0,1) => 3, (1,1) => 4, (2,0) => 5,
                (0,2) => 6, (2,1) => 7, (1,2) => 8, (2,2) => 9, _ => 0
            };
        }
    }

    internal static bool Rectangle(Point[] p)
    {
        if (p.Length != 4 || p.Select(v => v.Id).Distinct().Count() != 4) return false;
        for (int i = 0; i < 4; i++)
        {
            var a = p[i];
            var b = p[(i+1)%4];
            var c = p[(i+2)%4];
            double dot = (a.X-b.X)*(c.X-b.X) + (a.Y-b.Y)*(c.Y-b.Y);
            if (a.Distance(b) < 0.001 || Math.Abs(dot) > 1e-6 * a.Distance(b) * b.Distance(c)) return false;
        }
        return true;
    }
}
