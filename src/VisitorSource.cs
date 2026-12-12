using System;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Globalization;
namespace Radar {
// Adapter for the user supplied anonymous visitor page. No authentication or applicant information.
public class VisitorSource:IAdapter {
 public const string Site="http://211.166.6.109:9998/#/position?iden=tourist";
 public string Version{get{return PageSize==20?"visitor-page-2026-3":"visitor-fast-2026-3";}}
 public int PageSize{get;private set;}public Action<int,int> Progress;public Func<bool> Cancelled;
 public const int ResponseTimeoutSeconds=120,MaximumMinutes=15;DateTime last=DateTime.MinValue,started=DateTime.UtcNow;volatile bool stopped;
 public VisitorSource(int pageSize=100){if(pageSize!=20&&pageSize!=100)throw new ArgumentException("网页读取分页只能是20或100");PageSize=pageSize;}
 public void Stop(){stopped=true;}
 public static bool Supports(string input){Uri u;return Uri.TryCreate(input,UriKind.Absolute,out u)&&u.Scheme=="http"&&u.Host=="211.166.6.109"&&u.Port==9998&&u.AbsolutePath=="/"&&string.IsNullOrEmpty(u.UserInfo)&&u.Fragment=="#/position?iden=tourist";}
 public Page Fetch(int page){Check();int delay=(PageSize==20?650:900)-(int)(DateTime.UtcNow-last).TotalMilliseconds;if(delay>0)Thread.Sleep(delay);Check();last=DateTime.UtcNow;var result=Parse(Read(page),page,PageSize);if(Progress!=null)Progress(page,(result.Total+PageSize-1)/PageSize);return result;}
 void Check(){if(stopped||(Cancelled!=null&&Cancelled()))throw new SourceException("CANCELLED");if(DateTime.UtcNow-started>TimeSpan.FromMinutes(MaximumMinutes))throw new SourceException("CRAWL_TIMEOUT");}
 string Read(int page){Check();string stamp=Clock.Now.ToString(CultureInfo.InvariantCulture);string sign;using(var hash=MD5.Create())sign=BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes("123456789"+stamp+"idslimit"+PageSize+"page"+page+"queryStr"))).Replace("-","").ToLowerInvariant();
  var request=(HttpWebRequest)WebRequest.Create("http://211.166.6.109:9998/enroll/post/listVisitor?page="+page+"&limit="+PageSize+"&queryStr=");request.Method="GET";request.KeepAlive=false;request.Accept="application/json";request.Headers["timestamp"]=stamp;request.Headers["sign"]=sign;request.Timeout=ResponseTimeoutSeconds*1000;request.ReadWriteTimeout=ResponseTimeoutSeconds*1000;request.AllowAutoRedirect=false;request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
  try{using(var response=(HttpWebResponse)request.GetResponse()){if(response.StatusCode!=HttpStatusCode.OK)throw new SourceException("SOURCE_HTTP_"+(int)response.StatusCode);using(var stream=response.GetResponseStream())using(var bytes=new MemoryStream()){var buffer=new byte[8192];int n;while((n=stream.Read(buffer,0,buffer.Length))>0){if(bytes.Length+n>2000000)throw new SourceException("FIELD_TOO_LONG");bytes.Write(buffer,0,n);}return Encoding.UTF8.GetString(bytes.ToArray());}}}
  catch(WebException e){if(stopped)throw new SourceException("CANCELLED");if(e.Status==WebExceptionStatus.Timeout)throw new SourceException("TIMEOUT");using(var response=e.Response as HttpWebResponse){if(response!=null)throw new SourceException(((int)response.StatusCode).ToString());}throw new SourceException("SOURCE_NETWORK");}
 }
 static string S(Dictionary<string,object> d,string k){object value;return d.TryGetValue(k,out value)&&value!=null?Convert.ToString(value,CultureInfo.InvariantCulture).Trim():null;}
 static int? N(Dictionary<string,object> d,string k){var s=S(d,k);if(string.IsNullOrEmpty(s)||s=="—"||s=="--")return null;int n;if(!int.TryParse(s,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<0)throw new SourceException("FIELD_INVALID");return n;}
 public static Page Parse(string json,int page){return Parse(json,page,20);}public static Page Parse(string json,int page,int pageSize){Dictionary<string,object> root;try{root=Json.Read<Dictionary<string,object>>(json);}catch{throw new SourceException("SCHEMA_INVALID");}if(root==null||S(root,"code")!="200")throw new SourceException("SOURCE_REJECTED");object data;object raw;if(!root.TryGetValue("data",out data)||!(data is Dictionary<string,object>))throw new SourceException("SCHEMA_INVALID");var d=(Dictionary<string,object>)data;int total=N(d,"total")??0;if(total<1||total>200000||!d.TryGetValue("data",out raw)||!(raw is System.Collections.IEnumerable))throw new SourceException("SCHEMA_INVALID");var rows=new List<Position>();foreach(object item in (System.Collections.IEnumerable)raw){var row=item as Dictionary<string,object>;if(row==null)throw new SourceException("SCHEMA_INVALID");rows.Add(Map(row));}if(rows.Count!=Math.Min(pageSize,total-(page-1)*pageSize))throw new SourceException("PAGE_MISSING");return new Page{Number=page,Total=total,Positions=rows};}
 static Position Map(Dictionary<string,object> row){string sex=S(row,"isSex"),edu=S(row,"educationBackground"),school=S(row,"isDoubletop");var p=new Position{Id=S(row,"postCode"),Title=S(row,"post"),Unit=S(row,"needHandsUnit"),Branch=S(row,"unit"),Category=S(row,"jobProperties"),Work=S(row,"doJob"),Quota=N(row,"quantity"),Count=N(row,"postNum"),Sex=sex=="0"?"女":sex=="1"?"男":sex=="2"?"不限":null,SourceUrl=Site,AnnouncementVersion="public-visitor-2026"};
  string[] degrees={"本科","硕士研究生","博士研究生"};string normalizedEdu=edu=="本科生"?"本科":edu;int index=Array.IndexOf(degrees,normalizedEdu);p.Education=index>=0?degrees.Skip(index).ToArray():string.IsNullOrWhiteSpace(edu)?new string[0]:new[]{edu};p.Majors=(S(row,"subject")??"").Split(new[]{'、','；',';','，',',','\r','\n','/'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x!="").Distinct().ToArray();var requirements=new List<string>();if(school!=null)requirements.Add("院校及学科层次："+(school=="1"?"“双一流”建设高校及建设学科":"一本以上"));string extra=S(row,"specialRequirement");var extraLabels=new Dictionary<string,string>{{"1","应为“双一流”建设高校毕业生"},{"2","前置学历均应为“双一流”建设高校毕业生"},{"3","前置学历均应为“双一流”建设高校及建设学科毕业生"}};string extraLabel;if(!string.IsNullOrEmpty(extra))requirements.Add(extraLabels.TryGetValue(extra,out extraLabel)?extraLabel:"其他要求："+extra+"（来源原文待核实）");p.Requirements=string.Join("；",requirements);
  string place=S(row,"forceStation");if(!string.IsNullOrWhiteSpace(place))p.Locations.AddRange(PlaceParser.Parse(place));
  DateTime modified;if(DateTime.TryParseExact(S(row,"modifyTime"),"yyyy-MM-dd'T'HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out modified))p.SourceTime=(long)(DateTime.SpecifyKind(modified,DateTimeKind.Unspecified).AddHours(-8)-new DateTime(1970,1,1)).TotalMilliseconds;Collector.Validate(p);return p;
 }
}
}
