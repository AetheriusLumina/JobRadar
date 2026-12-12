using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using Radar;
class BrandBuild {
 static void Main(string[] args){string dir=args[0];Directory.CreateDirectory(dir);var images=new List<byte[]>();var sizes=new[]{16,24,32,48,64,128,256};foreach(int size in sizes)using(var b=new Bitmap(size,size))using(var g=Graphics.FromImage(b))using(var memory=new MemoryStream()){g.Clear(Color.Transparent);Brand.Draw(g,new RectangleF(0,0,size,size));b.Save(memory,ImageFormat.Png);images.Add(memory.ToArray());if(size==256)b.Save(Path.Combine(dir,"岗位雷达-logo.png"),ImageFormat.Png);}using(var output=new BinaryWriter(File.Create(Path.Combine(dir,"radar.ico")))){output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;for(int i=0;i<sizes.Length;i++){output.Write((byte)(sizes[i]==256?0:sizes[i]));output.Write((byte)(sizes[i]==256?0:sizes[i]));output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)32);output.Write(images[i].Length);output.Write(offset);offset+=images[i].Length;}foreach(var image in images)output.Write(image);}}
}
