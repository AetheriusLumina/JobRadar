using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Text;

namespace Radar {
public static class Json {
 public static string Write(object value) { return new JavaScriptSerializer { MaxJsonLength=50000000, RecursionLimit=80 }.Serialize(value); }
 public static T Read<T>(string text) { return new JavaScriptSerializer { MaxJsonLength=50000000, RecursionLimit=80 }.Deserialize<T>(text); }
}
public static class Clock {
 public static long Now { get { return (long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds; } }
 public static string Display(long ms) { return ms<=0?"—":new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(ms).AddHours(8).ToString("MM-dd HH:mm")+" 北京时间"; }
 public static string Iso(long ms) { return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(ms).ToString("o"); }
 public const long Hour=3600000;
}
public class Location { public string Province {get;set;} public string City {get;set;} }
public static class PlaceParser {
 static readonly KeyValuePair<string,string>[] Names=new[]{
  new KeyValuePair<string,string>("内蒙古自治区","内蒙古自治区"),new KeyValuePair<string,string>("广西壮族自治区","广西壮族自治区"),new KeyValuePair<string,string>("西藏自治区","西藏自治区"),new KeyValuePair<string,string>("宁夏回族自治区","宁夏回族自治区"),new KeyValuePair<string,string>("新疆维吾尔自治区","新疆维吾尔自治区"),new KeyValuePair<string,string>("香港特别行政区","香港特别行政区"),new KeyValuePair<string,string>("澳门特别行政区","澳门特别行政区"),
  new KeyValuePair<string,string>("黑龙江省","黑龙江省"),new KeyValuePair<string,string>("北京市","北京市"),new KeyValuePair<string,string>("天津市","天津市"),new KeyValuePair<string,string>("上海市","上海市"),new KeyValuePair<string,string>("重庆市","重庆市"),new KeyValuePair<string,string>("河北省","河北省"),new KeyValuePair<string,string>("山西省","山西省"),new KeyValuePair<string,string>("辽宁省","辽宁省"),new KeyValuePair<string,string>("吉林省","吉林省"),new KeyValuePair<string,string>("江苏省","江苏省"),new KeyValuePair<string,string>("浙江省","浙江省"),new KeyValuePair<string,string>("安徽省","安徽省"),new KeyValuePair<string,string>("福建省","福建省"),new KeyValuePair<string,string>("江西省","江西省"),new KeyValuePair<string,string>("山东省","山东省"),new KeyValuePair<string,string>("河南省","河南省"),new KeyValuePair<string,string>("湖北省","湖北省"),new KeyValuePair<string,string>("湖南省","湖南省"),new KeyValuePair<string,string>("广东省","广东省"),new KeyValuePair<string,string>("海南省","海南省"),new KeyValuePair<string,string>("四川省","四川省"),new KeyValuePair<string,string>("贵州省","贵州省"),new KeyValuePair<string,string>("云南省","云南省"),new KeyValuePair<string,string>("陕西省","陕西省"),new KeyValuePair<string,string>("甘肃省","甘肃省"),new KeyValuePair<string,string>("青海省","青海省"),
  new KeyValuePair<string,string>("广西省","广西壮族自治区"),new KeyValuePair<string,string>("内蒙古","内蒙古自治区"),new KeyValuePair<string,string>("黑龙江","黑龙江省"),new KeyValuePair<string,string>("北京","北京市"),new KeyValuePair<string,string>("天津","天津市"),new KeyValuePair<string,string>("上海","上海市"),new KeyValuePair<string,string>("重庆","重庆市"),new KeyValuePair<string,string>("河北","河北省"),new KeyValuePair<string,string>("山西","山西省"),new KeyValuePair<string,string>("辽宁","辽宁省"),new KeyValuePair<string,string>("吉林","吉林省"),new KeyValuePair<string,string>("江苏","江苏省"),new KeyValuePair<string,string>("浙江","浙江省"),new KeyValuePair<string,string>("安徽","安徽省"),new KeyValuePair<string,string>("福建","福建省"),new KeyValuePair<string,string>("江西","江西省"),new KeyValuePair<string,string>("山东","山东省"),new KeyValuePair<string,string>("河南","河南省"),new KeyValuePair<string,string>("湖北","湖北省"),new KeyValuePair<string,string>("湖南","湖南省"),new KeyValuePair<string,string>("广东","广东省"),new KeyValuePair<string,string>("海南","海南省"),new KeyValuePair<string,string>("四川","四川省"),new KeyValuePair<string,string>("贵州","贵州省"),new KeyValuePair<string,string>("云南","云南省"),new KeyValuePair<string,string>("陕西","陕西省"),new KeyValuePair<string,string>("甘肃","甘肃省"),new KeyValuePair<string,string>("青海","青海省"),new KeyValuePair<string,string>("广西","广西壮族自治区"),new KeyValuePair<string,string>("西藏","西藏自治区"),new KeyValuePair<string,string>("宁夏","宁夏回族自治区"),new KeyValuePair<string,string>("新疆","新疆维吾尔自治区"),new KeyValuePair<string,string>("香港","香港特别行政区"),new KeyValuePair<string,string>("澳门","澳门特别行政区")};
 static string Compact(string value){return new string((value??"").Where(c=>!char.IsWhiteSpace(c)).ToArray()).Trim();}
 public static List<Location> Parse(string value){var result=new List<Location>();foreach(string source in (value??"").Split(new[]{'、','；',';','，',',','/'},StringSplitOptions.RemoveEmptyEntries)){string part=Compact(source);if(part=="")continue;var match=Names.FirstOrDefault(x=>part.StartsWith(x.Key,StringComparison.Ordinal));if(match.Key==null){result.Add(new Location{City=part});continue;}string city=part.Substring(match.Key.Length).Trim();if(city.StartsWith("省")||city.StartsWith("市"))city=city.Substring(1);if(city==""&&new[]{"北京市","天津市","上海市","重庆市"}.Contains(match.Value))city=match.Value;result.Add(new Location{Province=match.Value,City=city==""?null:city});}return result;}
 public static string CityKey(string value){string s=Compact(value);return s.EndsWith("市",StringComparison.Ordinal)?s.Substring(0,s.Length-1):s;}
}
public class Position {
 public string Id {get;set;} public string Title {get;set;} public string Unit {get;set;}
 public string Branch {get;set;} public List<Location> Locations {get;set;}
 public int? Quota {get;set;} public int? Count {get;set;}
 public string[] Education {get;set;} public string Degree {get;set;} public string[] Majors {get;set;}
 public string MajorGroup {get;set;} public int? MaxAge {get;set;} public string Sex {get;set;}
 public string Category {get;set;} public string Work {get;set;} public string Requirements {get;set;}
 public string SourceUrl {get;set;} public long? SourceTime {get;set;} public string AnnouncementVersion {get;set;}
 public long? Deadline {get;set;} public string DeadlineEvidence {get;set;}
 public Position() { Locations=new List<Location>(); Education=new string[0]; Majors=new string[0]; }
 public string StaticJson() { var old=Count; Count=null; var text=Json.Write(this); Count=old; return text; }
 public string Place { get { return string.Join(" / ",Locations.Select(l=>(l.Province??"地区待核实")+" "+(l.City??"城市未注明"))); } }
 public double? Ratio { get { return Count.HasValue&&Quota>0 ? (double?)Count.Value/Quota.Value : null; } }
}
public class Campaign { public string Id {get;set;} public string Name {get;set;} public long Start {get;set;} public long End {get;set;} public string Mode {get;set;} public Campaign(){Mode="import";} }
public class Envelope { public int Schema {get;set;} public Campaign Campaign {get;set;} public long SampledAt {get;set;} public int ExpectedTotal {get;set;} public List<Position> Positions {get;set;} public bool ConfirmTotalChange {get;set;} public string ChangeReason {get;set;} }
public class Page { public int Number; public int Total; public string Version="1"; public List<Position> Positions; }
public class RunInfo { public long Id; public string Campaign; public long Time; public string Status; public int Expected; public int Valid; public int Pages; public int ExpectedPages; public string Error; public string Adapter; }
public class Snapshot { public RunInfo Run; public List<Position> Positions=new List<Position>(); }
public class Criterion { public string Id {get;set;} public string Name {get;set;} public int Weight {get;set;} public string Description {get;set;} public string Standard {get;set;} public string EvidenceType {get;set;} }
public class ScoreEntry { public string PositionId {get;set;} public string CriterionId {get;set;} public int? Value {get;set;} public int? DerivedValue {get;set;} public string Evidence {get;set;} public string Type {get;set;} public long EditedAt {get;set;} }
public class Scheme {
 public string Id {get;set;} public string Name {get;set;} public List<Criterion> Criteria {get;set;} public Dictionary<string,ScoreEntry> Scores {get;set;}
 public string[] PreferredProvinces {get;set;} public bool RegionRule {get;set;} public bool RatioRule {get;set;} public double[] RatioBands {get;set;}
 public Scheme(){Criteria=new List<Criterion>(); Scores=new Dictionary<string,ScoreEntry>(); PreferredProvinces=new string[0]; RatioBands=new double[]{5,10,20,50};}
 public static Scheme Default(){return new Scheme {Id="default",Name="我的方案",Criteria=new List<Criterion>{
  new Criterion{Id="region",Name="地区意愿",Weight=3},new Criterion{Id="work",Name="工作内容",Weight=3},new Criterion{Id="path",Name="发展路径",Weight=2},new Criterion{Id="cost",Name="生活成本",Weight=2},new Criterion{Id="ratio",Name="报名/招录比",Weight=0},new Criterion{Id="growth",Name="报名增速",Weight=0},new Criterion{Id="quota",Name="招录人数",Weight=0}}};}
 public int? Value(Position p,Criterion c){ScoreEntry s;if(Scores.TryGetValue(p.Id+"|"+c.Id,out s)&&s.Value.HasValue)return s.Value;
  if(c.Id=="region"&&RegionRule&&p.Locations.Count>0&&p.Locations.All(l=>!string.IsNullOrWhiteSpace(l.Province)))return p.Locations.Any(l=>PreferredProvinces.Contains(l.Province))?5:2;
  if(c.Id=="ratio"&&RatioRule&&p.Ratio.HasValue){return 5-RatioBands.Count(b=>p.Ratio.Value>b);}return null;}
 public string Evidence(Position p,Criterion c){ScoreEntry s;if(Scores.TryGetValue(p.Id+"|"+c.Id,out s)&&s.Value.HasValue)return "用户评分 / "+s.Evidence+" / "+Clock.Display(s.EditedAt); if(Value(p,c).HasValue)return c.Id=="region"?"用户规则：偏好省份 5，其余 2；多地点任一符合":"用户自选报名/招录比区间映射";return "未评分 / 待核实";}
}
public class ScoreResult { public double? Observed; public double Coverage; public double? Min; public double? Max; public bool Eligible {get{return Observed.HasValue&&Coverage>=.70;}} }
public class Profile {
 public string[] Provinces {get;set;} public string Education {get;set;} public string Degree {get;set;} public string Major {get;set;} public int? Age {get;set;} public string Sex {get;set;}
 public string[] ExtraRequirements {get;set;} public Dictionary<string,Confirmation> Confirmations {get;set;}
 public Profile(){Provinces=new string[0];ExtraRequirements=new string[0];Confirmations=new Dictionary<string,Confirmation>();}
}
public class Confirmation {public bool Pass {get;set;} public string Evidence {get;set;} public long At {get;set;}}
public class HardResult { public string Status; public List<string> Reasons=new List<string>(); public List<string> Unknown=new List<string>(); }
public class Filter {public string Search="";public string Branch="";public string Province="";public string City="";public string Hard="全部";public bool OnlyWatch;public string Education="";public string Category="";}
public class Bucket { public string Name; public int Jobs; public int Quota; public int MissingQuota; public double Percent; }
public static class Decision {
 public static ScoreResult Score(Position p,Scheme scheme){double total=0,known=0,sum=0;foreach(var c in scheme.Criteria){if(c.Weight<0||c.Weight>5)throw new ArgumentException("权重必须在0–5之间");if(c.Weight==0)continue;total+=c.Weight;var s=scheme.Value(p,c);if(s.HasValue){if(s<1||s>5)throw new ArgumentException("满意度必须在1–5之间");known+=c.Weight;sum+=c.Weight*(s.Value-1)/4.0;}}
  return new ScoreResult{Observed=known==0?(double?)null:100*sum/known,Coverage=total==0?0:known/total,Min=total==0?(double?)null:100*sum/total,Max=total==0?(double?)null:100*(sum+total-known)/total};}
 public static HardResult Hard(Position p,Profile user){var r=new HardResult(); Action<string,bool?> check=(key,pass)=>{Confirmation manual;if(user.Confirmations.TryGetValue(p.Id+"|"+key,out manual)&&!string.IsNullOrWhiteSpace(manual.Evidence)){pass=manual.Pass;}if(!pass.HasValue)r.Unknown.Add(key);else if(!pass.Value)r.Reasons.Add(key);};
  if(user.Provinces.Length>0)check("地区",p.Locations.Any(l=>user.Provinces.Contains(l.Province))?(bool?)true:p.Locations.Count==0||p.Locations.Any(l=>string.IsNullOrEmpty(l.Province))?null:(bool?)false);
  if(!string.IsNullOrEmpty(user.Education))check("学历",p.Education.Length==0?(bool?)null:p.Education.Contains(user.Education));
  if(!string.IsNullOrEmpty(user.Degree))check("学位",string.IsNullOrEmpty(p.Degree)?(bool?)null:p.Degree=="不限"||p.Degree==user.Degree);
  if(!string.IsNullOrEmpty(user.Major))check("专业",p.Majors.Length==0?(bool?)null:p.Majors.Contains("不限")||p.Majors.Contains(user.Major)?(bool?)true:null);
  if(user.Age.HasValue)check("年龄",p.MaxAge.HasValue?(bool?)(user.Age<=p.MaxAge):null);
  if(!string.IsNullOrEmpty(user.Sex))check("性别/身份",string.IsNullOrEmpty(p.Sex)?(bool?)null:p.Sex=="不限"||p.Sex==user.Sex);
  foreach(var x in user.ExtraRequirements)check(x,null);
  // Free-text official conditions must be acknowledged; absence of a rule is never a pass.
  if(!string.IsNullOrWhiteSpace(p.Requirements))check("其他官方要求",null);
  r.Status=r.Reasons.Count>0?"不符合":r.Unknown.Count>0?"待核实":"符合";return r;}
 public static List<Position> Apply(IEnumerable<Position> rows,Filter f,Profile profile,HashSet<string> watch){return rows.Where(p=>
  (string.IsNullOrWhiteSpace(f.Search)||(p.Id+" "+p.Title+" "+p.Unit+" "+p.Place+" "+string.Join(" ",p.Majors)).IndexOf(f.Search,StringComparison.OrdinalIgnoreCase)>=0)&&
  (f.Branch==""||(p.Branch??"未分类")==f.Branch)&&(f.Province==""||p.Locations.Any(l=>(l.Province??"地区未注明")==f.Province)||(f.Province=="地区未注明"&&p.Locations.Count==0))&&
  (f.City==""||p.Locations.Any(l=>(l.City??"城市未注明")==f.City)||(f.City=="城市未注明"&&p.Locations.Count==0))&&
  (f.Education==""||p.Education.Contains(f.Education))&&(f.Category==""||p.Category==f.Category)&&(!f.OnlyWatch||watch.Contains(p.Id))&&
  (f.Hard=="全部"||f.Hard=="含待核实"&&Hard(p,profile).Status!="不符合"||f.Hard==Hard(p,profile).Status)).ToList();}
 public static List<Position> Rank(IEnumerable<Position> rows,Scheme s,Profile profile,bool conservative,bool defaultBoard){if(s.Criteria.All(c=>c.Weight==0))return rows.Where(p=>!defaultBoard||Hard(p,profile).Status!="不符合").OrderBy(p=>p.Id,StringComparer.Ordinal).ToList();return rows.Where(p=>!defaultBoard||(Hard(p,profile).Status!="不符合"&&Score(p,s).Eligible)).OrderByDescending(p=> (conservative?Score(p,s).Min:Score(p,s).Observed)??-1).ThenBy(p=>Hard(p,profile).Status=="符合"?0:Hard(p,profile).Status=="待核实"?1:2).ThenByDescending(p=>Score(p,s).Coverage).ThenBy(p=>p.Id,StringComparer.Ordinal).ToList();}
 public static List<Bucket> Group(List<Position> rows,Func<Position,IEnumerable<string>> select,bool quota){double denominator=quota?rows.Sum(p=>p.Quota??0):rows.Count;var groups=new Dictionary<string,Bucket>();foreach(var p in rows){foreach(var k in select(p).DefaultIfEmpty("未注明").Select(x=>string.IsNullOrEmpty(x)?"未注明":x).Distinct()){Bucket b;if(!groups.TryGetValue(k,out b)){b=new Bucket{Name=k};groups[k]=b;}b.Jobs++;b.Quota+=p.Quota??0;if(!p.Quota.HasValue)b.MissingQuota++;}}foreach(var b in groups.Values)b.Percent=denominator==0?0:100*(quota?b.Quota:b.Jobs)/denominator;return groups.Values.OrderByDescending(b=>quota?b.Quota:b.Jobs).ThenBy(b=>b.Name).ToList();}
 public static readonly Dictionary<string,string> Capitals=new Dictionary<string,string>{{"河北省","石家庄市"},{"山西省","太原市"},{"辽宁省","沈阳市"},{"吉林省","长春市"},{"黑龙江省","哈尔滨市"},{"江苏省","南京市"},{"浙江省","杭州市"},{"安徽省","合肥市"},{"福建省","福州市"},{"江西省","南昌市"},{"山东省","济南市"},{"河南省","郑州市"},{"湖北省","武汉市"},{"湖南省","长沙市"},{"广东省","广州市"},{"海南省","海口市"},{"四川省","成都市"},{"贵州省","贵阳市"},{"云南省","昆明市"},{"陕西省","西安市"},{"甘肃省","兰州市"},{"青海省","西宁市"},{"内蒙古自治区","呼和浩特市"},{"广西壮族自治区","南宁市"},{"西藏自治区","拉萨市"},{"宁夏回族自治区","银川市"},{"新疆维吾尔自治区","乌鲁木齐市"}};
 public static string CityKind(Location l){if(string.IsNullOrEmpty(l.City))return "城市未注明";if(new[]{"北京市","上海市","天津市","重庆市"}.Contains(l.Province)&&PlaceParser.CityKey(l.City)==PlaceParser.CityKey(l.Province))return "直辖市 · "+l.Province;string cap;return Capitals.TryGetValue(l.Province??"",out cap)&&PlaceParser.CityKey(l.City)==PlaceParser.CityKey(cap)?cap:"其他城市";}
 public static string Hash(string s){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-","").ToLowerInvariant();}
}
}
