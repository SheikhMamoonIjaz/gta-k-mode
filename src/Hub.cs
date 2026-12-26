using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Path=System.IO.Path;
namespace Coast {
 public partial class Hub:Window {

  const string bg="#100F22",panel="#21213F",edge="#484975",ink="#151428",fg="#FFF6EF",muted="#B1B6DD",mint="#59F6CF",pink="#FF779E",gold="#FFD470",dim="#30305A",rail="#171730";
  static string[] names={"VODKA","Project Americas","LarpCity"};
  static string[] nav={"Play","Graphics","Launchers","K Mode","Sessions","Options","Guide","Display","Updates","Controller","Live"};
  static string[] appKeys={"Chrome","ChatGPT","Teams","Spotify","Discord","Edge","Firefox","Brave","Telegram","Slack"};
  static string[] procs={"chrome","ChatGPT","ms-teams","Spotify","Discord","msedge","firefox","brave","Telegram","slack"};
  static string[] small={"Laptop","Monitor"};
  static string[] art={
    "0001100000/0011110000/0111111000/1111111100/0111111000/0110011000/0110011000",
    "1111111111/1000000001/1000011001/1000100101/1011000011/1111111111/0000110000/0011111100",
    "0000011110/0000111110/0111100110/0111111110/0011111100/0101111000/1000100000/0000100000",
    "0111111000/0100001000/0101111110/0101000010/0111000010/0001000010/0001111110",
    "0000000110/0000000110/0000110110/0000110110/0110110110/0110110110/0110110110/1111111111",
    "0010000100/1111111111/0010000100/0000110000/1111111111/0000110000/0100000010/1111111111/0100000010",
    "0111101111/0100110001/0100110001/0100110001/0100110001/0111111111/0000110000",
    "11100000111/11100000111/01110001110/01110001110/00111011100/00111011100/00011111000/00011111000/00001110000/00000100000",
    "00000100000/00001110000/00011111000/00111011100/00111011100/01110001110/01111111110/11111111111/11100000111/11000000011",
    "00000110000/00001111000/00001111000/01101111011/01101111011/11111111111/10111011010/11111111111/10111101110/11111111111",
    "00111111111100/00100000000100/00100000000100/00100000000100/00100000000100/00100000000100/00100000000100/00111111111100/00000000000000/11111111111111/01111111111110",
    "11111111111111/10000000000001/10000000000001/10000000000001/10000000000001/10000000000001/10000000000001/11111111111111/00000011000000/00000111100000/00011111111000",
    "00001111000/00111111100/01100000110/11000100011/11000100011/11000111011/11000000011/01100000110/00111111100/00011110000",
    "00001000000/00011100010/00011000110/00111101110/01111111110/01101110110/01101010110/01100000110/00110001100/00011111000",
    "01110001110/11111111111/11111111111/11111111111/01111111110/00111111100/00011111000/00001110000/00000100000",
    "001111111100/011111111110/111011111011/110001110111/111011111111/111111111111/111000000111/110000000011",
    "00000000011/00000000111/00000001110/11000011100/11100111000/01111110000/00111100000/00011000000"
  };
  // Five columns per letter. The title and menu artwork are rasterized at whole pixel steps.
  static string letters="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-+.!?";
  static string[] data={"0E11111F111111","1E11111E11111E","0F10101010100F","1E11111111111E","1F10101E10101F","1F10101E101010","0F10101711110F","1111111F111111","1F04040404041F","0702020212120C","11121418141211","1010101010101F","111B1515111111","11191513111111","0E11111111110E","1E11111E101010","0E11111115120D","1E11111E141211","0F10100E01011E","1F040404040404","1111111111110E","11111111110A04","1111111515150A","11110A040A1111","11110A04040404","1F01020408101F","0E11131519110E","040C040404040E","0E11010204081F","1E01010E01011E","02060A121F0202","1F10101E01011E","0E10101E11110E","1F010204080808","0E11110E11110E","0E11110F01010E","0000001F000000","0004041F040400","00000000000606","04040404040004","0E110102040004"};
  Canvas ui; Options opt; bool dirty,demo,pad,changingDetail;int page,sub,guide,session,detailPage;
  string toast="",stamp;string accent{get{return opt.Night?mint:gold;}}
  Button primary;TextBlock live,mem,gamepad;
  ControlTemplate simple;static string assets=Sync.Root+@"KMode\";
  Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>();
  [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("xinput1_4.dll")]static extern uint XInputGetState(int id,[Out]byte[] state);
  static bool Pad(){try{for(int i=0;i<4;i++)if(XInputGetState(i,new byte[16])==0)return true;}catch{}return false;}

