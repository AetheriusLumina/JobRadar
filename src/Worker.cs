using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
namespace Radar {
public static class Worker {
 [STAThread] public static int Main(string[] args){string folder=Paths.Data;int i=Array.IndexOf(args,"--data");if(i>=0&&i+1<args.Length)folder=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(folder);
  try{using(var db=new Store(Path.Combine(folder,"radar.sqlite"))){string id=db.Get("active-campaign","");var c=db.Campaigns().FirstOrDefault(x=>x.Id==id);db.Set("worker-last",Clock.Iso(Clock.Now));if(c==null){db.Set("worker-state","未选择活动");return 0;}if(Clock.Now<c.Start||Clock.Now>=c.End){db.Set("worker-state","活动未开始或已截止，后台停止");if(Clock.Now>=c.End&&db.Get("task-enabled","false")=="true")try{Scheduler.Disable(db);}catch{db.Set("task-status","活动结束；任务移除失败，请手动修复");}return 0;}
   if(args.Contains("--scheduled")&&db.Get("task-enabled","false")!="true")return 0;
   var last=db.Runs(id).FirstOrDefault(r=>r.Status=="complete");if(last!=null&&Clock.Now-last.Time<3*Clock.Hour){DeliverNotifications(db,folder);db.Set("worker-state","尚未到下个采样周期，已防止重复补跑；待发提醒已检查");return 0;}
   if(c.Mode=="demo"){int round=db.Runs(id).Count(r=>r.Status=="complete");Collector.Collect(db,c,new DemoAdapter(5194,round),Clock.Now);db.Set("worker-state","合成样本已完整采样；未请求官网");}
   else if(db.Get("source-kind:"+id,"")=="xlsx-static"){DeliverNotifications(db,folder);db.Set("worker-state","Excel是静态快照，不重复采样；待发提醒已检查");return 0;}
   else if(db.Get("source-kind:"+id,"")=="visitor"){var run=Collector.Collect(db,c,new VisitorSource(),Clock.Now);db.Set("worker-state",run.Status=="complete"?"公开访客岗位已完整采样":Diagnostics.Explain(run.Error));}
   else{string import=db.Get("import-file:"+id,"");if(!File.Exists(import)){db.Set("worker-state","等待用户提供新的获准导入文件；没有官网采集权限");return 0;}var e=Json.Read<Envelope>(File.ReadAllText(import));if(e.Schema!=1||e.Campaign.Id!=id)throw new SourceException("SCHEMA_INVALID");if(last!=null&&e.SampledAt<=last.Time){db.Set("worker-state","导入文件没有新完整采样，历史保留真实缺口");return 0;}Collector.Collect(db,c,new ImportAdapter(e),e.SampledAt,e.ConfirmTotalChange,e.ChangeReason);db.Set("worker-state","用户导入文件已检查");}
   if(db.Get("local-notify","true")=="true"&&!Alerts.Quiet(Clock.Now,int.Parse(db.Get("quiet-start","23")),int.Parse(db.Get("quiet-end","7")))){
    var unseen=db.Db.Query("SELECT e.id FROM notification_events e JOIN alert_rules r ON r.id=e.rule_id WHERE r.campaign_id=? AND r.enabled=1 AND e.created_at>? ORDER BY e.created_at",c.Id,long.Parse(db.Get("local-notify-at","0")));
    if(unseen.Count>0){db.Set("local-notify-at",Clock.Now.ToString());using(var icon=new NotifyIcon{Icon=SystemIcons.Information,Visible=true,Text="岗位雷达 · 非官方"}){icon.ShowBalloonTip(4000,"岗位雷达 · 非官方",unseen.Count+"项关注岗位变化，请打开应用查看证据和时间。",ToolTipIcon.Info);for(int n=0;n<16;n++){Application.DoEvents();Thread.Sleep(250);}icon.Visible=false;}}
   }
   DeliverNotifications(db,folder);
  }return 0;}catch(SourceException e){Diagnostics.Log(folder,"worker",e.Code,0);return 2;}catch{Diagnostics.Log(folder,"worker","WORKER_FAILED",0);return 1;}
 }
 static void DeliverNotifications(Store db,string folder){string topic=db.Get("push-topic","");if(db.Get("push-enabled","false")=="true"&&PhonePush.Valid(topic)){Alerts.DeliverPhone(db,body=>PhonePush.Send(topic,body),Clock.Now);return;}MailConfig cfg;try{cfg=Credentials.Load(folder);}catch(Exception){db.Set("mail-enabled","false");db.Set("worker-state","邮箱凭据无法由当前Windows用户解密，已安全关闭邮件");Diagnostics.Log(folder,"mail","DPAPI_LOAD_FAILED",0);return;}if(cfg!=null&&cfg.Verified)Alerts.Deliver(db,body=>Smtp.Send(cfg,body),Clock.Now);}
}
}
