using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
namespace Radar {
// Original geometric logo: a radar sweep, rising signal and warm target point.
public static class Brand {
 public static void Draw(Graphics g,RectangleF rect){var saved=g.Save();g.TranslateTransform(rect.X,rect.Y);g.ScaleTransform(rect.Width/256,rect.Height/256);g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var shape=new GraphicsPath()){shape.AddArc(8,8,72,72,180,90);shape.AddArc(176,8,72,72,270,90);shape.AddArc(176,176,72,72,0,90);shape.AddArc(8,176,72,72,90,90);shape.CloseFigure();using(var b=new LinearGradientBrush(new Rectangle(0,0,256,256),Color.FromArgb(50,99,99),Color.FromArgb(78,135,128),45f))g.FillPath(b,shape);}
  using(var p=new Pen(Color.FromArgb(116,213,228,214),5)){g.DrawArc(p,41,41,174,174,-45,302);g.DrawArc(p,73,73,110,110,-45,290);}
  using(var p=new Pen(Color.FromArgb(246,241,222),10)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;g.DrawLines(p,new[]{new PointF(61,158),new PointF(101,129),new PointF(133,141),new PointF(184,83)});}
  using(var b=new SolidBrush(Color.FromArgb(231,184,108)))g.FillEllipse(b,170,69,29,29);g.Restore(saved);
 }
 public static Icon Load(){using(var stream=typeof(Brand).Assembly.GetManifestResourceStream("radar.ico")){return stream==null?(Icon)SystemIcons.Application.Clone():new Icon(stream);}}
}
}
