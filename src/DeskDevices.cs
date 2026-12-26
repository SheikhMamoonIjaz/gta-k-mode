using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Coast {
 // Reuse the same XInput binding and packet layout as the controller page.
 public partial class Hub {
  [DllImport("xinput1_4.dll")]static extern uint XInputGetCapabilities(int index,uint flags,[Out]byte[] data);
  internal static string PadLink(PadReading reading){
   if(!reading.online)return "";
   var data=new byte[20];
   try{
    if(XInputGetCapabilities(reading.slot-1,0,data)==0)
     return (BitConverter.ToUInt16(data,2)&2)!=0?"Wireless":"Wired";
   }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
   return "";
  }
  internal static PadReading DeskPad(){
   var data=new byte[16];
   try{
    for(int slot=0;slot<4;slot++)
     if(XInputGetState(slot,data)==0)return PadReading.Read(slot,data);
   }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
   return new PadReading();
  }
 }

 // Enumerating devices never opens an audio stream. Only StartMicTest starts a
 // short shared stream. No capture buffer, sample data or file is requested.
 internal sealed class DeskDevices:IDisposable {
  public sealed class State {
   public string MicName="No microphone",OutputName="No audio output";
   public int MicVolume=-1,OutputVolume=-1;
   public bool MicMuted,OutputMuted,PadConnected;
   public string Controller="Not connected",Bluetooth="Unknown",Wifi="Unknown",Link="";
   public int Slot;
   public string Mic {get{return Describe(MicName,MicVolume,MicMuted);}}
   public string Output {get{return Describe(OutputName,OutputVolume,OutputMuted);}}
   static string Describe(string name,int level,bool muted){
    return name+(muted?" · Muted":level<0?"":" · "+level+"%");
   }
  }

  public static Task<State> ReadAsync(){return Task.Run(()=>Read());}
  public static State Read(){
   var info=new State();Enumerator e=null;
   try{
    e=(Enumerator)new Factory();
    DescribeEndpoint(e,1,ref info.MicName,ref info.MicVolume,ref info.MicMuted);
    DescribeEndpoint(e,0,ref info.OutputName,ref info.OutputVolume,ref info.OutputMuted);
   }catch(COMException){}catch(InvalidCastException){}
   finally{Release(e);}
   var pad=Hub.DeskPad();
   if(pad.online){
    string pressed=pad.Pressed();
    info.PadConnected=true;info.Slot=pad.slot;info.Link=Hub.PadLink(pad);
    info.Controller="Controller "+pad.slot+" · "+(pressed.Length==0?"Ready":pressed);
   }
   try{info.Bluetooth=FindRadio();}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
   try{info.Wifi=Wireless();}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
   return info;
  }

  // Windows console defaults are the normal app endpoints. Never substitute
  // another microphone or change any Windows defaults, mutes or volume values.
  [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Factory{}
  [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
  interface Enumerator {
   void SkipEnum();void Default(int flow,int role,out Device d);
  }
  [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("D666063F-1587-4E43-81F1-B948E807363F")]
  interface Device {
   void Activate(ref Guid id,int context,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
   void Properties(int mode,out Store s);
   void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
   void Status(out uint state);
  }
  [StructLayout(LayoutKind.Sequential,Pack=4)]struct Key {public Guid id;public uint property;}
  [StructLayout(LayoutKind.Explicit,Size=24)]struct Value {
   [FieldOffset(0)]public ushort type;[FieldOffset(8)]public IntPtr text;
  }
  [DllImport("ole32.dll")]static extern int PropVariantClear(ref Value value);
  [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
  interface Store {
   void SkipCount();void SkipAt();void Get(ref Key key,out Value value);
  }
  [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
  interface Volume {
   void Skip1();void Skip2();void Skip3();void Skip4();void Skip5();void Skip6();
   void Scalar(out float level);
   void Skip8();void Skip9();void Skip10();void Skip11();void Skip12();
   void Muted(out int muted);
  }
  [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
  interface Meter {void Peak(out float level);}
  [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2")]
  interface Client {
   void Initialize(int shared,uint flags,long duration,long period,IntPtr format,IntPtr session);
   void SkipBufferSize();void SkipLatency();void SkipPadding();void SkipFormats();
   void MixFormat(out IntPtr format);void SkipPeriod();void Start();void Stop();
  }

  static void Release(object obj){if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
  static T Get<T>(Device d) where T:class{
   object obj;var guid=typeof(T).GUID;
   d.Activate(ref guid,23,IntPtr.Zero,out obj);
   return (T)obj;
  }
  static int Percent(float n){return (int)Math.Round(100.0*Math.Max(0,Math.Min(1,n)));}
  static string Friendly(Device dev,string fallback){
   Store store=null;
   try{
    dev.Properties(0,out store);
    var key=new Key{id=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),property=14};
    Value value;store.Get(ref key,out value);
    try{
     var title=value.type==31?Marshal.PtrToStringUni(value.text):null;
     return String.IsNullOrWhiteSpace(title)?fallback:title;
    }finally{PropVariantClear(ref value);}
   }catch(COMException){return fallback;}
   finally{Release(store);}
  }
  static void DescribeEndpoint(Enumerator e,int flow,ref string name,ref int volume,ref bool muted){
   Device d=null;Volume v=null;
   try{
    e.Default(flow,0,out d);
    name=Friendly(d,flow==1?"Default microphone":"Default output");
    v=Get<Volume>(d);
    int m;float n;v.Muted(out m);muted=m!=0;v.Scalar(out n);volume=Percent(n);
   }catch(COMException){}catch(InvalidCastException){}
   finally{Release(v);Release(d);}
  }

  readonly object gate=new object();
  Thread worker;
  volatile bool cancel,testing;
  bool disposed;
  volatile int level,peak;
  volatile string message="Test microphone";
  public int Level {get{return level;}}
  public int Peak {get{return peak;}}
  public bool Testing {get{return testing;}}
  public string Message {get{return message;}}

  public void StartMicTest(){
   lock(gate){
    if(disposed||testing)return;
    cancel=false;level=peak=0;message="Opening microphone…";
    worker=new Thread(Measure){IsBackground=true,Name="K Mode mic level"};
    worker.SetApartmentState(ApartmentState.STA);
    testing=true;
    try{worker.Start();}catch{testing=false;worker=null;message="Test unavailable";}
   }
  }
  public void StopMicTest(){
   Thread thread;
   lock(gate){cancel=true;thread=worker;}
   // Never block a closing window indefinitely on an unresponsive audio driver.
   if(thread!=null&&thread!=Thread.CurrentThread)thread.Join(250);
  }
  public void Dispose(){
   lock(gate){disposed=true;}
   StopMicTest();
  }
  static bool SameInput(Enumerator e,Device original,string id){
   uint state;original.Status(out state);
   if(state!=1)return false;
   Device current=null;
   try{
    string now;e.Default(1,0,out current);current.Id(out now);
    return String.Equals(id,now,StringComparison.OrdinalIgnoreCase);
   }finally{Release(current);}
  }
  void Measure(){
   Enumerator e=null;Device d=null;Volume v=null;Client c=null;Meter meter=null;
   bool started=false;
   try{
    if(cancel)return;
    e=(Enumerator)new Factory();e.Default(1,0,out d);
    string id;d.Id(out id);
    int muted;v=Get<Volume>(d);v.Muted(out muted);
    if(muted!=0){message="Microphone muted";return;}
    if(cancel)return;
    c=Get<Client>(d);
    IntPtr format;c.MixFormat(out format);
    try{c.Initialize(0,0,10000000,0,format,IntPtr.Zero);}
    finally{Marshal.FreeCoTaskMem(format);}
    meter=Get<Meter>(d);
    if(cancel)return;
    c.Start();started=true;
    var timer=Stopwatch.StartNew();
    long nextCheck=0;
    while(!cancel && timer.ElapsedMilliseconds<8000){
     long now=timer.ElapsedMilliseconds;
     if(now>=nextCheck){
      if(!SameInput(e,d,id)){message="Input changed. Test again.";return;}
      v.Muted(out muted);
      if(muted!=0){message="Microphone muted";return;}
      message="Speak now · "+(8-now/1000)+" s";
      nextCheck=now+200;
     }
     float raw;meter.Peak(out raw);
     int percent=Percent(raw);
     peak=Math.Max(peak,percent);
     level=Math.Max(percent,level*4/5);
     Thread.Sleep(35);
    }
    message=peak==0?"Input below 1%":"Peak "+peak+"%";
   }catch(Exception){message="Mic unavailable. Check input.";}
   finally{
    if(started)try{c.Stop();}catch(COMException){}
    Release(meter);Release(c);Release(v);Release(d);Release(e);
    lock(gate){
     if(cancel)message="Test stopped";
     level=0;worker=null;testing=false;
    }
   }
  }

  // This tests for a local Bluetooth adapter, not discovery or pairing.
  [DllImport("bthprops.cpl")]static extern IntPtr BluetoothFindFirstRadio(ref uint size,out IntPtr radio);
  [DllImport("bthprops.cpl")]static extern bool BluetoothFindRadioClose(IntPtr handle);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  static string FindRadio(){
   uint size=4;IntPtr radio;
   var search=BluetoothFindFirstRadio(ref size,out radio);
   if(search==IntPtr.Zero)return "Not detected";
   try{return radio==IntPtr.Zero?"Unknown":"Available";}
   finally{if(radio!=IntPtr.Zero)CloseHandle(radio);BluetoothFindRadioClose(search);}
  }

  // Read only radio state. No network scans, SSIDs, profiles or credentials.
  [DllImport("wlanapi.dll")]static extern uint WlanOpenHandle(uint version,IntPtr reserved,out uint result,out IntPtr handle);
  [DllImport("wlanapi.dll")]static extern uint WlanCloseHandle(IntPtr handle,IntPtr reserved);
  [DllImport("wlanapi.dll")]static extern uint WlanEnumInterfaces(IntPtr handle,IntPtr reserved,out IntPtr list);
  [DllImport("wlanapi.dll")]static extern uint WlanQueryInterface(IntPtr handle,ref Guid id,int opcode,IntPtr reserved,out int bytes,out IntPtr data,out int type);
  [DllImport("wlanapi.dll")]static extern void WlanFreeMemory(IntPtr p);
  static string Wireless(){
   IntPtr h;uint version;
   if(WlanOpenHandle(2,IntPtr.Zero,out version,out h)!=0)return "Unavailable";
   IntPtr list=IntPtr.Zero;
   try{
    if(WlanEnumInterfaces(h,IntPtr.Zero,out list)!=0||list==IntPtr.Zero)return "Unavailable";
    // WLAN_INTERFACE_INFO has a GUID, 256 WCHARs and a 32-bit state.
    int count=Marshal.ReadInt32(list);
    if(count<1||count>256)return "No adapter";
    bool on=false,unknown=false;
    for(int i=0;i<count;i++){
     IntPtr row=IntPtr.Add(list,8+i*532);
     if(Marshal.ReadInt32(row,528)==1)return "Connected";
     var id=(Guid)Marshal.PtrToStructure(row,typeof(Guid));int bytes,type;IntPtr data;
     if(WlanQueryInterface(h,ref id,4,IntPtr.Zero,out bytes,out data,out type)!=0){unknown=true;continue;}
     try{
      if(data==IntPtr.Zero||bytes<16){unknown=true;continue;}
      int n=Marshal.ReadInt32(data);
      if(n<1||n>(bytes-4)/12){unknown=true;continue;}
      for(int phy=0;phy<n;phy++){
       int software=Marshal.ReadInt32(data,8+12*phy),hardware=Marshal.ReadInt32(data,12+12*phy);
       if(software==1&&hardware==1)on=true;
       else if(software!=2&&hardware!=2)unknown=true;
      }
     }finally{if(data!=IntPtr.Zero)WlanFreeMemory(data);}
    }
    return on?"On · disconnected":unknown?"Disconnected":"Off";
   }finally{
    if(list!=IntPtr.Zero)WlanFreeMemory(list);
    WlanCloseHandle(h,IntPtr.Zero);
   }
  }
 }
}
