using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Net.Sockets;
using System.Net.Security;
using System.Net.Mail;
using System.Threading;

namespace Radar {
public class AlertRule {public string Id {get;set;}public string PositionId {get;set;}public string Kind {get;set;}public double Threshold {get;set;}public bool Enabled {get;set;}public bool Immediate {get;set;}public bool Automatic {get;set;}public int Revision {get;set;}}
public static class Alerts {
 public const string WatchCountKind="报名人数变化";
 public static readonly string[] ManualKinds={"人数达到","本轮新增","24小时新增","比值跨越","关键信息变更","截止剩余小时"};
 public static readonly string[] Kinds=(new[]{WatchCountKind}).Concat(ManualKinds).ToArray();
 public static double? Value(Store db,string campaign,AlertRule rule,Position p,Position old,long time){switch(rule.Kind){case WatchCountKind:return old==null||!p.Count.HasValue||!old.Count.HasValue?null:(double?)(p.Count-old.Count);case "人数达到":return p.Count;case "本轮新增":return old==null||!p.Count.HasValue||!old.Count.HasValue?null:(double?)(p.Count-old.Count);case "24小时新增":return Store.Delta(db.History(campaign,p.Id),time,p.Count,24,int.Parse(db.Get("tolerance24","90")));case "比值跨越":return p.Ratio;case "关键信息变更":return old==null?null:(double?)(p.StaticJson()!=old.StaticJson()?1:0);case "截止剩余小时":return p.Deadline.HasValue&&!string.IsNullOrEmpty(p.DeadlineEvidence)?(double?)(p.Deadline.Value-time)/Clock.Hour:null;default:return null;}}
 static bool Above(AlertRule r,double n){return r.Kind==WatchCountKind?n!=0:r.Kind=="截止剩余小时"?n>=0&&n<=r.Threshold:r.Kind=="关键信息变更"?n>0:n>=r.Threshold;}
 public static void EnsureWatchCountRule(Store db,string campaign,string position){var rule=Rules(db,campaign).FirstOrDefault(r=>r.PositionId==position&&r.Automatic&&r.Kind==WatchCountKind);if(rule==null)Save(db,campaign,new AlertRule{Id="auto-count-"+Decision.Hash(campaign+"|"+position).Substring(0,24),PositionId=position,Kind=WatchCountKind,Threshold=0,Enabled=true,Immediate=false,Automatic=true});else if(!rule.Enabled){rule.Enabled=true;rule.Immediate=false;Save(db,campaign,rule);}}
 public static void EnsureWatchCountRules(Store db){foreach(var row in db.Db.Query("SELECT campaign_id,position_id FROM watchlist"))EnsureWatchCountRule(db,(string)row["campaign_id"],(string)row["position_id"]);}
 public static void Save(Store db,string campaign,AlertRule rule){if(!Kinds.Contains(rule.Kind)||double.IsNaN(rule.Threshold)||double.IsInfinity(rule.Threshold)||rule.Threshold<0)throw new ArgumentException("提醒规则无效");if(rule.Enabled&&!db.Watch(campaign).Contains(rule.PositionId))throw new ArgumentException("请先关注该岗位");if(string.IsNullOrEmpty(rule.Id))rule.Id=Guid.NewGuid().ToString("N");var existing=db.Db.Query("SELECT revision FROM alert_rules WHERE id=?",rule.Id);rule.Revision=existing.Count==0?1:(int)(long)existing[0]["revision"]+1;
  var snap=db.Latest(campaign);var p=snap.Positions.FirstOrDefault(x=>x.Id==rule.PositionId);double? value=p==null||snap.Run==null?null:Value(db,campaign,rule,p,null,snap.Run.Time);bool? above=value.HasValue?(bool?)Above(rule,value.Value):null;
  db.Db.Transaction(()=>{db.Db.Exec("INSERT OR IGNORE INTO alert_rules(id,campaign_id,position_id,data,enabled,was_above,revision) VALUES(?,?,?,?,?,?,?)",rule.Id,campaign,rule.PositionId,Json.Write(rule),rule.Enabled,above,rule.Revision);db.Db.Exec("UPDATE alert_rules SET data=?,enabled=?,was_above=?,revision=? WHERE id=?",Json.Write(rule),rule.Enabled,above,rule.Revision,rule.Id);
   db.Db.Exec("UPDATE notification_outbox SET status='cancelled' WHERE status IN ('pending','retry') AND event_id IN (SELECT id FROM notification_events WHERE rule_id=?)",rule.Id);
   if(rule.Enabled&&rule.Immediate&&above==true&&snap.Run!=null&&Clock.Now-snap.Run.Time<=4*Clock.Hour)Enqueue(db,rule,snap.Run,p,value.Value);
  });}
 public static List<AlertRule> Rules(Store db,string campaign){return db.Db.Query("SELECT data FROM alert_rules WHERE campaign_id=?",campaign).Select(r=>Json.Read<AlertRule>((string)r["data"])).ToList();}
 public static void Disable(Store db,string campaign){foreach(var r in Rules(db,campaign)){r.Enabled=false;Save(db,campaign,r);}}
 public static void Evaluate(Store db,Campaign campaign,RunInfo run,Snapshot old,List<Position> rows){var byId=rows.ToDictionary(p=>p.Id);var before=old.Positions.ToDictionary(p=>p.Id);foreach(var entry in db.Db.Query("SELECT * FROM alert_rules WHERE campaign_id=? AND enabled=1",campaign.Id)){
  var rule=Json.Read<AlertRule>((string)entry["data"]);Position p,prev;before.TryGetValue(rule.PositionId,out prev);if(!byId.TryGetValue(rule.PositionId,out p))continue;
  if((p.Deadline.HasValue&&run.Time>=p.Deadline)||run.Time>=campaign.End){rule.Enabled=false;db.Db.Exec("UPDATE alert_rules SET enabled=0,data=? WHERE id=?",Json.Write(rule),rule.Id);continue;}
  // Historical imports and stale data produce no new notification.
  if(Clock.Now-run.Time>4*Clock.Hour)continue;
  if(old.Run!=null&&run.Time-old.Run.Time>4*Clock.Hour&&rule.Kind=="本轮新增")continue;
  var value=Value(db,campaign.Id,rule,p,prev,run.Time);if(!value.HasValue)continue;bool above=Above(rule,value.Value);bool? was=entry["was_above"]==null?(bool?)null:(long)entry["was_above"]==1;
  bool changed=(rule.Kind=="关键信息变更"||rule.Kind==WatchCountKind)&&above; if(above&&(was==false||was==null&&rule.Immediate||changed))Enqueue(db,rule,run,p,value.Value);
  db.Db.Exec("UPDATE alert_rules SET was_above=? WHERE id=?",above,rule.Id);
 }}
 static void Enqueue(Store db,AlertRule rule,RunInfo run,Position p,double value){if(db.Db.Scalar("SELECT id FROM notification_events WHERE rule_id=? AND run_id=?",rule.Id,run.Id)!=null)return;string id=Decision.Hash(rule.Id+"|"+rule.Revision+"|"+run.Id+"|"+p.Id);db.Db.Exec("INSERT OR IGNORE INTO notification_events(id,rule_id,run_id,created_at,payload) VALUES(?,?,?,?,?)",id,rule.Id,run.Id,Clock.Now,Json.Write(new {Position=p.Id,Title=p.Title,Rule=rule.Kind,Value=value,CurrentCount=p.Count,SampledAt=run.Time,Run=run.Id,Note="非官方，信息以官方为准；报名/招录比不代表录取概率。"}));db.Db.Exec("INSERT OR IGNORE INTO notification_outbox(event_id,status,next_at) VALUES(?,'pending',?)",id,Clock.Now);}
 public static string Label(string json){try{var d=Json.Read<Dictionary<string,object>>(json);string title=Convert.ToString(d["Title"]),rule=Convert.ToString(d["Rule"]);double value=Convert.ToDouble(d["Value"]);if(rule==WatchCountKind){string change=value>0?"+"+value.ToString("0"):value.ToString("0");return title+" · 报名人数 "+Convert.ToString(d["CurrentCount"])+"（"+change+"）";}return title+" · "+rule+" · "+value.ToString("0.##");}catch{return "岗位变化，请打开应用查看";}}
 public static bool Quiet(long now,int start,int end){int hour=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(now).AddHours(8).Hour;return start==end?false:start<end?hour>=start&&hour<end:hour>=start||hour<end;}
 public static void Deliver(Store db,Func<string,DeliveryResult> sender,long now){DeliverCore(db,sender,now,"mail-enabled","last-mail-at");}
 public static void DeliverPhone(Store db,Func<string,DeliveryResult> sender,long now){DeliverCore(db,sender,now,"push-enabled","last-push-at");}
 static void DeliverCore(Store db,Func<string,DeliveryResult> sender,long now,string enabledKey,string lastKey){using(var gate=new Mutex(false,"Local\\RadarNotify-"+Decision.Hash(db.FilePath).Substring(0,24))){bool own=false;try{try{own=gate.WaitOne(0);}catch(AbandonedMutexException){own=true;}if(!own)return;
  db.Db.Exec("UPDATE notification_outbox SET status='unknown',last_code='PROCESS_INTERRUPTED' WHERE status='sending'");
  if(db.Get(enabledKey,"false")!="true"||Quiet(now,int.Parse(db.Get("quiet-start","23")),int.Parse(db.Get("quiet-end","7"))))return;
  long last=long.Parse(db.Get(lastKey,"0"));if(now-last<30*60000L)return;
  db.Db.Exec("UPDATE notification_outbox SET status='cancelled',last_code='RULE_DISABLED_OR_EXPIRED' WHERE status IN ('pending','retry') AND event_id IN (SELECT e.id FROM notification_events e JOIN alert_rules r ON e.rule_id=r.id JOIN campaigns c ON c.id=r.campaign_id WHERE r.enabled=0 OR c.end<?)",now);
  var rows=db.Db.Query("SELECT o.event_id,e.payload FROM notification_outbox o JOIN notification_events e ON e.id=o.event_id JOIN alert_rules r ON e.rule_id=r.id WHERE o.status IN ('pending','retry') AND o.next_at<=? AND r.enabled=1 ORDER BY e.created_at LIMIT 100",now);if(rows.Count==0)return;
  var ids=rows.Select(r=>(string)r["event_id"]).ToArray();db.Db.Transaction(()=>{foreach(string id in ids)db.Db.Exec("UPDATE notification_outbox SET status='sending',attempts=attempts+1 WHERE event_id=?",id);db.Set(lastKey,now.ToString());});
   DeliveryResult result;try{result=sender("岗位雷达 · 非官方变化摘要\r\n\r\n"+string.Join("\r\n",rows.Select(r=>Label((string)r["payload"])))+"\r\n\r\n关闭提醒：在应用的数据健康/设置中关闭手机推送，或取消关注岗位。电脑关机时不保证提醒。");}catch{result=new DeliveryResult{Status="unknown",Code="UNEXPECTED_SEND_ERROR"};}
  db.Db.Transaction(()=>{foreach(string id in ids){long count=Convert.ToInt64(db.Db.Scalar("SELECT attempts FROM notification_outbox WHERE event_id=?",id));string state=result.Status=="retry"&&count>=3?"failed":result.Status;db.Db.Exec("UPDATE notification_outbox SET status=?,last_code=?,next_at=? WHERE event_id=?",state,result.Code,now+(long)Math.Pow(2,count)*30*60000L,id);}db.Db.Exec("INSERT INTO delivery_attempts(event_ids,at,result,code) VALUES(?,?,?,?)",Json.Write(ids),now,result.Status,result.Code);});
 }finally{if(own)gate.ReleaseMutex();}}}
}
public class MailConfig { public string Host {get;set;}public int Port {get;set;}public bool ImplicitTls {get;set;}public string Address {get;set;}public string Credential {get;set;}public string VerificationHash {get;set;}public long VerificationExpires {get;set;}public int VerificationAttempts {get;set;}public bool Verified {get;set;} }
public static class Credentials {
 static readonly byte[] Entropy=Encoding.UTF8.GetBytes("Radar-local-user-v1");
 public static void Save(string folder,MailConfig config){Directory.CreateDirectory(folder);byte[] encrypted;try{encrypted=ProtectedData.Protect(Encoding.UTF8.GetBytes(Json.Write(config)),Entropy,DataProtectionScope.CurrentUser);}catch(CryptographicException){throw new CryptographicException("无法使用Windows当前用户保护凭据。未写入明文、未启用邮箱；请在正常登录账户下重试。");}string path=Path.Combine(folder,"mail.dpapi");File.WriteAllBytes(path+".tmp",encrypted);if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);}
 public static MailConfig Load(string folder){string p=Path.Combine(folder,"mail.dpapi");if(!File.Exists(p))return null;return Json.Read<MailConfig>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(p),Entropy,DataProtectionScope.CurrentUser)));}
 public static void Delete(string folder){string p=Path.Combine(folder,"mail.dpapi");if(File.Exists(p))File.Delete(p);}
 public static string NewCode(MailConfig cfg){byte[] b=new byte[4];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);string code=(BitConverter.ToUInt32(b,0)%1000000).ToString("D6");cfg.VerificationHash=Decision.Hash(code);cfg.VerificationExpires=Clock.Now+10*60000;cfg.VerificationAttempts=0;cfg.Verified=false;return code;}
 public static bool Verify(MailConfig cfg,string code){cfg.VerificationAttempts++;cfg.Verified=cfg.VerificationAttempts<=5&&cfg.VerificationExpires>=Clock.Now&&Decision.Hash(code)==cfg.VerificationHash;return cfg.Verified;}
}
public class DeliveryResult {public string Status;public string Code;}
// Narrow SMTP implementation records whether DATA could have been accepted. It never retries ambiguous sends.
public static class Smtp {
 public static DeliveryResult Send(MailConfig cfg,string body,bool testLocal=false){bool submitted=false;try{
  var address=new MailAddress(cfg.Address);if(address.Address!=cfg.Address||cfg.Address.Contains("\r")||cfg.Address.Contains("\n")||cfg.Credential.Contains("\r")||cfg.Credential.Contains("\n"))throw new ArgumentException();
  if(!testLocal&&(cfg.Port!=465&&cfg.Port!=587))throw new ArgumentException();
  using(var client=new TcpClient()){var connecting=client.BeginConnect(cfg.Host,cfg.Port,null,null);if(!connecting.AsyncWaitHandle.WaitOne(10000))return new DeliveryResult{Status="retry",Code="SMTP_CONNECT_TIMEOUT"};client.EndConnect(connecting);client.ReceiveTimeout=15000;client.SendTimeout=15000;
   System.IO.Stream stream=client.GetStream();if(cfg.ImplicitTls&&!testLocal){var ssl=new SslStream(stream,false);ssl.AuthenticateAsClient(cfg.Host,null,System.Security.Authentication.SslProtocols.Tls12,true);stream=ssl;}
   StreamReader reader=new StreamReader(stream,Encoding.ASCII,false,1024,true);StreamWriter writer=new StreamWriter(stream,Encoding.ASCII,1024,true){NewLine="\r\n",AutoFlush=true};
   Func<int> read=()=>{string line;int code=0;for(int i=0;i<100;i++){line=reader.ReadLine();if(line==null||line.Length<3||!int.TryParse(line.Substring(0,3),out code))throw new IOException();if(line.Length<4||line[3]!='-')return code;}throw new IOException();};
   Action<string,int> cmd=(s,expected)=>{writer.WriteLine(s);int code=read();if(code!=expected)throw new SourceException(code>=500?"SMTP_REJECTED":"SMTP_TEMPORARY");};
   if(read()!=220)throw new SourceException("SMTP_GREETING");cmd("EHLO localhost",250);
   if(!cfg.ImplicitTls&&!testLocal){cmd("STARTTLS",220);reader.Dispose();writer.Dispose();var ssl=new SslStream(stream,false);ssl.AuthenticateAsClient(cfg.Host,null,System.Security.Authentication.SslProtocols.Tls12,true);stream=ssl;reader=new StreamReader(stream,Encoding.ASCII,false,1024,true);writer=new StreamWriter(stream,Encoding.ASCII,1024,true){NewLine="\r\n",AutoFlush=true};cmd("EHLO localhost",250);}
   cmd("AUTH LOGIN",334);cmd(Convert.ToBase64String(Encoding.UTF8.GetBytes(cfg.Address)),334);writer.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(cfg.Credential)));if(read()!=235)return new DeliveryResult{Status="failed",Code="SMTP_AUTH_FAILED"};
   cmd("MAIL FROM:<"+cfg.Address+">",250);cmd("RCPT TO:<"+cfg.Address+">",250);cmd("DATA",354);
   string message="From: <"+cfg.Address+">\r\nTo: <"+cfg.Address+">\r\nSubject: =?utf-8?B?"+Convert.ToBase64String(Encoding.UTF8.GetBytes("岗位雷达 · 非官方提醒"))+"?=\r\nDate: "+DateTime.UtcNow.ToString("r")+"\r\nMessage-ID: <"+Guid.NewGuid().ToString("N")+"@radar.local>\r\nMIME-Version: 1.0\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n"+Convert.ToBase64String(Encoding.UTF8.GetBytes(body),Base64FormattingOptions.InsertLineBreaks);
   submitted=true;writer.Write(message+"\r\n.\r\n");writer.Flush();int final=read();if(final!=250)return new DeliveryResult{Status=final>=500?"failed":"retry",Code="SMTP_DATA_REJECTED"};return new DeliveryResult{Status="sent",Code="SMTP_ACCEPTED"};
  }
 }catch(SourceException e){return new DeliveryResult{Status=submitted?"unknown":e.Code=="SMTP_REJECTED"?"failed":"retry",Code=submitted?"SMTP_RESULT_UNKNOWN":e.Code};}catch{return new DeliveryResult{Status=submitted?"unknown":"retry",Code=submitted?"SMTP_RESULT_UNKNOWN":"SMTP_CONNECTION_OR_TLS"};}}
}
}


