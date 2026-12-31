using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AppRescueLab {
 // Only exact current-user Windows cache roots and known cache filenames. No contents read.
 internal static class WindowsCache {
  internal const string Thumbnail="winthumb", Crash="wincrash";
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly Regex ThumbNames=new Regex(@"^thumbcache_(?:16|32|48|96|256|768|1280|1920|2560)\.db$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex DumpNames=new Regex(@"^[^\\/:]{1,130}\.exe\.[0-9]{1,10}\.dmp$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  const int ThumbAge=7,DumpAge=30;
  [DllImport("advapi32.dll",SetLastError=true)] static extern uint GetSecurityInfo(SafeFileHandle handle,int objectType,uint flags,out IntPtr owner,IntPtr group,IntPtr dacl,IntPtr sacl,out IntPtr sd);
  [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
  internal static bool Kind(string kind){return kind==Thumbnail||kind==Crash;}
  internal static string Title(string kind){return kind==Thumbnail?"Windows 缩略图缓存":"Windows 崩溃诊断转储";}
  internal static bool SameUserOwner(SafeFileHandle h){
   if(h==null||h.IsInvalid||!DiskAccess.Verified)return false;
   IntPtr owner=IntPtr.Zero,sd=IntPtr.Zero;
   try{
    if(GetSecurityInfo(h,1,1,out owner,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,out sd)!=0||owner==IntPtr.Zero)return false;
    using(var identity=WindowsIdentity.GetCurrent()){return identity.User!=null&&identity.User.Equals(new SecurityIdentifier(owner));}
   }catch{return false;}finally{if(sd!=IntPtr.Zero)LocalFree(sd);}
  }
  static string Local {
   get {
#if RESCUE_TEST
    if(!String.IsNullOrEmpty(FixtureLocal))return DiskScope.Canonical(FixtureLocal);
#endif
    return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));
   }
  }
#if RESCUE_TEST
  internal static string FixtureLocal;
#endif
  static string Root(string kind){
   string local=Local;if(local==null||!Kind(kind))return null;
   return DiskScope.Canonical(Path.Combine(local,kind==Thumbnail?@"Microsoft\Windows\Explorer":"CrashDumps"));
  }
  static bool ExactRoot(CleanRoot root){
   if(root==null||!Kind(root.Kind)||!CI.Equals(DiskScope.Canonical(root.Path),Root(root.Kind))||!DiskScope.IsC(root.Path)||root.Depth!=0)return false;
   if(!String.IsNullOrEmpty(root.DynamicBase)||!String.IsNullOrEmpty(root.ProofExe)||root.InstallStamp.HasValue)return false;
   return root.Kind==Thumbnail?root.AgeDays>=ThumbAge:root.AgeDays>=DumpAge;
  }
  internal static bool Allowed(CleanRoot root){return ExactRoot(root)&&!root.ObserveOnly&&root.Kind==Thumbnail;}
  static bool NameAllowed(CleanRoot root,string path){
   if(!ExactRoot(root)||!DiskScope.IsC(path)||!CI.Equals(Path.GetDirectoryName(path),root.Path))return false;
   string n=Path.GetFileName(path);
   return root.Kind==Thumbnail?ThumbNames.IsMatch(n):DumpNames.IsMatch(n);
  }
  internal static bool FileAllowed(CleanRoot root,string path){return Allowed(root)&&NameAllowed(root,path);}
  static bool Old(DiskCleaner.Stamp f,int age,DateTime now){
   try{return DateTime.FromFileTimeUtc(f.Create)<=now.AddDays(-age)&&DateTime.FromFileTimeUtc(f.Write)<=now.AddDays(-age);}catch{return false;}
  }
  internal static void Append(DiskScan scan,CancellationToken token){
   if(scan==null||scan.Cancelled||!DiskAccess.Verified||token.IsCancellationRequested)return;
   var timer=Stopwatch.StartNew();
   foreach(string kind in new[]{Thumbnail,Crash}){
    if(token.IsCancellationRequested||!DiskAccess.Verified)break;
    string rootPath=Root(kind);if(rootPath==null)continue;
    var c=new DiskCategory{Kind=kind,Name=Title(kind),Drive="C:",Universal=true,Installed=true};
    c.Hint=kind==Thumbnail?"仅识别当前用户可重建的旧缩略图缓存，不清理索引、图标缓存或原始图片。资源管理器正在使用的文件自动跳过；不会结束资源管理器。":"仅统计默认 CrashDumps 中30天以上的应用崩溃转储；诊断数据不能重建，本工具不删除。";
    var root=new CleanRoot(rootPath,kind,kind==Thumbnail?ThumbAge:DumpAge,0){ObserveOnly=kind==Crash};
    int visits=0;var now=DateTime.UtcNow;var seen=new HashSet<string>(CI);
    using(var chain=DiskCleaner.OpenChain(rootPath)){
     if(chain==null)continue;
     try{
      foreach(string raw in Directory.EnumerateFiles(rootPath)){
       if(token.IsCancellationRequested||!DiskAccess.Verified||timer.Elapsed.TotalSeconds>=8||++visits>4096){c.Partial=true;break;}
       string p=DiskScope.Canonical(raw);if(p==null||!NameAllowed(root,p))continue;
       DiskCleaner.Stamp info;
       using(var h=DiskCleaner.OpenObserveFile(p)){
        if(!DiskCleaner.ReadObserveFile(h,p,out info)){c.Skipped++;continue;}
       }
       if(kind==Crash&&!Old(info,DumpAge,now))continue;
       if(!seen.Add(info.Volume+":"+info.Index))continue;
       c.ObservedCount++;c.ObservedBytes+=info.Length;
       if(kind==Crash){c.ReadOnlyCount++;c.ReadOnlyBytes+=info.Length;continue;}
       if(!Old(info,root.AgeDays,now)){c.RecentCount++;c.RecentBytes+=info.Length;continue;}
       using(var h=DiskCleaner.OpenOwnedScanFile(p)){
        DiskCleaner.Stamp locked;
        if(!DiskCleaner.ReadFile(h,p,out locked)||!info.SameFile(locked)||!SameUserOwner(h)||!DiskCleaner.Eligible(p,root,locked,now)){c.Skipped++;c.ReadOnlyCount++;c.ReadOnlyBytes+=info.Length;continue;}
        c.Files.Add(new DiskFile(root,p,locked,chain.Stamps.ToArray()));
       }
      }
     }catch{c.Skipped++;c.Partial=true;}
    }
    if(c.ObservedCount>0||c.Partial){
     c.Roots.Add(root);
     c.Status=kind==Crash?"诊断资料 · 仅统计":c.Files.Count>0?(c.Partial?"可清理 · 分批":"可清理"):c.RecentCount>0?"近期/占用 · 暂无旧项":"正在使用或权限限制 · 仅统计";
     scan.Categories.Add(c);scan.Limited|=c.Partial;
    }
   }
   if(token.IsCancellationRequested){scan.Cancelled=true;foreach(var c in scan.Categories){c.Files.Clear();c.Status="已取消 · 未保留候选";}}
  }
 }
}
