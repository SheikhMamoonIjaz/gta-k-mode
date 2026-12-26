using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Coast {
 // Original pixel artwork. One pixel in this buffer is an integer sprite unit.
 internal class SpriteSurface {
  public readonly int W,H;
  public int[] pixels;
  readonly int[] spans=new int[128];
  public readonly WriteableBitmap bitmap;
  public SpriteSurface(int w,int h){
   W=w;H=h;pixels=new int[W*H];bitmap=new WriteableBitmap(W,H,96,96,PixelFormats.Bgra32,null);
  }
  public void Update(){bitmap.WritePixels(new Int32Rect(0,0,W,H),pixels,W*4,0);}
  public void Dot(int x,int y,int c){if(x>=0&&x<W&&y>=0&&y<H)pixels[y*W+x]=c|unchecked((int)0xff000000);}
  public void Fill(int x,int y,int w,int h,int c){
   int x2=Math.Min(x+w,W),y2=Math.Min(y+h,H);x=Math.Max(0,x);c|=unchecked((int)0xff000000);
   for(int j=Math.Max(0,y);j<y2;j++)for(int i=x;i<x2;i++)pixels[j*W+i]=c;
  }
  public static int Blend(int a,int b,double t){
   t=Math.Min(1,Math.Max(0,t));double f=1-t;
   return ((int)((a>>16&255)*f+(b>>16&255)*t)<<16)|((int)((a>>8&255)*f+(b>>8&255)*t)<<8)|(int)((a&255)*f+(b&255)*t);
  }
  public void Stroke(int x,int y,int x2,int y2,int c){
   int steps=Math.Max(1,Math.Max(Math.Abs(x2-x),Math.Abs(y2-y)));
   for(int k=0;k<=steps;k++)Dot(x+(x2-x)*k/steps,y+(y2-y)*k/steps,c);
  }
  public void Oval(int x,int y,int rx,int ry,int c){
   for(int j=-ry;j<=ry;j++){
    int r=(int)Math.Round(rx*Math.Sqrt(1.0-j*j/(double)(ry*ry)));
    Fill(x-r,y+j,1+2*r,1,c);
   }
  }
  public void Shape(int c,params int[] xy){
   int n=xy.Length,lo=H,hi=0;
   for(int j=1;j<n;j+=2){lo=Math.Min(lo,xy[j]);hi=Math.Max(hi,xy[j]);}
   for(int y=lo;y<hi;y++){
    int count=0;
    for(int i=0;i<n;i+=2){
     int k=i==0?n-2:i-2,a=xy[i+1],b=xy[k+1];
     if((a<=y&&b>y)||(b<=y&&a>y))spans[count++]=xy[i]+(xy[k]-xy[i])*(y-a)/(b-a);
    }
    Array.Sort(spans,0,count);
    for(int i=0;i+1<count;i+=2)Fill(spans[i],y,spans[i+1]-spans[i]+1,1,c);
   }
  }
  public void Star(int x,int y,int size,int c){
   Stroke(x-size,y,x+size,y,c);Stroke(x,y-size,x,y+size,c);Dot(x,y,0xffffff);
  }
  public void Stamp(SpriteSurface sprite,int x,int y){
   for(int row=0;row<sprite.H;row++){
    int ty=y+row;if(ty<0||ty>=H)continue;
    for(int col=Math.Max(0,-x);col<sprite.W&&x+col<W;col++){
     int px=sprite.pixels[row*sprite.W+col];if(px!=0)pixels[ty*W+x+col]=px;
    }
   }
  }
 }
 internal sealed class ShoreDrive:SpriteSurface {
  readonly bool moon;
  readonly Random random=new Random(613);
  readonly int[] scenery;
  readonly SpriteSurface coupe=new SpriteSurface(151,56);
  public ShoreDrive(bool night):base(399,108){
   moon=night;
   PaintSky();City();Promenade();DrawCar();Wordmark();
   scenery=(int[])pixels.Clone();Frame(0);
  }
  int Hue(int night,int day){return moon?night:day;}
  void PaintSky(){
   const int center=262;
   for(int y=0;y<67;y++){
    int tint=y<31?Blend(Hue(0x100c39,0x3c1169),Hue(0x6437be,0xe24489),y/31.0):Blend(Hue(0x6437be,0xe24489),Hue(0xff85be,0xffb95e),(y-31)/35.0);
    for(int x=0;x<W;x++){
     double radius=Math.Sqrt((x-center)*(x-center)+(y-36)*(y-36));
     double halo=Math.Max(0,1-radius/86);halo*=halo;
     Dot(x,y,Blend(tint,Hue(0x39dfed,0xffec70),halo*1.25));
    }
   }
   for(int i=0;i<147;i++){int x=random.Next(W),y=random.Next(34);
    Dot(x,y,i%5==0?0xfdfbdf:Hue(0x9364ec,0xfda8cd));}
   for(int i=0;i<22;i++){
    int x=random.Next(108,W),y=random.Next(5,52),w=random.Next(12,54);
    int p=Blend(Hue(0x251b6c,0x8c246d),Hue(0xca5acc,0xff7876),y/52.0);
    for(int j=0;j<5;j++)Fill(x+random.Next(w/2),y-j,random.Next(3,w),1,p);
    Fill(x-4,y+1,w/2,1,Blend(p,0xffcae2,.39));
   }
   for(int y=-26;y<=26;y++){
    if(!moon&&(y==6||y==11||y==12||y==16||y==17||y==20||y==21||y==22||y==24))continue;
    int rx=(int)Math.Sqrt(26*26-y*y);
    int c=Blend(Hue(0xebffff,0xfffcc2),Hue(0x70c8ff,0xff7436),(y+20)/42.0);
    Fill(center-rx,35+y,rx*2+1,1,c);
   }
   if(moon){
    for(int k=0;k<22;k++){
     int y=random.Next(-19,20),x=random.Next(-20,16);
     if(x*x+y*y>338)continue;
     Fill(center+x,35+y,random.Next(1,4),random.Next(1,3),y<0?0xafedfe:0x92cdfb);
    }
   }
   for(int k=0;k<9;k++){
    int y=40+random.Next(13),x=k%2==0?286-random.Next(15):210+random.Next(12);
    Fill(x,y,random.Next(16,40),1,Hue(0xa373dc,0xffab64));
   }
   // A handful of distant birds.
   for(int j=0;j<3;j++){
    int x=218+j*7,y=16+(j%2)*4-j;
    Stroke(x-3,y-1,x,y+1,0x281440);Stroke(x+1,y,x+3,y-2,0x281440);
   }
  }
  void Tower(int x,int y,int w,int c,bool lights){
   int side=Math.Max(1,w/3),trim=Hue(0x693ca6,0xaa406f);
   Fill(x,y,w,65-y,c);Fill(x+w-side,y,side,65-y,Blend(c,trim,.55));
   Fill(x+w/3,y-2,w/3,2,c);
   if(!lights)return;
   int light=Hue(0x50f2ef,0xffda83);
   if(w>11){
    Fill(x+1,y+1,w-3,1,light);Fill(x+w-3,y+1,1,64-y,Hue(0x755ac2,0xff7e72));
    Fill(x+w/2,y-7,1,6,c);Dot(x+w/2,y-7,0xfe467a);
   }
   for(int k=y+4;k<63;k+=3)for(int a=x+1;a<x+w-side;a+=3){
    int p=random.Next(10);
    Fill(a,k,Math.Min(2,x+w-side-a),1,p<5?Blend(c,trim,.48):p<7?0xcb6ac7:p==9?light:Hue(0x8a9cf5,0xf94d81));
   }
  }
  void City(){
   for(int x=15;x<399;){
    int w=random.Next(4,10),h=random.Next(4,18);
    if(Math.Abs(x-262)<26)h/=2;
    Tower(x,65-h,w,Hue(0x794399,0xcd4776),false);x+=w+random.Next(3);
   }
   for(int x=8;x<399;){
    int w=random.Next(6,18),h=random.Next(11,33);
    if(Math.Abs(x-257)<36)h=Math.Min(h,random.Next(3,8));
    Tower(x,65-h,w,Hue(0x301e64,0x5e2768),true);x+=w+random.Next(3);
   }
   Tower(192,22,14,0x25194a,true);Tower(203,36,11,0x1c1749,true);
   Tower(306,20,16,0x21194a,true);Tower(322,29,10,0x3d2160,true);
   Tower(344,37,20,0x171545,true);

   // Causeway and light trail.
   for(int i=0;i<2;i++){
    int x=224+i*56;
    Fill(x,44,2,20,0x282056);Fill(x+1,44,1,20,0xc869ac);Dot(x,43,0xffdb93);
    for(int k=0;k<=4;k++){Stroke(x+1,46,x-4-k*4,57,0x633478);Stroke(x+1,46,x+5+k*4,57,0x633478);}
   }
   Fill(203,57,102,3,0x252050);Fill(201,57,107,1,0xff98ae);
   for(int x=202;x<311;x+=7)Fill(x,56,2,1,0xffeb8f);
   // Broken vertical reflections.
   Fill(0,64,W,18,Hue(0x2c1d69,0x832572));
   for(int y=64;y<82;y++){
    for(int j=0;j<90;j++){
     int x=random.Next(W),refx=Math.Min(398,x+random.Next(3));
     int c=pixels[(63-(y-64)*2)*W+refx];
     Fill(x,y,random.Next(2,9),1,Blend(c,Hue(0x3e2377,0x892b70),random.Next(1,8)/10.0));
    }
    for(int j=0;j<3;j++)Fill(252+random.Next(21),y,random.Next(3,14),1,Hue(0x63d8ec,0xffb066));
   }
  }
  void Palm(int bx,int by,int height,int bend,int radius,int color){
   int cx=bx+bend,cy=by-height;
   for(int i=0;i<height;i++){
    double t=i/(double)height;
    int x=bx+(int)(bend*t*t),w=(int)(radius*(.12-.07*t));
    Fill(x-w,by-i,2*w+1,1,color);
    if(i%4==1)Stroke(x-w,by-i,x+w,by-i-1,0x35214e);
    if(i%3!=2)Dot(x+(bend<0?-w:w),by-i,0x68306b);
   }
   for(int sign=-1;sign<=1;sign+=2){
    for(int j=0;j<5;j++){
     double angle=(-1.26+j*.57)+random.NextDouble()*.23;
     double r=radius*(.79+.28*random.NextDouble());
     for(int k=0;k<r;k++){
      double t=k/r;
      int x=cx+sign*(int)(k*Math.Cos(angle));
      int y=cy+(int)(k*Math.Sin(angle)-r*.23*Math.Sin(Math.PI*t));
      Fill(x,y,2,2,color);
      int len=(int)(r*.26*(1-t)*random.Next(3,12)/10);
      if(k%5!=0)Stroke(x,y+1,x+sign*(int)(len*Math.Sin(angle+.2)),y+1+len,color);
     }
    }
   }
   Oval(cx,cy+2,3,3,color);
  }
  void Promenade(){
   Fill(0,84,W,24,0x130d32);Fill(0,87,W,2,0x653070);Fill(0,85,W,1,0xb762a0);
   for(int j=0;j<97;j++)Fill(random.Next(W),random.Next(91,108),random.Next(2,24),1,j%5==0?0x59224c:0x2d1a46);
   for(int x=-4;x<W;x+=22)Fill(x,75,2,10,0x160e2d);
   for(int k=0;k<3;k++){Fill(0,74+k*4,W,1,0x110d26);Fill(0,73+k*4,W,1,0x7d4fa2);}
   Palm(133,84,51,-6,21,0x191339);Palm(170,84,61,11,26,0x130e2b);
   Palm(348,84,35,-6,16,0x23163e);Palm(389,85,69,-13,34,0x110c29);
   Fill(339,34,28,10,0x13123a);Fill(340,35,26,8,0xff499c);Fill(341,36,24,6,0x4c2264);
   int[] sign={5,5,7,5,5, 7,5,5,5,7, 7,2,2,2,2, 7,4,6,4,7, 4,4,4,4,7};
   for(int l=0;l<5;l++)for(int y=0;y<5;y++)for(int x=0;x<3;x++)
    if((sign[l*5+y]&(4>>x))!=0)Dot(343+l*4+x,37+y,0xffecd3);
   for(int j=0;j<50;j++){
    int x=random.Next(2)==0?random.Next(142,184):random.Next(381,410);
    Stroke(x,85,x+random.Next(-7,8),random.Next(75,85),0x100d26);
   }
   // Retain dark space for the chrome title without obscuring the skyline.
   for(int y=0;y<H;y++)for(int x=0;x<185;x++){
    double weight=.91*Math.Min(1,(182-x)/72.0);
    if(x>(150-y/3)&&((x+y)%4)==0)weight-=.06;
    Dot(x,y,Blend(pixels[y*W+x],0x0f0c2a,weight));
   }
  }

  void Wheel(int x,int y,int rx,int ry){
   var s=coupe;s.Oval(x,y,rx+1,ry+1,0x0b081c);
   s.Oval(x,y,rx,ry,0x26162d);s.Oval(x+1,y,rx-1,ry,0x0c0c20);
   s.Oval(x+1,y,rx-2,ry-2,0xcc92ba);s.Oval(x+1,y,rx-3,ry-3,0x3f2b54);
   s.Oval(x+1,y,rx-4,ry-4,0x130c2c);
   for(int k=0;k<6;k++){
    double a=k*Math.PI/3+.24;
    s.Stroke(x+1,y,x+1+(int)((rx-3)*Math.Cos(a)),y+(int)((ry-3)*Math.Sin(a)),k>2?0xffdac0:0x806c99);
   }
   s.Oval(x+1,y,1,2,0xef947c);s.Dot(x+1,y,0xffeddc);
  }
  void DrawCar(){
   var p=coupe;
   const int dark=0x100927,red=0xe62556,amber=0xff8e65,shadow=0x63103e,glass=0x28143f;
   p.Oval(72,48,70,4,0x0b081e);
   p.Fill(4,50,127,1,0x501439);p.Fill(41,51,64,1,0xc82664);
   // Far wheel and black outline.
   p.Oval(23,41,10,9,dark);
   p.Shape(dark,3,26,7,23,25,20,47,8,58,5,88,5,101,8,121,18,142,22,146,28,145,38,141,41,85,48,11,46,4,41);
   // Painted cabin and the violet band reflected on the glass.
   p.Shape(amber,22,24,49,9,58,6,88,6,101,9,122,20,120,24);
   p.Shape(glass,29,21,51,10,64,8,88,8,111,17,118,20);
   p.Shape(0x653366,45,14,66,8,87,8,77,12);
   p.Shape(0xef699f,30,21,62,9,68,9,43,20);
   p.Shape(0x8e4281,45,21,75,10,78,10,52,21);
   p.Shape(0x301238,37,18,70,16,74,21,28,21);
   for(int k=0;k<4;k++)p.Stroke(34+k*4,20-k*2,71+k*2,19-k*2,0x120f30);
   p.Shape(0xff5571,64,22,84,7,93,7,121,19,120,23);
   p.Shape(0xffdf99,78,14,85,8,93,8,108,13,119,19,114,20);
   p.Shape(0x151232,75,21,86,9,94,9,107,14,117,20);
   p.Shape(0x663669,86,11,91,10,97,11,86,20,80,20);
   p.Stroke(91,10,82,20,0xdb77a2);p.Stroke(98,11,102,20,dark);
   p.Shape(0xffc387,106,14,119,20,127,21,117,22);
   p.Fill(111,17,7,3,dark);p.Fill(112,17,5,1,0xf14c69);
   // Haunch, side vent and under-door sill.
   p.Shape(red,6,27,23,21,64,20,83,19,121,19,142,23,145,29,142,37,77,46,12,42);
   p.Shape(0xffbf78,14,24,27,20,81,20,111,19,121,20,140,23,75,24);
   p.Shape(0xff506c,15,25,56,22,101,21,136,23,72,27);
   p.Shape(0xff916b,62,33,80,23,135,23,143,26,105,27);
   p.Shape(0xb41248,70,37,84,30,125,27,135,28,145,29,144,35,128,39,83,43);
   p.Shape(0x6e123c,84,38,122,31,127,34,118,40,84,45);
   p.Shape(0x19102c,84,34,100,30,94,38,86,39);
   p.Stroke(84,34,97,31,amber);p.Stroke(94,39,101,29,0xf7495c);
   p.Stroke(101,28,117,26,0xffc28a);
   p.Stroke(117,23,114,37,shadow);p.Stroke(113,37,101,39,shadow);
   p.Stroke(85,43,119,38,red);p.Stroke(85,44,119,39,amber);
   p.Fill(102,26,6,1,shadow);p.Fill(103,25,4,1,0xffda9f);
   p.Fill(138,24,5,2,0xffedb3);p.Fill(143,25,2,2,0xffffff);
   p.Fill(137,32,7,2,dark);p.Stroke(137,35,144,34,0xff6c58);
   // Full-width tail bar, split rear panel, twin exhausts, lip spoiler.
   p.Shape(shadow,5,26,61,25,63,31,59,43,11,43,5,39);
   p.Shape(0x261029,5,28,59,27,56,34,7,35);
   p.Fill(7,28,47,2,0xff2858);p.Fill(8,28,44,1,0xff9876);
   for(int x=0;x<3;x++){
    p.Fill(8+x*4,30,3,3,red);p.Fill(9+x*4,30,2,2,0xffccc4);
    p.Fill(40+x*5,30,4,3,red);p.Fill(41+x*5,30,3,2,0xffccc4);
   }
   p.Fill(23,29,13,5,0x100c2c);p.Fill(29,30,2,2,0xffac86);
   p.Shape(0xf33559,6,35,57,34,60,37,53,40,8,39);
   p.Fill(9,35,44,1,0xff805d);p.Fill(24,36,12,5,0x351336);p.Fill(25,37,10,3,0xffbd91);p.Fill(27,38,6,1,shadow);
   p.Shape(0x200c27,6,39,22,39,24,41,36,41,38,39,56,39,54,45,13,45);
   for(int j=0;j<2;j++)for(int k=0;k<2;k++){
    p.Oval(14+k*5+j*28,42,2,1,0xcc7890);p.Fill(13+k*5+j*28,42,3,1,dark);
   }
   p.Stroke(9,45,53,46,0xa51d50);
   p.Fill(11,18,2,6,shadow);p.Fill(55,18,2,6,shadow);
   p.Shape(0x3a0c34,2,18,9,17,62,16,57,19,6,21);
   p.Stroke(4,18,61,16,0xff946d);p.Stroke(5,24,62,23,0xffdf9c);
   p.Stroke(53,24,64,24,0xfff1c1);
   p.Oval(70,39,13,13,dark);p.Oval(128,33,10,11,dark);
   Wheel(70,40,10,12);Wheel(128,34,8,10);
   p.Stroke(58,31,63,26,0xffbd7c);p.Stroke(64,26,73,25,0xffbd7c);
   p.Stroke(73,25,79,28,0xffbd7c);p.Stroke(79,28,83,36,0xff7059);
   p.Stroke(118,28,123,23,0xffdf91);p.Fill(123,23,9,1,0xffdf91);
  }
  void Wordmark(){
   // Custom twelve-row slanted racing alphabet, rendered with stacked enamel highlights.
   int[][] forms={
    new[]{0xfe,0x1ff,0x1c7,0x1c0,0x1c0,0x1df,0x1df,0x1c7,0x1c7,0x1ff,0xfe},
    new[]{0x1ff,0x1ff,0x38,0x38,0x38,0x38,0x38,0x38,0x38,0x38,0x38},
    new[]{0x7c,0xfe,0x1c7,0x1c7,0x1c7,0x1ff,0x1ff,0x1c7,0x1c7,0x1c7,0x1c7},
    new[]{0x7e,0xff,0x1c0,0x1c0,0x1fe,0x1ff,0x1c7,0x1c7,0x1c7,0x1ff,0xfe}};
   for(int layer=0;layer<4;layer++)for(int l=0;l<4;l++){
    for(int row=0;row<11;row++)for(int col=0;col<9;col++){
     if((forms[l][row]&(256>>col))==0)continue;
     for(int i=0;i<3;i++){
      int yy=row*3+i;
      int x=17+30*l+(l==3?8:0)+col*3+(32-yy)/5,y=26+yy;
      int c=l==3?Blend(0xffed8d,0xff335f,yy/31.0):yy<14?Blend(0x83ecff,0xffffff,yy/10.0):yy<17?0xfffaff:Blend(0xb498ff,0xf9ddfe,(yy-17)/14.0);
      if(layer==0)Fill(x-3,y-3,9,13,0x090622);
      else if(layer==1)Fill(x,y+5,3,1,l==3?0xb82e56:0x763291);
      else if(layer==2)Fill(x,y+2,3,1,l==3?0x85153e:0x44237d);
      else Fill(x,y,3,1,c);
     }
    }
   }
   // Pixel speed dashes and an offset finish stripe.
   for(int j=0;j<4;j++)for(int x=0;x<9;x++)
    if((j+x)%2==0)Fill(24+x*3-j,11+j*2,3,2,Hue(0x62fce2,0xffd77d));
   for(int j=0;j<3;j++){
    Fill(54-j,12+j*2,38-j*9,1,Hue(0x5db9e9,0xfa6890));
    Fill(16-j,69+j*2,130-j*19,1,j==0?0xff5b9a:0x8d4089);
   }

  }
  public void Frame(int t){
   Array.Copy(scenery,pixels,pixels.Length);
   for(int j=0;j<11;j++){
    int x=139+(37*j)%251,y=4+(23*j)%33;
    int k=(t+j*11)%31;if(k<9)Star(x,y,Math.Min(k,8-k)/2,0xffefc4);
   }
   for(int j=0;j<22;j++){
    int x=177+(j*53+t/2)%197,y=65+j*5%9;
    if((t+j)%7<3)Fill(x,y,1+j%5,1,x>235&&x<285?0xffe1ae:0x9976ed);
   }
   for(int j=0;j<28;j++){
    int x=(j*89+1800-t*(2+j%5)%480)%480-50;
    Fill(x,91+j*7%17,4+j%4*7,1,j%3==0?0xba3269:0x51235e);
   }
   int sx=199+(int)Math.Round(Math.Sin(t*.067)*3),sy=49+(t%25==5?1:0);
   for(int j=0;j<4;j++)Fill(sx-16-j*4,sy+30+j,27+j*2,1,0xc42256);
   Stamp(coupe,sx,sy);
   if(t%48<8)Star(sx+60,sy+22,Math.Min(t%48,7-t%48),0xffdeb2);
   if(t%53<9)Star(51,26,Math.Min(t%53,8-t%53),0xffffff);
   Update();
  }
 }
 public partial class Hub {
  ShoreDrive drive;
  long nextFrame;
  int frame;
  Canvas startCover,startTitle;
  Border progressBar;
  long coverTime;
  DispatcherTimer arcade;
  void PickSky(){
   if(drive==null||nightColor!=opt.Night){
    nightColor=opt.Night;drive=new ShoreDrive(opt.Night);
   }
  }
  bool nightColor;
  Image SpriteImage(SpriteSurface s,int x,int y,int w,int h,Canvas host){
   var i=new Image{Source=s.bitmap,Stretch=Stretch.Fill,SnapsToDevicePixels=true,IsHitTestVisible=false};
   RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.NearestNeighbor);return At(i,x,y,w,h,host);
  }
  void Hero(int x,int y,int w,int h){
   PickSky();
   var artHost=At(new Canvas{ClipToBounds=true,IsHitTestVisible=false},x,y,w,h);
   SpriteImage(drive,0,0,w,h,artHost);
   int a=20,b=h-54;
   string tone=opt.Night?"#5AF0E6":"#FFCA73";
   Box(a,b,278,33,"#100D25",0,null,artHost);
   Box(a,b,4,33,tone,0,null,artHost);
   string profile=opt.Launcher==1?"IN RUNNER":opt.Screen==1?"1440P":"1080P";
   string generation=opt.Launcher==0&&opt.Current.Neural?(opt.Current.NeuralPair?"NR + 2X":"DLSS 5"):opt.Current.Factor(opt.Launcher)>0?"FG "+opt.Current.Factor(opt.Launcher)+"X":"FG OFF";
   Pixel(opt.Launcher==1?"SIZE IN RUNNER":(opt.Launcher==0&&opt.Current.Quality?"QUALITY ":"NATIVE ")+profile+"  "+generation,a+15,b+10,2,"#FFF8FD",artHost);
  }
  void DismissCover(){
   if(startCover==null)return;
   ui.Children.Remove(startCover);startCover=null;startTitle=null;progressBar=null;
   PreviewKeyDown-=SkipCover;
  }
  bool SkipSplashKey(KeyEventArgs e){if(startCover==null)return false;SkipCover(this,e);return true;}
  void SkipCover(object sender,KeyEventArgs e){
   if(startCover==null)return;
   e.Handled=true;DismissCover();
  }
  void ShowIntro(){
   if(!opt.Splash||startCover!=null)return;
   PickSky();
   int w=logicalWidth,mid=w/2;
   startCover=At(new Canvas{Background=B("#100D27"),ClipToBounds=true,Cursor=Cursors.Hand},0,0,w,752);
   var c=startCover;
   Panel.SetZIndex(c,9000);
   var rnd=new Random(86);
   for(int i=0;i<75;i++){
    int x=rnd.Next(w),y=rnd.Next(362);
    if(Math.Abs(x-mid)>225||y<97)Box(x,y,2,2,i%3==0?"#8551A8":"#3C315C",0,null,c);
   }
   startTitle=At(new Canvas(),mid-220,59,440,256,c);
   Img("K.png",156,0,128,128,startTitle);
   Pixel("GTA K MODE",53,164,6,"#5B235D",startTitle);
   Pixel("GTA K MODE",53,158,6,"#FFF5F3",startTitle);
   string tone=opt.Night?mint:gold;
   for(int i=0;i<7;i++){
    Box(47+14*i,228,9,6,tone,0,null,startTitle);
    Box(305+14*i,228,9,6,tone,0,null,startTitle);
   }
   Pixel("QUICK PLAY",162,224,2,tone,startTitle);
   int pictureWidth=Math.Min(w,1340),height=(int)(pictureWidth*108.0/399);
   int top=486-height/2;
   SpriteImage(drive,(w-pictureWidth)/2,top,pictureWidth,height,c);
   Box(0,top-4,w,4,"#C14D9A",0,null,c);
   Box(0,top+height,w,3,tone,0,null,c);
   Box(0,top+height+3,w,4,"#352666",0,null,c);
   progressBar=Box(0,top-4,1,4,"#FCF9CE",0,null,c);
   var skip=Label("Press any key or click to skip",mid-165,700,15,"#DBCAE8",true,330,c);
   skip.TextAlignment=TextAlignment.Center;
   startCover.PreviewMouseDown+=(s,e)=>{e.Handled=true;DismissCover();};
   PreviewKeyDown+=SkipCover;
   coverTime=arcadeClock.ElapsedMilliseconds;
  }
  readonly Stopwatch arcadeClock=Stopwatch.StartNew();
  void StartArcade(){
   if(demo||arcade!=null)return;
   arcade=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(34)};
   arcade.Tick+=PlayArcade;arcade.Start();
   Closed+=(s,e)=>{arcade.Stop();arcade.Tick-=PlayArcade;drive=null;};
   Deactivated+=(s,e)=>{ClearNavigation();arcade.Interval=TimeSpan.FromMilliseconds(540);};
   Activated+=(s,e)=>{ClearNavigation();arcade.Interval=TimeSpan.FromMilliseconds(34);};
  }
  void ResetArcade(){
   DismissCover();ResetPadPage();
  }
  void PlayArcade(object sender,EventArgs e){
   long now=arcadeClock.ElapsedMilliseconds;
   if(!IsActive||WindowState==WindowState.Minimized||dialog){
    ClearNavigation();return;
   }
   if(startCover!=null){
    double t=(now-coverTime)/(opt.Motion?1440.0:750.0);
    if(t>=1)DismissCover();
    else if(opt.Motion){
     Canvas.SetTop(startTitle,59+2*Math.Floor(29*Math.Pow(1-Math.Min(1,t*3.6),3)));
     progressBar.Width=Math.Max(1,Math.Floor(logicalWidth*t/6)*6);
     startCover.Opacity=Math.Min(1,(1-t)*8);
    }
   }
   if(opt.Motion&&(page==0||startCover!=null)&&drive!=null&&now>=nextFrame){
    nextFrame=now+81;drive.Frame(frame++%26000);
   }
   PollArcadePad(now);
  }
 }
}
