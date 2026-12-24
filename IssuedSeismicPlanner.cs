using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace OptiStruct.LoadsDesigner;

public enum ReviewedSeismicDirectionRule { Unknown, OneHorizontalAtATime, TwoHorizontalTogether, ThreeDirectionsTogether, HorizontalVerticalPairs }
public enum ReviewedBuildingCategory { Unknown, Normal, Important, Critical, Special }
public enum ReviewedVerticalDemand { Unknown, NotRequired, Required, OptionalReviewed }
[JsonConverter(typeof(ReviewedSeismicRoleJsonConverter))]
public enum ReviewedSeismicRole { Unknown=0, Dead=1, Imposed=2, EarthquakeX=3, EarthquakeY=4, EarthquakeZ=5 }
public sealed class ReviewedSeismicRoleJsonConverter : JsonConverter<ReviewedSeismicRole>
{
    public override ReviewedSeismicRole Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
    {
        if(reader.TokenType!=JsonTokenType.String)throw new JsonException("Case role must be an explicit named value, not a number.");
        string? name=reader.GetString();
        if(name is null||!Enum.GetNames<ReviewedSeismicRole>().Contains(name,StringComparer.Ordinal)||!Enum.TryParse<ReviewedSeismicRole>(name,out var role)||role==ReviewedSeismicRole.Unknown)
            throw new JsonException("Unrecognized or unknown explicit case role.");
        return role;
    }
    public override void Write(Utf8JsonWriter writer,ReviewedSeismicRole value,JsonSerializerOptions options)
    {
        if(!Enum.IsDefined(value)||value==ReviewedSeismicRole.Unknown)throw new JsonException("Cannot serialize an unknown case role as reviewed evidence.");
        writer.WriteStringValue(value.ToString());
    }
}
[JsonConverter(typeof(ReviewedActionKindJsonConverter))]
public enum ReviewedActionKind { Unknown, SignedLinearStatic, DirectionalResponseSpectrum }
public sealed class ReviewedActionKindJsonConverter : JsonConverter<ReviewedActionKind>
{
    public override ReviewedActionKind Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
    {
        if(reader.TokenType!=JsonTokenType.String)throw new JsonException("Case action kind must be explicit and named.");
        string? name=reader.GetString();
        if(name is null||!Enum.GetNames<ReviewedActionKind>().Contains(name,StringComparer.Ordinal)||!Enum.TryParse<ReviewedActionKind>(name,out var kind)||kind==ReviewedActionKind.Unknown)
            throw new JsonException("Unrecognized or unknown action kind.");
        return kind;
    }
    public override void Write(Utf8JsonWriter writer,ReviewedActionKind value,JsonSerializerOptions options)
    {
        if(!Enum.IsDefined(value)||value==ReviewedActionKind.Unknown)throw new JsonException("Cannot serialize unknown action kind as reviewed evidence.");
        writer.WriteStringValue(value.ToString());
    }
}
public sealed record ReviewedLoadCase(string Name,[property:JsonRequired,JsonConverter(typeof(ReviewedSeismicRoleJsonConverter))] ReviewedSeismicRole Role,[property:JsonRequired,JsonConverter(typeof(ReviewedActionKindJsonConverter))] ReviewedActionKind Kind,string EffectEvidence);
public sealed record ReviewedCaseRoleBinding(string Name,[property:JsonRequired,JsonConverter(typeof(ReviewedSeismicRoleJsonConverter))] ReviewedSeismicRole Role,[property:JsonRequired,JsonConverter(typeof(ReviewedActionKindJsonConverter))] ReviewedActionKind Kind,string ModelSha256,string RoleEvidence);
public enum ReviewedSpectrumOrdinateUnit { Unknown, NormalizedSaOverG, AccelerationMps2 }
public sealed record ReviewedSpectrumPoint([property:JsonRequired] double PeriodSec,[property:JsonRequired] double Ordinate);
public sealed record ReviewedSpectrumInput(string Axis,string SpectrumCase,string ModalCase,string ModelSha256,string PrincipalAxisEvidence,string CurveAndDampingEvidence,string MassSourceEvidence,
    string ReferenceBaseForceEvidence,string NativeResultEvidence,[property:JsonRequired] bool CasesFinished,double CumulativeModalMassFraction,double ReferenceBaseForceKN,double UnscaledSpectrumBaseForceKN,string FunctionName="",ReviewedSpectrumOrdinateUnit OrdinateUnit=ReviewedSpectrumOrdinateUnit.Unknown,ReviewedSpectrumPoint[]? Curve=null,double? DampingRatio=null,double? StoredNativeScale=null,string ScaleUnitEvidence="",string ModalCombination="",string CoordinateSystem="",double? RotationDegrees=null,string DirectionMappingEvidence="");
