using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Radar {
public sealed class Store : IDisposable {
 public readonly Sqlite Db; public readonly string FilePath; public const string Version="0.6.3";
 public Store(string file){FilePath=Path.GetFullPath(file);Db=new Sqlite(FilePath);try{Migrate();Alerts.EnsureWatchCountRules(this);}catch{Db.Dispose();throw;}}
 void Migrate(){long version=Convert.ToInt64(Db.Scalar("PRAGMA user_version"));if(version>1)throw new InvalidOperationException("数据库由更新版本创建，请使用新版本程序");if(version==1)return;
  if(new FileInfo(FilePath).Length>4096)Backup(FilePath+".before-v1.bak");
  Db.Transaction(()=>{foreach(var sql in new[]{
   "CREATE TABLE campaigns(id TEXT PRIMARY KEY, name TEXT NOT NULL, start INTEGER NOT NULL, end INTEGER NOT NULL, mode TEXT NOT NULL)",
   "CREATE TABLE collection_runs(id INTEGER PRIMARY KEY, campaign_id TEXT NOT NULL REFERENCES campaigns(id), sampled_at INTEGER NOT NULL, finished_at INTEGER NOT NULL, expected INTEGER NOT NULL, valid INTEGER NOT NULL, pages INTEGER NOT NULL, expected_pages INTEGER NOT NULL, status TEXT NOT NULL CHECK(status IN ('complete','partial','failed')), error TEXT, adapter TEXT NOT NULL, schema_version INTEGER NOT NULL DEFAULT 1, coverage_hash TEXT)",
   "CREATE INDEX run_time ON collection_runs(campaign_id,status,sampled_at)",
   "CREATE TABLE positions(campaign_id TEXT NOT NULL REFERENCES campaigns(id), id TEXT NOT NULL, data TEXT NOT NULL, hash TEXT NOT NULL, run_id INTEGER NOT NULL REFERENCES collection_runs(id), PRIMARY KEY(campaign_id,id))",
   "CREATE TABLE position_versions(campaign_id TEXT NOT NULL, position_id TEXT NOT NULL, run_id INTEGER NOT NULL REFERENCES collection_runs(id), ended_run INTEGER REFERENCES collection_runs(id), data TEXT NOT NULL, hash TEXT NOT NULL, PRIMARY KEY(campaign_id,position_id,run_id))",
   "CREATE TABLE run_coverage(campaign_id TEXT NOT NULL, position_id TEXT NOT NULL, run_id INTEGER NOT NULL REFERENCES collection_runs(id), PRIMARY KEY(campaign_id,position_id,run_id))",
   "CREATE INDEX coverage_run ON run_coverage(run_id,position_id)",
   "CREATE TABLE count_events(campaign_id TEXT NOT NULL, position_id TEXT NOT NULL, run_id INTEGER NOT NULL REFERENCES collection_runs(id), value INTEGER, kind TEXT NOT NULL, PRIMARY KEY(campaign_id,position_id,run_id))",
   "CREATE TABLE user_profiles(id TEXT PRIMARY KEY,data TEXT NOT NULL)",
   "CREATE TABLE decision_schemes(id TEXT PRIMARY KEY,campaign_id TEXT NOT NULL REFERENCES campaigns(id),data TEXT NOT NULL)",
   "CREATE TABLE criteria(scheme_id TEXT NOT NULL REFERENCES decision_schemes(id) ON DELETE CASCADE,id TEXT NOT NULL,data TEXT NOT NULL,PRIMARY KEY(scheme_id,id))",
   "CREATE TABLE position_scores(scheme_id TEXT NOT NULL REFERENCES decision_schemes(id) ON DELETE CASCADE,position_id TEXT NOT NULL,criterion_id TEXT NOT NULL,data TEXT NOT NULL,PRIMARY KEY(scheme_id,position_id,criterion_id))",
   "CREATE TABLE score_evidence(id INTEGER PRIMARY KEY,scheme_id TEXT NOT NULL REFERENCES decision_schemes(id),position_id TEXT NOT NULL,criterion_id TEXT NOT NULL,data TEXT NOT NULL,edited_at INTEGER NOT NULL)",
   "CREATE TABLE watchlist(campaign_id TEXT NOT NULL REFERENCES campaigns(id),position_id TEXT NOT NULL,note TEXT NOT NULL DEFAULT '',PRIMARY KEY(campaign_id,position_id))",
   "CREATE TABLE notes(campaign_id TEXT NOT NULL REFERENCES campaigns(id),position_id TEXT NOT NULL,note TEXT NOT NULL,PRIMARY KEY(campaign_id,position_id))",
   "CREATE TABLE alert_rules(id TEXT PRIMARY KEY,campaign_id TEXT NOT NULL REFERENCES campaigns(id),position_id TEXT NOT NULL,data TEXT NOT NULL,enabled INTEGER NOT NULL,was_above INTEGER,revision INTEGER NOT NULL DEFAULT 1)",
   "CREATE TABLE notification_events(id TEXT PRIMARY KEY,rule_id TEXT NOT NULL REFERENCES alert_rules(id),run_id INTEGER NOT NULL REFERENCES collection_runs(id),created_at INTEGER NOT NULL,payload TEXT NOT NULL,UNIQUE(rule_id,run_id))",
   "CREATE TABLE notification_outbox(event_id TEXT PRIMARY KEY REFERENCES notification_events(id),status TEXT NOT NULL,attempts INTEGER NOT NULL DEFAULT 0,next_at INTEGER NOT NULL,last_code TEXT)",
   "CREATE TABLE delivery_attempts(id INTEGER PRIMARY KEY,event_ids TEXT NOT NULL,at INTEGER NOT NULL,result TEXT NOT NULL,code TEXT NOT NULL)",
   "CREATE TABLE settings(key TEXT PRIMARY KEY,value TEXT NOT NULL)",
   "PRAGMA user_version=1"})Db.Exec(sql);});}
 public void SaveCampaign(Campaign c){if(c==null||string.IsNullOrWhiteSpace(c.Id)||c.Id.Length>100||string.IsNullOrWhiteSpace(c.Name)||c.Start>=c.End||!(c.Mode=="demo"||c.Mode=="import"))throw new ArgumentException("活动须有稳定ID、名称、有效时间窗口与demo/import类型");
  var old=Campaigns().FirstOrDefault(x=>x.Id==c.Id);if(old!=null&&(old.Mode!=c.Mode||old.Start!=c.Start||old.End!=c.End))throw new ArgumentException("同一活动ID的模式/窗口不可静默更改；请使用新ID");
  Db.Exec("INSERT OR IGNORE INTO campaigns(id,name,start,end,mode) VALUES(?,?,?,?,?)",c.Id,c.Name,c.Start,c.End,c.Mode);}
 public List<Campaign> Campaigns(){return Db.Query("SELECT * FROM campaigns ORDER BY start DESC").Select(r=>new Campaign{Id=(string)r["id"],Name=(string)r["name"],Start=(long)r["start"],End=(long)r["end"],Mode=(string)r["mode"]}).ToList();}
 public string Get(string key,string fallback){return (string)Db.Scalar("SELECT value FROM settings WHERE key=?",key)??fallback;}
 public void Set(string key,string value){Db.Exec("INSERT OR REPLACE INTO settings(key,value) VALUES(?,?)",key,value);}
 public Profile Profile(string campaign){var text=(string)Db.Scalar("SELECT data FROM user_profiles WHERE id=?",campaign);return text==null?new Profile():Json.Read<Profile>(text);}
 public void SaveProfile(string campaign,Profile p){Db.Exec("INSERT OR REPLACE INTO user_profiles(id,data) VALUES(?,?)",campaign,Json.Write(p));}
 public Scheme Scheme(string campaign,string id=null){var key=id??Get("scheme:"+campaign,"default");var text=(string)Db.Scalar("SELECT data FROM decision_schemes WHERE id=? AND campaign_id=?",campaign+":"+key,campaign);return text==null?Radar.Scheme.Default():Json.Read<Scheme>(text);}
 public List<Scheme> Schemes(string campaign){return Db.Query("SELECT data FROM decision_schemes WHERE campaign_id=?",campaign).Select(r=>Json.Read<Scheme>((string)r["data"])).ToList();}
 public void SaveScheme(string campaign,Scheme s){if(s.Criteria.Count>30||s.Criteria.Any(c=>c.Weight<0||c.Weight>5)||s.Criteria.Select(c=>c.Id).Distinct().Count()!=s.Criteria.Count)throw new ArgumentException("评分维度无效");if(s.RatioBands.Length!=4||s.RatioBands.Where((x,i)=>x<0||i>0&&x<=s.RatioBands[i-1]).Any())throw new ArgumentException("比值规则须有4个严格递增的非负边界");string key=campaign+":"+s.Id;
  Db.Transaction(()=>{Db.Exec("INSERT OR IGNORE INTO decision_schemes(id,campaign_id,data) VALUES(?,?,?)",key,campaign,Json.Write(s));Db.Exec("UPDATE decision_schemes SET data=? WHERE id=?",Json.Write(s),key);
   Db.Exec("DELETE FROM criteria WHERE scheme_id=?",key);foreach(var c in s.Criteria)Db.Exec("INSERT INTO criteria(scheme_id,id,data) VALUES(?,?,?)",key,c.Id,Json.Write(c));
   Db.Exec("DELETE FROM position_scores WHERE scheme_id=?",key);foreach(var entry in s.Scores.Values)Db.Exec("INSERT INTO position_scores(scheme_id,position_id,criterion_id,data) VALUES(?,?,?,?)",key,entry.PositionId,entry.CriterionId,Json.Write(entry));Set("scheme:"+campaign,s.Id);});}
 public void SaveScore(string campaign,Scheme scheme,ScoreEntry e){if(e.Value<1||e.Value>5||string.IsNullOrWhiteSpace(e.Evidence)||e.Evidence.Length>10000)throw new ArgumentException("评分需填写1–5分和依据（最长10000字）");e.EditedAt=Clock.Now;e.Type="用户记录，未经官方验证";scheme.Scores[e.PositionId+"|"+e.CriterionId]=e;SaveScheme(campaign,scheme);Db.Exec("INSERT INTO score_evidence(scheme_id,position_id,criterion_id,data,edited_at) VALUES(?,?,?,?,?)",campaign+":"+scheme.Id,e.PositionId,e.CriterionId,Json.Write(e),e.EditedAt);}
 public HashSet<string> Watch(string c){return new HashSet<string>(Db.Query("SELECT position_id FROM watchlist WHERE campaign_id=?",c).Select(r=>(string)r["position_id"]));}
 public void Watch(string c,string p,bool on){if(on){Db.Exec("INSERT OR IGNORE INTO watchlist(campaign_id,position_id) VALUES(?,?)",c,p);Alerts.EnsureWatchCountRule(this,c,p);}else {foreach(var rule in Alerts.Rules(this,c).Where(r=>r.PositionId==p)){rule.Enabled=false;Alerts.Save(this,c,rule);}Db.Exec("DELETE FROM watchlist WHERE campaign_id=? AND position_id=?",c,p);}}
 public string Note(string c,string p){return (string)Db.Scalar("SELECT note FROM notes WHERE campaign_id=? AND position_id=?",c,p)??"";}
 public void Note(string c,string p,string text){if(text.Length>50000)throw new ArgumentException("备注最多50000字");Db.Exec("INSERT OR REPLACE INTO notes(campaign_id,position_id,note) VALUES(?,?,?)",c,p,text);}
 public List<RunInfo> Runs(string campaign){return Db.Query("SELECT * FROM collection_runs WHERE campaign_id=? ORDER BY sampled_at DESC,id DESC",campaign).Select(r=>new RunInfo{Id=(long)r["id"],Campaign=campaign,Time=(long)r["sampled_at"],Expected=(int)(long)r["expected"],Valid=(int)(long)r["valid"],Pages=(int)(long)r["pages"],ExpectedPages=(int)(long)r["expected_pages"],Status=(string)r["status"],Error=(string)r["error"],Adapter=(string)r["adapter"]}).ToList();}
 public Snapshot Latest(string c){return At(c,Runs(c).FirstOrDefault(r=>r.Status=="complete"));}
 public Snapshot At(string c,RunInfo run){var snap=new Snapshot{Run=run};if(run==null)return snap;
  foreach(var row in Db.Query("SELECT v.data,(SELECT value FROM count_events e WHERE e.campaign_id=v.campaign_id AND e.position_id=v.position_id AND e.run_id<=? ORDER BY e.run_id DESC LIMIT 1) AS value FROM position_versions v JOIN run_coverage rc ON rc.campaign_id=v.campaign_id AND rc.position_id=v.position_id AND rc.run_id=? WHERE v.campaign_id=? AND v.run_id<=? AND (v.ended_run IS NULL OR v.ended_run>?)",run.Id,run.Id,c,run.Id,run.Id)){
   var p=Json.Read<Position>((string)row["data"]);p.Count=row["value"]==null?(int?)null:(int)(long)row["value"];snap.Positions.Add(p);}return snap;}
 public List<Tuple<long,int?>> History(string c,string p){return Db.Query("SELECT r.sampled_at, (SELECT e.value FROM count_events e WHERE e.campaign_id=rc.campaign_id AND e.position_id=rc.position_id AND e.run_id<=r.id ORDER BY e.run_id DESC LIMIT 1) AS value FROM run_coverage rc JOIN collection_runs r ON r.id=rc.run_id WHERE rc.campaign_id=? AND rc.position_id=? AND r.status='complete' ORDER BY r.sampled_at",c,p).Select(r=>Tuple.Create((long)r["sampled_at"],r["value"]==null?(int?)null:(int)(long)r["value"])).ToList();}
 public static int? Delta(List<Tuple<long,int?>> history,long now,int? count,int hours,int toleranceMinutes){if(!count.HasValue)return null;long target=now-hours*Clock.Hour;var old=history.Where(h=>h.Item1<now&&Math.Abs(h.Item1-target)<=toleranceMinutes*60000L&&h.Item2.HasValue).OrderBy(h=>Math.Abs(h.Item1-target)).ThenByDescending(h=>h.Item1).FirstOrDefault();return old==null?null:(int?)(count.Value-old.Item2.Value);}
 public Dictionary<string,List<Tuple<long,int?>>> Histories(string c){var result=new Dictionary<string,List<Tuple<long,int?>>>();foreach(var r in Db.Query("SELECT rc.position_id,r.sampled_at,(SELECT value FROM count_events e WHERE e.campaign_id=rc.campaign_id AND e.position_id=rc.position_id AND e.run_id<=r.id ORDER BY e.run_id DESC LIMIT 1) AS value FROM run_coverage rc JOIN collection_runs r ON rc.run_id=r.id WHERE rc.campaign_id=? AND r.status='complete' ORDER BY r.sampled_at",c)){string id=(string)r["position_id"];if(!result.ContainsKey(id))result[id]=new List<Tuple<long,int?>>();result[id].Add(Tuple.Create((long)r["sampled_at"],r["value"]==null?(int?)null:(int)(long)r["value"]));}return result;}
 public void Backup(string target){if(Path.GetFullPath(target)==FilePath)throw new ArgumentException("备份不能覆盖当前数据库");Db.Exec("VACUUM INTO ?",Path.GetFullPath(target));}
 public string Integrity(){return Convert.ToString(Db.Scalar("PRAGMA integrity_check"));}
 public void Dispose(){Db.Dispose();}
}
}

