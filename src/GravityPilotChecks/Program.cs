using System.Data;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using ETABSv1;
using Pilot=OptiStruct.LoadsDesigner.UniformGravityPilot;
using T=OptiStruct.LoadsDesigner.UniformGravityTransaction;

static class Check
{
    static void Require(bool ok,string label){if(!ok)throw new Exception(label);}
    static int Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving+=(c,n)=>n.Name=="ETABSv1"?c.LoadFromAssemblyPath(@"C:\Program Files\Computers and Structures\ETABS 24\ETABSv1.dll"):null;
        TestCore();
        TestPilot();
        TestDlls(args);
        return 0;
    }
    static void TestDlls(string[] paths)
    {
        var proxy=DispatchProxy.Create<cSapModel,NoAccess>();var calls=(NoAccess)(object)proxy;
        int count=0;
        foreach(string file in paths)
        {
            var a=AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(file));
            bool helper=a.GetName().Name=="EtabsHelper.Plugin";
            string ns=helper?"CSiNET8PluginExample1":"OptiStruct.LoadsDesigner";
            var list=new Dictionary<string,string[]> {
                ["EtabsWindAutomation.EtabsLoadApplier"]=helper?
                    ["EnsureWindPatternsAndCases","ApplyWindStoryForces","ApplyConfiguredBeamAndSlabLoads","ApplyConfiguredModifiers","ApplyStudio","CreateConfiguredCombinations"]:
                    ["EnsureWindPatternsAndCases","ApplyWindStoryForces","ApplyConfiguredBeamAndSlabLoads","ApplyConfiguredModifiers","CreateConfiguredCombinations"],
                [ns+".LoadAssigner"]=["AssignAllLoads"],[ns+".EtabsModelUpdater"]=["PushOptimizedThicknessSilent"]};
            if(helper)list[ns+".StaticWindAssignment"]=["Apply"];
            else
            {
                list[ns+".SelectionLoadService"]=["AssignAreaPressure","AssignWallLineLoad","AssignWallToDetectedBeams"];
                list[ns+".LoadCaseCreator"]=["CreateAllCases"];list[ns+".LoadPatternCreator"]=["CreateAllPatterns"];
                list[ns+".LoadCombinationCreator"]=["CreateAllCombinations"];list[ns+".EquivalentStaticSeismicBuilder"]=["Build"];list[ns+".LoadPatternManager"]=["FixSelfWeightMultiplier"];
            }
            foreach(var (type,names) in list)
            {
                var cls=a.GetType(type,true)!;
                foreach(string name in names){
                    var method=cls.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static).Single(m=>m.Name==name&&(name!="CreateConfiguredCombinations"||m.IsPublic));
                    object? Default(Type t)=>t==typeof(cSapModel)?proxy:t==typeof(StringBuilder)?new StringBuilder():t==typeof(string)?"unapproved-user.EDB":
                        t==typeof(DataTable)?new DataTable():t.IsValueType?Activator.CreateInstance(t):null;
                    object? obj=null;
                    if(!method.IsStatic)
                    {
                        var ctor=cls.GetConstructors(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).First(c=>c.GetParameters().Any(p=>p.ParameterType==typeof(cSapModel)));
                        obj=ctor.Invoke(ctor.GetParameters().Select(x=>Default(x.ParameterType)).ToArray());
                    }
                    try { method.Invoke(obj,method.GetParameters().Select(x=>Default(x.ParameterType)).ToArray());throw new Exception("MODEL WRITE NOT HELD: "+type+"."+name); }
                    catch(TargetInvocationException e) when(e.InnerException is InvalidOperationException inner&&inner.Message.Contains("No model changes were attempted.")) {count++;}
                }
            }
            Require(calls.Calls==0,"Actual candidate hit CSI model while evaluating a held write");
            Console.WriteLine(a.GetName().Name+": held write entry points reject before any CSI call.");
        }
        Console.WriteLine($"Exact DLL guard routes: {count}; mocked CSI model accesses: {calls.Calls}");
    }
    public class NoAccess:DispatchProxy
    {
        public int Calls;
        protected override object? Invoke(MethodInfo? targetMethod,object?[]? args){Calls++;throw new Exception("Unexpected ETABS call "+targetMethod?.Name);}
    }

    const string Pattern="QA_SDL"; static readonly T.UniformRow Existing=new("OTHER","Global",10,2);
    static T.Target Id()=>new(Path.GetFullPath("scope.qa-copy.EDB"),new string('A',64),"kN_m_C",false);
    static T.Request[] Requests()=>[new("B",4),new("A",2.5)];
    static Port Fresh()=>new(){Id=Id(),Rows=new(){{"A",[Existing]},{"B",[]}}};
    static void TestCore()
    {
        var p=Fresh();var review=T.Prepare(p,p.Id,Pattern,Requests());
        var good=T.Apply(p,review,p.Id);
        Require(good.VerifiedApplied&&p.Applies.SequenceEqual(["A","B"])&&p.Rows["A"].Contains(Existing)&&p.Rows["A"].Single(x=>x.Pattern==Pattern).Value==2.5,"Deterministic non-overwrite");
        foreach(string mode in new[]{"locked","wrongfile","hash","units","stale","pattern","geometry"}){
            p=Fresh();review=T.Prepare(p,p.Id,Pattern,Requests());var approved=p.Id;
            switch(mode){
                case "locked":p.Id=p.Id with {IsLocked=true};break;case "wrongfile":p.Id=p.Id with {FullPath=Path.GetFullPath("other.qa-copy.EDB")};break;
                case "hash":p.Id=p.Id with {SavedSha256=new string('B',64)};break;case "units":p.Id=p.Id with {Units="N_mm_C"};break;
                case "stale":p.Rows["B"].Add(Existing);break;case "pattern":p.PatternOk=false;break;case "geometry":p.BadArea="B";break;
            }
            var blocked=T.Apply(p,review,approved);Require(!blocked.VerifiedApplied&&!blocked.MayHavePartialChanges&&p.Applies.Count==0,"Preflight "+mode);
        }
        p=Fresh();p.Rows["B"].Add(new(Pattern,"Global",10,5));
        try{T.Prepare(p,p.Id,Pattern,Requests());throw new Exception("overwrite accepted");}catch(InvalidOperationException){}
        foreach(var bad in new[]{new[]{new T.Request("A",double.NaN)},new[]{new T.Request("A",-1)},new[]{new T.Request("A",2),new T.Request("a",4)}}){
            p=Fresh();try{T.Prepare(p,p.Id,Pattern,bad);throw new Exception("Invalid or repeated targets accepted");}catch(InvalidOperationException){}
        }
        p=Fresh();review=T.Prepare(p,p.Id,Pattern,Requests());p.FailAfterWrite="B";
        var rollback=T.Apply(p,review,p.Id);
        Require(!rollback.VerifiedApplied&&rollback.VerifiedRestored&&!rollback.MayHavePartialChanges&&p.Removes.SequenceEqual(["B","A"])&&p.Rows["A"].SequenceEqual([Existing])&&p.Rows["B"].Count==0,"Rollback exact originals when CSI mutates then errors");
        p=Fresh();review=T.Prepare(p,p.Id,Pattern,Requests());p.CorruptAfterWrite="B";
        var uncertain=T.Apply(p,review,p.Id);
        Require(!uncertain.VerifiedApplied&&!uncertain.VerifiedRestored&&uncertain.MayHavePartialChanges&&p.Removes.SequenceEqual(["A"])&&p.Rows["B"].Count==1,"No deletion of uncorroborated row");
        p=Fresh();review=T.Prepare(p,p.Id,Pattern,Requests());p.FailAfterWrite="B";p.FailDelete="B";
        var failedRollback=T.Apply(p,review,p.Id);
        Require(!failedRollback.VerifiedApplied&&failedRollback.MayHavePartialChanges,"Never mark failed rollback success");
        Console.WriteLine("Transaction: PASS append-only deterministic readback, identity/lock/hash/units and stale/pattern/target refusal, overwrite and invalid-load refusal, reverse rollback and unverified partial failure.");
    }
    static void TestPilot()
    {
        var local=Path.GetFullPath("QA_TWO_SLABS_NOT_FOR_CONSTRUCTION.qa-copy.EDB");
        var pilotIdentity=Id() with { FullPath=local };
        Port Local(){
            var p=Fresh();p.Id=pilotIdentity;p.Rows["A"]=[new("OLD_SDL","Global",10,2.5),new("OLD_LL","Global",10,4)];
            p.Rows["B"]=[new("OLD_SDL","Global",10,1),new("OLD_LL","Global",10,3)];return p;
        }
        const string rows="B = 2.50\nA = 1.25";
        var inputs=Pilot.Parse(local,Pattern,rows);
        var p=Local();var preview=Pilot.Build(inputs,p);
        Require(p.Applies.Count==0&&preview.Display.Contains("OLD_SDL")&&preview.Display.Contains("OLD_LL")&&
                preview.Display.Contains("APPEND 1.25")&&preview.Display.Contains("APPEND 2.5")&&preview.Display.Contains(p.Id.SavedSha256),
            "Preview must disclose quantities and preserve existing data without mutation.");
        var wrong=Pilot.Confirm(preview,inputs,"APPEND other.EDB",p);
        Require(!wrong.VerifiedApplied&&p.Applies.Count==0,"Wrong confirmation not held.");
        var changed=Pilot.Confirm(preview,Pilot.Parse(local,Pattern,"B = 2.51\nA = 1.25"),preview.Confirmation,p);
        Require(!changed.VerifiedApplied&&p.Applies.Count==0,"Edited pressure bypassed review.");
        var good=Pilot.Confirm(preview,inputs,preview.Confirmation,p);
        Require(good.VerifiedApplied&&p.Applies.SequenceEqual(["A","B"])&&p.Rows["A"].SequenceEqual([new("OLD_SDL","Global",10,2.5),new("OLD_LL","Global",10,4),new(Pattern,"Global",10,1.25)])&&
            p.Rows["B"].SequenceEqual([new("OLD_SDL","Global",10,1),new("OLD_LL","Global",10,3),new(Pattern,"Global",10,2.50)]),
            "Two actual named targets must read back known new values while preserving both prior load rows.");
        var repeat=Pilot.Confirm(preview,inputs,preview.Confirmation,p);
        Require(!repeat.VerifiedApplied&&p.Applies.Count==2,"Stale confirmed preview repeated writes.");
        foreach(var invalid in new[]{("actual.EDB",Pattern,rows),(local,"DEAD",rows),(local,Pattern,"A=1\nA=2"),(local,Pattern,"A=1\nB=21"),
                   (local,Pattern,"A=1,25\nB=2"),(local,Pattern,"A=0\nB=2"),(local,Pattern,"A=1"),(local,Pattern,"A=1\nB=2\nC=3")}){
            try{Pilot.Parse(invalid.Item1,invalid.Item2,invalid.Item3);throw new Exception("Invalid UI input was accepted");}catch(InvalidOperationException){}
        }
        p=Local();preview=Pilot.Build(inputs,p);p.FailAfterWrite="B";
        var rollback=Pilot.Confirm(preview,inputs,preview.Confirmation,p);
        Require(!rollback.VerifiedApplied&&rollback.VerifiedRestored&&p.Applies.SequenceEqual(["A","B"])&&p.Removes.SequenceEqual(["B","A"])&&
            p.Rows.Values.All(x=>x.Count==2&&x.All(y=>y.Pattern!=Pattern)),"Second target failure did not safely restore both original slabs.");
        p=Local();preview=Pilot.Build(inputs,p);p.SwitchAfterWrite="A";
        var lost=Pilot.Confirm(preview,inputs,preview.Confirmation,p);
        Require(!lost.VerifiedApplied&&lost.MayHavePartialChanges&&p.Applies.SequenceEqual(["A"])&&p.Removes.Count==0,
            "Changed model identity must block any delete or second write; explicit partial stop required.");
        Console.WriteLine("Pilot tabs/core: exact disposable filename, QA pattern, decimal limits, confirmation and stale edit rejection, two-slab 1.25/2.50 readback preserving four originals, repeat blocked, second-write rollback and switched-model hard stop PASS.");
    }

    sealed class Port:T.Port
    {
        public T.Target Id;
        public Dictionary<string,List<T.UniformRow>> Rows=[];
        public List<string> Applies=[],Removes=[];
        public bool PatternOk=true;
        public string? BadArea,FailAfterWrite,CorruptAfterWrite,FailDelete,SwitchAfterWrite;
        public T.Target Current()=>Id;
        public bool IsReviewedZeroWeightPattern(string pattern)=>pattern==Pattern&&PatternOk;
        public string GeometryFingerprint(string area)=>Rows.ContainsKey(area)?(area==BadArea?"CHANGED":"GEOM:"+area):"";
        public IReadOnlyList<T.UniformRow> ReadUniform(string area)=>Rows[area].ToArray();
        public void AddWithoutReplacement(string area,T.UniformRow row){
            Applies.Add(area);Rows[area].Add(area==CorruptAfterWrite?row with {Value=row.Value+10}:row);
            if(area==SwitchAfterWrite)Id=Id with {FullPath=Path.GetFullPath("wrong.qa-copy.EDB")};
            if(area==FailAfterWrite)throw new InvalidOperationException("API returned nonzero after changing assignment");
        }
        public void RemovePattern(string area,string pattern){
            Removes.Add(area);if(area==FailDelete)throw new InvalidOperationException("API delete failed");
            Rows[area].RemoveAll(x=>x.Pattern==pattern);
        }
    }
}