public sealed record ReviewedIssuedSeismicInput(string Model,string ModelSha256,string Edition,string Zone,ReviewedBuildingCategory Category,string AdoptedBasisEvidence,
    ReviewedSeismicDirectionRule DirectionRule,ReviewedVerticalDemand VerticalDemand,string DirectionAndVerticalEvidence,[property:JsonRequired] bool? PlanRegular,[property:JsonRequired] bool? ElevationRegular,[property:JsonRequired] bool? OrthogonalResistingElements,[property:JsonRequired] bool? NoStiffnessEccentricity,
    string PrincipalAxesEvidence,double? FirstTranslationalMassX,double? FirstTranslationalMassY,string ModalClassificationEvidence,
    string GravityEffectEvidence,string AdditionalCombinationEvidence,string CombinationSignEvidence,ReviewedLoadCase[] Cases,string[] ExistingCaseNames,string[] ExistingCombinationNames,ReviewedSpectrumInput[] SpectrumInputs,ReviewedCaseRoleBinding[]? ExistingCaseRoleRoster=null);
public sealed record ReviewedCombinationTerm(string Case,double Factor);
public sealed record ReviewedCombination(string Name,string Family,string DominantAxis,IReadOnlyList<ReviewedCombinationTerm> Terms);
public sealed record SeismicPreviewRow(string Check,string Clause,string Status,double? Value,string Note);
public sealed record IssuedSeismicPreview(string Status,IReadOnlyList<SeismicPreviewRow> Review,IReadOnlyList<ReviewedCombination> Combinations);

/// <summary>One strict JSON boundary for the review UI; duplicate property names cannot silently overwrite evidence.</summary>
public static class IssuedSeismicEvidenceJson
{
    public static JsonSerializerOptions CreateOptions()
    {
        var opt=new JsonSerializerOptions{WriteIndented=true,PropertyNameCaseInsensitive=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
        opt.Converters.Add(new ReviewedSeismicRoleJsonConverter());opt.Converters.Add(new ReviewedActionKindJsonConverter());
        opt.Converters.Add(new JsonStringEnumConverter(allowIntegerValues:false));return opt;
    }
    public static ReviewedIssuedSeismicInput Read(string json)
    {
        if(string.IsNullOrWhiteSpace(json)||json.Length>8*1024*1024)throw new JsonException("Empty or excessive reviewed evidence.");
        using var doc=JsonDocument.Parse(json);
        static void Check(JsonElement e){
            if(e.ValueKind==JsonValueKind.Object){var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var p in e.EnumerateObject()){if(!seen.Add(p.Name))throw new JsonException("Duplicate or conflicting evidence property: "+p.Name);Check(p.Value);}}
            else if(e.ValueKind==JsonValueKind.Array){foreach(var v in e.EnumerateArray())Check(v);}
        }
        Check(doc.RootElement);return JsonSerializer.Deserialize<ReviewedIssuedSeismicInput>(doc.RootElement.GetRawText(),CreateOptions())??throw new JsonException("Missing reviewed evidence model.");
    }
}

