using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace Radar {
public static class Visual {
 public static readonly Color Canvas=Color.FromArgb(235,237,228),Surface=Color.FromArgb(245,243,234),SurfaceLow=Color.FromArgb(239,240,231);
 public static readonly Color Ink=Color.FromArgb(42,53,65),Muted=Color.FromArgb(96,105,112),Teal=Color.FromArgb(65,125,127),Clay=Color.FromArgb(184,112,90),Gold=Color.FromArgb(176,140,72),Lilac=Color.FromArgb(136,119,149),Sage=Color.FromArgb(129,154,132),Border=Color.FromArgb(227,229,228);
 public static readonly Color[] Series={Teal,Clay,Gold,Lilac,Sage,Color.FromArgb(122,148,174)};
 public static readonly Color[] Pastel={Color.FromArgb(225,239,235),Color.FromArgb(248,229,217),Color.FromArgb(246,237,209),Color.FromArgb(235,229,242),Color.FromArgb(232,237,220),Color.FromArgb(228,237,247)};
 public static GraphicsPath Round(RectangleF r,float radius){var p=new GraphicsPath();float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));if(d<=0)return p;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 public static void Fill(Graphics g,RectangleF r,Color c,float radius=10){if(r.Width<=0||r.Height<=0)return;using(var p=Round(r,radius))using(var b=new SolidBrush(c))g.FillPath(b,p);}
 public static void Card(Graphics g,RectangleF r){for(int i=3;i>=1;i--){var shadow=new RectangleF(r.X-i,r.Y+i,r.Width+2*i,r.Height+2*i);Fill(g,shadow,Color.FromArgb(5,48,62,61),15+i);}using(var p=Round(r,14))using(var brush=new LinearGradientBrush(r,Surface,SurfaceLow,LinearGradientMode.ForwardDiagonal)){g.FillPath(brush,p);using(var pen=new Pen(Border,1))g.DrawPath(pen,p);}using(var p=Round(new RectangleF(r.X+1,r.Y+1,r.Width-2,r.Height-2),13))using(var pen=new Pen(Surface,1))g.DrawPath(pen,p);}
 public static int Columns(int n){return n<=1?1:n<=4?2:n<=9?3:4;}
 public static List<RectangleF> Tile(RectangleF area,int count,float gap,int? columns=null){var list=new List<RectangleF>();if(count<=0)return list;int cols=columns??Columns(count),rows=(count+cols-1)/cols;float w=(area.Width-gap*(cols-1))/cols,h=(area.Height-gap*(rows-1))/rows;for(int i=0;i<count;i++)list.Add(new RectangleF(area.X+(i%cols)*(w+gap),area.Y+(i/cols)*(h+gap),w,h));return list;}
}
// Both screen and chart text use these same two font families, including hover details.
public sealed class TypeKit:IDisposable {
 readonly Dictionary<string,Font> cache=new Dictionary<string,Font>();public float Zoom=1;public float Smallest=1000;
 public Font Font(float size,bool latin,bool bold=false){bold=true;float s=(float)Math.Round(size*Zoom*4)/4;string key=(latin?"t":"s")+s+bold;Font f;if(!cache.TryGetValue(key,out f)){f=new Font(latin?"Times New Roman":"SimSun",s,FontStyle.Bold,GraphicsUnit.Pixel);cache[key]=f;}return f;}
 public static bool Latin(char c){return c<=0x024f;}
 public static List<Tuple<string,bool>> Runs(string text){var list=new List<Tuple<string,bool>>();if(string.IsNullOrEmpty(text))return list;int from=0;bool latin=Latin(text[0]);for(int i=1;i<=text.Length;i++)if(i==text.Length||Latin(text[i])!=latin){list.Add(Tuple.Create(text.Substring(from,i-from),latin));if(i<text.Length){from=i;latin=Latin(text[i]);}}return list;}
 public float Width(Graphics g,string text,float size,bool bold=false){float w=0;using(var sf=(StringFormat)StringFormat.GenericTypographic.Clone()){sf.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;foreach(var run in Runs(text))w+=g.MeasureString(run.Item1,Font(size,run.Item2,bold),10000,sf).Width;}return w;}
 public void Text(Graphics g,string text,RectangleF r,float size=16,Color? color=null,bool bold=false,StringAlignment align=StringAlignment.Near){if(r.Width<=0||r.Height<=0||string.IsNullOrEmpty(text))return;Smallest=Math.Min(Smallest,size*Zoom);string value=text.Replace("\r","").Replace("\n"," ");float width=Width(g,value,size,bold);if(width>r.Width){while(value.Length>0&&Width(g,value+"…",size,bold)>r.Width)value=value.Substring(0,value.Length-1);value+="…";width=Width(g,value,size,bold);}var state=g.Save();g.SetClip(r,CombineMode.Intersect);float x=align==StringAlignment.Far?r.Right-width:align==StringAlignment.Center?r.X+(r.Width-width)/2:r.X;float line=size*Zoom*1.35f;float y=r.Y+(r.Height-line)/2;using(var brush=new SolidBrush(color??Visual.Ink))using(var sf=(StringFormat)StringFormat.GenericTypographic.Clone()){sf.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;var sino=Font(size,false,bold);float baseline=sino.Size*sino.FontFamily.GetCellAscent(sino.Style)/sino.FontFamily.GetEmHeight(sino.Style);foreach(var run in Runs(value)){var font=Font(size,run.Item2,bold);float ascent=font.Size*font.FontFamily.GetCellAscent(font.Style)/font.FontFamily.GetEmHeight(font.Style);g.DrawString(run.Item1,font,brush,new PointF(x,y+baseline-ascent),sf);x+=g.MeasureString(run.Item1,font,10000,sf).Width;}}g.Restore(state);}
 public float ParagraphHeight(Graphics g,string text,float width,float size=16){float lines=0;foreach(string p in (text??"").Split('\n')){string line="";lines++;foreach(char ch in p){if(line.Length>0&&Width(g,line+ch,size)>width){lines++;line="";}line+=ch;}}return lines*size*Zoom*1.7f;}
 public float Paragraph(Graphics g,string text,RectangleF r,float size=16,Color? color=null){float y=r.Y,line=size*Zoom*1.7f;foreach(string paragraph in (text??"").Split('\n')){string buffer="";foreach(char c in paragraph){if(Width(g,buffer+c,size)>r.Width&&buffer.Length>0){Text(g,buffer,new RectangleF(r.X,y,r.Width,line),size,color);buffer="";y+=line;}buffer+=c;}Text(g,buffer,new RectangleF(r.X,y,r.Width,line),size,color);y+=line;}return y-r.Y;}
 public void Dispose(){foreach(var f in cache.Values)f.Dispose();cache.Clear();}
}
}
