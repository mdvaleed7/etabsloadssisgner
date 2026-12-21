using System.Text;
using ETABSv1;

namespace EtabsWindAutomation;

public static class EtabsModelExtractor
{
    public static IReadOnlyList<StoryGeometry> ReadStories(cSapModel sapModel, WindSettings settings, StringBuilder log)
    {
        if (!settings.ModelGeometry.UseEtabsStories)
        {
            return settings.ModelGeometry.ManualStories
                .OrderByDescending(s => s.HeightAboveGroundM)
                .ToArray();
        }

        var storyCount = 0;
        string[] storyNames = Array.Empty<string>();
        double[] elevations = Array.Empty<double>();
        double[] heights = Array.Empty<double>();
        bool[] isMaster = Array.Empty<bool>();
        string[] similarTo = Array.Empty<string>();
        bool[] spliceAbove = Array.Empty<bool>();
        double[] spliceHeight = Array.Empty<double>();

        double baseElevation = 0;
        int[] colors = [];
        EtabsApi.Check(
            sapModel.Story.GetStories_2(ref baseElevation,
                ref storyCount,
                ref storyNames,
                ref elevations,
                ref heights,
                ref isMaster,
                ref similarTo,
                ref spliceAbove,
                ref spliceHeight, ref colors),
            "Story.GetStories_2");
        if (storyCount <= 0 || storyNames?.Length != storyCount ||
            elevations?.Length != storyCount || heights?.Length != storyCount)
            throw new InvalidOperationException("Incomplete ETABS story data.");

        var stories = new List<StoryGeometry>();
        for (var i = 0; i < storyCount; i++)
        {
            if (!double.IsFinite(elevations[i]) || !double.IsFinite(heights[i]) || heights[i] <= 0)
                throw new InvalidOperationException($"Invalid dimensions for story {storyNames[i]}.");
            if (elevations[i] <= 0.0)
            {
                continue;
            }

            var (widthX, widthY) = GetStoryPlanDimensions(sapModel, storyNames[i]);

            stories.Add(new StoryGeometry
            {
                Name = storyNames[i],
                StoryHeightM = heights[i],
                HeightAboveGroundM = elevations[i],
                WidthXM = widthX,
                WidthYM = widthY,
                TerrainCategory = settings.TerrainCategory
            });
        }

        if (stories.Count == 0) throw new InvalidOperationException("No stories above ground datum.");
        var ordered = stories.OrderByDescending(s => s.HeightAboveGroundM).ToArray();
        log.AppendLine($"Read {ordered.Length} positive-elevation stories from ETABS.");
        return ordered;
    }

    private static (double WidthX, double WidthY) GetStoryPlanDimensions(cSapModel sapModel, string storyName)
    {
        var pointCount = 0;
        string[] pointNames = Array.Empty<string>();
        var ret = sapModel.PointObj.GetNameListOnStory(storyName, ref pointCount, ref pointNames);
        if (ret != 0 || pointCount < 2 || pointNames?.Length != pointCount)
            throw new InvalidOperationException($"Cannot read point list for story {storyName}.");

        var xs = new List<double>(pointCount);
        var ys = new List<double>(pointCount);
        for (var i = 0; i < pointCount; i++)
        {
            var x = 0.0;
            var y = 0.0;
            var z = 0.0;
            ret = sapModel.PointObj.GetCoordCartesian(pointNames[i], ref x, ref y, ref z, "Global");
            if (ret != 0 || !double.IsFinite(x) || !double.IsFinite(y))
                throw new InvalidOperationException($"Invalid coordinates on story {storyName}.");
            xs.Add(x);
            ys.Add(y);
        }

        var widthX = xs.Max() - xs.Min();
        var widthY = ys.Max() - ys.Min();
        if (widthX <= 0.0 || widthY <= 0.0)
            throw new InvalidOperationException($"Invalid plan dimensions for story {storyName}.");

        return (widthX, widthY);
    }
}