/// <summary>Issued IS 1893:2025 numerical preview only; never assigns a case, scale, combination or model property.</summary>
public static class IssuedSeismicPlanner
{
    private const string Code="IS 1893 (Part 1):2025";
    private static bool Text(string? s)=>!string.IsNullOrWhiteSpace(s);
    private static bool Hash(string? s)=>s is {Length:64}&&s.All(Uri.IsHexDigit);
    private static bool Ratio(double x)=>double.IsFinite(x)&&x>=0&&x<=1;
    private static bool Positive(double x)=>double.IsFinite(x)&&x>0;
    private static bool Unique(IEnumerable<string> names)=>names.All(n=>Text(n)&&n==n.Trim())&&names.Distinct(StringComparer.OrdinalIgnoreCase).Count()==names.Count();
    public static IssuedSeismicPreview Review(ReviewedIssuedSeismicInput? input)
    {
        List<SeismicPreviewRow> review=[];List<ReviewedCombination> combos=[];
        void Row(string check,string clause,string status,double? value,string note)=>review.Add(new(check,Code+" "+clause,status,value,note));
        IssuedSeismicPreview Hold(string reason){Row("Combination plan","8.4","NOT_CHECKED",null,reason);return new("NOT_CHECKED",review,Array.Empty<ReviewedCombination>());}
        if(input is null||!Text(input.Model)||!Hash(input.ModelSha256)||input.Edition!="IS1893-2025"||input.Zone is not ("II" or "III" or "IV" or "V" or "VI")||
            !Text(input.AdoptedBasisEvidence)||input.Category==ReviewedBuildingCategory.Unknown||!Enum.IsDefined(input.Category))return Hold("Require exact reviewed issued-2025 basis, model digest, zone and building category. No legacy coefficients or default values substituted.");
        var e=input;
        if(e.PlanRegular is null||e.ElevationRegular is null||e.OrthogonalResistingElements is null||e.NoStiffnessEccentricity is null)return Hold("Require explicit reviewed plan/elevation regularity, resisting-element orientation and stiffness eccentricity; no default false or guessed applicability.");
        Row("Adopted project requirements","8.4.2","NOT_CHECKED",null,"Engineer must review amendments, building-specific additional combinations and nonseismic cases. This preview does not claim complete code compliance.");
        bool staticEligible=Text(e.PrincipalAxesEvidence)&&Text(e.ModalClassificationEvidence)&&e.FirstTranslationalMassX is double mx&&e.FirstTranslationalMassY is double my&&Ratio(mx)&&Ratio(my)&&Math.Min(mx,my)>=.8;
        if(!Text(e.PrincipalAxesEvidence)||!Text(e.ModalClassificationEvidence)||e.FirstTranslationalMassX is not double fx||e.FirstTranslationalMassY is not double fy||!Ratio(fx)||!Ratio(fy))
            Row("Equivalent static primary method","8.3.3.1","NOT_CHECKED",null,"Need independently classified first translational mode mass in each principal plan direction, not first global mode.");
        else Row("Equivalent static primary method","8.3.3.1",Math.Min(fx,fy)>=.8?"REVIEW_WITHIN_REFERENCE":"REVIEW_BELOW_REFERENCE",Math.Min(fx,fy),"80% in each direction is the numerical eligibility reference; failure does not remove the independently calculated equivalent-static base-force reference for dynamic force scaling. Confirm project applicability separately.");
        if(!Enum.IsDefined(e.DirectionRule)||e.DirectionRule==ReviewedSeismicDirectionRule.Unknown||!Enum.IsDefined(e.VerticalDemand)||e.VerticalDemand==ReviewedVerticalDemand.Unknown||!Text(e.DirectionAndVerticalEvidence))return Hold("Review directional and vertical applicability including regularity, stiffness eccentricity, system orientation, site class, stability, spans, overhangs and prestressing; do not assume a horizontal-only case.");
        bool mandatory3=e.Zone is "V" or "VI"||(e.Zone is "III" or "IV")&&e.Category!=ReviewedBuildingCategory.Normal||e.PlanRegular==false||e.ElevationRegular==false||e.VerticalDemand==ReviewedVerticalDemand.Required;
        if(mandatory3&&e.DirectionRule!=ReviewedSeismicDirectionRule.ThreeDirectionsTogether)return Hold("Known three-direction applicability conflicts with the selected rule. Review 8.4.3.3 and supply vertical earthquake effects.");
        if(e.DirectionRule==ReviewedSeismicDirectionRule.OneHorizontalAtATime&&(e.PlanRegular==false||e.ElevationRegular==false||e.OrthogonalResistingElements==false||e.NoStiffnessEccentricity==false||e.VerticalDemand!=ReviewedVerticalDemand.NotRequired))return Hold("One-horizontal-direction rule lacks its regular/orthogonal/no-eccentricity and vertical applicability evidence.");
        if(e.DirectionRule==ReviewedSeismicDirectionRule.TwoHorizontalTogether&&(e.OrthogonalResistingElements==true||e.VerticalDemand!=ReviewedVerticalDemand.NotRequired))return Hold("Two-horizontal-together rule is scoped here to reviewed nonorthogonal resisting elements with no required vertical effects.");
        if(e.DirectionRule==ReviewedSeismicDirectionRule.HorizontalVerticalPairs&&(!(e.Zone is "III" or "IV")||e.Category!=ReviewedBuildingCategory.Normal||e.PlanRegular==false||e.ElevationRegular==false||e.VerticalDemand!=ReviewedVerticalDemand.OptionalReviewed))return Hold("Horizontal+vertical paired alternative needs reviewed normal regular Zone III/IV scope; no broad default.");
        if(mandatory3&&e.VerticalDemand!=ReviewedVerticalDemand.Required)return Hold("Vertical applicability flag contradicts mandatory three-direction evidence.");
        if(!Text(e.GravityEffectEvidence)||!Text(e.AdditionalCombinationEvidence)||!Text(e.CombinationSignEvidence))return Hold("Need gravity effect mapping and factor review, additional building-specific combinations review, and signed/dynamic result combination method evidence. Do not treat response-spectrum envelopes as signed static vectors.");
        var cases=e.Cases??[];var roster=e.ExistingCaseNames??[];var existing=e.ExistingCombinationNames;
        if(cases.Length==0||cases.Length>1000||!Unique(roster)||existing is null||!Unique(existing)||!Unique(cases.Select(c=>c?.Name??""))||cases.Any(c=>c is null||!Text(c.EffectEvidence)||!Enum.IsDefined(c.Role)||c.Role==ReviewedSeismicRole.Unknown||!Enum.IsDefined(c.Kind)||c.Kind==ReviewedActionKind.Unknown)||!cases.All(c=>roster.Contains(c.Name,StringComparer.OrdinalIgnoreCase)))return Hold("Need exact unique existing case identities, roster and reviewed effect provenance; no phantom terms or overwrite assumptions.");
        var bindings=e.ExistingCaseRoleRoster;
        if(bindings is null||bindings.Length!=cases.Length||bindings.Any(b=>b is null||!Text(b.RoleEvidence)||!Hash(b.ModelSha256)||!b.ModelSha256.Equals(e.ModelSha256,StringComparison.OrdinalIgnoreCase)||b.Role==ReviewedSeismicRole.Unknown||!Enum.IsDefined(b.Role)||b.Kind==ReviewedActionKind.Unknown||!Enum.IsDefined(b.Kind))||!Unique(bindings.Select(b=>b?.Name??"")))return Hold("Require an explicit independently reviewed existing-case role/type roster anchored to the same model digest. Old name-only templates must be updated; no implicit dead-load role.");
        var bindingByName=bindings.ToDictionary(b=>b.Name,StringComparer.OrdinalIgnoreCase);
        if(cases.Any(c=>!bindingByName.TryGetValue(c.Name,out var b)||b.Role!=c.Role||b.Kind!=c.Kind))return Hold("Contradictory reviewed case role/type or missing case binding. No combination recipe generated.");
        if(cases.Any(c=>(c.Role is ReviewedSeismicRole.Dead or ReviewedSeismicRole.Imposed)&&c.Kind!=ReviewedActionKind.SignedLinearStatic))return Hold("Dead/imposed effects must be reviewed signed linear cases in this bounded preview.");
        var dead=cases.Where(c=>c.Role==ReviewedSeismicRole.Dead).ToArray();var imposed=cases.Where(c=>c.Role==ReviewedSeismicRole.Imposed).ToArray();var x=cases.Where(c=>c.Role==ReviewedSeismicRole.EarthquakeX).ToArray();var y=cases.Where(c=>c.Role==ReviewedSeismicRole.EarthquakeY).ToArray();var z=cases.Where(c=>c.Role==ReviewedSeismicRole.EarthquakeZ).ToArray();
        bool needsZ=e.DirectionRule is ReviewedSeismicDirectionRule.ThreeDirectionsTogether or ReviewedSeismicDirectionRule.HorizontalVerticalPairs;
        if(dead.Length==0||imposed.Length==0||x.Length!=1||y.Length!=1||z.Length!=(needsZ?1:0))return Hold("Need one or more reviewed DL/IL effects, exactly one EL effect per applicable axis; vertical missing or unexpected.");
        if(!staticEligible&&cases.Any(c=>(c.Role is ReviewedSeismicRole.EarthquakeX or ReviewedSeismicRole.EarthquakeY or ReviewedSeismicRole.EarthquakeZ)&&c.Kind==ReviewedActionKind.SignedLinearStatic))return Hold("Static earthquake effect as primary design action needs independent 80% first-translational eligibility; an equivalent-static force reference alone is not a primary static case.");
        var spectra=e.SpectrumInputs??[];var dynamicCases=cases.Where(c=>c.Kind==ReviewedActionKind.DirectionalResponseSpectrum).ToArray();
        var axisCases=new Dictionary<string,ReviewedLoadCase>(StringComparer.Ordinal){["X"]=x[0],["Y"]=y[0]};if(needsZ)axisCases.Add("Z",z[0]);
        if(spectra.Length!=dynamicCases.Length||spectra.Any(s=>s is null)||!Unique(spectra.Select(s=>s.Axis)))return Hold("Require exactly one reviewed spectrum-scale evidence row per directional spectrum effect, no extraneous or duplicate axes.");
        bool scaleHeld=false;
        foreach(var q in spectra){
            if(!axisCases.TryGetValue(q.Axis,out var target)||target.Kind!=ReviewedActionKind.DirectionalResponseSpectrum||!target.Name.Equals(q.SpectrumCase,StringComparison.OrdinalIgnoreCase)||!roster.Contains(q.ModalCase,StringComparer.OrdinalIgnoreCase)||cases.Any(c=>c.Name.Equals(q.ModalCase,StringComparison.OrdinalIgnoreCase))||
                !Hash(q.ModelSha256)||!q.ModelSha256.Equals(e.ModelSha256,StringComparison.OrdinalIgnoreCase)||!q.CasesFinished||!Text(q.PrincipalAxisEvidence)||!Text(q.CurveAndDampingEvidence)||!Text(q.MassSourceEvidence)||!Text(q.ReferenceBaseForceEvidence)||!Text(q.NativeResultEvidence)||!Ratio(q.CumulativeModalMassFraction)||!Positive(q.ReferenceBaseForceKN)||!Positive(q.UnscaledSpectrumBaseForceKN)||!Text(q.FunctionName)||q.OrdinateUnit==ReviewedSpectrumOrdinateUnit.Unknown||!Enum.IsDefined(q.OrdinateUnit)||q.Curve is not {Length:>=2 and <=20000} curve||curve.Any(v=>v is null||!double.IsFinite(v.PeriodSec)||v.PeriodSec<0||!double.IsFinite(v.Ordinate)||v.Ordinate<0)||!curve.Zip(curve.Skip(1),(a,b)=>b.PeriodSec>a.PeriodSec).All(v=>v)||!curve.Any(v=>v.Ordinate>0)||q.DampingRatio is not double damping||!Positive(damping)||damping>=1||q.StoredNativeScale is not double nativeScale||!Positive(nativeScale)||!Text(q.ScaleUnitEvidence)||q.ModalCombination!="CQC"||!Text(q.CoordinateSystem)||q.RotationDegrees is not double rot||!double.IsFinite(rot)||!Text(q.DirectionMappingEvidence)){
                Row("Spectrum force scale "+q.Axis,"8.3.3.2(e)(4)","NOT_CHECKED",null,"Missing exact finished spectrum/modal provenance, reviewed curve with strictly increasing periods and explicit units, positive damping/native scale with reviewed unit mapping, CQC or coordinate/direction mapping, mass/source, independent reference/base force magnitudes. No spectrum coefficients invented.");scaleHeld=true;continue;}
            Row("Spectrum setup "+q.Axis,"8.3.3.2(e)(2)","REVIEW_ONLY",q.DampingRatio,$"Reviewed function {q.FunctionName}; {curve.Length} period/ordinate points ({q.OrdinateUnit}), CQC, stored native scale={nativeScale:G6}, coordinates={q.CoordinateSystem}, rotation={rot:G6} degrees. Native readback and unit conversion not verified.");
            if(q.CumulativeModalMassFraction<.90){Row("Spectrum force scale "+q.Axis,"8.3.3.2(d),(e)(3)","NOT_CHECKED",q.CumulativeModalMassFraction,"Actual missing-mass correction is not implemented or qualified here; below 90% hold. No guessed amplification.");scaleHeld=true;continue;}
            double factor=Math.Max(1,q.ReferenceBaseForceKN/q.UnscaledSpectrumBaseForceKN);
            if(!Positive(factor)){Row("Spectrum force scale "+q.Axis,"8.3.3.2(e)(4)","NOT_CHECKED",null,"Nonfinite scale ratio.");scaleHeld=true;continue;}
            Row("Spectrum force scale "+q.Axis,"8.3.3.2(e)(4)","REVIEW_ONLY",factor,"Force-resultant scale reference only, never downscale. Displacement amplification is not required by this ratio. Native case setup, applied design effect and result reanalysis remain unverified; don't apply one shared multiplier to both force and deformation results.");
        }
        if(scaleHeld)return Hold("Unqualified spectrum evidence; no directional combination preview from incomplete dynamic action mapping.");
        string clause=e.DirectionRule switch{ReviewedSeismicDirectionRule.OneHorizontalAtATime=>"8.4.3.1",ReviewedSeismicDirectionRule.TwoHorizontalTogether=>"8.4.3.2",ReviewedSeismicDirectionRule.ThreeDirectionsTogether=>"8.4.3.3",ReviewedSeismicDirectionRule.HorizontalVerticalPairs=>"8.4.3.4",_=>throw new InvalidOperationException()};
        var groups=e.DirectionRule switch{
            ReviewedSeismicDirectionRule.OneHorizontalAtATime=>new[]{new[]{"X"},new[]{"Y"}},
            ReviewedSeismicDirectionRule.TwoHorizontalTogether=>new[]{new[]{"X","Y"},new[]{"Y","X"}},
            ReviewedSeismicDirectionRule.ThreeDirectionsTogether=>new[]{new[]{"X","Y","Z"},new[]{"Y","X","Z"},new[]{"Z","X","Y"}},
            ReviewedSeismicDirectionRule.HorizontalVerticalPairs=>new[]{new[]{"X","Z"},new[]{"Z","X"},new[]{"Y","Z"},new[]{"Z","Y"}},_=>Array.Empty<string[]>()};
        var families=new[]{(Name:"DL_IL",Dead:1.2,Imposed:1.2),(Name:"DL_HIGH",Dead:1.5,Imposed:0d),(Name:"DL_LOW",Dead:.9,Imposed:0d)};
        foreach(var fam in families)foreach(var g in groups)for(int mask=0;mask<(1<<g.Length);mask++){
            List<ReviewedCombinationTerm> terms=new();terms.AddRange(dead.Select(c=>new ReviewedCombinationTerm(c.Name,fam.Dead)));if(fam.Imposed!=0)terms.AddRange(imposed.Select(c=>new ReviewedCombinationTerm(c.Name,fam.Imposed)));
            var sign=new string[g.Length];for(int j=0;j<g.Length;j++){double factor=(j==0?1d:.3)*((mask&(1<<j))!=0?1:-1);sign[j]=g[j]+(factor>0?"P":"N");terms.Add(new(axisCases[g[j]].Name,factor));}
            string name="IS25_"+fam.Name+"_"+g[0]+"_"+string.Join("_",sign);
            if(existing.Contains(name,StringComparer.OrdinalIgnoreCase)||roster.Contains(name,StringComparer.OrdinalIgnoreCase))return Hold("Combination name collision: "+name+". No existing name is overwritten.");
            combos.Add(new(name,fam.Name,g[0],terms));
        }
        if(!Unique(combos.Select(c=>c.Name)))return Hold("Generated recipe identity collision.");
        Row("Combination plan",clause,"REVIEW_ONLY",combos.Count,"Concrete/steel limit-state seismic recipes only; independently signed directional 1.0/0.3 terms are already design earthquake effects. Not a signed response-spectrum vector or ETABS combination assignment. Review other load families and project-specific additional combinations.");
        return new("REVIEW_ONLY",review,combos);
    }
}
