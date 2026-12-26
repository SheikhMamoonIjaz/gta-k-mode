using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;

namespace KModeMonitor {
 // Shared by the desktop preview and the session monitor. A process name alone
 // never qualifies an app for cleanup. Each wildcard spans one folder name.
 internal sealed class App {
  internal readonly string key, name, file, id, label;
  readonly Regex pattern;

  App(string key,string process,string path,string appId="",string title=""){
   this.key=key;name=process;file=Environment.ExpandEnvironmentVariables(path);
   id=appId;label=String.IsNullOrEmpty(title)?key:title;
   if(file.Contains("*"))pattern=new Regex(@"\A"+Regex.Escape(file).Replace(@"\*",@"[^\\/:]+")+@"\z",
    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  }
  internal bool Match(string path){
   if(String.IsNullOrWhiteSpace(path))return false;
   try{
    if(!String.Equals(Path.GetFullPath(path),path,StringComparison.OrdinalIgnoreCase))return false;
    return pattern==null?String.Equals(file,path,StringComparison.OrdinalIgnoreCase):pattern.IsMatch(path);
   }catch{return false;}
  }
  internal string Files(){
   try{
    if(pattern==null)return File.Exists(file)?file:"";
    var halves=file.Split('*');
    string root=Path.GetDirectoryName(halves[0]);
    if(!Directory.Exists(root))return "";
    return Directory.EnumerateDirectories(root,Path.GetFileName(halves[0])+"*",SearchOption.TopDirectoryOnly)
     .Select(folder=>folder+halves[1]).Where(path=>Match(path)&&File.Exists(path))
     .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()??"";
   }catch{return "";}
  }
  delegate bool Visitor(IntPtr hwnd,IntPtr arg);
  [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visitor,IntPtr arg);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint command);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int size);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder text,int size);
  [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
  // Index handles only. Inspect classes and titles only after a path and
  // Windows session match. Never close modal dialogs or helper windows.
  internal static Dictionary<uint,List<IntPtr>> Windows(){
   var groups=new Dictionary<uint,List<IntPtr>>();
   EnumWindows((h,_ )=>{
    uint pid;
    if(GetWindow(h,4)!=IntPtr.Zero||GetWindowThreadProcessId(h,out pid)==0)return true;
    List<IntPtr> group;
    if(!groups.TryGetValue(pid,out group))groups.Add(pid,group=new List<IntPtr>());
    group.Add(h);return true;
   },IntPtr.Zero);
   return groups;
  }
  internal bool KnownTray(string klass,string title){
   bool chromium=klass.StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal);
   return key=="Grok Bot"&&chromium&&title.Equals("Grok Bot",StringComparison.OrdinalIgnoreCase)||
    key=="qBittorrent"&&klass.StartsWith("Qt",StringComparison.Ordinal)&&klass.EndsWith("QWindowIcon",StringComparison.Ordinal)&&title.StartsWith("qBittorrent",StringComparison.OrdinalIgnoreCase)||
    key=="WhatsApp"&&(chromium||klass=="WinUIDesktopWin32WindowClass")&&title=="WhatsApp"||
    key=="Teams"&&(chromium||klass=="TeamsWebView")&&title=="Microsoft Teams"||
    key=="Discord"&&chromium&&title=="Discord";
  }
  internal bool CanClose(IntPtr h,uint pid){
   uint owner;
   if(GetWindowThreadProcessId(h,out owner)==0||owner!=pid||!IsWindowEnabled(h)||GetWindow(h,4)!=IntPtr.Zero)return false;
   var name=new StringBuilder(160);
   if(GetClassName(h,name,name.Capacity)==0||name.ToString()=="#32770")return false;
   if(IsWindowVisible(h))return true;
   var text=new StringBuilder(256);
   return GetWindowText(h,text,text.Capacity)>0&&KnownTray(name.ToString(),text.ToString());
  }
  internal bool RequestClose(IntPtr h,uint pid){
   return CanClose(h,pid)&&PostMessageW(h,0x0010,IntPtr.Zero,IntPtr.Zero);
  }
  internal static readonly App[] Apps={
   new App("Chrome","chrome",@"%ProgramFiles%\Google\Chrome\Application\chrome.exe"),
   new App("ChatGPT","ChatGPT",@"%ProgramFiles%\WindowsApps\OpenAI.Codex_*__2p2nqsd0c76g0\app\ChatGPT.exe","OpenAI.Codex_2p2nqsd0c76g0!App"),
   new App("Teams","ms-teams",@"%ProgramFiles%\WindowsApps\MSTeams_*__8wekyb3d8bbwe\ms-teams.exe","MSTeams_8wekyb3d8bbwe!MSTeams"),
   new App("Spotify","Spotify",@"%ProgramFiles%\WindowsApps\SpotifyAB.SpotifyMusic_*__zpdnekdrzrea0\Spotify.exe","SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"),
   new App("Discord","Discord",@"%LocalAppData%\Discord\app-*\Discord.exe"),
   new App("Edge","msedge",@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe"),
   new App("Firefox","firefox",@"%ProgramFiles%\Mozilla Firefox\firefox.exe"),
   new App("Brave","brave",@"%ProgramFiles%\BraveSoftware\Brave-Browser\Application\brave.exe"),
   new App("Telegram","Telegram",@"%AppData%\Telegram Desktop\Telegram.exe"),
   new App("Slack","slack",@"%LocalAppData%\slack\app-*\slack.exe"),
   new App("BlueStacks Sound","BlueStacks Sound",@"%LocalAppData%\BlueStacks Sound\BlueStacks Sound.exe"),
   new App("BlueStacks","HD-Player",@"%ProgramFiles%\BlueStacks_nxt\HD-Player.exe"),
   new App("qBittorrent","qbittorrent",@"%ProgramFiles%\qBittorrent\qbittorrent.exe"),
   new App("VLC","vlc",@"%ProgramFiles%\VideoLAN\VLC\vlc.exe"),
   new App("Steam","steam",@"%ProgramFiles(x86)%\Steam\steam.exe"),
   new App("Epic Games","EpicGamesLauncher",@"%ProgramFiles(x86)%\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe"),
   new App("Opera","opera",@"%LocalAppData%\Programs\Opera\opera.exe"),
   new App("WhatsApp","WhatsApp.Root",@"%ProgramFiles%\WindowsApps\5319275A.WhatsAppDesktop_*__cv1g1gvanyjgm\WhatsApp.Root.exe","5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App"),
   new App("Antigravity","Antigravity",@"%LocalAppData%\Programs\antigravity\Antigravity.exe"),
   new App("VS Code","Code",@"%LocalAppData%\Programs\Microsoft VS Code\Code.exe"),
   new App("Zoom","Zoom",@"%AppData%\Zoom\bin\Zoom.exe"),
   new App("Grok Bot","Grok Bot",@"%LocalAppData%\Programs\Grok Bot\Grok Bot.exe"),
   new App("ChatGPT Classic","ChatGPT Classic",@"%ProgramFiles%\WindowsApps\OpenAI.ChatGPT-Desktop_*__2p2nqsd0c76g0\app\ChatGPT Classic.exe","OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0!ChatGPT"),
   new App("Telegram Store","Telegram",@"%ProgramFiles%\WindowsApps\TelegramMessengerLLP.TelegramDesktop_*__t4vj0pshhgkwm\Telegram.exe","TelegramMessengerLLP.TelegramDesktop_t4vj0pshhgkwm!Telegram.TelegramDesktop.Store")
  };
 }
}
