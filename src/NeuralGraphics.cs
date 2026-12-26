using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Coast {
 // A separate switch keeps saved 3x/4x preferences intact during a 2x neural session.
 internal static class VodkaFrames {
  internal static readonly int[] Choices={0,2,3,4};
  internal static string Value(int factor,bool neural,bool paired=false){
   if(!Choices.Contains(factor))throw new InvalidDataException("Choose Off, 2×, 3× or 4× for frame generation.");
   int effective=neural?(paired?2:0):factor;
   return effective==0?"off":effective+"x";
  }
  internal static bool HasNeuralModel(){
   try{return new FileInfo(Path.Combine(Sync.V,@"dlss\nvngx_dlssnr.dll")).Length>0;}catch{return false;}
  }
  internal static string PairProblem(string gpu,int driver,string version,bool model,bool fg){
   Version v;
   if(!Version.TryParse(version,out v)||v<new Version(0,9,0))return "Use VODKA 0.9.0 or later for these controls.";
   if(!Regex.IsMatch(gpu??"",@"\bRTX\b.*\b(Ada|Blackwell)\b|\bGeForce RTX [45]\d{3}\b",RegexOptions.IgnoreCase))
    return "Native 2× pairing requires a recognized RTX Ada or Blackwell GPU.";
   if(driver<61088)return "Check your NVIDIA driver. Use version 610.88 or later.";
   if(!model)return "Install the Neural Rendering model in VODKA under System → Runtimes.";
   if(!fg)return "Check Frame Generation and Reflex files in VODKA under System → Runtimes.";
   return "";
  }
  internal static string PairIssue(){
   return PairProblem(Machine.Device,Machine.NvidiaDriver,Official.VersionOfLauncher(),HasNeuralModel(),
    new[]{@"streamline\nvngx_dlssg.dll",@"streamline\sl.dlss_g.dll",@"streamline\sl.interposer.dll",@"streamline\sl.reflex.dll"}
     .All(name=>File.Exists(Path.Combine(Sync.V,name))));
  }
  internal static void CheckModel(bool paired=false){
   if(!Machine.Dlss||!HasNeuralModel())throw new IOException("DLSS 5 needs the NVIDIA model. Check System → Runtimes in VODKA.");
   if(paired){string issue=PairIssue();if(issue!="")throw new IOException(issue);}
  }
  internal static string Apply(string text,int factor,bool neural,bool paired=false,NeuralLook look=null){
   text=Sync.SetIni(text,"frame_generation",Value(factor,neural,paired));
   if(neural||Regex.IsMatch(text,@"(?im)^\s*neural_rendering\s*="))
    text=Sync.SetIni(text,"neural_rendering",neural?"on":"off");
   if(neural){
    text=Sync.SetIni(text,"neural_rendering_passes","1x");
    if(paired)text=Sync.SetIni(text,"reflex","on");
    if(look!=null)text=look.Render(text);
   }
   return text;
  }
 }

 public sealed class NeuralLook {
  public string Style="natural",Strength="60%",Detail="50%",Tone="0%",Skin="auto",Mask="on",Preset="auto";
  internal static readonly string[] Styles={"natural","standard","cinematic"},Strengths={"20%","40%","60%","80%","100%"},
   Amounts={"0%","25%","50%","75%","100%"},Skins={"auto","0%","25%","50%","75%","100%"},
   Presets={"auto","a","b"};
  // Older dashboards used the strength increments for all three detail sliders.
  static string MigrateStep(string value){
   switch(value){
    case "20%":return "25%";
    case "40%":case "60%":return "50%";
    case "80%":return "75%";
    default:return value;
   }
  }
  internal void Check(){
   Detail=MigrateStep(Detail);Skin=MigrateStep(Skin);Tone=MigrateStep(Tone);
   if(!Styles.Contains(Style)||!Strengths.Contains(Strength)||!Amounts.Contains(Detail)||!Amounts.Contains(Tone)
    ||!Skins.Contains(Skin)||!Presets.Contains(Preset)||(Mask!="on"&&Mask!="off"))
     throw new InvalidDataException("Check your DLSS 5 profile settings.");
  }
  internal string Render(string ini){
   Check();
   foreach(var item in new Dictionary<string,string>{{"style",Style},{"strength",Strength},{"detail",Detail},
    {"local_tone",Tone},{"skin_detail",Skin},{"auto_mask",Mask},{"preset",Preset}})
    ini=Sync.SetIni(ini,"neural_rendering_"+item.Key,item.Value);
   return ini;
  }
 }

 internal static class GameFolder {
  const string Title="game_scarlett_master.exe";
  internal static string Locate(string folder){
   if(String.IsNullOrWhiteSpace(folder)||!Regex.IsMatch(folder,@"^[A-Za-z]:[\\/]")||folder.IndexOf(':',2)>=0||
      folder.IndexOfAny(new[]{'\r','\n','"'})>=0)throw new InvalidDataException("Select a local game folder.");
   string path=Path.GetFullPath(folder).TrimEnd('\\','/');
   if(path.Length>3){
    foreach(string candidate in new[]{path,Path.Combine(path,"game")}){
     var exe=new FileInfo(Path.Combine(candidate,Title));
     if(exe.Exists&&exe.Length>0)return candidate;
    }
   }
   throw new DirectoryNotFoundException("Choose the folder containing "+Title+" or its parent.");
  }
  internal static string Update(string json,string target){
   var codec=new JavaScriptSerializer();
   var config=codec.Deserialize<Dictionary<string,object>>(json);
   object obj;
   if(config==null||!config.TryGetValue("paths",out obj)||!(obj is Dictionary<string,object>))
    throw new InvalidDataException("Set up VODKA once before changing the game folder.");
   var paths=(Dictionary<string,object>)obj;
   string resolved=Locate(target);
   if(paths.TryGetValue("gameDir",out obj)&&String.Equals(obj as string,resolved,StringComparison.OrdinalIgnoreCase))return json;
   paths["gameDir"]=resolved;return codec.Serialize(config);
  }
  internal static void Bind(string folder){
   if(Sync.Armed()||Sync.InGame()||DeskShaders.Busy||Integrations.Installing||Sync.Running(Sync.Targets[0]))
    throw new IOException("Close VODKA and finish the current session before choosing a folder.");
   string path=Integrations.VConfig;
   byte[] original=File.ReadAllBytes(path);
   string before=new System.Text.UTF8Encoding(false,true).GetString(original).TrimStart('\uFEFF');
   string result=Update(before,folder);
   if(result!=before){
    var change=new Sync.Change{Id=0,Before=original,After=Sync.Bytes(result,original.Take(3).SequenceEqual(new byte[]{239,187,191}))};
    Sync.Commit(new List<Sync.Change>{change});
    try{
     Integrations.Scan();
     if(!String.Equals(Integrations.GameDir,Locate(folder),StringComparison.OrdinalIgnoreCase))
      throw new IOException("The selected folder could not be confirmed.");
    }catch{
     if(String.Equals(path,Integrations.VConfig,StringComparison.OrdinalIgnoreCase)&&File.ReadAllBytes(path).SequenceEqual(change.After))
      Sync.Commit(new List<Sync.Change>{new Sync.Change{Id=0,Before=change.After,After=original}});
     Integrations.Scan();throw;
    }
   }else Integrations.Scan();
  }
 }
}
