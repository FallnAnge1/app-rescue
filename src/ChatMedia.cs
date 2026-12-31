using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
namespace AppRescueLab {
 internal sealed class ChatMediaItem {
  internal string Path,Product,Category,Month;
  internal DiskCleaner.Stamp Info;
  internal DiskCleaner.Stamp[] Parents;
 }
 internal sealed class ChatMediaGroup {
  internal string Product,Category,Month,Status;
  internal int ObservedCount,Skipped;
  internal long ObservedBytes;
  internal bool Running;
  internal readonly List<ChatMediaItem> Items=new List<ChatMediaItem>();
  internal int EligibleFiles{get{return Items.Count;}}
  internal long EligibleBytes{get{return Items.Sum(x=>x.Info.Length);}}
 }
 internal sealed class ChatMediaReport {
  internal readonly List<ChatMediaGroup> Groups=new List<ChatMediaGroup>();
  internal bool Cancelled,Limited,Denied;
  internal string Reason;
 }
 // Only narrowly classified, explicitly opt-in chat media. This is NOT a regenerable cache
 // classifier. No file contents read, no business documents/voice/database, no deletion here.
 internal static class ChatMedia {
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly Regex WorkAccount=new Regex(@"^[0-9]{16}$",RegexOptions.CultureInvariant);
  static readonly Regex LegacyAccount=new Regex(@"^(?:wxid_)?[a-zA-Z0-9_-]{4,100}$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex MonthName=new Regex(@"^[0-9]{4}-(0[1-9]|1[0-2])$",RegexOptions.CultureInvariant);
  static readonly string[] RootNames={"WXWork","WeChat Files","xwechat_files"};
  static readonly string[] ConfigValues={"FileSavePath","FileStoragePath","FileStorageDir","FileSaveDir","DataPath","DataDir","DataFolder","DataLocation","UserDataPath","UserDataDir","SavePath","StoragePath","StorageDir"};
  static readonly HashSet<string> RootSkip=new HashSet<string>(new[]{"Windows","Windows.old","Program Files","Program Files (x86)","Users","ProgramData","Recovery","System Volume Information","$Recycle.Bin","PerfLogs","Documents and Settings","OneDrive","Dropbox","iCloudDrive","backup","backups","WindowsApps"},CI);
  sealed class Place {internal string Root,Account,CategoryDir,MonthDir,Product,Category,Month;}
  sealed class Budget {
   internal readonly CancellationToken Token;internal readonly ChatMediaReport Report;internal readonly Stopwatch Watch=Stopwatch.StartNew();
   internal int Visits,Files;internal Action<string> Progress;internal long Next;
   internal Budget(CancellationToken t,ChatMediaReport r,Action<string> p){Token=t;Report=r;Progress=p;}
   internal bool Stop{get{if(Token.IsCancellationRequested){Report.Cancelled=true;return true;}if(Visits>=4000||Files>=70000||Watch.ElapsedMilliseconds>=45000){Report.Limited=true;return true;}return false;}}
   internal void Update(){if(Progress==null||Watch.ElapsedMilliseconds<Next)return;Next=Watch.ElapsedMilliseconds+500;try{Progress("扫描聊天媒体元数据："+Files.ToString(CultureInfo.InvariantCulture)+" 个文件");}catch{}}
  }
#if RESCUE_TEST
  internal static string FixtureRoot;
  internal static bool FixtureClosed=true;
#endif
  static string At(string p,string rel){try{return p==null?null:DiskScope.Canonical(System.IO.Path.Combine(p,rel));}catch{return null;}}
  static string Name(string p){return System.IO.Path.GetFileName(p.TrimEnd('\\'));}
  static string Parent(string p){return System.IO.Path.GetDirectoryName(p);}
  static bool Eq(string a,string b){return CI.Equals(a,b);}
  static bool Owner(string path,bool directory){
   try{var owner=directory?Directory.GetAccessControl(path,AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)):File.GetAccessControl(path,AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));return owner!=null&&Eq(owner.Value,PrivilegePolicy.Self.Sid);}catch{return false;}
  }
  static bool OwnedDir(string p){if(p==null)return false;using(var chain=DiskCleaner.OpenChain(p))return chain!=null&&Owner(p,true);}
  static bool HasDir(string p){if(p==null)return false;using(var chain=DiskCleaner.OpenChain(p))return chain!=null;}
  static string Product(string root){var n=Name(root);return Eq(n,"WXWork")?"wxwork":Eq(n,"WeChat Files")||Eq(n,"xwechat_files")?"weixin":null;}
  internal static bool Closed(string product,string root){
#if RESCUE_TEST
   if(FixtureRoot!=null&&Eq(DiskCleaner.Canonical(FixtureRoot),root))return FixtureClosed;
#endif
   if(!DiskCleaner.BrowserClosed(product))return false;
   // Former versions have separate utility/player/browser processes; conservatively fail closed if active.
   string[] extra=product=="weixin"?new[]{"WeChatUtility","WeChatPlayer","WeChatWeb","WeChatBrowser","WeixinAppEx"}:new[]{"WeWork","WeWorkWeb","WXWorkHelper","WXWorkApp"};
   try{foreach(var n in extra){var ps=Process.GetProcessesByName(n);try{if(ps.Length>0)return false;}finally{foreach(var p in ps)p.Dispose();}}return true;}catch{return false;}
  }
  static List<string> ConfiguredRoots(){
   var list=new List<string>();
   foreach(var k in new[]{@"Software\Tencent\WeChat",@"Software\Tencent\Weixin",@"Software\Tencent\WXWork"})try{using(var sub=Registry.CurrentUser.OpenSubKey(k,false)){if(sub==null)continue;foreach(var n in ConfigValues){var v=sub.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    if(String.IsNullOrWhiteSpace(v))continue;var p=DiskScope.Canonical(v.Trim().Trim('"'));if(p==null||p.Length<=3)continue;
    if(RootNames.Any(x=>Eq(x,Name(p))))list.Add(p);
    else foreach(var x in RootNames){var a=At(p,x);if(a!=null)list.Add(a);}
   }}}catch{}
   return list.Distinct(CI).ToList();
  }
  static List<string> RootCandidates(Budget b,bool allParents){
   var roots=new HashSet<string>(CI);
#if RESCUE_TEST
   if(FixtureRoot!=null){var f=DiskScope.Canonical(FixtureRoot);if(f!=null&&RootNames.Any(x=>Eq(x,Name(f))))roots.Add(f);return roots.ToList();}
#endif
   foreach(var folder in new[]{Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData}){
    var p=DiskScope.Canonical(Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify));if(p==null)continue;
    foreach(var n in RootNames){var root=At(p,n);if(root!=null)roots.Add(root);if(folder==Environment.SpecialFolder.LocalApplicationData||folder==Environment.SpecialFolder.ApplicationData){var t=At(p,@"Tencent\"+n);if(t!=null)roots.Add(t);}}
   }
   foreach(var p in ConfiguredRoots())roots.Add(p);
   foreach(var n in RootNames){var p=At(DiskScope.Root,n);if(p!=null)roots.Add(p);}
   if(allParents)using(var chain=DiskCleaner.OpenChain(DiskScope.Root)){
    if(chain!=null)try{int count=0;foreach(var raw in Directory.EnumerateDirectories(DiskScope.Root)){
      if(b!=null&&b.Stop)break;if(++count>180){if(b!=null)b.Report.Limited=true;break;}
      var p=DiskScope.Canonical(raw);if(p==null||RootSkip.Contains(Name(p))||Name(p).StartsWith("$",StringComparison.Ordinal)||Name(p).StartsWith(".",StringComparison.Ordinal))continue;
      // Probe only named app data roots immediately underneath a locally owned directory.
      if(!OwnedDir(p))continue;foreach(var n in RootNames){var q=At(p,n);if(q!=null)roots.Add(q);}
    }}catch{}
   }
   return roots.ToList();
  }
  static bool ApprovedRoot(string root){
   if(root==null||Product(root)==null||!OwnedDir(root))return false;
#if RESCUE_TEST
   if(FixtureRoot!=null)return Eq(DiskCleaner.Canonical(FixtureRoot),root);
#endif
   if(RootCandidates(null,false).Contains(root,CI))return true;
   var p=Parent(root);
   // A user-created immediate C: data container, never an application install/system folder.
   return p!=null&&!Eq(p,DiskScope.Root)&&Eq(Parent(p),DiskScope.Root)&&!RootSkip.Contains(Name(p))&&!Name(p).StartsWith("$",StringComparison.Ordinal)&&!Name(p).StartsWith(".",StringComparison.Ordinal)&&OwnedDir(p);
  }
  static bool OldMonth(string text,DateTime utc){
   DateTime t;
   try{return MonthName.IsMatch(text)&&DateTime.TryParseExact(text,"yyyy-MM",CultureInfo.InvariantCulture,DateTimeStyles.None,out t)&&t.AddMonths(1).ToUniversalTime()<utc.AddDays(-30);}catch{return false;}
  }
  static bool Age(DiskCleaner.Stamp x,DateTime now){try{return x.Create>0&&x.Write>0&&DateTime.FromFileTimeUtc(x.Create)<now.AddDays(-30)&&DateTime.FromFileTimeUtc(x.Write)<now.AddDays(-30);}catch{return false;}}
  static bool MediaExtension(string path,string category){
   string x=System.IO.Path.GetExtension(path);
   return category=="image"?(Eq(x,".jpg")||Eq(x,".jpeg")||Eq(x,".png")):category=="video"&&Eq(x,".mp4");
  }
  static bool SafeStamp(DiskCleaner.Stamp x){const uint forbidden=1|4|16|64|1024|4096;return x.Length>0&&x.Index!=0&&x.Links==1&&(x.Attributes&forbidden)==0;}
  static bool Account(string root,string acct,string product){
   if(!Eq(Parent(acct),root)||!OwnedDir(acct))return false;
   if(product=="wxwork")return WorkAccount.IsMatch(Name(acct))&&HasDir(At(acct,"Data"))&&OwnedDir(At(acct,"Cache"));
   // Legacy layout only. The newer xwechat_files structures are observed by ProtectedData,
   // not classified here without a confirmed date/media-level format.
   return Eq(Name(root),"WeChat Files")&&LegacyAccount.IsMatch(Name(acct))&&HasDir(At(acct,"Msg"))&&OwnedDir(At(acct,"FileStorage"));
  }
  static bool Classify(string path,string prod,string cat,string month,out Place place){
   place=null;
   var p=DiskScope.Canonical(path);if(p==null||!Eq(p,path)||!MediaExtension(p,cat)||!MonthName.IsMatch(month??""))return false;
   var m=Parent(p);if(m==null||!Eq(Name(m),month))return false;
   var dir=Parent(m);if(dir==null||!Eq(Name(dir),cat=="image"?"Image":"Video"))return false;
   var bucket=Parent(dir);if(bucket==null||!Eq(Name(bucket),prod=="wxwork"?"Cache":"FileStorage"))return false;
   var acct=Parent(bucket);var root=acct==null?null:Parent(acct);
   if(root==null||!Eq(Product(root),prod)||!ApprovedRoot(root)||!Account(root,acct,prod)||!OwnedDir(dir)||!OwnedDir(m))return false;
   place=new Place{Root=root,Account=acct,CategoryDir=dir,MonthDir=m,Product=prod,Category=cat,Month=month};return true;
  }
  // Allowed is intentionally valid for a missing original during restore. Quarantine must
  // verify source/destination identity on held exclusive handles, including source owner.
  internal static bool Allowed(ChatMediaItem item){
   if(item==null||!DiskAccess.Verified||!DiskAccess.InScope||!DiskScope.IsReady()||item.Parents==null)return false;
   try{
    Place p;if(!Classify(item.Path,item.Product,item.Category,item.Month,out p)||!OldMonth(item.Month,DateTime.UtcNow)||!Age(item.Info,DateTime.UtcNow)||!SafeStamp(item.Info)||!Closed(item.Product,p.Root))return false;
    using(var chain=DiskCleaner.OpenChain(p.MonthDir,item.Parents))return chain!=null&&DiskAccess.Verified;
   }catch{return false;}
  }
  static ChatMediaGroup Group(ChatMediaReport r,string prod,string cat,string month,bool running){
   var g=r.Groups.FirstOrDefault(x=>x.Product==prod&&x.Category==cat&&x.Month==month);
   if(g!=null){g.Running|=running;return g;}
   g=new ChatMediaGroup{Product=prod,Category=cat,Month=month,Running=running,Status=""};r.Groups.Add(g);return g;
  }
  static IEnumerable<string> Children(string p,Budget b,int limit){
   var result=new List<string>();
   if(p==null||b.Stop)return result;
   using(var chain=DiskCleaner.OpenChain(p)){
    if(chain==null)return result;
    try{int count=0;foreach(var raw in Directory.EnumerateDirectories(p)){
     if(b.Stop)break;if(++count>limit){b.Report.Limited=true;break;}b.Visits++;
     var s=DiskScope.Canonical(raw);if(s!=null&&Eq(Parent(s),p))result.Add(s);
    }}catch{}
   }
   return result;
  }
  static void ScanMonth(Budget b,string root,string acct,string prod,string cat,string monthDir,bool running,DateTime now,HashSet<string> paths){
   string month=Name(monthDir);if(!MonthName.IsMatch(month))return;
   var group=Group(b.Report,prod,cat,month,running);
   using(var chain=DiskCleaner.OpenChain(monthDir)){
    if(chain==null||!Owner(monthDir,true)){group.Skipped++;return;}
    var parents=chain.Stamps.ToArray();
    try{foreach(var raw in Directory.EnumerateFiles(monthDir)){
     if(b.Stop)break;b.Files++;b.Update();
     string path=DiskScope.Canonical(raw);
     if(path==null||!Eq(Parent(path),monthDir)||!paths.Add(path)||!MediaExtension(path,cat)){group.Skipped++;continue;}
     DiskCleaner.Stamp observed;
     using(var handle=DiskCleaner.OpenObserveFile(path)){
      if(!DiskCleaner.ReadObserveFile(handle,path,out observed)){group.Skipped++;continue;}
     }
     group.ObservedCount++;group.ObservedBytes+=observed.Length;
     if(running||!OldMonth(month,now)||!Age(observed,now)||!SafeStamp(observed))continue;
     using(var h=DiskCleaner.OpenScanFile(path)){
      DiskCleaner.Stamp stamp;
      if(!DiskCleaner.ReadFile(h,path,out stamp)||!stamp.SameFile(observed)||!Owner(path,false)||!Age(stamp,now)||!SafeStamp(stamp)){group.Skipped++;continue;}
      group.Items.Add(new ChatMediaItem{Path=path,Product=prod,Category=cat,Month=month,Info=stamp,Parents=parents});
     }
    }}catch{group.Skipped++;}
   }
  }
  static ChatMediaReport DeniedReport(){return new ChatMediaReport{Denied=true,Reason="未获得已验证普通用户 C 盘扫描权限。"};}
  static ChatMediaReport ScanCore(CancellationToken token,Action<string> progress){
   if(!DiskAccess.Verified||!DiskAccess.InScope||!DiskScope.IsReady())return DeniedReport();
   var r=new ChatMediaReport();var b=new Budget(token,r,progress);var now=DateTime.UtcNow;
   var paths=new HashSet<string>(CI);
   var closed=new Dictionary<string,bool>(CI);
   var found=new HashSet<string>(CI);var modern=new HashSet<string>(CI);
   foreach(var root in RootCandidates(b,true)){
    if(b.Stop)break;if(!ApprovedRoot(root))continue;
    string prod=Product(root);if(prod==null)continue;
    bool running=!Closed(prod,root);
    if(!closed.ContainsKey(prod))closed[prod]=!running;else closed[prod]&=!running;
    if(Eq(Name(root),"xwechat_files")){modern.Add(prod);continue;}
    foreach(var acct in Children(root,b,100)){
     if(b.Stop)break;if(!Account(root,acct,prod))continue;found.Add(prod);
     var bucket=At(acct,prod=="wxwork"?"Cache":"FileStorage");
     foreach(var cat in new[]{"image","video"}){
      var dir=At(bucket,cat=="image"?"Image":"Video");if(!OwnedDir(dir))continue;
      foreach(var month in Children(dir,b,180)){
       if(b.Stop)break;if(!OwnedDir(month))continue;
       ScanMonth(b,root,acct,prod,cat,month,running,now,paths);
      }
     }
    }
    closed[prod]&=Closed(prod,root);
   }
   foreach(var prod in new[]{"weixin","wxwork"}){
    bool ready;bool running=closed.TryGetValue(prod,out ready)&&!ready;
    if(!r.Groups.Any(x=>x.Product==prod)){
     var g=Group(r,prod,"image","—",running);
     g.Status=modern.Contains(prod)?"新版聊天数据格式未验证，仅在受保护资料中统计":found.Contains(prod)?"未发现可分类的C盘日期媒体":"未发现C盘可识别聊天媒体目录";
    }
    foreach(var g in r.Groups.Where(x=>x.Product==prod)){
     if(running||g.Running){g.Running=true;g.Items.Clear();if(g.Month!="—")g.Status="应用运行中，退出后重新扫描";}
     else if(g.Month!="—")g.Status=g.Items.Count>0?"可选旧媒体，非垃圾缓存":g.ObservedCount>0?"未满足安全日期、格式或所有者条件":"未发现可分类媒体";
    }
   }
   // Recheck immediately after all products, which prevents a reopened earlier product
   // from leaving apparently actionable rows. A later move independently rechecks again.
   foreach(var g in r.Groups.Where(x=>x.Items.Count>0).ToList()){
    var f=g.Items[0];Place p;
    if(!Classify(f.Path,f.Product,f.Category,f.Month,out p)||!Closed(f.Product,p.Root)){
     g.Running=true;g.Items.Clear();g.Status="应用状态或目录变化，重新扫描";
    }
   }
   if(token.IsCancellationRequested){r.Cancelled=true;foreach(var g in r.Groups)g.Items.Clear();}
   if(!DiskAccess.Verified)return DeniedReport();
   if(r.Limited)r.Reason="达到扫描上限，仅部分统计；可重新扫描。";
   if(r.Cancelled)r.Reason="扫描已取消，不生成候选。";
   return r;
  }
  internal static ChatMediaReport Scan(CancellationToken token,Action<string> progress=null){
   return DiskAccess.Execute(()=>ScanCore(token,progress),()=>DeniedReport());
  }
#if RESCUE_TEST
  internal static bool AgeFixture(DiskCleaner.Stamp x,DateTime now){return Age(x,now);}
  internal static bool MonthFixture(string m,DateTime now){return OldMonth(m,now);}
#endif
 }
}


