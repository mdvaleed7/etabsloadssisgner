namespace OptiStruct.LoadsDesigner;

// Offline-qualified transaction core; no live vendor writer or UI command enables it in this build.
internal static class UniformGravityTransaction
{
    internal readonly record struct Target(string FullPath,string SavedSha256,string Units,bool IsLocked);
    internal readonly record struct UniformRow(string Pattern,string CoordinateSystem,int Direction,double Value);
    internal readonly record struct Request(string Area,double PressureKnM2);
    internal sealed record Review(Target Target,string Pattern,IReadOnlyList<Request> Requested,IReadOnlyList<RowSnapshot> Original);
    internal sealed record RowSnapshot(string Area,string Geometry,IReadOnlyList<UniformRow> Rows);
    internal sealed record Outcome(bool VerifiedApplied,bool VerifiedRestored,bool MayHavePartialChanges,string Message);
    internal interface Port
    {
        // Must corroborate exact active authoritative .EDB path (including vendor alias), saved hash, live units and lock.
        Target Current();
        // Require existing named, reviewed SDL/live pattern and zero self-weight multiplier. Never create or alter it.
        bool IsReviewedZeroWeightPattern(string pattern);
        // Require live horizontal solid slab, no opening/duplicates and explicit object identity.
        string GeometryFingerprint(string area);
        IReadOnlyList<UniformRow> ReadUniform(string area);
        void AddWithoutReplacement(string area,UniformRow row);
        // Must delete only this (area, pattern) under stable identity. Never clear whole object or pattern.
        void RemovePattern(string area,string pattern);
    }
    private static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
    private static void Require(bool condition,string why)
    {
        if(!condition)throw new InvalidOperationException(why);
    }
    private static bool Matches(Target a,Target b)=>Names.Equals(a.FullPath,b.FullPath)&&Names.Equals(a.SavedSha256,b.SavedSha256)&&
        a.Units==b.Units&&!a.IsLocked&&!b.IsLocked;
    private static void ValidateTarget(Target t)
    {
        Require(!string.IsNullOrWhiteSpace(t.FullPath)&&Path.IsPathFullyQualified(t.FullPath)&&
            t.FullPath.EndsWith(".qa-copy.EDB",StringComparison.OrdinalIgnoreCase)&&
            t.SavedSha256 is {Length:64}&&t.SavedSha256.All(Uri.IsHexDigit)&&t.Units=="kN_m_C"&&!t.IsLocked,
            "Need an exact, unlocked saved .qa-copy.EDB in kN_m_C with corroborated checksum.");
    }
    private static UniformRow[] Snapshot(IReadOnlyList<UniformRow> rows)
    {
        Require(rows is not null&&rows.All(x=>!string.IsNullOrWhiteSpace(x.Pattern)&&!string.IsNullOrWhiteSpace(x.CoordinateSystem)&&
            x.Direction>0&&double.IsFinite(x.Value)),"Invalid typed load-assignment readback.");
        return rows!.OrderBy(x=>x.Pattern,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.CoordinateSystem,StringComparer.OrdinalIgnoreCase)
            .ThenBy(x=>x.Direction).ThenBy(x=>x.Value).ToArray();
    }
    private static bool SameRows(IReadOnlyList<UniformRow> a,IReadOnlyList<UniformRow> b)=>
        a.Count==b.Count&&a.Zip(b).All(x=>Names.Equals(x.First.Pattern,x.Second.Pattern)&&
            Names.Equals(x.First.CoordinateSystem,x.Second.CoordinateSystem)&&x.First.Direction==x.Second.Direction&&
            Math.Abs(x.First.Value-x.Second.Value)<=Math.Max(1e-9,Math.Abs(x.Second.Value)*1e-9));
    private static UniformRow Create(string pattern,double pressure)=>new(pattern,"Global",10,pressure);
    internal static Review Prepare(Port port,Target explicitTarget,string pattern,IEnumerable<Request> requested)
    {
        ValidateTarget(explicitTarget);
        Require(Matches(explicitTarget,port.Current()),"Active ETABS file, units or lock does not match the approved QA copy.");
        Require(!string.IsNullOrWhiteSpace(pattern)&&port.IsReviewedZeroWeightPattern(pattern),"Use an approved existing zero-weight pattern.");
        var plan=requested.OrderBy(x=>x.Area,Names).ToArray();
        Require(plan.Length is >0 and <=500&&plan.All(x=>!string.IsNullOrWhiteSpace(x.Area)&&double.IsFinite(x.PressureKnM2)&&x.PressureKnM2>0)&&
            plan.Select(x=>x.Area).Distinct(Names).Count()==plan.Length,"Exact unique targets and finite positive gravity pressure are required.");
        RowSnapshot[] before=plan.Select(r=>{
            var geometry=port.GeometryFingerprint(r.Area); Require(!string.IsNullOrWhiteSpace(geometry),"Unsupported, missing or ambiguous slab object "+r.Area);
            var rows=Snapshot(port.ReadUniform(r.Area));
            Require(!rows.Any(x=>Names.Equals(x.Pattern,pattern)),"Existing target-pattern load would be overwritten at "+r.Area+". This pilot creates new rows only.");
            return new RowSnapshot(r.Area,geometry,Array.AsReadOnly(rows));
        }).ToArray();
        Require(Matches(explicitTarget,port.Current()),"ETABS identity changed during review.");
        return new Review(explicitTarget,pattern,Array.AsReadOnly(plan),Array.AsReadOnly(before));
    }
    internal static Outcome Apply(Port port,Review reviewed,Target confirmedTarget)
    {
        var touched=new List<int>();
        bool CanTouch()=>Matches(confirmedTarget,port.Current());
        IReadOnlyList<UniformRow> Before(int i)=>reviewed.Original[i].Rows;
        var plan=reviewed.Requested;
        string pattern=reviewed.Pattern;
        void VerifyBefore(int i) {
            Require(CanTouch(),"Active target changed; not touching any other model.");
            Require(!string.IsNullOrWhiteSpace(reviewed.Original[i].Geometry)&&Names.Equals(port.GeometryFingerprint(plan[i].Area),reviewed.Original[i].Geometry),"Slab geometry changed: "+plan[i].Area);
            Require(SameRows(Snapshot(port.ReadUniform(plan[i].Area)),Before(i)),"Load assignment changed since review: "+plan[i].Area);
        }
        try
        {
            ValidateTarget(confirmedTarget);
            Require(!string.IsNullOrWhiteSpace(pattern)&&plan.Count is >0 and <=500&&reviewed.Original.Count==plan.Count&&
                plan.Select(x=>x.Area).Distinct(Names).Count()==plan.Count&&plan.All(x=>!string.IsNullOrWhiteSpace(x.Area)&&double.IsFinite(x.PressureKnM2)&&x.PressureKnM2>0)&&
                plan.Zip(reviewed.Original).All(x=>Names.Equals(x.First.Area,x.Second.Area)&&
                    !Snapshot(x.Second.Rows).Any(row=>Names.Equals(row.Pattern,pattern))),"Invalid or altered exact review snapshot.");
            Require(Matches(reviewed.Target,confirmedTarget)&&CanTouch(),"Confirmation does not match the exact reviewed unlocked QA copy.");
            Require(port.IsReviewedZeroWeightPattern(pattern),"Pattern changed after review.");
            for(int i=0;i<plan.Count;i++)VerifyBefore(i);
            for(int i=0;i<plan.Count;i++)
            {
                VerifyBefore(i);
                var req=plan[i];var row=Create(pattern,req.PressureKnM2);
                touched.Add(i); // API may mutate before returning an error.
                port.AddWithoutReplacement(req.Area,row);
                Require(CanTouch()&&Names.Equals(port.GeometryFingerprint(req.Area),reviewed.Original[i].Geometry),"Target or geometry changed during write; do not use results.");
                Require(SameRows(Snapshot(port.ReadUniform(req.Area)),Snapshot(Before(i).Append(row).ToArray())),
                    "Typed assignment readback disagrees for "+req.Area);
            }
            Require(CanTouch(),"ETABS identity changed before final verification.");
            for(int i=0;i<plan.Count;i++)
                Require(Names.Equals(port.GeometryFingerprint(plan[i].Area),reviewed.Original[i].Geometry)&&SameRows(Snapshot(port.ReadUniform(plan[i].Area)),Snapshot(Before(i).Append(Create(pattern,plan[i].PressureKnM2)).ToArray())),
                    "Final assignment snapshot differs: "+plan[i].Area);
            return new(true,false,false,$"Verified {plan.Count} explicitly reviewed uniform gravity assignments; no existing target-pattern loads replaced.");
        }
        catch(Exception failure)
        {
            if(touched.Count==0)return new(false,false,false,"No writes attempted: "+failure.Message);
            var errors=new List<string>();
            foreach(int i in touched.AsEnumerable().Reverse())
            {
                string area=plan[i].Area;
                try
                {
                    Require(CanTouch()&&Names.Equals(port.GeometryFingerprint(area),reviewed.Original[i].Geometry),"Target cannot be reverified for rollback.");
                    var now=Snapshot(port.ReadUniform(area));
                    if(SameRows(now,Before(i)))continue;
                    Require(SameRows(now,Snapshot(Before(i).Append(Create(pattern,plan[i].PressureKnM2)).ToArray())),
                        "Unexpected rows; preserved them instead of deleting unverified data.");
                    port.RemovePattern(area,pattern);
                    Require(CanTouch()&&SameRows(Snapshot(port.ReadUniform(area)),Before(i)),"Original rows not verified after rollback.");
                }
                catch(Exception e){errors.Add(area+": "+e.Message);}
            }
            return errors.Count==0?new(false,true,false,"Apply failed; original assignment snapshots restored: "+failure.Message):
                new(false,false,true,"PARTIAL CHANGES POSSIBLE; no success claimed: "+failure.Message+" Rollback: "+string.Join("; ",errors));
        }
    }
}
