using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Radar {
public partial class MainForm {
 NotifyIcon tray;System.Windows.Forms.Timer residentTimer;EventWaitHandle showSignal;bool residentActive,allowResidentExit;long residentLastLaunch,nextResidentCheck;
 public void ConfigureResident(bool startHidden,bool registerStartup=true){
  residentActive=true;db.Set("resident-enabled","true");db.Set("task-enabled","false");db.Set("task-status","主程序常驻，每3小时自动更新；不依赖Windows计划任务");
  if(registerStartup)try{using(var key=Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))key.SetValue("JobRadarOpen","\""+Application.ExecutablePath+"\" --background",RegistryValueKind.String);db.Set("resident-startup","已随当前用户登录自动启动");}catch(Exception ex){db.Set("resident-startup","本次常驻有效；登录自启动写入失败："+ex.Message);}else db.Set("resident-startup","测试模式未修改登录启动项");
  var menu=new ContextMenuStrip();menu.Items.Add("打开岗位雷达",null,(s,e)=>ShowResident());menu.Items.Add("立即检查更新",null,(s,e)=>LaunchResidentWorker(true));menu.Items.Add(new ToolStripSeparator());menu.Items.Add("退出岗位雷达",null,(s,e)=>ExitResident());
  tray=new NotifyIcon{Icon=Brand.Load(),Visible=true,Text="岗位雷达 · 自动更新运行中",ContextMenuStrip=menu};tray.DoubleClick+=(s,e)=>ShowResident();
  FormClosing+=(s,e)=>{db.Set("resident-last-close",e.CloseReason.ToString());if(!residentActive||allowResidentExit||e.CloseReason==CloseReason.WindowsShutDown)return;if(busy){e.Cancel=true;tray.ShowBalloonTip(2500,"岗位雷达","正在保存数据，完成后会继续常驻。",ToolTipIcon.Info);return;}e.Cancel=true;Hide();db.Set("resident-window","后台常驻");if(db.Get("resident-close-tip","false")!="true"){db.Set("resident-close-tip","true");tray.ShowBalloonTip(3500,"岗位雷达仍在运行","窗口已关闭，软件会在托盘中每3小时自动更新。右击托盘图标可彻底退出。",ToolTipIcon.Info);}};
  showSignal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\JobRadarOpenShow-"+Decision.Hash(Path.GetDirectoryName(db.FilePath)).Substring(0,24));residentTimer=new System.Windows.Forms.Timer{Interval=500};residentTimer.Tick+=(s,e)=>{if(showSignal.WaitOne(0))ShowResident();if(Clock.Now>=nextResidentCheck){nextResidentCheck=Clock.Now+60000;ResidentTick();}};residentTimer.Start();
  if(startHidden)Shown+=(s,e)=>{Hide();db.Set("resident-window","登录后后台常驻");};Shown+=(s,e)=>ResidentTick();
 }
 void ShowResident(){Show();WindowState=FormWindowState.Normal;Activate();BringToFront();db.Set("resident-window","界面已打开");LoadData(false);Repaint();}
 void ExitResident(){if(busy){tray.ShowBalloonTip(2500,"岗位雷达","正在保存数据，请稍后再退出。",ToolTipIcon.Info);return;}allowResidentExit=true;residentTimer.Stop();tray.Visible=false;Close();}
 void ResidentTick(){if(!residentActive||busy||campaign==null||StaticSource()||campaign.Mode=="demo"||Clock.Now<campaign.Start||Clock.Now>=campaign.End)return;var last=runs.FirstOrDefault(r=>r.Status=="complete");if(last!=null&&Clock.Now-last.Time<3*Clock.Hour)return;if(Clock.Now-residentLastLaunch<10*60000L)return;LaunchResidentWorker(false);}
 void LaunchResidentWorker(bool force){if(campaign==null||StaticSource()){if(force)Toast("Excel是静态快照，文件变化后请重新导入");return;}residentLastLaunch=Clock.Now;db.Set("resident-last-launch",Clock.Iso(residentLastLaunch));try{string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Radar.Collector.exe");Process.Start(new ProcessStartInfo(exe,"--resident --data \""+Path.GetDirectoryName(db.FilePath)+"\""){UseShellExecute=false,CreateNoWindow=true});if(force)Toast("已启动一次后台更新检查");}catch(Exception ex){db.Set("worker-state","后台更新启动失败："+ex.Message);if(force)Toast("后台更新启动失败："+ex.Message);}}
 protected override void Dispose(bool disposing){if(disposing){if(residentTimer!=null)residentTimer.Dispose();if(showSignal!=null)showSignal.Dispose();if(tray!=null){tray.Visible=false;tray.Dispose();}}base.Dispose(disposing);}
}
}
