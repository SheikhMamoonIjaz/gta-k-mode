using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

namespace Coast {
 internal static partial class Integrations {
  // Only for a first installation. The publisher owns updates to an existing
  // launcher. Never replace a runtime, profile, cache or save folder.
  static string Unpack(int i,Stream source,string scratch){
   if(i!=0&&i!=1)throw new InvalidOperationException();
   if(Directory.Exists(scratch)||File.Exists(scratch))throw new IOException("The unpack folder is in use.");
   Directory.CreateDirectory(scratch);
   string root=Path.GetFullPath(scratch).TrimEnd('\\')+"\\";
   long bytes=0;
   using(var zip=new ZipArchive(source,ZipArchiveMode.Read,true)){
    if(zip.Entries.Count<2||zip.Entries.Count>4096)throw new InvalidDataException("Unexpected file count.");
    foreach(var entry in zip.Entries){
     string rel=entry.FullName.Replace('/','\\');
     if(rel==""||rel.StartsWith("\\")||rel.Contains(":")||rel.Length>200||rel.Split('\\').Any(s=>
       s==".."||s=="."||s.EndsWith(".")||s.EndsWith(" ")||Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\..*)?$",RegexOptions.IgnoreCase)))
      throw new InvalidDataException("The package contains an invalid filename.");
     string path=Path.GetFullPath(Path.Combine(root,rel));
     if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unexpected extraction path.");
     if(rel.EndsWith("\\"))continue;
     Directory.CreateDirectory(Path.GetDirectoryName(path));
     using(var input=entry.Open())
     using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      byte[] buffer=new byte[65536];int n;
      while((n=input.Read(buffer,0,buffer.Length))>0){
       bytes+=n;if(bytes>1536L*1024*1024)throw new InvalidDataException("Package is too large.");
       output.Write(buffer,0,n);
      }
      if(output.Length!=entry.Length)throw new InvalidDataException("Incomplete package file.");
     }
    }
   }
   var matches=Directory.GetDirectories(scratch).Concat(new[]{scratch}).Where(f=>ValidateFolder(i,f)!="").ToArray();
   if(matches.Length!=1)throw new InvalidDataException("The publisher changed its package layout.");
   return matches[0];
  }
  public static void FirstInstall(int i,Action<string> done){
   Validate(i);
   lock(Gate){
    if(i>1||Locations[i]!=""||Staging[i]||Fetching[i])throw new IOException("Check your launcher folders and wait for downloads.");
    Staging[i]=true;Progress[i]="Verifying package…";
   }
   ThreadPool.QueueUserWorkItem(_=>{
    string result="";
    try{
     if(Playing())throw new OperationCanceledException();
     var c=Fetch(i);Publish(i,c);
     if(!Eligible(i,c)||!IsTag(c.Tag))throw new InvalidDataException("Release unavailable.");
     string file=Dest(i,c);
     string parent=Path.Combine(Sync.Root,"KMode","Apps",KeysForFolder[i]);Directory.CreateDirectory(parent);
     string final=Path.Combine(parent,Number(c.Tag));
     if(Directory.Exists(final))throw new IOException("This version already has a folder. Use Choose folder.");
     string scratch=Path.Combine(parent,"incomplete-"+Guid.NewGuid().ToString("N").Substring(0,10));
     string found;
     using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
      if(stream.Length!=c.Bytes)throw new InvalidDataException();
      using(var sha=SHA256.Create()){
       string hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
       if(!String.Equals(hash,c.Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
      }
      if(Playing())throw new OperationCanceledException();
      stream.Position=0;
      lock(Gate){Progress[i]="Installing…";}
      found=Unpack(i,stream,scratch);
     }
     string exe=Path.Combine(found,i==0?"vodka-launcher.exe":"AmericasLauncher.exe");
     var meta=System.Diagnostics.FileVersionInfo.GetVersionInfo(exe);
     string installed=Regex.Match(meta.ProductVersion??meta.FileVersion??"",@"\d+\.\d+\.\d+").Value;
     if(installed!=Number(c.Tag))throw new InvalidDataException("Package version differs.");
     if(Playing())throw new OperationCanceledException();
     lock(Gate){
      if(Locations[i]!="")throw new IOException("The selected folder changed.");
      Directory.Move(scratch,final);
      SetFolder(i,final+found.Substring(scratch.Length));
     }
    }catch(OperationCanceledException){result="Setup paused for gameplay.";}
     catch(Exception ex){result="Could not install a verified copy. Check the release and your folder. "+ex.Message;}
    finally{lock(Gate){Staging[i]=false;Progress[i]="";}try{done(result);}catch{}}
   });
  }
 }
}