  [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out]byte[] info);
  static double Free(){byte[] z=new byte[64];z[0]=64;return GlobalMemoryStatusEx(z)?BitConverter.ToUInt64(z,16)/1073741824.0:0;}
  static Brush B(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
  T At<T>(T e,double x,double y,double w,double h,Canvas parent=null) where T:FrameworkElement{
   Canvas.SetLeft(e,x);Canvas.SetTop(e,y);if(w>=0)e.Width=w;if(h>=0)e.Height=h;(parent??ui).Children.Add(e);return e;
  }
  Border Box(int x,int y,int w,int h,string color,int radius=0,string border=null,Canvas par=null){
   Border layer=radius>0&&w>=40&&h>28?new Cartridge():new Border();if(layer is Cartridge)RenderOptions.SetEdgeMode(layer,EdgeMode.Aliased);
   layer.CornerRadius=new CornerRadius(0);layer.Background=B(color);layer.BorderBrush=B(border??color);layer.BorderThickness=new Thickness(border==null?0:1);return At(layer,x,y,w,h,par);
  }
  TextBlock Label(string t,int x,int y,int size,string color,bool bold=false,int w=-1,Canvas par=null){
   return At(new TextBlock{Text=t,FontFamily=new FontFamily("Segoe UI"),FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.NoWrap},x,y,w,-1,par);
  }
  Button Btn(string t,int x,int y,int w,int h,Action job,string color=null,string ink=null,int size=14,string border=null){
   var b=At(new Button{Content=t,Background=B(color??panel),Foreground=B(ink??fg),FontSize=size,FontWeight=FontWeights.SemiBold,
    BorderBrush=B(border??edge),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,Template=simple},x,y,w,h);
   SetPlate(b);b.Click+=(s,a)=>{try{job();}catch(Exception ex){Warn(ex.Message);}};
   return b;
  }
  Image Img(string file,int x,int y,int w,int h,Canvas par=null){
   var i=new Image{Source=new BitmapImage(new Uri(Path.Combine(assets,file))),Stretch=Stretch.Fill};
   RenderOptions.SetBitmapScalingMode(i,BitmapScalingMode.NearestNeighbor);return At(i,x,y,w,h,par);
  }
  void DrawGlyph(Canvas c,string[] lines,int x,int y,int scale,string color){
   var visual=new DrawingVisual(); using(var dc=visual.RenderOpen()){
    for(int i=0;i<lines.Length;i++)for(int k=0;k<lines[i].Length;k++)
     if(lines[i][k]!='.')dc.DrawRectangle(B(lines[i][k]=='+'?"#FFFFFF":color),null,new Rect(k*scale,i*scale,scale,scale));}
   var rt=new RenderTargetBitmap(lines[0].Length*scale,lines.Length*scale,96,96,PixelFormats.Pbgra32);rt.Render(visual);rt.Freeze();
   var im=new Image{Source=rt};RenderOptions.SetBitmapScalingMode(im,BitmapScalingMode.NearestNeighbor);At(im,x,y,rt.PixelWidth,rt.PixelHeight,c);
  }

  void Glyph(int id,int x,int y,int zoom,string c,Canvas par=null){
   DrawGlyph(par??ui,art[id].Replace("0",".").Split('/'),x,y,zoom,c);
  }
  void Pixel(string value,int x,int y,int scale,string color,Canvas par=null){
   string text=value.ToUpperInvariant(),key=text+color+scale;
   if(!cache.ContainsKey(key)){
    int w=0;var v=new DrawingVisual();var pen=B(color);
    using(var dc=v.RenderOpen()){
     foreach(char ch in text){
      int n=letters.IndexOf(ch);if(n<0){w+=4*scale;continue;}
      for(int row=0;row<7;row++){int bits=Convert.ToInt32(data[n].Substring(row*2,2),16);for(int c=0;c<5;c++)if((bits&(16>>c))!=0)dc.DrawRectangle(pen,null,new Rect(w+c*scale,row*scale,scale+(scale>2?1:0),scale));}w+=6*scale;
     }
    }
    var rt=new RenderTargetBitmap(w,7*scale,96,96,PixelFormats.Pbgra32);rt.Render(v);rt.Freeze();
    cache[key]=rt;
   }
   var img=new Image{Source=cache[key]};RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.NearestNeighbor);
   At(img,x,y,(int)img.Source.Width,(int)img.Source.Height,par);
  }
  void Warn(string s){if(demo)throw new Exception(s);dialog=true;try{MessageBox.Show(this,s,"GTA K Mode",MessageBoxButton.OK,MessageBoxImage.Information);}finally{dialog=false;}}
  bool Ask(string s){dialog=true;try{return MessageBox.Show(this,s,"GTA K Mode",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}finally{dialog=false;}}
  TextBlock Wrap(string s,int x,int y,int w,int size=14,string c=muted){
   var t=Label(s,x,y,size,c,false,w);t.TextWrapping=TextWrapping.Wrap;t.LineHeight=size+6;return t;
  }
  void Cap(string s,int x,int y,string c=muted){var l=Label(s.ToUpperInvariant(),x,y,14,c,true);l.FontFamily=new FontFamily("Consolas");}
  void Rule(int x,int y,int w){Box(x,y,w,1,edge);}
  void Start(string title,string text){
   Pixel(title,230,88,3,fg);Label(text,230,126,15,muted);
  }
  void Pick(int i){opt.Launcher=i;sub=0;search="";detailPage=0;Changed();}
  void ScreenPick(int i){opt.Screen=i;opt.Automatic=false;Changed();}
  static readonly int[] navOrder={0,7,1,2,3,8,4,9,10,5,6};
  void Changed(){editSerial++;if(changingDetail&&(page==1&&pictureTab==1||page==2&&opt.Launcher!=1&&sub==0))opt.Current.Preset="Custom";dirty=true;toast="";Draw();}
  void Note(string t){toast=t;Draw();}
  void Go(int i){editSerial++;page=i;sub=0;toast="";Draw();}
  void Tabs(int x,int y,int w,string[] labels,int selected,Action<int> set){
   for(int j=0;j<labels.Length;j++){int i=j;bool active=i==selected;int a=w/labels.Length;
    var btn=Btn(labels[i],x+i*a,y,a-5,36,()=>set(i),active?"#363356":panel,active?accent:muted,14,active?accent:edge);
    AutomationProperties.SetHelpText(btn,active?"Selected":"Select");
   }
  }
  void Choice(int x,int y,int w,int h,string title,string detail,int icon,bool selected,Action act,string tone=null){
    string c=tone??accent;var but=Btn("",x,y,w,h,act,selected?"#272941":panel,fg,15,selected?c:edge);
    var body=new Canvas{Width=w-2,Height=h-2};but.Content=body;AutomationProperties.SetName(but,title+" "+detail);
    int ix=icon==10||icon==11?16:18;
    Glyph(icon,ix,(h-art[icon].Split('/').Length*2)/2-1,2,selected?c:muted,body);
    int tx=(icon==10||icon==11)?60:54;
    Label(title,tx,h/2-23,16,selected?fg:"#DADDF5",true,-1,body);Label(detail,tx,h/2+2,13,selected?"#C8CCE8":muted,false,-1,body);
    if(selected){Box(3,11,3,h-25,c,0,null,body);Glyph(16,w-25,10,1,c,body);}
  }
  void Toggle(string title,string hint,int x,int y,int w,bool value,Action<bool> set,bool enabled=true){
   var b=Btn("",x,y,w,54,()=>{set(!value);changingDetail=true;Changed();changingDetail=false;},"Transparent",fg,13,"Transparent");
   AutomationProperties.SetName(b,title+(value?" on":" off"));b.ToolTip=hint;
   var c=new Canvas{Width=w-2,Height=52};b.Content=c;
   Label(title,1,4,15,fg,true,-1,c);Label(hint,1,26,13,muted,false,-1,c);
   Box(w-48,14,42,21,ink,0,null,c);Box(w-46,16,38,17,value?mint:"#53547C",0,null,c);
   Box(value?w-23:w-44,18,13,13,value?ink:"#CBD1EE",0,null,c);if(value)Glyph(16,w-43,19,1,ink,c);b.IsEnabled=enabled;
  }
  void Cycle(string title,string hint,int x,int y,int w,string[] values,int index,Action<int> set,bool full=false){
   int space=full?234:146;int left=x+w-space-6;
   Label(title,x+1,y+5,15,fg,true); Label(hint,x+1,y+28,13,muted);
   var bb=Btn("‹",left,y+6,30,34,()=>{set((index+values.Length-1)%values.Length);changingDetail=true;Changed();changingDetail=false;},dim,fg,20);
   var f=Btn("›",x+w-36,y+6,30,34,()=>{set((index+1)%values.Length);changingDetail=true;Changed();changingDetail=false;},dim,fg,20);
   var lb=Label(index<0?"Custom":values[index],left+30,y+14,14,accent,true,space-60);lb.TextAlignment=TextAlignment.Center;
   lb.TextTrimming=TextTrimming.CharacterEllipsis;lb.ToolTip=lb.Text;
   AutomationProperties.SetName(bb,"Previous "+title);AutomationProperties.SetName(f,"Next "+title);bb.ToolTip=f.ToolTip=hint;
  }
  void DrawTop(){
   Box(0,0,logicalWidth,56,rail);Box(0,56,198,696,rail);Rule(0,55,logicalWidth);Box(197,56,1,696,edge);
   Img("K.png",17,7,42,42);Pixel("GTA K MODE",70,21,2,fg);
   ActiveHeader();
   Glyph(15,logicalWidth-536,20,2,pad?mint:muted);gamepad=Label(pad?"Controller ready":"No controller",logicalWidth-503,17,14,pad?mint:muted,false,122);
   mem=Label("",logicalWidth-382,17,14,muted,true,166);mem.TextAlignment=TextAlignment.Right;
   var mn=Btn("—",logicalWidth-199,6,38,42,()=>WindowState=WindowState.Minimized,"Transparent",muted,17,"Transparent");
   AutomationProperties.SetName(mn,"Minimize");mn.ToolTip="Minimize";
   var mx=Btn(full?"❐  Window":"□  Full screen",logicalWidth-159,9,108,36,()=>ResizeHub(!full),dim,fg,14);
   mx.ToolTip=full?"Restore window   ·   F11 or Esc":"Full screen   ·   F11";
   AutomationProperties.SetName(mx,full?"Restore window":"Full screen");
   var cl=Btn("×",logicalWidth-48,6,42,42,Close,"Transparent",fg,22,"Transparent");
   cl.ToolTip="Close";AutomationProperties.SetName(cl,"Close");
   Pixel("GARAGE",22,76,2,"#8487B6");
   for(int j=0;j<nav.Length;j++){int i=navOrder[j],y=102+j*41+(j>=6?10:0);if(j==6)Rule(22,y-6,150);
    bool active=page==i;var b=Btn("",9,y,180,38,()=>{if(i==8)ViewUpdates();else Go(i);},active?"#34315E":"Transparent",fg,14,active?"#5D5E92":"Transparent");
    AutomationProperties.SetName(b,nav[i]);b.ToolTip=nav[i]+(j<9?"  ·  Alt+"+(j+1):"");
    var c=new Canvas{Width=178,Height=36};b.Content=c;
    if(active)Box(3,10,3,16,accent,0,null,c); NavIcon(i,c,active?accent:muted);Pixel(nav[i],46,12,2,active?accent:"#D2D1EF",c);
   }
   if(Upgrade)Box(166,322,7,7,gold);
   Rule(22,579,151);Cap("SESSION",22,595);
   live=Label("",22,621,14,mint,true);
   var rs=Btn("Restore now",20,669,155,41,Restore,dim,fg);
   rs.ToolTip="Reconnect Wi-Fi and reopen apps for the rest of this session.";
   Label("Ctrl + R",68,717,12,muted);
   Tick();
  }
  void Tick(){

   pad=Pad();if(mem==null)return;
   gamepad.Text=pad?"Controller ready":"No controller";gamepad.Foreground=B(pad?mint:muted);
   mem.Text=Free().ToString("0.0")+" / "+Machine.Total.ToString("0")+" GB free";
   bool pending=File.Exists(Sync.Root+"restore.json"),watching=Sync.Watching();
   live.Text=pending?"●  Session open":Sync.Armed()?"●  Waiting for game":watching?"●  Ready to play":"○  Helper missing";
   live.Foreground=B(watching?mint:pink);
  }
  void Bottom(){
   Box(198,667,logicalWidth-198,85,rail);Rule(198,667,logicalWidth-198);
   var t=Label(toast!=""?toast:dirty?"Changes ready to save":(opt.Focus?"K Mode":"Normal")+"   /   "+small[opt.Screen]+"   /   "+names[opt.Launcher],230,687,15,toast!=""?mint:fg,true,logicalWidth-636);
   t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=t.Text;
   var ids=PendingUpdates();bool required=ids.Contains(opt.Launcher);
   if(ids.Length>0){
    int first=required?opt.Launcher:ids[0];
    string line=names[first]+" "+Integrations.Read(first).Latest+" available"+(ids.Length>1?"  +"+(ids.Length-1):"")+"   →   "+(required?"Update first":"Review");
    var notice=Btn(line,226,706,Math.Min(395,logicalWidth-635),33,ViewUpdates,"Transparent",gold,13,"Transparent");
    notice.ToolTip="Open Updates to review the latest launcher versions.";
   }else Label(opt.AllSync?"Sync connected launchers before play.":"Sync this launcher before play.",230,711,13,muted);
   var btn=Btn("Save & sync",logicalWidth-390,685,144,46,()=>Apply(false),dim,fg,15);btn.ToolTip="Save your settings and update launcher files. Ctrl + S";
   string go=new[]{"Play GTA 6",opt.Runner==Sync.Community?"Play CNF":"Open Americas","Play LarpCity"}[opt.Launcher];

   bool running=ActiveRun();
   bool present=Sync.Ready(opt.Launcher);
   bool maintenance=required&&page==8&&updateTab==opt.Launcher;
   string tone=required&&!running?gold:accent;
   primary=Btn("",logicalWidth-232,681,201,54,()=>{
    if(running)Go(10);
    else if(maintenance&&Integrations.Read(opt.Launcher).RequiresUpdate)UpdateOrOpen(opt.Launcher);
    else Apply(true);
   },tone,ink,16,tone);
   if(!running&&(Integrations.Installing||checkingPlay||maintenance&&Integrations.Read(opt.Launcher).Busy))primary.IsEnabled=false;
   PixelButton(primary,running?"View Live":Integrations.Installing?"Updating":checkingPlay?"Checking":maintenance?(Integrations.Read(opt.Launcher).CanStage?"Install now":opt.Launcher==2?"Releases":"Open updater"):required?"Update first":!present?"Find Apps":go,ink,2,true);
   primary.ToolTip=running?"View running session":required?"Please update "+names[opt.Launcher]+" before playing.":!present?"Set up your launchers":opt.Launcher==0?"Start the game through VODKA Quick Play. Ctrl + Enter":opt.Launcher==2?"Start the game with the installed LarpCity runner.":opt.Runner==Sync.Community?"Start Community through Americas.":"Open the launcher, then press Play there.";
  }
  void Home(){
   Hero(230,81,798,216);
   Cap("CHOOSE A LAUNCHER",230,320);
   Btn("Shaders & VRAM  →",447,310,193,34,()=>{
    using(var desk=Process.Start(new ProcessStartInfo(typeof(Hub).Assembly.Location,"--desk-memory"){UseShellExecute=false,WorkingDirectory=Sync.Root}))
     if(desk!=null)WindowState=WindowState.Minimized;
   },"Transparent",gold,14,"Transparent").ToolTip="Open the GTA 6 Game Mode dashboard. Its VODKA profiles are separate.";
   Btn(Upgrade?"Updates ready  →":"Apps & updates  →",645,310,193,34,ViewUpdates,"Transparent",Upgrade?gold:mint,14,"Transparent");
   Btn("Launcher settings  →",853,310,175,34,()=>Go(2),"Transparent",mint,14,"Transparent");
   for(int j=0;j<3;j++){int i=j;Choice(230+270*i,351,258,70,names[i],LauncherLine(i),7+i,opt.Launcher==i,()=>Pick(i),new[]{mint,pink,"#BDADFF"}[i]);}
   Cap("DISPLAY",230,447);Btn(opt.Automatic?"✓  Auto detect  →":"Auto detect  →",464,436,151,34,()=>Go(7),"Transparent",opt.Automatic?mint:muted,14,"Transparent");
   Cap("PLAY MODE",639,447);Btn("Choose apps  →",881,436,147,34,()=>Go(3),"Transparent",mint,14,"Transparent");
   Choice(230,478,385,72,"Laptop","1920 × 1080   /   Full HD",10,opt.Screen==0,()=>ScreenPick(0));
   Choice(230,561,385,72,"Monitor","2560 × 1440   /   Quad HD",11,opt.Screen==1,()=>ScreenPick(1));
   Choice(639,478,389,72,"Normal","Stay online and keep apps open",12,!opt.Focus,()=>{opt.Focus=false;Changed();});
   Choice(639,561,389,72,"K Mode",ModeLine(),13,opt.Focus,()=>{opt.Focus=true;Changed();},mint);
  }
  string ModeLine(){int n=opt.Selected.Count(e=>e.Value);return (opt.Offline?"Go offline":"Stay online")+" and "+(n==0?"keep apps open":"close "+n+" selected app"+(n==1?"":"s"));}

}}
