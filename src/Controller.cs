using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Coast {
 // XINPUT_STATE consists of a 4-byte packet counter followed by the 12-byte
 // XINPUT_GAMEPAD. No vibration, input injection, driver or global hook.
 internal struct PadReading {
  public int slot,buttons,lt,rt,lx,ly,rx,ry;
  public uint packet;
  public bool online {get{return slot>0;}}
  public static PadReading Read(int index,byte[] bytes){
   return new PadReading {slot=index+1,packet=BitConverter.ToUInt32(bytes,0),
    buttons=BitConverter.ToUInt16(bytes,4),lt=bytes[6],rt=bytes[7],
    lx=BitConverter.ToInt16(bytes,8),ly=BitConverter.ToInt16(bytes,10),
    rx=BitConverter.ToInt16(bytes,12),ry=BitConverter.ToInt16(bytes,14)};
  }
  public static int Percent(int v){return (int)Math.Round(v*100.0/(v<0?32768:32767));}
  public bool Down(int mask){return (buttons&mask)!=0;}
  public string Pressed(){
   string s="";
   string[] keys={"Up","Down","Left","Right","Menu","View","L3","R3","LB","RB","","","A","B","X","Y","LT","RT"};
   for(int i=0;i<keys.Length;i++){
    if(keys[i].Length==0||!(i==16?lt>30:i==17?rt>30:Down(1<<i)))continue;
    s+=(s==""?"":" + ")+keys[i];
   }
   return s;
  }
 }

 // All surfaces are drawn on a 156 x 98 pixel grid. Only the moving parts
 // need to be painted again when the controller reports a new packet.
 internal sealed class PocketPad:SpriteSurface {
  const int black=0x0D0D23,deep=0x30284D,blue=0x614EB5,lilac=0xAE99FD,
   white=0xFDF0FF,mint=0x59F6CF,coral=0xFF77A3,lemon=0xFFD470;
  readonly int[] basePixels;
  public PocketPad():base(156,98){
   Oval(77,87,60,5,0x09081C);
   for(int i=0;i<6;i++){
    int xx=i%2==0?7:138,yy=6+(i/2)*7;
    Fill(xx,yy,10-i/2*3,1,0x443467);
   }
   // Rubber underbody, rim and layered face shell.
   Shape(black,9,49,15,30,24,16,40,12,115,12,131,16,140,30,146,49,151,76,
    149,86,143,92,132,93,124,87,108,69,47,69,31,87,23,93,12,92,6,86,4,76);
   Shape(blue,10,51,17,29,25,18,38,14,117,14,130,18,138,29,145,52,149,75,
    147,84,142,89,132,90,125,84,109,66,46,66,30,84,23,90,13,89,8,84,6,75);
   Shape(0x9651B9,8,77,15,59,22,52,133,52,140,59,147,77,146,83,141,88,
    133,89,126,83,109,65,46,65,29,83,22,89,14,88,9,83);
   Shape(deep,12,68,25,48,131,48,143,70,143,80,138,85,132,84,110,66,
    44,66,23,84,17,85,12,81);
   Shape(0xC9BDFD,8,68,15,38,23,24,32,19,50,17,105,17,123,19,132,24,140,38,
    147,68,146,81,142,84,136,83,130,78,110,60,45,60,25,78,19,83,13,84,9,81);
   Shape(lilac,12,59,32,43,123,43,143,59,147,71,145,80,139,82,128,73,110,63,
    45,63,27,73,16,82,10,79,8,71);
   Shape(white,18,33,24,23,35,18,120,18,131,23,137,33,127,26,99,24,56,24,28,26);
   Shape(0xEBDFFF,16,51,21,35,35,25,120,25,134,35,139,51,129,64,99,60,56,60,26,64);
   Shape(0x8C7DE6,20,68,28,55,54,46,101,46,127,55,135,68,120,63,104,65,50,65,35,63);
   for(int side=0;side<=1;side++){
    for(int i=0;i<8;i++){
     int x=12+i%4*2,y=70+i/4*3-i%4;
     Dot(side==1?155-x:x,y,0x6F5FB6);
    }
    int sign=side==0?1:-1;
    for(int i=0;i<3;i++){
     int x=side==0?11+i*3:144-i*3;
     Stroke(x,78-i,x+sign*8,70-i,white);
     Stroke(x,79-i,x+sign*8,71-i,blue);
    }
   }
   for(int i=0;i<4;i++)Fill(72+i*3,44,2,1,0x8A7AB5);
   Fill(73,59,10,2,deep);Fill(73,59,10,1,lilac);
   basePixels=(int[])pixels.Clone();
  }
  void Shoulder(int x,int pull,bool pressed){
   int drop=pull*4/255;
   Fill(x+4,1+drop,17,13,black);Fill(x+6,2+drop,13,10,blue);
   Fill(x+6,2+drop,13,2,pull>30?mint:lilac);
   Fill(x+4,6+drop,17,5,deep);
   int top=pressed?11:9;
   Fill(x,top,25,8,black);Fill(x+2,top-1,21,2,black);
   Fill(x+1,top+1,23,5,pressed?mint:blue);
   Fill(x+2,top,21,2,pressed?white:lilac);
   for(int j=0;j<4;j++)Fill(x+7+j*3,top+3,2,2,pressed?0x268C99:deep);
  }
  void Stick(int cx,int cy,int dx,int dy,bool on){
   Oval(cx,cy+1,12,12,blue);Oval(cx,cy,12,12,black);
   Oval(cx,cy,11,11,dx*1.0*dx+dy*1.0*dy>62000000?mint:0x8775D4);
   Oval(cx,cy,10,10,deep);
   int x=cx+(int)Math.Round(dx*5.0/32768),y=cy-(int)Math.Round(dy*5.0/32768);
   Oval(x,y+1,8,8,black);Oval(x,y,8,8,on?lemon:0x7168AA);Oval(x,y,7,7,on?coral:deep);
   Fill(x-3,y-5,7,1,on?white:lilac);
   for(int j=-1;j<=1;j++)for(int k=-1;k<=1;k++)Dot(x+j*3,y+k*3,on?deep:blue);
  }
  void Face(int x,int y,int color,bool pressed,int pattern){
   Oval(x,y+1,6,6,deep);Oval(x,y,6,6,pressed?white:black);
   Oval(x,y,5,5,pressed?color:deep);
   for(int row=0;row<5;row++)for(int col=0;col<3;col++)
    if((pattern&(1<<(14-col-row*3)))!=0)Dot(x-1+col,y-2+row,pressed?black:color);
   if(pressed){Dot(x+4,y-5,white);Dot(x+5,y-4,white);}
  }
  void Option(int x,bool menu,bool on){
   Oval(x,37,5,5,deep);Oval(x,36,5,5,on?mint:black);
   int color=on?black:white;
   if(menu)for(int i=0;i<3;i++)Fill(x-2,34+i*2,5,1,color);
   else{Fill(x-3,34,5,3,color);Fill(x-2,35,6,5,on?mint:black);Fill(x-1,36,5,3,color);}
  }
  public void Render(PadReading r){
   Array.Copy(basePixels,pixels,pixels.Length);
   Shoulder(25,r.lt,r.Down(256));Shoulder(106,r.rt,r.Down(512));
   Oval(78,26,6,6,black);Oval(78,26,5,5,r.online?mint:0x594F8D);
   for(int k=0;k<2;k++){
    Stroke(75+k,23,75+k,29,black);
    Stroke(76+k,26,79+k,23,black);Stroke(76+k,26,79+k,29,black);
   }
   Option(63,false,r.Down(32));Option(93,true,r.Down(16));
   Stick(34,38,r.lx,r.ly,r.Down(64));Stick(101,56,r.rx,r.ry,r.Down(128));
   Oval(54,56,13,13,blue);Oval(54,56,12,12,0x7A6DC3);
   Fill(50,45,9,23,black);Fill(43,52,23,9,black);
   Fill(51,46,7,20,deep);Fill(44,53,21,6,deep);
   for(int n=0;n<4;n++){
    int dx=n==2?-1:n==3?1:0,dy=n==0?-1:n==1?1:0;
    int x=54+dx*7,y=56+dy*7;
    if(r.Down(1<<n))Fill(x-3,y-3,7,7,mint);
    int col=r.Down(1<<n)?black:lilac;
    for(int i=0;i<3;i++)for(int k=-i;k<=i;k++)Dot(x+dx*(1-i)+dy*k,y+dy*(1-i)+dx*k,col);
   }
   // Each glyph is a 3 x 5 monochrome bit mask.
   Face(121,50,mint,r.Down(4096),0x2BED);
   Face(133,38,coral,r.Down(8192),0x6BAE);
   Face(109,38,0x74DAFF,r.Down(16384),0x5AAD);
   Face(121,26,lemon,r.Down(32768),0x5A92);
   Update();
  }
 }
 public partial class Hub {
  readonly byte[] padPacket=new byte[16];
  int padSlot=-1,previousKeys,heldDirection;
  long padScanAt,padBusyAt,padRepeatAt,menuSince;
  bool padReleased,padBusy;
  PocketPad padArt;
  TextBlock padTitle,padHint,padKeys,padLeft,padRight,padLT,padRT;
  Border leftGauge,rightGauge;
  PadReading painted;
  bool paintedBusy;
  internal static void VerifyPad(){
   // This exercises our parser and pixel buffer only. Nothing is sent to a
   // device, the operating system or an application.
   var bytes=new byte[]{1,2,3,4,0x12,0x81,255,128,0,128,255,127,0,64,0,192};
   var r=PadReading.Read(3,bytes);
   if(r.slot!=4||r.packet!=0x04030201||r.buttons!=0x8112||r.lt!=255||r.rt!=128||
      PadReading.Percent(r.lx)!=-100||PadReading.Percent(r.ly)!=100||
      PadReading.Percent(r.rx)!=50||PadReading.Percent(r.ry)!=-50||
      r.Pressed()!="Down + Menu + LB + Y + LT + RT")
    throw new InvalidOperationException("Controller packet test failed.");
   var sprite=new PocketPad();var idle=new PadReading{slot=1};
   sprite.Render(idle);var baseline=(int[])sprite.pixels.Clone();
   for(int i=0;i<22;i++){
    if(i==10||i==11)continue; // XInput reserves these two bits.
    var sample=idle;
    if(i<16)sample.buttons=1<<i;
    else if(i==16)sample.lt=255;else if(i==17)sample.rt=255;
    else if(i==18)sample.lx=-32768;else if(i==19)sample.ly=32767;
    else if(i==20)sample.rx=32767;else sample.ry=-32768;
    sprite.Render(sample);
    if(sprite.pixels.SequenceEqual(baseline))throw new InvalidOperationException("Controller display failed at control "+i+".");
   }
   sprite.Render(idle);
   if(!sprite.pixels.SequenceEqual(baseline))throw new InvalidOperationException("Controller display did not reset.");
  }
  void CaptureSplash(){
   if(!demo)return;
   bool old=opt.Splash;
   try{
    opt.Splash=true;ShowIntro();
    if(progressBar!=null)progressBar.Width=logicalWidth*0.63;
   }finally{opt.Splash=old;}
  }
  void ResetPadPage(){
   padArt=null;padTitle=padHint=padKeys=padLeft=padRight=padLT=padRT=null;
   leftGauge=rightGauge=null;
  }
  void ClearNavigation(){
   previousKeys=heldDirection=0;
   menuSince=padRepeatAt=padScanAt=padBusyAt=0;
   padReleased=false;
  }
  PadReading ReadPad(){
   try{
    if(padSlot>=0&&XInputGetState(padSlot,padPacket)==0)return PadReading.Read(padSlot,padPacket);
    for(int i=0;i<4;i++){
     if(i==padSlot||XInputGetState(i,padPacket)!=0)continue;
     padSlot=i;return PadReading.Read(i,padPacket);
    }
   }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
   padSlot=-1;return new PadReading();
  }
  TextBlock AxisText(int y){
   var v=Label("",814,y,14,fg,true,191);
   v.FontFamily=new FontFamily("Consolas");v.TextAlignment=TextAlignment.Right;
   return v;
  }
  void ControllerPage(){
   Start("CONTROLLER","Move the sticks, pull the triggers or tap a button. This screen only tests your controls.");
   Box(230,166,492,337,"#191636",3,"#544D87");
   // Dotted backdrop and corner registration marks frame the sprite.
   var background=new SpriteSurface(156,98);
   for(int y=3;y<98;y+=6)for(int x=3;x<156;x+=6)background.Dot(x,y,0x37305C);
   for(int i=0;i<4;i++){
    int x=i%2==0?0:155,y=i<2?0:97;
    background.Stroke(x,y,x+(x==0?5:-5),y,0x906BAD);
    background.Stroke(x,y,x,y+(y==0?5:-5),0x906BAD);
   }
   background.Update();
   SpriteImage(background,242,188,468,294,ui);
   padArt=new PocketPad();
   SpriteImage(padArt,242,188,468,294,ui);
   Box(738,166,290,337,panel,3,edge);
   Glyph(15,759,188,2,accent);
   padTitle=Label("",791,183,16,fg,true,221);
   Rule(759,220,247);
   Cap("LT",759,240);Cap("RT",759,273);
   Box(793,244,152,10,bg);Box(793,277,152,10,bg);
   leftGauge=Box(793,244,0,10,mint);rightGauge=Box(793,277,0,10,pink);
   padLT=Label("",950,237,15,mint,true,56);padLT.TextAlignment=TextAlignment.Right;
   padRT=Label("",950,270,15,pink,true,56);padRT.TextAlignment=TextAlignment.Right;
   Rule(759,308,247);
   Cap("L STICK",759,326);Cap("R STICK",759,358);
   padLeft=AxisText(326);padRight=AxisText(358);
   Rule(759,393,247);Cap("PRESSED",759,411);
   padKeys=Wrap("",759,437,248,15,fg);padKeys.MaxHeight=47;
   padKeys.TextTrimming=TextTrimming.CharacterEllipsis;
   padHint=Label("",230,519,15,accent,true,797);
   Rule(230,557,798);
   Pixel("NAVIGATION",230,581,2,fg);
   Label(opt.Gamepad?"D-pad moves   /   A selects   /   B goes home   /   LB and RB switch pages":"Enable controller navigation to browse with your gamepad.",230,611,14,muted);
   Btn("Navigation settings",821,582,207,45,()=>Go(5),dim,fg);
   padBusy=!demo&&Sync.InGame();
   padBusyAt=arcadeClock.ElapsedMilliseconds+1500;
   PadReading r=padBusy?new PadReading():ReadPad();PaintPad(r,true);
  }
  static string StickValues(int x,int y){
   return String.Format("X {0,4}%   Y {1,4}%",PadReading.Percent(x),PadReading.Percent(y));
  }
  void PaintPad(PadReading r,bool force){
   if(padArt==null)return;
   bool changed=force||r.slot!=painted.slot||padBusy!=paintedBusy;
   if(!changed&&r.packet==painted.packet)return;
   if(changed){
    padTitle.Text=padBusy?"Game in progress":r.online?"Controller "+r.slot+" connected":"Waiting for controller";
    padTitle.Foreground=B(r.online?mint:gold);
    padHint.Foreground=B(r.online?accent:gold);
    padHint.Text=padBusy?"Preview pauses during gameplay. Return here when the game closes.":
     !r.online?"Connect an Xbox-compatible controller or its USB receiver. This page checks automatically.":
     opt.Gamepad?"Navigation pauses during this test. Hold Menu for one second to return to Play.":
                 "Navigation is off. Select a page in the sidebar to leave this test.";
   }
   padArt.Render(r);painted=r;paintedBusy=padBusy;
   if(!r.online){
    leftGauge.Width=rightGauge.Width=0;
    padLT.Text=padRT.Text=padLeft.Text=padRight.Text=padKeys.Text="—";
    return;
   }
   leftGauge.Width=Math.Round(152*r.lt/255.0);rightGauge.Width=Math.Round(152*r.rt/255.0);
   padLT.Text=Math.Round(100*r.lt/255.0)+"%";padRT.Text=Math.Round(100*r.rt/255.0)+"%";
   padLeft.Text=StickValues(r.lx,r.ly);padRight.Text=StickValues(r.rx,r.ry);
   string keys=r.Pressed();padKeys.Text=keys.Length==0?"No buttons held":keys;
   padKeys.ToolTip=padKeys.Text;
  }
  // Directional focus follows the visible button positions, including in
  // widescreen mode. Arrow presses cannot activate a button by themselves.
  static Point ButtonCenter(Button b){
   return new Point(Canvas.GetLeft(b)+b.Width/2,Canvas.GetTop(b)+b.Height/2);
  }
  Button[] NavButtons(){
   return ui.Children.OfType<Button>().Where(b=>b.IsEnabled&&b.IsVisible&&b.Focusable).ToArray();
  }
  void PadStart(){
   var first=NavButtons().FirstOrDefault(b=>Canvas.GetLeft(b)<198&&
            Canvas.GetTop(b)>64&&AutomationProperties.GetName(b)==nav[page]);
   if(first!=null)first.Focus();
  }
  void MovePad(int direction){
   Button current=Keyboard.FocusedElement as Button;
   if(current==null||!ui.Children.Contains(current)){PadStart();return;}
   Point p=ButtonCenter(current);
   bool vertical=direction<=2;
   int sign=direction==1||direction==4?-1:1;
   Button closest=null;double min=Double.PositiveInfinity;
   foreach(Button b in NavButtons()){
    if(b==current)continue;
    Point q=ButtonCenter(b);
    if(p.Y>=56&&q.Y<56&&!vertical)continue;
    double forward=sign*(vertical?q.Y-p.Y:q.X-p.X);
    double cross=Math.Abs(vertical?q.X-p.X:q.Y-p.Y);
    if(forward<8)continue;
    double gap=Math.Max(0,cross-((vertical?b.Width:b.Height)/2));
    double score=forward+gap*4+cross*0.35;
    if(score<min){min=score;closest=b;}
   }
   if(closest!=null)closest.Focus();
  }
  void SelectPad(){
   var chosen=Keyboard.FocusedElement as Button;
   if(chosen==null||!chosen.IsEnabled||!chosen.IsVisible||!ui.Children.Contains(chosen)){PadStart();return;}
   int oldPage=page;
   Point center=ButtonCenter(chosen);
   chosen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,chosen));
   if(!IsVisible||!IsActive||WindowState==WindowState.Minimized||dialog||page==9||ui.Children.Contains(chosen))return;
   if(page!=oldPage){PadStart();return;}
   var replacement=NavButtons().FirstOrDefault(b=>(ButtonCenter(b)-center).Length<2);
   if(replacement!=null)replacement.Focus();else PadStart();
  }
  void PollArcadePad(long now){
   // Arcade already checks focus, minimized state and native dialogs.
   if(demo||now<padScanAt||(!opt.Gamepad&&page!=9&&startCover==null))return;
   if(now>=padBusyAt){
    padBusy=Sync.InGame();padBusyAt=now+1500;
   }
   int was=padSlot;
   var r=padBusy?new PadReading():ReadPad();
   if(page==9)PaintPad(r,false);
   if(!r.online||was!=padSlot){
    previousKeys=heldDirection=0;padReleased=false;menuSince=0;
    if(!r.online){padScanAt=now+800;return;}
   }
   if(!padReleased){
    if(r.buttons==0)padReleased=true;
    return;
   }
   int taps=r.buttons&~previousKeys;previousKeys=r.buttons;
   if(startCover!=null){
    if(taps!=0){DismissCover();ClearNavigation();}
    return;
   }
   if(!opt.Gamepad)return;
   if(page==9){
    if(!r.Down(16))menuSince=0;
    else if(menuSince==0)menuSince=now;
    else if(now-menuSince>=1000){ClearNavigation();Go(0);PadStart();}
    return;
   }
   menuSince=0;
   try{NavigatePad(taps,r,now);}
   catch(Exception error){ClearNavigation();Warn(error.Message);}
  }
  void NavigatePad(int taps,PadReading r,long now){
   if(popup){
    if((taps&8192)!=0){Later();return;}
    if((taps&(256|512))!=0)return;
   }
   if((taps&(256|512))!=0){
    int j=Array.IndexOf(navOrder,page);
    Go(navOrder[(j+((taps&256)!=0?-1:1)+navOrder.Length)%navOrder.Length]);
    if(page!=9)PadStart();
    return;
   }
   if((taps&8192)!=0){Go(0);PadStart();return;}
   if((taps&4096)!=0){SelectPad();return;}
   int direction=r.buttons&15;
   if(direction==0){heldDirection=0;return;}
   direction=direction&-direction;
   if(direction!=heldDirection||now>=padRepeatAt){
    padRepeatAt=now+(direction==heldDirection?165:435);
    heldDirection=direction;MovePad(direction);
   }
  }
 }
}
