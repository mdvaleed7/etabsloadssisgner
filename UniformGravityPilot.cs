using System.Globalization;
using System.Text;

namespace OptiStruct.LoadsDesigner;

// Exactly two named, bounded, append-only SDL assignments for the technical QA workflow.
internal static class UniformGravityPilot
{
    internal const string ScopeSuffix="_NOT_FOR_CONSTRUCTION.qa-copy.EDB";
    internal const string HoldMessage="QA copy only. This pilot never saves, replaces existing loads, creates cases/patterns or runs analysis.";
    internal sealed record Inputs(string Path,string Pattern,IReadOnlyList<UniformGravityTransaction.Request> Assignments);
    internal sealed record Preview(Inputs Inputs,UniformGravityTransaction.Target Target,UniformGravityTransaction.Review Review,string Confirmation,string Display);
    internal static Inputs Parse(string path,string pattern,string lines)
    {
        path=path.Trim();pattern=pattern.Trim();
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal)||
           !Path.GetFileName(path).EndsWith(ScopeSuffix,StringComparison.Ordinal))
            throw new InvalidOperationException($"Enter the existing full local path of the disposable model ending exactly in {ScopeSuffix}.");
        path=Path.GetFullPath(path);
        if(new DriveInfo(Path.GetPathRoot(path)!).DriveType!=DriveType.Fixed)
            throw new InvalidOperationException("Use a fixed local disk for the disposable QA copy.");
        if(pattern.Length is <4 or >50||!pattern.StartsWith("QA_",StringComparison.Ordinal)||pattern.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='_'))
            throw new InvalidOperationException("Enter the existing QA_ pattern name (ASCII letters, numbers or underscores).");
        string[] rows=lines.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        if(rows.Length!=2)throw new InvalidOperationException("Provide exactly two slab lines: unique object ID = pressure in kN/m².");
        var targets=rows.Select(line=>{
            string[] cells=line.Split('=',StringSplitOptions.TrimEntries);
            if(cells.Length!=2||cells[0].Length is <1 or >80||cells[0].Any(char.IsControl)||
               !double.TryParse(cells[1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double pressure)||
               !double.IsFinite(pressure)||pressure<=0||pressure>20)
                throw new InvalidOperationException("Each line must be an exact slab object ID and a positive decimal pressure up to 20 kN/m² (example: QA_SLAB_A = 1.25).");
            return new UniformGravityTransaction.Request(cells[0],pressure);
        }).ToArray();
        if(targets.Select(c=>c.Area).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=2)
            throw new InvalidOperationException("The two slab object IDs must be distinct.");
        return new(path,pattern,Array.AsReadOnly(targets));
    }

    internal static Preview Build(Inputs inputs,UniformGravityTransaction.Port port)
    {
        var target=port.Current();
        if(!StringComparer.OrdinalIgnoreCase.Equals(target.FullPath,inputs.Path))
            throw new InvalidOperationException("Active ETABS model is not the exact named disposable target.");
        var review=UniformGravityTransaction.Prepare(port,target,inputs.Pattern,inputs.Assignments);
        string confirmation="APPEND "+Path.GetFileName(inputs.Path);
        var text=new StringBuilder();
        text.AppendLine("REVIEW ONLY — no write attempted.")
            .AppendLine($"Target: {target.FullPath}")
            .AppendLine($"SHA-256: {target.SavedSha256}")
            .AppendLine($"Units: {target.Units}; existing zero-weight Super Dead pattern: {inputs.Pattern}.")
            .AppendLine("New loads: Global gravity (direction 10), one uniform object load per named slab. No replacement.");
        foreach(var (row,original) in review.Requested.Zip(review.Original))
        {
            text.AppendLine($"{row.Area}: APPEND {row.PressureKnM2.ToString("G17",CultureInfo.InvariantCulture)} kN/m²; {original.Rows.Count} existing rows preserved.");
            foreach(var prior in original.Rows)
                text.AppendLine($"  Existing {prior.Pattern}: {prior.Value.ToString("G17",CultureInfo.InvariantCulture)} kN/m² ({prior.CoordinateSystem}, direction {prior.Direction}).");
        }
        text.AppendLine("Type exactly: "+confirmation);
        return new(inputs,target,review,confirmation,text.ToString());
    }

    internal static UniformGravityTransaction.Outcome Confirm(Preview preview,Inputs current,string typed,UniformGravityTransaction.Port port)
    {
        bool same=StringComparer.OrdinalIgnoreCase.Equals(preview.Inputs.Path,current.Path)&&
            preview.Inputs.Pattern==current.Pattern&&preview.Inputs.Assignments.SequenceEqual(current.Assignments);
        if(!same||!string.Equals(preview.Confirmation,typed,StringComparison.Ordinal))
            return new(false,false,false,"No writes attempted. Preview inputs or exact confirmation do not match.");
        return UniformGravityTransaction.Apply(port,preview.Review,preview.Target);
    }
}
