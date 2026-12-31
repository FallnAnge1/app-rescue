using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace AppRescueLab {
 // Synchronous, thread-bound lease. Only the chat scanner and confirmed chat cleanup enter it.
 internal static class ChatDrives {
  [ThreadStatic]static HashSet<string> drives;
  sealed class Lease:IDisposable {
   readonly HashSet<string> previous=drives;
   internal Lease(bool enable){
    drives=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if(!enable||!DiskAccess.InScope||!DiskAccess.Verified)return;
    foreach(var drive in DriveInfo.GetDrives()){
     try{if(drive.DriveType==DriveType.Fixed&&drive.IsReady&&drive.Name.Length==3)drives.Add(drive.Name);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
   }
   public void Dispose(){drives=previous;}
  }
  internal static IDisposable Enter(bool enabled){return new Lease(enabled);}
  internal static bool Allows(string p){return DiskAccess.InScope&&drives!=null&&p!=null&&p.Length>=3&&drives.Contains(p.Substring(0,3));}
  internal static IEnumerable<string> Volumes{get{return drives.OrderBy(x=>x);}}
  internal static bool SnapshotEntry(DiskScan s,DiskCategory c){
   if(!s.ChatMode||!c.ChatOnly44||!s.ChatDrives44.Contains(c.Drive,StringComparer.OrdinalIgnoreCase)||c.Roots.Count==0)return false;
   var roots=new HashSet<string>(c.Roots.Select(r=>r.Path),StringComparer.OrdinalIgnoreCase);
   return roots.All(p=>p.StartsWith(c.Drive+"\\",StringComparison.OrdinalIgnoreCase)&&s.ChatPaths44.Any(root=>DiskCleaner.Under(p,root)))&&
    c.Files.All(f=>f.Extra!=null&&f.Extra.Chat&&roots.Contains(f.Extra.Dir)&&roots.Contains(f.Root.Path)&&DiskCleaner.Under(f.Path,f.Extra.Dir));
  }
 }
 internal static partial class ProtectedData {
  static readonly string[] ChatNames44={"WXWork","WeChat Files","xwechat_files"};
  static bool Recognized44(string path){return path!=null&&path.Length>3&&ChatNames44.Contains(Name(path),CI);}
  static bool PathAllowed44(string p){
   if(!ChatDrives.Allows(p))return false;
   var parts=p.Substring(3).Split('\\');
   if(parts.Length>0&&Eq(parts[0],"Users")){
    string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    if(!Eq(p,home)&&!DiskCleaner.Under(p,home))return false;
   }
   return !parts.Any(s=>s.StartsWith("$")||s.StartsWith(".")||(!Eq(s,"Users")&&RootSkip.Contains(s)));
  }
  // A selected parent, app folder or account subfolder must resolve to a known product layout.
  internal static List<string> Resolve44(string input){
   var candidates=new HashSet<string>(CI);
   var p=DiskCleaner.Canonical(input);
   if(p==null||!PathAllowed44(p))return candidates.ToList();
   for(string cur=p;cur!=null&&cur.Length>3;cur=Path.GetDirectoryName(cur)){
    if(Recognized44(cur)){candidates.Add(cur);break;}
   }
   if(candidates.Count==0)foreach(string name in ChatNames44){
    var child=At(p,name);if(child!=null)candidates.Add(child);
   }
   return candidates.Where(x=>SafeDirectory(x)&&Buckets43(x).Any()).ToList();
  }
  internal static List<string> Locate44(DiskScan s,CancellationToken token,string[] manual,Action<string> progress){
   var found=new HashSet<string>(CI);
   Action<string> add=p=>{token.ThrowIfCancellationRequested();foreach(var path in Resolve44(p))found.Add(path);};
   if(manual!=null)foreach(var p in manual)add(p);
   foreach(var p in ConfiguredPaths())add(p);
   foreach(var folder in new[]{Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.LocalApplicationData}){
    var p=DiskCleaner.Canonical(Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify));
    if(p!=null){add(p);add(At(p,"Tencent"));}
   }
   foreach(var volume in ChatDrives.Volumes){
    token.ThrowIfCancellationRequested();s.ChatDrives44.Add(volume.Substring(0,2));
    if(progress!=null)progress("查找 "+volume.Substring(0,2)+" 微信和企业微信目录…");
    var queue=new Queue<Tuple<string,int>>();queue.Enqueue(Tuple.Create(volume,0));
    var watch=Stopwatch.StartNew();int visits=0;
    while(queue.Count>0){
     token.ThrowIfCancellationRequested();
     if(++visits>1800||watch.ElapsedMilliseconds>5500){s.Limited=true;break;}
     var item=queue.Dequeue();
     using(var chain=DiskCleaner.OpenChain(item.Item1)){
      if(chain==null)continue;
      try{
       int count=0;
       foreach(var d in new DirectoryInfo(item.Item1).EnumerateDirectories()){
        token.ThrowIfCancellationRequested();
        if(++count>900||watch.ElapsedMilliseconds>5500){s.Limited=true;break;}
        if(!SafeChild(d))continue;
        var path=DiskCleaner.Canonical(d.FullName);
        if(path==null||!PathAllowed44(path))continue;
        if(Recognized44(path)){add(path);continue;}
        if(item.Item2<3&&queue.Count<2000)queue.Enqueue(Tuple.Create(path,item.Item2+1));
       }
      }catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
   }
   s.ChatPaths44.AddRange(found.OrderBy(p=>p,CI));
   return s.ChatPaths44;
  }
 }
}
