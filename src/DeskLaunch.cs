using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Coast {
 // The dashboard exits during play. Hand the runtime its own file handle
 // instead of a pipe that could break on dashboard exit or block a render.
 internal static class DeskLaunch {
  [StructLayout(LayoutKind.Sequential)]
  struct Startup {
   public int cb;
   public IntPtr reserved,desktop,title;
   public int x,y,w,h,xChars,yChars,attr,flags;
   public short show,cbReserved;
   public IntPtr reservedBytes,input,output,error,attributes;
  }
  [StructLayout(LayoutKind.Sequential)]
  struct ProcessInfo { public IntPtr process,thread;public int pid,tid; }
  [StructLayout(LayoutKind.Sequential)]
  struct Security {public int size;public IntPtr descriptor;public int inherit;}
  [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
  static extern SafeFileHandle CreateFileW(string name,uint access,uint share,ref Security sa,int create,int flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr bytes);
  [DllImport("kernel32.dll",SetLastError=true)]
  static extern bool UpdateProcThreadAttribute(IntPtr list,int flags,IntPtr attribute,IntPtr buffer,IntPtr size,IntPtr prev,IntPtr result);
  [DllImport("kernel32.dll")]static extern void DeleteProcThreadAttributeList(IntPtr list);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
  static extern bool CreateProcessW(string application,StringBuilder command,IntPtr process,IntPtr thread,bool inherit,
     uint flags,IntPtr environment,string folder,ref Startup startup,out ProcessInfo created);
  static int Redirect(ProcessStartInfo info,string path){
   var sa=new Security{size=Marshal.SizeOf(typeof(Security)),inherit=1};
   using(var input=CreateFileW("NUL",0x80000000,3,ref sa,3,0,IntPtr.Zero))
   using(var output=CreateFileW(path,0x40000000,7,ref sa,3,0,IntPtr.Zero)){
    if(input.IsInvalid||output.IsInvalid)return 0;
    var config=new Startup{cb=Marshal.SizeOf(typeof(Startup)),flags=0x100,input=input.DangerousGetHandle(),
     output=output.DangerousGetHandle(),error=output.DangerousGetHandle()};
    IntPtr bytes=IntPtr.Zero,env=IntPtr.Zero,handles=IntPtr.Zero;
    bool ready=false;
    InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref bytes);
    if(bytes.ToInt64()<1)return 0;
    config.attributes=Marshal.AllocHGlobal(bytes);
    try{
     ready=InitializeProcThreadAttributeList(config.attributes,1,0,ref bytes);
     if(!ready)return 0;
     handles=Marshal.AllocHGlobal(2*IntPtr.Size);
     Marshal.WriteIntPtr(handles,config.input);
     Marshal.WriteIntPtr(handles,IntPtr.Size,config.output);
     // PROC_THREAD_ATTRIBUTE_HANDLE_LIST restricts inheritance to NUL and the log.
     if(!UpdateProcThreadAttribute(config.attributes,0,new IntPtr(0x20002),handles,new IntPtr(2*IntPtr.Size),IntPtr.Zero,IntPtr.Zero))return 0;
     var vars=info.EnvironmentVariables;
     string block=String.Join("\0",vars.Keys.Cast<string>().OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).Select(k=>k+"="+vars[k]))+"\0\0";
     env=Marshal.StringToHGlobalUni(block);
     var cmd=new StringBuilder("\""+info.FileName+"\" "+info.Arguments);
     ProcessInfo child;
     // CREATE_NO_WINDOW | EXTENDED_STARTUPINFO_PRESENT | CREATE_UNICODE_ENVIRONMENT
     if(!CreateProcessW(info.FileName,cmd,IntPtr.Zero,IntPtr.Zero,true,0x08080400,env,info.WorkingDirectory,ref config,out child))return 0;
     CloseHandle(child.thread);CloseHandle(child.process);
     return child.pid;
    }finally{
     if(ready)DeleteProcThreadAttributeList(config.attributes);
     Marshal.FreeHGlobal(config.attributes);Marshal.FreeHGlobal(handles);Marshal.FreeHGlobal(env);
     GC.KeepAlive(output);GC.KeepAlive(input);
    }
   }
  }
  internal static Process Start(ProcessStartInfo info,string directory,bool capture){
   if(info.UseShellExecute||!Path.IsPathRooted(info.FileName)||!File.Exists(info.FileName))throw new IOException("Check the VODKA runtime location.");
   int id=0;
   if(capture){
    string log=Path.Combine(directory,"DeskRuntime.log");
    // Rotate by replacement. Avoid truncating an older hard-linked file.
    try{
     if(new DriveInfo(Path.GetPathRoot(directory)).AvailableFreeSpace>2L*1024*1024*1024){
      Sync.Put(log,new byte[0]);id=Redirect(info,log);
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}catch(EntryPointNotFoundException){}
   }
   Process p;
   // Only fall back before creation. A failed attach must never launch twice.
   if(id==0)p=Process.Start(info);
   else try{p=Process.GetProcessById(id);}catch(ArgumentException){throw new IOException("VODKA closed during startup. Check Shaders for details.");}
   if(p==null)return null;
   try{
    var entry=new {pid=p.Id,size=info.EnvironmentVariables["LARP_RESOLUTION"],started=p.StartTime.ToUniversalTime().ToString("o"),logging=id!=0};
    Sync.Put(Path.Combine(directory,"desk-run.json"),Sync.Bytes(new JavaScriptSerializer().Serialize(entry),false));
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   return p;
  }
 }
}
