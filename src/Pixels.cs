using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
public class Pixels {
 static Bitmap b; static Graphics g; static Random r=new Random(65);
 static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
 static Color mix(Color a,Color z,double t){t=Math.Max(0,Math.Min(1,t));return Color.FromArgb((int)(a.R+(z.R-a.R)*t),(int)(a.G+(z.G-a.G)*t),(int)(a.B+(z.B-a.B)*t));}
 static void box(int x,int y,int w,int h,Color c){using(var p=new SolidBrush(c))g.FillRectangle(p,x,y,w,h);}
 static void rect(int x,int y,int w,int h,string s){box(x,y,w,h,C(s));}
 static void line(int x,int y,int x2,int y2,string s){using(var p=new Pen(C(s)))g.DrawLine(p,x,y,x2,y2);}
 static void start(int w,int h){b=new Bitmap(w,h);g=Graphics.FromImage(b);g.SmoothingMode=SmoothingMode.None;}
 static void end(string file){g.Dispose();b.Save(file,ImageFormat.Png);b.Dispose();}
 static void palm(int x,int y,int h,double lean,int size){
  string c="0B1129";
  for(int j=0;j<h;j++){int dx=(int)(lean*(j/(double)h)*(j/(double)h));rect(x+dx,y-j,2+(j<h/2?1:0),1,c);}
  x+=(int)lean;y-=h;
  for(int l=-1;l<=1;l+=2)for(int a=0;a<4;a++){
   int w=(int)(size*(a==0?.38:a==1?.83:a==2?1:.62)*(1+r.NextDouble()*.15));
   for(int i=0;i<=w;i++){
    double f=i/(double)w;
    int yy=y+(int)(size*((a-.9)*.24*f-(.4+.05*a)*Math.Sin(f*2.9)))+(a==0?(int)(-f*size*.4):0);
    rect(x+l*i,yy,2,1+(int)((1-f)*2),c);
    if(i>1&&i%3!=0)line(x+l*i,yy+1,x+l*(i+1),yy+r.Next(2,5),c);
   }
  }
 }
 static void road(bool night) {
  start(266,72);r=new Random(245);
  var zenith=C(night?"0D113F":"37206A"); var middle=C(night?"42227B":"D84091"); var horizon=C(night?"A54EA0":"FF965F");
  for(int y=0;y<72;y++){
   Color sky=y<25?mix(zenith,middle,y/25.0):mix(middle,horizon,(y-25)/13.0);
   box(0,y,266,1,sky);
   for(int x=85;x<266;x++){
    double d=Math.Sqrt(Math.Pow(x-184,2)+Math.Pow(y-27,2));
    if(d<55)b.SetPixel(x,y,mix(sky,C(night?"9549CB":"FF8465"),.63*(1-d/55)));
   }
  }
  for(int i=0;i<104;i++){
   int x=r.Next(45,266),y=r.Next(0,23);rect(x,y,1,1,i%4==0?"FFF2C2":"AD87DC");
   if(i%27==0){rect(x-1,y,3,1,"FED29F");rect(x,y-1,1,3,"FFE9B3");}
  }
  for(int i=0;i<26;i++){
   int x=r.Next(90,263),y=r.Next(6,31),w=r.Next(5,26);
   rect(x,y,w,1,night?"513188":"DB4C92"); rect(x+w/3,y-1,w/2,1,night?"45327F":"B33E91");
  }
  for(int i=-20;i<=20;i++){int w=(int)Math.Sqrt(400-i*i); if(!night&&(i==2||i==6||i==9||i==10||i==13||i==14))continue;
   box(184-w,27+i,2*w+1,1,mix(C(night?"B0FEFF":"FFF9A4"),C(night?"C3A1F1":"FF8452"),(i+14)/28.0));
  }
  if(night)for(int i=0;i<13;i++)rect(174+r.Next(17),13+r.Next(17),r.Next(2,6),1,"BDCCF5");
  for(int l=0;l<3;l++)for(int x=47;x<266;){
   int w=r.Next(3,8)+l,h=r.Next(5,12);if(x<157||x>206)h+=r.Next(1,13);else h=r.Next(2,6);
   if(l==2)h=(int)(h*.55);int a=42-h;
   string c=l==0?"873576":l==1?"412068":"161B40";
   rect(x,a,w,h,c);rect(x+1,a-1,w-2,2,c);
   if(l==1&&h>10){rect(x,a,1,h,"B63782");rect(x+1,a-1,w-2,1,"ED749B");if(r.Next(2)==1){rect(x+2,a-5,1,5,c);rect(x+2,a-5,1,1,"FA8C81");}}
   for(int j=a+2;j<41;j+=2)for(int k=x+1;k<x+w-1;k+=2)if(r.Next(3)==2)rect(k,j,1,1,r.Next(3)==1?"71D6F5":l==1?"FFAC80":"D564B1");
   x+=w+r.Next(2);
  }
  for(int i=42;i<51;i++){box(0,i,266,1,mix(C("E75389"),C("38277D"),(i-42)/6.0));for(int j=0;j<64;j++){int x=r.Next(45,266);rect(x,i,r.Next(1,6),1,x>166&&x<207?"FFAC65":r.Next(4)==1?"C05CA8":"593598");}}
  rect(0,51,266,21,"1B173B");rect(0,51,266,1,"0E0D29");
  rect(0,53,266,1,"734679");rect(0,54,266,1,"3A285B");
  for(int i=0;i<102;i++)rect(r.Next(99,266),r.Next(56,72),r.Next(2,16),1,r.Next(5)==3?"493070":"2F2352");
  rect(98,47,168,1,"1B1535");rect(98,48,168,1,"CC6696");
  for(int i=80;i<270;i+=13)rect(i,48,1,4,"191436");
  for(int i=0;i<4;i++){rect(77+i*61,66,28,1,"F9AD78");rect(81+i*61,65,28,1,"9F5881");}
  palm(123,51,34,6,14);palm(143,51,23,-4,10);palm(244,52,43,-9,20);palm(256,51,29,5,14);palm(218,51,20,2,8);
  for(int x=0;x<158;x++)for(int y=0;y<72;y++){
   double a=Math.Max(.02,Math.Min(1,(x-38)/114.0));a=a*a*(3-2*a);
   b.SetPixel(x,y,mix(mix(C("16152F"),C("1F1641"),y/72.0),b.GetPixel(x,y),a));
  }
  car();
  end(night?"Moon.png":"Sun.png");
 }
 static void car(){
  string deep="090D22",shadow="241644",hi="FFD2BA",pink="FF487B",panel="CF215C",glow="9CF5EF";
  rect(137,62,91,2,deep);rect(145,64,70,1,"AA245C");rect(150,65,56,1,"512457");
  for(int q=0;q<3;q++)rect(120-q*4,55+q,32+q*5,1,q==0?"7A4582":"BF668A");
  rect(136,53,92,9,deep);rect(139,51,86,4,deep);rect(147,49,79,4,deep);
  for(int y=0;y<12;y++){
   int x=177-(int)(y*1.8),w=22+(int)(y*2.95);
   rect(x,38+y,w+2,1,deep);
   rect(x+2,39+y,w,1,pink);
   if(y>=2&&y<=9){
    rect(x+4,39+y,w-6,1,"241B49");
    rect(x+5,39+y,9+(int)(y*.6),1,y<6?"744596":"4D387F");
    rect(x+6,39+y,6,1,y<6?"FF998D":"B8508D");
    rect(186,39+y,2,1,"151331");rect(196+y/3,39+y,1,1,"4BA9D0");
   }
  }
  rect(175,39,25,1,hi);rect(222,45,9,2,deep);rect(221,44,10,1,pink);rect(224,47,2,3,deep);
  rect(143,51,83,7,panel);rect(138,53,88,3,pink);rect(150,49,76,3,pink);
  line(140,52,171,48,hi);rect(172,48,52,1,hi);rect(136,55,38,1,deep);
  rect(140,54,21,3,"FFDEB0");rect(139,54,18,2,"FFFAE5");rect(161,54,5,2,"FFB332");
  rect(215,50,11,3,deep);rect(217,51,8,1,"FF994A");rect(207,48,12,1,pink);
  rect(167,47,6,2,deep);rect(168,47,4,1,glow);
  rect(186,53,16,1,"F6819E");rect(187,56,15,2,"911852");rect(196,51,4,1,deep);rect(184,59,20,1,"FE5374");
  rect(137,58,33,1,"7E1947");rect(140,60,20,1,"384679");rect(138,57,9,1,hi);
  rect(140,59,2,1,glow);rect(218,58,8,1,pink);
  foreach(var x in new[]{177,210}){
   rect(x-6,55,13,6,deep);rect(x-5,53,11,10,deep);rect(x-3,52,7,12,deep);
   rect(x-4,55,9,6,"37335C");rect(x-3,54,7,9,"53426A");rect(x-2,54,5,1,"FDB589");
   rect(x-3,55,1,4,hi);rect(x-2,61,5,1,"8770BA");rect(x-2,56,5,5,deep);rect(x-1,57,3,2,glow);
  }
 }
 static void artIcon(){
  start(32,32);string k="10122D",m="49F6D6",p="FF548C";
  rect(6,1,20,30,k);rect(3,3,26,26,k);rect(1,6,30,20,k);
  rect(6,2,20,1,m);rect(3,4,3,1,m);rect(2,6,1,13,m);rect(28,12,2,13,p);rect(26,25,2,2,p);rect(6,28,20,1,p);
  rect(3,11,6,2,p);rect(2,15,6,2,"FF975C");rect(1,19,6,2,"FEDA70");
  for(int i=0;i<19;i++){
   int x=10-i/6,t=8+Math.Abs(i-9);
   string q=i<5?"FFEE96":i<10?"FFBB51":"FF745B";
   rect(x,7+i,5,1,"C43277");rect(x,6+i,5,1,q);
   if(i>=8&&i<=10)rect(x+4,6+i,5,1,q);
   rect(t+4,7+i,6,1,"B93075");rect(t+4,6+i,6,1,q);
  }
  rect(19,6,8,1,"FFF7CA");rect(10,6,5,1,"FFF7CA");
  g.Dispose();b.Save("K.png",ImageFormat.Png);
  int[] dims={16,32,48,64,128,256};var sprites=new List<byte[]>();
  foreach(int n in dims){using(var a=new Bitmap(n,n))using(var ms=new MemoryStream()){for(int x=0;x<n;x++)for(int y=0;y<n;y++)a.SetPixel(x,y,b.GetPixel(x*32/n,y*32/n));a.Save(ms,ImageFormat.Png);sprites.Add(ms.ToArray());}}
  using(var w=new BinaryWriter(File.Create("K.ico"))){w.Write((short)0);w.Write((short)1);w.Write((short)dims.Length);int offset=6+16*dims.Length;
   for(int i=0;i<dims.Length;i++){w.Write((byte)dims[i]);w.Write((byte)dims[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(sprites[i].Length);w.Write(offset);offset+=sprites[i].Length;}
   foreach(var a in sprites)w.Write(a);}
  b.Dispose();
 }
 public static void Main(){road(false);road(true);artIcon();}
}
