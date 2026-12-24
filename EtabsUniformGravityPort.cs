using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ETABSv1;

namespace OptiStruct.LoadsDesigner;

// Deliberately no UI entry point. The caller must bind the approved exact ETABS PID using typed CSI Helper.GetObjectProcess.
internal sealed class EtabsUniformGravityPort(cSapModel model,string approvedPath,string reviewedPattern,bool allowIsolatedRollbackProbe=false)
    : UniformGravityTransaction.Port
{
    private static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    private readonly string file=Path.GetFullPath(approvedPath);
    private readonly Dictionary<string,UniformGravityTransaction.UniformRow> attempts=new(Names);
    private static void Check(int result,string what)
    {
        if(result!=0)throw new InvalidOperationException($"{what}: ETABS return {result}.");
    }
    public UniformGravityTransaction.Target Current()
    {
        string full=model.GetModelFilename(true);
        bool direct=Path.IsPathFullyQualified(full??"")&&Names.Equals(Path.GetFullPath(full!),file);
        bool alias=!direct&&Names.Equals(Path.GetExtension(full),".$et")&&Names.Equals(model.GetModelFilename(false),Path.GetFileName(file))&&
            Path.IsPathFullyQualified(model.GetModelFilepath())&&Names.Equals(Path.GetFullPath(Path.Combine(model.GetModelFilepath(),Path.GetFileName(file))),file);
        if((!direct&&!alias)||!file.EndsWith(".qa-copy.EDB",StringComparison.OrdinalIgnoreCase)||!File.Exists(file))
            throw new InvalidOperationException("The active saved ETABS QA-copy path was not corroborated.");
        for(FileSystemInfo? entry=new FileInfo(file);entry is not null;entry=entry is FileInfo info?info.Directory:((DirectoryInfo)entry).Parent)
            if((entry.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException("Reparse points are not allowed in the disposable target path.");
        using var read=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        return new(file,Convert.ToHexString(SHA256.HashData(read)),model.GetPresentUnits().ToString(),model.GetModelIsLocked());
    }
    public bool IsReviewedZeroWeightPattern(string pattern)
    {
        if(!Names.Equals(pattern,reviewedPattern)||string.IsNullOrWhiteSpace(pattern))return false;
        eLoadPatternType type=default;double sw=double.NaN;
        return model.LoadPatterns.GetLoadType(pattern,ref type)==0&&type==eLoadPatternType.SuperDead&&
            model.LoadPatterns.GetSelfWTMultiplier(pattern,ref sw)==0&&sw==0;
    }
    public string GeometryFingerprint(string area)
    {
        if(model.GetPresentUnits()!=eUnits.kN_m_C)return "";
        int n=0;string[] nameList=[];
        if(model.AreaObj.GetNameList(ref n,ref nameList)!=0||n<1||nameList?.Length!=n||
           nameList.Count(x=>Names.Equals(x,area))!=1)return "";
        eAreaDesignOrientation orientation=default;
        if(model.AreaObj.GetDesignOrientation(area,ref orientation)!=0||orientation!=eAreaDesignOrientation.Floor)return "";
        var geometry=new GeometricTopologyAnalyzer(model,GravityUnits.From(eUnits.kN_m_C));
        var corners=geometry.Floor(area);
        if(corners.Length!=4||corners.Select(p=>p.Id).Distinct(Names).Count()!=4||!GeometricTopologyAnalyzer.Rectangle(corners)||
           !EtabsDataExtractor.ReadSlab(model,area,out string material,out string section,out double thickness,out _)||
           !double.IsFinite(thickness)||thickness<=0||string.IsNullOrWhiteSpace(section)||string.IsNullOrWhiteSpace(material))return "";
        string json=System.Text.Json.JsonSerializer.Serialize(new{area,section,material,thickness,corners});
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }
    public IReadOnlyList<UniformGravityTransaction.UniformRow> ReadUniform(string area)
    {
        int n=0;string[] objects=[],patterns=[],axes=[];int[] dirs=[];double[] values=[];
        Check(model.AreaObj.GetLoadUniform(area,ref n,ref objects,ref patterns,ref axes,ref dirs,ref values,eItemType.Objects),"Read exact uniform loads at "+area);
        if(n==0)return [];
        if(n<0||objects?.Length!=n||patterns?.Length!=n||axes?.Length!=n||dirs?.Length!=n||values?.Length!=n||
           objects.Any(x=>!Names.Equals(x,area)))throw new InvalidOperationException("Incomplete or mismatched uniform loads at "+area);
        return Enumerable.Range(0,n).Select(i=>new UniformGravityTransaction.UniformRow(patterns[i],axes[i],dirs[i],values[i])).ToArray();
    }
    public void AddWithoutReplacement(string area,UniformGravityTransaction.UniformRow row)
    {
        var now=Current();
        if(now.IsLocked||now.Units!="kN_m_C"||!IsReviewedZeroWeightPattern(row.Pattern)||GeometryFingerprint(area).Length==0||
           row.CoordinateSystem!="Global"||row.Direction!=10||!double.IsFinite(row.Value)||row.Value<=0||
           ReadUniform(area).Any(x=>Names.Equals(x.Pattern,row.Pattern))||!attempts.TryAdd(area,row))
            throw new InvalidOperationException("Append-only typed gravity target changed or is invalid.");
        Check(model.AreaObj.SetLoadUniform(area,row.Pattern,row.Value,10,false,"Global",eItemType.Objects),"Append exact Global gravity load at "+area);
    }
    public void RemovePattern(string area,string pattern)
    {
        if(!allowIsolatedRollbackProbe)
            throw new InvalidOperationException("Native DeleteLoadUniform is not yet qualified. Manual scratch review required.");
        var now=Current();
        if(now.IsLocked||now.Units!="kN_m_C"||!attempts.TryGetValue(area,out var expected)||!Names.Equals(expected.Pattern,pattern))
            throw new InvalidOperationException("No approved exact attempted assignment to roll back.");
        var matching=ReadUniform(area).Where(x=>Names.Equals(x.Pattern,pattern)).ToArray();
        if(matching.Length!=1||matching[0].Direction!=10||!Names.Equals(matching[0].CoordinateSystem,"Global")||
           Math.Abs(matching[0].Value-expected.Value)>Math.Max(1e-9,expected.Value*1e-9))
            throw new InvalidOperationException("Could not verify the exact newly appended row; no delete issued.");
        Check(model.AreaObj.DeleteLoadUniform(area,pattern,eItemType.Objects),"Remove only newly appended exact pattern at "+area);
    }
}

