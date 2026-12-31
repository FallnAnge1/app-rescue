using System;
using System.Collections.Generic;
using System.IO;
namespace AppRescueLab {
 // General cache operations stay on C:. ChatDrives grants a separate chat-only scope. Process and
 // memory engines still use the general Canonical/Guard, so ordinary apps on other drives
 // remain visible and actionable according to the separate process authorization policy.
 internal static class DiskScope {
  internal const string Root=@"C:\";
  internal static bool HasPrefix(string path){return path!=null&&path.Length>=3&&path.StartsWith(Root,StringComparison.OrdinalIgnoreCase);}
  internal static string Canonical(string path){return HasPrefix(path)?DiskCleaner.Canonical(path):null;}
  internal static bool IsC(string path){return Canonical(path)!=null;}
  internal static bool DriveMatches(string drive){return !String.IsNullOrWhiteSpace(drive)&&drive.TrimEnd((char)92).Equals("C:",StringComparison.OrdinalIgnoreCase);}
  internal static bool IsReady(){try{var d=new DriveInfo(Root);return d.DriveType==DriveType.Fixed&&d.IsReady&&d.TotalSize>0;}catch{return false;}}
  // A file open during a disk operation must have had its exact physical parent verified
  // and held against rename, delete and reparse substitution. No opening a C: text alias
  // through a junction first and checking the real drive only afterward.
  [ThreadStatic]static Dictionary<string,int> held;
  internal static void ResetHeld(){if(held!=null)held.Clear();}
  internal static string Hold(string path){
   if(!DiskAccess.InScope)return null;if(!HasPrefix(path)&&!ChatDrives.Allows(path))return null;
   if(held==null)held=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
   int n;held.TryGetValue(path,out n);held[path]=n+1;return path;
  }
  internal static void Release(string path){
   if(path==null||held==null)return;
   int n;if(!held.TryGetValue(path,out n))return;
   if(n<=1)held.Remove(path);else held[path]=n-1;
  }
  internal static bool ParentHeld(string path){
   if(!DiskAccess.InScope)return true;
   string p=DiskCleaner.Canonical(path);if(p==null||p.Length<=3||held==null)return false;
   string parent=Path.GetDirectoryName(p);return parent!=null&&held.ContainsKey(parent);
  }
  internal static DiskScan FilterSnapshot(DiskScan scan){
   if(scan==null)return scan;
   scan.Drives=scan.Drives.FindAll(d=>DriveMatches(d.Drive));
   scan.Categories=scan.Categories.FindAll(c=>ChatDrives.SnapshotEntry(scan,c)||(String.IsNullOrWhiteSpace(c.Drive)||c.Drive=="—"||System.Linq.Enumerable.All(c.Drive.Split('/'),x=>DriveMatches(x)))&&System.Linq.Enumerable.All(c.Roots,x=>IsC(x.Path))&&System.Linq.Enumerable.All(c.Files,x=>IsC(x.Path)&&IsC(x.Root.Path)));
   if(scan.Deep!=null){
    scan.Deep.Drives.RemoveAll(d=>!DriveMatches(d));
    scan.Deep.Findings.RemoveAll(f=>!DriveMatches(f.Drive)||!IsC(f.Path));
    foreach(var key in new List<string>(scan.Deep.DriveDirectories.Keys))if(!DriveMatches(key))scan.Deep.DriveDirectories.Remove(key);
   }
   if(scan.DataUsage!=null)scan.DataUsage.Groups.RemoveAll(g=>!DriveMatches(g.Drive)||!System.Linq.Enumerable.All(g.Roots,x=>IsC(x)));
   return scan;
  } }
}
