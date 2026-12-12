using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.IO;

namespace Radar {
public interface IAdapter {string Version{get;} int PageSize{get;} Page Fetch(int page);}
public class ImportAdapter:IAdapter {
 readonly Envelope envelope;public string Version{get{return "import-1";}}public int PageSize{get{return 100;}}public ImportAdapter(Envelope data){envelope=data;}
 public Page Fetch(int page){return new Page{Number=page,Total=envelope.ExpectedTotal,Positions=envelope.Positions.Skip((page-1)*PageSize).Take(PageSize).ToList()};}
}
public class SourceException:Exception{public readonly string Code;public SourceException(string code):base(code){Code=code;}}
public class DemoAdapter:IAdapter {
 readonly int size;readonly int round;readonly string fault;public int Requests;public string Version{get{return "synthetic-1";}}
 public int PageSize{get{return 100;}}
 public DemoAdapter(int count=5194,int round=0,string fault=""){size=count;this.round=round;this.fault=fault;}
 public Page Fetch(int page){Requests++;if(page==2){if(fault=="403"||fault=="429"||fault=="CAPTCHA"||fault=="TIMEOUT")throw new SourceException(fault);if(fault=="missing")throw new SourceException("PAGE_MISSING");}
  var rows=new List<Position>();for(int i=(page-1)*PageSize;i<Math.Min(page*PageSize,size);i++){
   string[] provinces={"山东省","江苏省","湖北省","四川省","广东省","北京市","陕西省","辽宁省","浙江省","福建省"};string[] cities={"济南市","南京市","武汉市","成都市","广州市","北京市","西安市","沈阳市","杭州市","福州市"};string[] branches={"陆军（合成）","海军（合成）","空军（合成）","其他系统（合成）"};string[] jobs={"软件研发","通信工程","数据分析","装备保障","教学科研","管理协调"};
   var p=new Position{Id="DEMO-"+i.ToString("D5"),Title=jobs[i%jobs.Length],Unit="示例单位 "+(i%53+1).ToString("D2"),Branch=i%19==0?null:branches[i%4],Quota=i%41==0?(int?)null:1+i%4,Count=i%47==0?(int?)null:Math.Max(0,i%83+(i%3==0?round*2:0)),Education=i%23==0?new string[0]:i%3==0?new[]{"本科","硕士研究生","博士研究生"}:new[]{"硕士研究生","博士研究生"},Majors=i%17==0?new string[0]:new[]{"计算机科学与技术","软件工程"},MajorGroup=i%17==0?null:"工学（合成分类）",Degree=i%7==0?null:"不限",Sex=i%11==0?null:"不限",MaxAge=i%9==0?(int?)null:35,Work="合成工作说明；仅用于功能演示。",Category=i%2==0?"技术岗位（合成）":"管理岗位（合成）",Requirements=i%13==0?"需核实专业方向与其他资格（合成）":null,AnnouncementVersion="demo-v1",SourceUrl=null};
   if(i%29!=0)p.Locations.Add(new Location{Province=provinces[i%10],City=i%31==0?null:cities[i%10]});if(i%101==0)p.Locations.Add(new Location{Province="山东省",City="青岛市"});
   if(fault=="rename"&&i==150)p.Id=null;if(fault=="duplicate"&&i==100)p.Id="DEMO-00000";if(fault=="correction"&&i==0)p.Count=1;if(fault=="static"&&i==1)p.Quota=8;rows.Add(p);
  }return new Page{Number=page,Total=size+(fault=="total"&&page>1?1:0),Positions=rows};}
}
public static class Collector {
 public static void Validate(Position p){if(p==null||string.IsNullOrWhiteSpace(p.Id)||p.Id.Length>120||string.IsNullOrWhiteSpace(p.Title)||p.Title.Length>300||p.Count<0||p.Quota<=0||p.Quota>100000||p.Count>100000000)throw new SourceException("FIELD_INVALID");if(p.Locations==null||p.Education==null||p.Majors==null||p.Locations.Any(l=>l==null)||p.Locations.Count>30)throw new SourceException("SCHEMA_INVALID");if(p.Deadline.HasValue&&string.IsNullOrWhiteSpace(p.DeadlineEvidence))throw new SourceException("DEADLINE_UNVERIFIED");if(p.SourceUrl!=null){Uri url;if(!Uri.TryCreate(p.SourceUrl,UriKind.Absolute,out url)||(url.Scheme!="https"&&!VisitorSource.Supports(p.SourceUrl))||!string.IsNullOrEmpty(url.UserInfo))throw new SourceException("URL_INVALID");}if(Json.Write(p).Length>50000)throw new SourceException("FIELD_TOO_LONG");}
 public static RunInfo Collect(Store store,Campaign campaign,IAdapter adapter,long sampledAt,bool confirmChange=false,string changeReason=null,Action<int,int> progress=null,int delayMs=0){store.SaveCampaign(campaign);if(sampledAt>Clock.Now+5*60000L||sampledAt<campaign.Start||sampledAt>campaign.End)throw new ArgumentException("采样时间超出活动窗口或未来时间，请核对时钟");
  string lockName="Local\\RadarCollector-"+Decision.Hash(store.FilePath).Substring(0,24);using(var mutex=new Mutex(false,lockName)){bool acquired=false;try{try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}if(!acquired)throw new SourceException("COLLECTOR_BUSY");
   var previous=store.Latest(campaign.Id);if(previous.Run!=null&&sampledAt<=previous.Run.Time)throw new SourceException("OUT_OF_ORDER");
   var rows=new List<Position>();var ids=new HashSet<string>();int expected=0,pages=0,expectedPages=0;string error=null;
   try{for(int n=1;n<=Math.Max(1,expectedPages);n++){Page page=null;for(int attempt=0;attempt<3;attempt++){try{page=adapter.Fetch(n);break;}catch(SourceException e){if((e.Code!="TIMEOUT"&&e.Code!="SOURCE_NETWORK")||attempt==2)throw;Thread.Sleep(Math.Max(1500,delayMs)*(1<<attempt));}}
     int pageSize=adapter.PageSize;if(pageSize<1||pageSize>500)throw new SourceException("SCHEMA_INVALID");if(page==null||page.Version!="1"||page.Number!=n||page.Positions==null||page.Positions.Count>pageSize)throw new SourceException("SCHEMA_INVALID");
     if(n==1){expected=page.Total;if(expected<=0||expected>200000)throw new SourceException("TOTAL_INVALID");expectedPages=(expected+pageSize-1)/pageSize;}else if(page.Total!=expected)throw new SourceException("TOTAL_CHANGED");
     if(page.Positions.Count!=Math.Min(pageSize,expected-(n-1)*pageSize))throw new SourceException("PAGE_MISSING");
     foreach(var p in page.Positions){Validate(p);if(!ids.Add(p.Id))throw new SourceException("DUPLICATE_ID");rows.Add(p);}pages++;if(progress!=null)progress(pages,expectedPages);if(delayMs>0)Thread.Sleep(delayMs);
    }
    if(rows.Count!=expected||pages!=expectedPages)throw new SourceException("COVERAGE_MISMATCH");
    if(previous.Run!=null){var oldIds=new HashSet<string>(previous.Positions.Select(p=>p.Id));bool changed=oldIds.Except(ids).Any()||Math.Abs(rows.Count-previous.Positions.Count)>Math.Max(1,previous.Positions.Count*.10);if(changed&&(!confirmChange||string.IsNullOrWhiteSpace(changeReason)))throw new SourceException("BASELINE_REVIEW");}
   }catch(SourceException e){error=e.Code;}catch{error="ADAPTER_FAILURE";}
   var result=new RunInfo{Campaign=campaign.Id,Time=sampledAt,Expected=expected,Valid=rows.Count,Pages=pages,ExpectedPages=expectedPages,Status=error==null?"complete":rows.Count>0?"partial":"failed",Error=error,Adapter=adapter.Version};
   store.Db.Transaction(()=>{store.Db.Exec("INSERT INTO collection_runs(campaign_id,sampled_at,finished_at,expected,valid,pages,expected_pages,status,error,adapter,coverage_hash) VALUES(?,?,?,?,?,?,?,?,?,?,?)",campaign.Id,sampledAt,Clock.Now,expected,rows.Count,pages,expectedPages,result.Status,error,adapter.Version,error==null?Decision.Hash(string.Join("\n",ids.OrderBy(x=>x,StringComparer.Ordinal))):null);result.Id=store.Db.LastId;
    if(error!=null)return;
    var old=previous.Positions.ToDictionary(p=>p.Id);foreach(var p in rows){Position prev;old.TryGetValue(p.Id,out prev);string data=p.StaticJson(),hash=Decision.Hash(data);var lastHash=(string)store.Db.Scalar("SELECT hash FROM positions WHERE campaign_id=? AND id=?",campaign.Id,p.Id);
     if(lastHash!=hash){store.Db.Exec("UPDATE position_versions SET ended_run=? WHERE campaign_id=? AND position_id=? AND ended_run IS NULL",result.Id,campaign.Id,p.Id);store.Db.Exec("INSERT INTO position_versions(campaign_id,position_id,run_id,data,hash) VALUES(?,?,?,?,?)",campaign.Id,p.Id,result.Id,data,hash);}
     store.Db.Exec("INSERT OR REPLACE INTO positions(campaign_id,id,data,hash,run_id) VALUES(?,?,?,?,?)",campaign.Id,p.Id,data,hash,result.Id);
     store.Db.Exec("INSERT INTO run_coverage(campaign_id,position_id,run_id) VALUES(?,?,?)",campaign.Id,p.Id,result.Id);
     if(prev==null||prev.Count!=p.Count)store.Db.Exec("INSERT INTO count_events(campaign_id,position_id,run_id,value,kind) VALUES(?,?,?,?,?)",campaign.Id,p.Id,result.Id,p.Count,prev==null?"first":p.Count<prev.Count?"correction":"change");
    }
    if(confirmChange)store.Set("total-review:"+result.Id,changeReason??"");
    Alerts.Evaluate(store,campaign,result,previous,rows); // same transaction: a committed run cannot lose its alerts after a crash.
   });
   Diagnostics.Log(Path.GetDirectoryName(store.FilePath),"collection",error??"COMPLETE",result.Id);return result;
  }finally{if(acquired)mutex.ReleaseMutex();}}}
}
}
