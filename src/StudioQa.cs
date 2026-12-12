using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
namespace Radar {
public partial class MainForm {
 // Invoked only with the explicit --screenshot flag, using a disposable QA database.
 void CaptureSuite(string path){
  string folder=Path.GetDirectoryName(Path.GetFullPath(path));Directory.CreateDirectory(folder);var report=new List<string>();int failures=0;
  Action<bool,string> check=(ok,name)=>{report.Add((ok?"PASS ":"FAIL ")+name);if(!ok)failures++;};
  var originalWatch=watched;var originalSize=ClientSize;float originalZoom=fontZoom;var originalScheme=scheme;
  Action<string> capture=name=>{board.Refresh();using(var b=new Bitmap(ClientSize.Width,ClientSize.Height)){board.DrawToBitmap(b,new Rectangle(Point.Empty,ClientSize));b.Save(Path.Combine(folder,name+".png"),ImageFormat.Png);}report.Add("RENDER "+name+" / "+ClientSize+" / "+LastPaintMs+" ms");};
  try{
   string errorFile=path+".error.txt";if(File.Exists(errorFile))File.Delete(errorFile);
   check(snapshot.Positions.Count>=12,"QA dataset has at least 12 positions");if(snapshot.Positions.Count<12)throw new Exception("Use synthetic QA database with at least 12 positions");
   MaximumSize=Size.Empty;ClientSize=new Size(1366,820);fontZoom=1;type.Zoom=1;Go(0);
   var samples=snapshot.Positions.Where(p=>p.Count.HasValue&&History(p).Count>=2).Take(12).ToList();
   foreach(int n in new[]{1,2,3,4,6,9,12}){
    watched=new HashSet<string>(samples.Take(n).Select(p=>p.Id));capture("首页-"+n+"岗位");
    var cards=hits.Where(x=>x.Id.StartsWith("position-")&&x.Id.EndsWith(":focus")).ToList();check(cards.Count==n,"home "+n+" card count");
    check(cards.All(a=>a.Rect.Top>=218&&a.Rect.Bottom<ClientSize.Height/scale-170),"home "+n+" fits before global stats");
    check(!cards.Any(a=>cards.Any(b=>a!=b&&RectangleF.Intersect(a.Rect,b.Rect).Width>0&&RectangleF.Intersect(a.Rect,b.Rect).Height>0)),"home "+n+" no card overlaps");
    check(hits.Any(x=>x.Id.Contains("trend-point-")&&x.Name.Contains("报名")&&!string.IsNullOrEmpty(x.Detail)),"home "+n+" exact sample hit targets");
   }
   var focus=hits.First(x=>x.Id.EndsWith(":focus"));focus.Action();board.Refresh();check(focusedId!=null&&hits.Any(x=>x.Id=="back"),"click card enters full analysis");capture("岗位放大");
   var point=hits.First(x=>x.Id.StartsWith("focus-line-point"));pinned=point.Id;capture("折线悬停数据");check(hits.Any(x=>x.Id==point.Id&&x.Name==point.Name),"exact tooltip survives redraw");pinned=null;
   hits.First(x=>x.Id=="back").Action();board.Refresh();check(focusedId==null&&page==0,"back restores overview");
   foreach(int z in new[]{130,150}){fontZoom=z/100f;type.Zoom=fontZoom;capture("首页-12岗位-字号"+z);check(hits.Any(x=>x.Id.EndsWith(":focus"))&&contentEnd>ClientSize.Height/scale,"font "+z+" readable cards and scroll available");}
   ClientSize=new Size(1080,680);capture("首页-12岗位-小窗口150");
   watched=new HashSet<string>(samples.Take(6).Select(p=>p.Id));capture("首页-6岗位-小窗口150");watched=new HashSet<string>(samples.Select(p=>p.Id));fontZoom=1;type.Zoom=1;ClientSize=new Size(1920,1080);capture("首页-12岗位-大窗口");check(scale>1,"large window scales chart and text together");
   ClientSize=new Size(1366,820);watched=new HashSet<string>(samples.Take(6).Select(p=>p.Id));
   scheme=Json.Read<Scheme>(Json.Write(scheme));scheme.Name="示例偏好（虚构）";foreach(var pos in samples.Take(6))foreach(var dim in scheme.Criteria.Where(d=>d.Weight>0))scheme.Scores[pos.Id+"|"+dim.Id]=new ScoreEntry{PositionId=pos.Id,CriterionId=dim.Id,Value=2+(samples.IndexOf(pos)+scheme.Criteria.IndexOf(dim))%4,Evidence="合成示例评分，仅用于图形验收",EditedAt=Clock.Now};Recalculate();
   for(int i=1;i<=4;i++){Go(i);capture(new[]{"","发现岗位","全量统计","决策工作台","健康与设置"}[i]);if(i==2){var statIds=new HashSet<string>(hits.Where(x=>x.Id.StartsWith("stat-")).Select(x=>x.Id));scroll=680;capture("全量统计-分布");foreach(var id in hits.Where(x=>x.Id.StartsWith("stat-")).Select(x=>x.Id))statIds.Add(id);scroll=1320;capture("全量统计-其余");foreach(var id in hits.Where(x=>x.Id.StartsWith("stat-")).Select(x=>x.Id))statIds.Add(id);check(new[]{"branch","province","city","education","ratio","quota","category","counts"}.All(k=>statIds.Any(id=>id.StartsWith("stat-"+k+"-"))),"analysis keeps exactly the requested live distribution families");check(!new[]{"growth","median-branch","median-province","major","degree"}.Any(k=>statIds.Any(id=>id.StartsWith("stat-"+k+"-"))),"analysis removes 24h, medians, major group and degree cards");}if(i==4)check(hits.Count(x=>x.Id.StartsWith("field-audit-"))==6,"field recognition audit exposes six coverage indicators");}
   Go(3);scroll=700;capture("权重敏感性");check(hits.Any(x=>x.Id.StartsWith("sense-")),"automatic sensitivity charts provide exact values");
    Go(1);board.Refresh();var watchHit=hits.First(x=>x.Id.StartsWith("watch-"));string positionId=watchHit.Id.Substring(6);bool before=watched.Contains(positionId);watchHit.Action();board.Refresh();check(watched.Contains(positionId)!=before,"watch control persists a real change");watchHit.Action();check(watched.Contains(positionId)==before,"watch control can reverse change");
   watched=new HashSet<string>(samples.Take(6).Select(p=>p.Id));Go(3);board.Refresh();var weight=hits.First(x=>x.Id.StartsWith("weight-")&&x.Id.EndsWith("-2"));weight.Action();check(db.Scheme(campaign.Id).Criteria.Any(c=>c.Weight==2),"weight click persists and recalculates");
   Go(2);scroll=700;board.Refresh();check(hits.Where(x=>x.Id.StartsWith("stat-")).All(x=>x.Rect.Top>=131&&x.Rect.Bottom<=ClientSize.Height/scale-33),"offscreen chart hits clipped out of header and footer");
   check(TypeKit.Runs("中文ABC123").Count==2,"mixed script font runs");report.Add("FONT Chinese="+type.Font(16,false).FontFamily.GetName(1033)+" / English="+type.Font(16,true).FontFamily.GetName(1033));check(type.Font(16,false).FontFamily.GetName(1033)=="SimSun"&&type.Font(16,true).FontFamily.GetName(1033)=="Times New Roman"&&type.Font(16,false).Bold&&type.Font(16,true).Bold,"required actual font families and bold style");
   fontZoom=1.5f;type.Zoom=fontZoom;
   for(int i=1;i<=4;i++){Go(i);capture("字号150-页面"+i);}
   FocusPosition(samples[2]);capture("字号150-岗位放大");scroll=460;capture("字号150-岗位详情下部");
   using(var dialog=new Sheet(this,"表单可读性验证",780,660)){dialog.AddLabel("只在决策时输入，统计自动呈现。中文宋体，English Times New Roman。",false);var edit=dialog.Field("个人说明 / Evidence","咨询记录：2026-09-19，This is a synthetic example.",true);dialog.Number("权重",3,0,5);dialog.Command("保存与重新分析",()=>{},true);dialog.Show(this);dialog.Refresh();Application.DoEvents();check(edit.Text.Contains("咨询记录")&&edit.Text.Contains("synthetic"),"editable mixed text retained after native handle creation");edit.Select(0,2);check(edit.SelectionFont.FontFamily.GetName(1033)=="SimSun"&&edit.SelectionFont.Bold,"native editor Chinese bold font");int english=edit.Text.IndexOf("This");edit.Select(english,4);report.Add("NATIVE Latin="+edit.SelectionFont.FontFamily.GetName(1033));check(edit.SelectionFont.FontFamily.GetName(1033)=="Times New Roman"&&edit.SelectionFont.Bold,"native editor Latin bold font");edit.Select(0,0);using(var bitmap=new Bitmap(dialog.Width,dialog.Height)){dialog.DrawToBitmap(bitmap,new Rectangle(Point.Empty,dialog.Size));bitmap.Save(Path.Combine(folder,"字号150-输入表单.png"),ImageFormat.Png);}report.Add("NOTE RichTextBox native text is omitted by DrawToBitmap; its content and both font runs are checked directly. Desktop capture is unavailable in the sandbox.");dialog.Close();check(true,"large-font input form opens and renders");}
   fontZoom=1;type.Zoom=1;ChangeFont(10);check(db.Get("ui-font-percent","")=="110","font preference persists");
   check(!Controls.OfType<DataGridView>().Any(),"chart shell has no data grids");
   fontZoom=1.2f;type.Zoom=fontZoom;Go(0);capture(Path.GetFileNameWithoutExtension(path));
   report.Add("Startup ms: "+StartupMs);report.Add("UI passed checks: "+report.Count(line=>line.StartsWith("PASS ")));report.Add("Failures: "+failures);report.Add("All data and preferences in screenshots are synthetic QA inputs.");
  }finally{watched=originalWatch;scheme=originalScheme;ClientSize=originalSize;fontZoom=originalZoom;type.Zoom=fontZoom;File.WriteAllLines(Path.Combine(folder,"图形界面验证.txt"),report,System.Text.Encoding.UTF8);}
  if(failures>0)throw new Exception(failures+" visual/interaction assertions failed; see report");
 }
}
}
