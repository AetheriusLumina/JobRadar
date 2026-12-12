using System;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
namespace Radar {
public static class Program {
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [STAThread]public static void Main(string[] args){var startup=System.Diagnostics.Stopwatch.StartNew();SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);string data=Paths.Data;int i=Array.IndexOf(args,"--data");if(i>=0&&i+1<args.Length)data=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(data);int shot=Array.IndexOf(args,"--screenshot");bool qa=shot>=0&&shot+1<args.Length,background=Array.IndexOf(args,"--background")>=0,residentTest=Array.IndexOf(args,"--resident-test")>=0;Mutex single=null;try{if(!qa){string instanceKey=Decision.Hash(data).Substring(0,24);bool created;single=new Mutex(true,"Local\\JobRadarOpenApp-"+instanceKey,out created);if(!created){if(!background)try{using(var signal=EventWaitHandle.OpenExisting("Local\\JobRadarOpenShow-"+instanceKey))signal.Set();}catch{}return;}}using(var store=new Store(Path.Combine(data,"radar.sqlite"))){var form=new MainForm(store);form.Shown+=(s,e)=>form.StartupMs=startup.ElapsedMilliseconds;if(qa){form.Shown+=(s,e)=>{var timer=new System.Windows.Forms.Timer{Interval=700};timer.Tick+=(ss,ee)=>{timer.Stop();try{form.SmokeAndCapture(args[shot+1]);}catch(Exception ex){File.WriteAllText(args[shot+1]+".error.txt",ex.ToString());}form.Close();};timer.Start();};}else form.ConfigureResident(background,!residentTest);Application.Run(form);}}catch(Exception ex){MessageBox.Show("岗位雷达无法启动。请保留个人数据并查看交付手册。\n\n"+ex.Message,"启动诊断",MessageBoxButtons.OK,MessageBoxIcon.Error);}finally{if(single!=null){try{single.ReleaseMutex();}catch{}single.Dispose();}}}
}
}
