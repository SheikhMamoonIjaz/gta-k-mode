using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Coast {
 // Stage beside each destination for an atomic final rename, even when the
 // backup folder is on a different volume. Null sources retire obsolete files.
 internal static class FileBatch {
  internal static string Local(string folder,string relative){
   string root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
   var dest=Path.GetFullPath(Path.Combine(root,relative));
   if(root.StartsWith(@"\\")||!dest.StartsWith(root,StringComparison.OrdinalIgnoreCase)||relative.Contains(":")||Path.IsPathRooted(relative))
    throw new IOException("Choose a local installation folder.");
   for(string at=dest;at!=null;at=Path.GetDirectoryName(at)){
    if((Directory.Exists(at)||File.Exists(at))&&(File.GetAttributes(at)&FileAttributes.ReparsePoint)!=0)
     throw new IOException("This installation uses a linked folder. Use the publisher’s installer.");
   }
   return dest;
  }
  static byte[] Hash(string path){
   using(var f=File.OpenRead(path))using(var sha=SHA256.Create())return sha.ComputeHash(f);
  }
  static void Copy(string from,string to){
   Directory.CreateDirectory(Path.GetDirectoryName(to));
   File.Copy(from,to);
   if(!Hash(from).SequenceEqual(Hash(to)))throw new IOException("Copy verification failed.");
  }
  internal static void Apply(string folder,string backup,Dictionary<string,string> files,Action ready,Action verify){
   var pending=new List<string>();
   var done=new Stack<string>();
   string tmp="."+Guid.NewGuid().ToString("N").Substring(0,12)+".tmp";
   if(Directory.Exists(backup))throw new IOException("Backup already exists.");
   Directory.CreateDirectory(backup);
   try{
    foreach(var item in files){
     string path=Local(folder,item.Key);
     if(File.Exists(path))Copy(path,Local(backup,item.Key));
     if(item.Value!=null){pending.Add(path+tmp);Copy(item.Value,path+tmp);}
    }
    File.WriteAllLines(Path.Combine(backup,"files.txt"),files.Keys);
    ready();
    foreach(var item in files){
     string path=Local(folder,item.Key),prior=Local(backup,item.Key);
     if(File.Exists(path)!=File.Exists(prior)||File.Exists(path)&&!Hash(path).SequenceEqual(Hash(prior)))
      throw new IOException("The installation changed. Please retry.");
     if(item.Value==null)File.Delete(path);
     else if(File.Exists(path))File.Replace(path+tmp,path,null);
     else File.Move(path+tmp,path);
     done.Push(item.Key);
    }
    verify();
    File.WriteAllText(Path.Combine(backup,"complete.txt"),DateTime.UtcNow.ToString("o"));
   }catch{
    bool failed=false;
    foreach(var rel in done)try{
     string path=Local(folder,rel),prior=Local(backup,rel);
     if(!File.Exists(prior))File.Delete(path);
     else{
      Copy(prior,path+tmp);
      if(File.Exists(path))File.Replace(path+tmp,path,null);else File.Move(path+tmp,path);
     }
    }catch{failed=true;}
    if(failed)throw new IOException("Restore incomplete. Check the backup in "+backup);
    throw;
   }finally{
    foreach(var path in pending)try{File.Delete(path);}catch{}
   }
  }
 }
}
