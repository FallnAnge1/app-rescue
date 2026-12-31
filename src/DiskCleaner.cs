using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AppRescueLab {
 internal sealed class DiskSpace {
  internal string Drive; internal long Total,Available;
 }
 internal sealed class CleanRoot {
  internal readonly string Path,Kind;internal bool ObserveOnly,UnknownFormatFolder;internal string ObserveReason,DynamicBase,ProofExe;internal DiskCleaner.Stamp? InstallStamp;
  internal readonly int AgeDays,Depth;
#if RESCUE_TEST
  internal bool TestFixture,TestPlatform,TestExternalIdentity;
#endif
  internal CleanRoot(string path,string kind,int age,int depth){Path=path;Kind=kind;AgeDays=age;Depth=depth;}
 }
 internal sealed class DiskFile {
  internal Batch42 Extra;internal readonly CleanRoot Root;
  internal readonly string Path;
  internal readonly DiskCleaner.Stamp Info;
  internal readonly DiskCleaner.Stamp[] Parents;
  internal DiskFile(CleanRoot root,string path,DiskCleaner.Stamp stamp,DiskCleaner.Stamp[] parents){Root=root;Path=path;Info=stamp;Parents=parents;}
  internal long Bytes{get{return Info.Length;}}
 }
 internal sealed class DiskCategory{
  internal bool ChatOnly44;internal string Kind,Name,Drive,Status;internal List<CleanRoot> Roots=new List<CleanRoot>();internal List<DiskFile> Files=new List<DiskFile>();
  internal int Skipped,ObservedCount,ReadOnlyCount,RecentCount,UnknownFormatCount;internal long ObservedBytes,ReadOnlyBytes,RecentBytes;internal bool Running,Installed,Partial,PartialReady,Universal;internal string Activity,Hint;internal int DisplayCount{get{return Math.Max(ObservedCount,Files.Count);}}internal long DisplayBytes{get{return Math.Max(ObservedBytes,Bytes);}}internal long Bytes{get{return Files.Sum(f=>f.Bytes);}}
 }
 internal sealed class DiskScan{
  internal bool ChatMode;internal readonly List<string> ChatDrives44=new List<string>(),ChatPaths44=new List<string>();internal List<DiskSpace> Drives=new List<DiskSpace>();internal List<DiskCategory> Categories=new List<DiskCategory>();internal bool Cancelled,Limited,DiskAccessDenied;internal string AccessReason;internal DateTime Time;internal DeepReport Deep;internal DataUsageReport DataUsage;
  internal int Count{get{return Categories.Sum(c=>c.Files.Count);}}
  internal long Bytes{get{return Categories.Sum(c=>c.Bytes);}}
  internal int ObservedCount{get{return Categories.Sum(c=>c.DisplayCount);}}internal long ObservedBytes{get{return Categories.Sum(c=>c.DisplayBytes);}}
 }
 internal sealed class DiskSelection {
  internal bool ConfirmedChat;internal readonly DiskCategory[] Groups;internal readonly DiskFile[] Files;
  internal DiskSelection(IEnumerable<DiskCategory> groups){Groups=groups.Where(g=>g.Files.Count>0&&!g.Running).ToArray();Files=Groups.SelectMany(g=>g.Files).ToArray();}
  internal long Bytes{get{return Files.Sum(f=>f.Bytes);}}
 }
 internal sealed class DiskOutcome{
  internal string Path,Kind,Reason;internal long Bytes;internal bool Deleted;
 }
 internal sealed class DiskResult{
  internal readonly List<DiskOutcome> Outcomes=new List<DiskOutcome>();internal bool Cancelled,Limited,DiskAccessDenied;internal string AccessReason;
  internal int Deleted{get{return Outcomes.Count(e=>e.Deleted);}}internal int Skipped{get{return Outcomes.Count(e=>!e.Deleted);}}internal long Bytes{get{return Outcomes.Where(e=>e.Deleted).Sum(e=>e.Bytes);}}
  internal int Requested;internal long? BeforeAvailable;
  internal List<DiskSpace> Drives;
  internal List<string> Report(){
   var lines=new List<string>{"已核实删除 "+Deleted+" 个文件 · 文件大小 "+DiskCleaner.Fmt(Bytes)+"；跳过/失败 "+Skipped+" 个；未处理 "+Math.Max(0,Requested-Outcomes.Count)+" 个。","文件大小为逻辑大小，不保证磁盘可用空间增加相同数值。"+(Cancelled?"操作已取消。":Limited?"已到安全时限。":"")};
   var after=Drives==null?null:Drives.FirstOrDefault(d=>DiskScope.DriveMatches(d.Drive));if(BeforeAvailable.HasValue&&after!=null){long delta=after.Available-BeforeAvailable.Value;lines.Add("C盘可用空间观察：清理前 "+DiskCleaner.Fmt(BeforeAvailable.Value)+"；清理后 "+DiskCleaner.Fmt(after.Available)+"；变化 "+(delta<0?"−":"+")+DiskCleaner.Fmt(Math.Abs(delta))+"。该变化包含同期其它程序的磁盘活动，不等于本工具释放量。");}foreach(var volume in Outcomes.Where(x=>x.Deleted).GroupBy(x=>Path.GetPathRoot(x.Path)))lines.Add(volume.Key+" 已删除 "+volume.Count()+" 个文件 · "+DiskCleaner.Fmt(volume.Sum(x=>x.Bytes)));foreach(var group in Outcomes.GroupBy(x=>x.Kind)){
    lines.Add(DiskCleaner.Title(group.Key)+"：已删除 "+group.Count(x=>x.Deleted)+" · "+DiskCleaner.Fmt(group.Where(x=>x.Deleted).Sum(x=>x.Bytes))+"；跳过/失败 "+group.Count(x=>!x.Deleted));
    foreach(var reason in group.Where(x=>!x.Deleted).GroupBy(x=>x.Reason))lines.Add("  "+reason.Key+"："+reason.Count()+" 个");
   }
   foreach(var e in Outcomes.Where(x=>!x.Deleted).Take(30))lines.Add(e.Reason+" · "+e.Path);
   if(Skipped>30)lines.Add("以上列出前 30 个跳过/失败路径，计数包含全部。");
   return lines;
  }
 }
 internal static partial class DiskCleaner {
  const uint AttrDirectory=0x10,AttrReparse=0x400,AttrOffline=0x1000,AttrReadOnly=1,AttrSystem=4,AttrDevice=0x40;
  const uint ReadData=1,ReadAttr=0x80,DeleteAccess=0x10000,ShareRead=1,ShareWrite=2,ShareDelete=4,OpenExisting=3,BackupSemantics=0x02000000,OpenReparse=0x00200000;
  const int MaxFiles=8000,MaxVisits=30000,MaxDirs=1800;
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly Regex ChromiumProfile=new Regex(@"^(Default|Profile [0-9]{1,5})$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex FirefoxProfile=new Regex(@"^[a-z0-9_-]{5,40}\.[a-z0-9._-]{1,60}$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  [StructLayout(LayoutKind.Sequential)] struct NativeStamp{public uint Attributes,CLow,CHigh,ALow,AHigh,WLow,WHigh,Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;}
  [StructLayout(LayoutKind.Sequential)] struct Disposition{[MarshalAs(UnmanagedType.U1)]public bool DeleteFile;}
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr sa,uint disposition,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle file,out NativeStamp info);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern uint GetFinalPathNameByHandleW(SafeFileHandle file,StringBuilder path,uint size,uint flags);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,ref Disposition data,uint size);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint GetDriveTypeW(string path);
  internal struct Stamp{
   internal uint Attributes,Volume,Links;
   internal ulong Index;
   internal long Create,Write,Length;
   internal bool SameIdentity(Stamp b){return Volume==b.Volume&&Index==b.Index&&Index!=0&&Create==b.Create&&((Attributes&AttrDirectory)==(b.Attributes&AttrDirectory));}
   internal bool SameFile(Stamp b){return SameIdentity(b)&&Write==b.Write&&Length==b.Length&&Attributes==b.Attributes&&Links==1&&b.Links==1;}
  }
  internal sealed class DirChain:IDisposable {
   internal readonly List<SafeFileHandle> Handles=new List<SafeFileHandle>();
   internal readonly List<Stamp> Stamps=new List<Stamp>();internal string ScopePath;
   public void Dispose(){for(int i=Handles.Count-1;i>=0;i--)Handles[i].Dispose();Handles.Clear();DiskScope.Release(ScopePath);ScopePath=null;}
  }
  sealed class Budget {
   readonly Stopwatch Clock=Stopwatch.StartNew();internal readonly CancellationToken Token;internal int Files,Visits,Dirs;internal bool Limited,SliceLimited;long sliceStart=-1;
   internal Budget(CancellationToken token){Token=token;}
   internal void BeginCategory(){sliceStart=Clock.ElapsedMilliseconds;SliceLimited=false;}
   internal bool GlobalStop{get{if(Token.IsCancellationRequested)return true;if(Clock.Elapsed.TotalSeconds>=32||Files>=MaxFiles||Visits>=MaxVisits||Dirs>=MaxDirs)Limited=true;return Limited;}}
   internal bool Stop{get{if(GlobalStop)return true;if(sliceStart>=0&&Clock.ElapsedMilliseconds-sliceStart>=8500)SliceLimited=true;return SliceLimited;}}
  }
  static long Join(uint high,uint low){return unchecked((long)(((ulong)high<<32)|low));}
  static bool ReadStamp(SafeFileHandle f,out Stamp result){
   result=new Stamp();NativeStamp s;if(f==null||f.IsInvalid||!GetFileInformationByHandle(f,out s))return false;
   result=new Stamp{Attributes=s.Attributes,Volume=s.Volume,Links=s.Links,Index=((ulong)s.IndexHigh<<32)|s.IndexLow,Create=Join(s.CHigh,s.CLow),Write=Join(s.WHigh,s.WLow),Length=Join(s.SizeHigh,s.SizeLow)};
   return result.Index!=0&&result.Create>=0&&result.Write>=0&&result.Length>=0;
  }
  // Fixed local drive, canonical DOS path, no ADS, UNC/device/relative paths, dots/space aliases or long paths.
  internal static string Canonical(string input){
   // General process-path helper remains unrestricted outside the synchronous disk scope.
   if(DiskAccess.InScope&&!DiskScope.HasPrefix(input)&&!ChatDrives.Allows(input))return null;
   try{
    if(String.IsNullOrWhiteSpace(input)||input.Length>240||input.Length<3||input[1]!=':'||input[2]!='\\'||!Char.IsLetter(input[0])||input.IndexOf(':',2)>=0||input.IndexOf('/')>=0)return null;
    string full=Path.GetFullPath(input),drive=Path.GetPathRoot(full);
    if(!CI.Equals(full.TrimEnd('\\'),input.TrimEnd('\\'))||drive.Length!=3||GetDriveTypeW(drive)!=3)return null;
    foreach(string c in full.Substring(3).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
     if(c=="."||c==".."||c.EndsWith(".")||c.EndsWith(" ")||c.Any(x=>Char.IsControl(x))||c.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
     string stem=c.Split('.')[0];if(new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(stem,CI))return null;
    }
    return full.Length==3?full:full.TrimEnd('\\');
   }catch{return null;}
  }
  internal static bool Under(string child,string dir){return child!=null&&dir!=null&&child.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
  static bool SamePath(SafeFileHandle h,string expected){
   var b=new StringBuilder(1024);uint n=GetFinalPathNameByHandleW(h,b,(uint)b.Capacity,0);if(n==0||n>=b.Capacity)return false;
   string value=b.ToString();if(!value.StartsWith(@"\\?\",StringComparison.Ordinal)||value.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase))return false;
   return CI.Equals(Canonical(value.Substring(4)),expected);
  }
  // Hold each physical ancestor against rename/delete for the lifetime of the file operation.
  // All directories are opened without following the final reparse point.
  internal static DirChain OpenChain(string dir,Stamp[] expected=null){
   var normalized=Canonical(dir);if(normalized==null)return null;
   DirChain chain=new DirChain();try{
    string drive=Path.GetPathRoot(normalized),current=drive;var parts=normalized.Substring(3).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries);var names=new List<string>{drive};
    foreach(var part in parts){current=Path.Combine(current,part);names.Add(current);}
    if(expected!=null&&names.Count!=expected.Length)return null;
    for(int i=0;i<names.Count;i++){
     var h=CreateFileW(names[i],ReadAttr,ShareRead|ShareWrite,IntPtr.Zero,OpenExisting,BackupSemantics|OpenReparse,IntPtr.Zero);
     if(h.IsInvalid){h.Dispose();return null;}chain.Handles.Add(h);Stamp info;
     if(!ReadStamp(h,out info)||(info.Attributes&AttrDirectory)==0||(info.Attributes&(AttrReparse|AttrOffline|AttrDevice))!=0||!SamePath(h,names[i])||(expected!=null&&!expected[i].SameIdentity(info)))return null;
     chain.Stamps.Add(info);
    }
    var complete=chain;complete.ScopePath=DiskScope.Hold(normalized);chain=null;return complete;
   }catch{return null;}finally{if(chain!=null)chain.Dispose();}
  }
  // Metadata-only handle for additional full-disk observations. Never grants deletion access.
  internal static SafeFileHandle OpenObserveFile(string path){if(!DiskScope.ParentHeld(path))return new SafeFileHandle(new IntPtr(-1),true);return CreateFileW(path,ReadAttr,ShareRead|ShareWrite|ShareDelete,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero);}
  internal static bool ReadObserveFile(SafeFileHandle h,string path,out Stamp info){return ReadStamp(h,out info)&&(info.Attributes&(AttrDirectory|AttrReparse|AttrOffline|AttrSystem|AttrDevice))==0&&info.Links==1&&SamePath(h,path);}
  internal static SafeFileHandle OpenScanFile(string path){if(!DiskScope.ParentHeld(path))return new SafeFileHandle(new IntPtr(-1),true);return CreateFileW(path,ReadAttr|ReadData,0,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero);}
  internal static SafeFileHandle OpenOwnedScanFile(string path){if(!DiskScope.ParentHeld(path))return new SafeFileHandle(new IntPtr(-1),true);return CreateFileW(path,ReadAttr|ReadData|0x20000,0,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero);}
  internal static bool ReadFile(SafeFileHandle h,string path,out Stamp info){
   return ReadStamp(h,out info)&&(info.Attributes&(AttrDirectory|AttrReparse|AttrOffline|AttrReadOnly|AttrSystem|AttrDevice))==0&&info.Links==1&&SamePath(h,path);
  }
  internal static bool Eligible(string file,CleanRoot root,Stamp info,DateTime now){
   if(!Under(file,root.Path)||info.Write<=0||info.Create<=0)return false;
   // Explicitly require temporary filename extensions rather than all user's temporary-directory contents.
   if(root.Kind=="temp"&&!new[]{".tmp",".temp"}.Contains(Path.GetExtension(file),CI))return false;
   if(!CandidatePath(file,root))return false;
   try{return DateTime.FromFileTimeUtc(info.Write)<=now.AddDays(-root.AgeDays)&&DateTime.FromFileTimeUtc(info.Create)<=now.AddDays(-root.AgeDays);}catch{return false;}
  }
  internal static string Fmt(long bytes){if(bytes<1024)return bytes+" B";if(bytes<1024L*1024)return (bytes/1024d).ToString("0.0")+" KB";if(bytes<1024L*1024*1024)return (bytes/1048576d).ToString("0.0")+" MB";return (bytes/1073741824d).ToString("0.00")+" GB";}
  internal static string Title(string kind){if(kind.StartsWith("43:"))return kind.Substring(3);if(WindowsCache.Kind(kind))return WindowsCache.Title(kind);switch(kind){case "winshader":return "Windows DirectX 缓存";case "qq":return "QQ 网页缓存";case "brave":return "Brave 浏览器缓存";case "opera":return "Opera 浏览器缓存";case "vivaldi":return "Vivaldi 浏览器缓存";case "qqbrowser":return "QQ浏览器缓存";case "360browser":return "360浏览器缓存";case "temp":return "用户临时文件";case "chrome":return "Chrome 浏览器缓存";case "edge":return "Edge 浏览器缓存";case "firefox":return "Firefox 浏览器缓存";case "qianniu":return "千牛工作台缓存";case "douyin":return "抖店 / 飞鸽缓存";case "pdd":return "拼多多商家工作台缓存";case "weixin":return "微信缓存（网页/图形）";case "wxwork":return "企业微信缓存（网页/图形）";case "jingmai":return "京麦应用缓存";default:return "缓存";}}
  static string[] BrowserNames(string kind){switch(kind){case "codex42":return new[]{"Codex.exe","codex-code-mode-host.exe"};case "wps42":return new[]{"wps.exe","et.exe","wpp.exe","wpscloudsvr.exe","wpscenter.exe","wpscef.exe","wpspdf.exe","wpsrenderer.exe","kcef.exe","kdocs.exe"};case "deep42":return new[]{"DeepSeek.exe","dsh-desktop.exe","DeepSeek Chat.exe"};case "clash42":return new[]{"clash-verge.exe","msedgewebview2.exe"};case "chrome":return new[]{"chrome.exe","chrome_proxy.exe"};case "edge":return new[]{"msedge.exe","msedge_proxy.exe","msedgewebview2.exe"};case "firefox":return new[]{"firefox.exe","plugin-container.exe"};case "qianniu":return new[]{"AliWorkbench.exe","AliRender.exe","AliWangWang.exe","Qianniu.exe","AliIM.exe","AliIMService.exe","AliWorkBenchAssist.exe","AliWorkbenchHelper.exe","windmillworker.exe","WWCmd.exe","QnDownloader.exe","TaobaoTestQuickLoginHelper.exe"};case "douyin":return new[]{"doudian.exe","抖店工作台.exe","DouDianWorkbench.exe","Feige.exe","FeigeWorkbench.exe"};case "pdd":return new[]{"PddWorkbench.exe","pddwebworkbench.exe","PDDWBGd.exe","PddBrowser.exe","PddService.exe","PddCoreService.exe"};case "weixin":return new[]{"Weixin.exe","WeChat.exe","WeChatAppEx.exe","WeChatOCR.exe"};case "wxwork":return new[]{"WXWork.exe","WXWorkWeb.exe","WeChatAppEx.exe","wecom-agent.exe","FlutterPlugins.exe","WXDrive_x64.exe","WeMailNode_x64.exe"};case "jingmai":return new[]{"JMAccountCenter.exe","JingMai.exe","JingMaiBrowser.exe","JMWorkStation.exe","JMCefSubProcess.exe","JdaWorkStation.exe"};case "qq":return new[]{"QQ.exe","QQApp.exe","QQNT.exe","QQProtect.exe"};case "brave":return new[]{"brave.exe"};case "opera":return new[]{"opera.exe","opera_browser.exe"};case "vivaldi":return new[]{"vivaldi.exe"};case "qqbrowser":return new[]{"QQBrowser.exe","QQBrowserService.exe"};case "360browser":return new[]{"360se.exe","360chrome.exe","360chromex.exe"};default:return new string[0];}}
  // Entire system process-name snapshot, not just windows visible to the user. Failure is closed.
  internal static bool BrowserClosed(string kind){
   var names=BrowserNames(kind);if(names.Length==0)return kind=="temp"||kind=="winshader"||kind==WindowsCache.Thumbnail;
   try{
    using(var h=API.CreateToolhelp32Snapshot(2,0)){
     if(h.IsInvalid)return false;var row=new API.PE();row.size=(uint)Marshal.SizeOf(typeof(API.PE));if(!API.Process32First(h,ref row))return false;
     do{if(names.Contains(row.file,CI))return false;}while(API.Process32Next(h,ref row));
     return Marshal.GetLastWin32Error()==18;
    }
   }catch{return false;}
  }
  internal static string ActivityReason(string kind){
   var wanted=BrowserNames(kind);if(wanted.Length==0)return "";
   var found=new HashSet<string>(CI);try{using(var h=API.CreateToolhelp32Snapshot(2,0)){if(h.IsInvalid)return "运行状态无法确认";var row=new API.PE();row.size=(uint)Marshal.SizeOf(typeof(API.PE));if(!API.Process32First(h,ref row))return "运行状态无法确认";do{if(wanted.Contains(row.file,CI))found.Add(row.file);}while(API.Process32Next(h,ref row));if(Marshal.GetLastWin32Error()!=18)return "运行状态无法确认";}}
   catch{return "运行状态无法确认";}
   if(found.Count==0)return "";
   if(kind=="pdd"&&found.All(n=>CI.Equals(n,"PddCoreService.exe")||CI.Equals(n,"PddService.exe")))return "后台守护组件仍运行："+String.Join("、",found);
   return "运行中的组件："+String.Join("、",found.Take(4));
  }
  internal static List<DiskSpace> ReadDisks(){
   var result=new List<DiskSpace>();try{var d=new DriveInfo(DiskScope.Root);if(d.DriveType!=DriveType.Fixed||!d.IsReady)return result;long total=d.TotalSize,available=d.AvailableFreeSpace;if(total>0&&available>=0)result.Add(new DiskSpace{Drive=DiskScope.Root,Total=total,Available=available});}catch{}return result;
  }
  static List<string> Profiles(string parent,Regex rule,Budget budget){
   var result=new List<string>();parent=Canonical(parent);if(parent==null)return result;
   using(var h=OpenChain(parent)){
    if(h==null)return result;
    try{foreach(var path in Directory.EnumerateDirectories(parent)){if(budget.Stop||result.Count>=64){if(result.Count>=64)budget.Limited=true;break;}budget.Visits++;string name=Path.GetFileName(path);if(rule.IsMatch(name)){var safe=Canonical(path);if(safe!=null&&Under(safe,parent))result.Add(safe);}}}catch{}
   }return result;
  }
  static List<DiskCategory> Discover(Budget budget){
   string local=Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));var list=new List<DiskCategory>();
   foreach(string k in new[]{"temp","chrome","edge","firefox"}){
    var c=new DiskCategory{Kind=k,Name=Title(k),Drive=local==null?"—":Path.GetPathRoot(local),Status="未找到安全目录"};list.Add(c);
    if(local==null||budget.Stop)continue;
    if(!BrowserClosed(k)){c.Status="软件运行中或状态不明 · 已跳过";continue;}
    if(k=="temp"){string root=Canonical(Path.Combine(local,"Temp"));if(root!=null)c.Roots.Add(new CleanRoot(root,k,7,0));}
    else if(k=="chrome"||k=="edge"){
     string baseDir=Path.Combine(local,k=="chrome"?@"Google\Chrome\User Data":@"Microsoft\Edge\User Data");
     foreach(var profile in Profiles(baseDir,ChromiumProfile,budget))foreach(var cache in new[]{"Cache","Code Cache","GPUCache"}){
      var root=Canonical(Path.Combine(profile,cache));if(root!=null)c.Roots.Add(new CleanRoot(root,k,1,4));
     }
    }else{
     var baseDir=Path.Combine(local,@"Mozilla\Firefox\Profiles");
     foreach(var profile in Profiles(baseDir,FirefoxProfile,budget)){var root=Canonical(Path.Combine(profile,@"cache2\entries"));if(root!=null)c.Roots.Add(new CleanRoot(root,k,1,1));}
    }
   }return list;
  }
  internal static bool AllowedRoot(CleanRoot root){
   if(root==null||root.ObserveOnly||!DiskScope.IsC(root.Path))return false;
   if(WindowsCache.Kind(root.Kind))return WindowsCache.Allowed(root);
#if RESCUE_TEST
   if(root.TestFixture)return true;
#endif
   var local=Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));if(local==null||!CI.Equals(Canonical(root.Path),root.Path))return false;
   if(root.Kind=="temp")return CI.Equals(root.Path,Path.Combine(local,"Temp"))&&root.AgeDays>=7;
   if(!String.IsNullOrEmpty(root.DynamicBase))return PlatformCache.DynamicLeaf(root)&&DynamicCacheEvidence.Allows(root.Kind,root.Path,root.ProofExe);
   return PlatformCache.Allowed(root);
  }
  internal static bool CandidatePath(string file,CleanRoot root){
   if(root==null||root.ObserveOnly||!DiskScope.IsC(root.Path)||!DiskScope.IsC(file)||!Under(file,root.Path))return false;
   if(WindowsCache.Kind(root.Kind))return WindowsCache.FileAllowed(root,file);
   if(root.Kind=="temp")return new[]{".tmp",".temp"}.Contains(Path.GetExtension(file),CI);
#if RESCUE_TEST
   if(root.TestFixture&&!root.TestPlatform)return root.Kind=="chrome"||root.Kind=="edge"||root.Kind=="firefox";
#endif
   return PlatformCache.FileAllowed(root,file);
  }
  static void Walk(string folder,CleanRoot root,DiskCategory category,Budget budget,DateTime now,int depth,HashSet<string> found){
   if(budget.Stop)return;budget.Dirs++;
   using(var chain=OpenChain(folder)){
    if(chain==null){category.Skipped++;return;}
    var parents=chain.Stamps.ToArray();
    try{
     // Enumerate files before child directories, and for Temp use exact extensions only.
     // Do not traverse arbitrary application subfolders in the real user's Temp root.
     IEnumerable<string> filePaths=root.Kind=="temp"?Directory.EnumerateFiles(folder,"*.tmp").Concat(Directory.EnumerateFiles(folder,"*.temp")):Directory.EnumerateFiles(folder);
     foreach(var pathRaw in filePaths){
      if(budget.Stop)return;budget.Visits++;var path=Canonical(pathRaw);
      if(path==null||!Under(path,root.Path)){category.Skipped++;continue;}
      if(!CandidatePath(path,root))continue;
      // Open exclusively for snapshotting; locked/in-use files are not candidates.
      using(var f=OpenScanFile(path)){
       Stamp info;if(!ReadFile(f,path,out info)||!Eligible(path,root,info,now)){category.Skipped++;continue;}
       var identity=info.Volume.ToString()+":"+info.Index.ToString();if(!found.Add(identity)){category.Skipped++;continue;}
       category.Files.Add(new DiskFile(root,path,info,parents));budget.Files++;
      }
    }
    if(depth<root.Depth)foreach(var dir in Directory.EnumerateDirectories(folder)){if(budget.Stop)return;budget.Visits++;var path=Canonical(dir);if(path==null||!Under(path,root.Path)){category.Skipped++;continue;}Walk(path,root,category,budget,now,depth+1,found);}
    }catch{category.Skipped++;}
   }
  }
  static DiskScan ScanGroups(List<DiskCategory> groups,Budget budget,DateTime now,List<DiskSpace> drives){
   var r=new DiskScan{Time=DateTime.Now,Drives=drives,Categories=groups};var found=new HashSet<string>();
   bool partial=false;
   foreach(var c in groups){
    if(!BrowserClosed(c.Kind)){c.Status="软件运行中或状态不明 · 已跳过";continue;}
    if(budget.GlobalStop){c.Status="达到扫描上限或已取消";continue;}
    budget.BeginCategory();
    int roots=0;
    foreach(var root in c.Roots){
     if(budget.Stop)break;
     string normalized=Canonical(root.Path);if(normalized==null||!CI.Equals(normalized,root.Path)||!AllowedRoot(root))continue;
     using(var check=OpenChain(root.Path)){if(check==null)continue;roots++;}
     Walk(root.Path,root,c,budget,now,0,found);
    }
    if(!BrowserClosed(c.Kind)){c.Files.Clear();c.Status="扫描时软件启动 · 已跳过";}
    else c.Status=c.Files.Count>0?(budget.Limited||budget.SliceLimited?"部分扫描 · 可选择":"可选择"):budget.Limited||budget.SliceLimited?"部分扫描 · 暂无候选":roots==0?"未找到安全目录":"无符合条件文件";
    partial=partial||budget.SliceLimited;
   }
   r.Cancelled=budget.Token.IsCancellationRequested;r.Limited=budget.Limited||partial;
   // Cancelled scan is never an authorization-able partial snapshot.
   if(r.Cancelled)foreach(var c in groups){c.Files.Clear();c.Status="已取消 · 无可清理项";}
   return r;
  }
  internal static DiskScan CUnavailable(){return new DiskScan{Time=DateTime.Now,DiskAccessDenied=true,AccessReason="C盘不存在、未就绪或不可访问；没有改扫其他磁盘。"};}
  internal static DiskScan DeniedScan(){
   return new DiskScan{Time=DateTime.Now,DiskAccessDenied=true,AccessReason="未能建立同一登录账户的可信普通磁盘权限。本次未读取缓存或删除文件。"};
  }
  internal static DiskScan Scan(CancellationToken token,Action<string> progress=null){
   // The entire synchronous read path stays within the verified ordinary token lease.
   return DiskAccess.Execute(()=>ScanWithin(token,progress),()=>DeniedScan());
  }
  static DiskScan ScanWithin(CancellationToken token,Action<string> progress){
   if(!DiskAccess.Verified)return DeniedScan();if(!DiskScope.IsReady())return CUnavailable();
   var scan=PlatformCache.Scan(token);if(!DiskAccess.Verified)return DeniedScan();WindowsCache.Append(scan,token);if(!scan.Cancelled&&progress!=null)progress("已核验缓存，统计聊天及应用资料…");
   var result=ProtectedData.Scan(scan,token,progress);
   return DiskAccess.Verified?DiskScope.FilterSnapshot(result):DeniedScan();
  }
#if RESCUE_TEST
  internal static DiskScan ScanFixture(string path,string kind,CancellationToken token){
   var root=DiskScope.Canonical(path);if(root==null)return new DiskScan{Time=DateTime.Now,DiskAccessDenied=true,AccessReason="仅C盘：非C盘测试路径未访问。"};
   var c=new DiskCategory{Kind=kind,Name=Title(kind),Drive=Path.GetPathRoot(root),Status="",Roots=new List<CleanRoot>{new CleanRoot(root,kind,kind=="temp"?7:1,5){TestFixture=true}}};
   return ScanGroups(new List<DiskCategory>{c},new Budget(token),DateTime.UtcNow,ReadDisks());
  }
#endif
  static string DeleteFileSnapshot(DiskFile item,DateTime now, CancellationToken token){
   if(token.IsCancellationRequested)return "已取消";
   if(!DiskAccess.Verified)return "普通磁盘权限上下文已失效";
   var path=DiskScope.Canonical(item.Path);if(path==null||!DiskScope.IsC(item.Root.Path)||!AllowedRoot(item.Root)||!CandidatePath(path,item.Root)||!BrowserClosed(item.Root.Kind))return "路径或软件状态变化";
   using(var chain=OpenChain(Path.GetDirectoryName(path),item.Parents)){
    if(chain==null)return "目录身份变化或不可安全访问";
    // Exclusive handle denies read/write/rename by concurrent users. No path-based delete.
    if(!DiskScope.ParentHeld(path))return "未核验C盘物理上级目录";
    var h=CreateFileW(path,ReadAttr|DeleteAccess|(WindowsCache.Kind(item.Root.Kind)?0x20000u:0u),0,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero);
    using(h){
     Stamp current;
     if(h.IsInvalid)return "文件在使用、已不存在或权限不足";
     if(!ReadFile(h,path,out current)||!item.Info.SameFile(current)||!Eligible(path,item.Root,current,now)||(WindowsCache.Kind(item.Root.Kind)&&!WindowsCache.SameUserOwner(h)))return "文件身份、链接、大小、时间或属性已变化";
     if(token.IsCancellationRequested)return "已取消";
     if(!BrowserClosed(item.Root.Kind))return "关联软件正在运行";
     if(!DiskAccess.Verified)return "普通磁盘权限上下文已失效";
     var d=new Disposition{DeleteFile=true};
     if(!SetFileInformationByHandle(h,4,ref d,1))return "系统拒绝删除";
    }
    // Handle closure commits the marked deletion. Recheck while all ancestors are still held.
    using(var verify=CreateFileW(path,ReadAttr,ShareRead|ShareWrite|ShareDelete,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero)){
     if(!verify.IsInvalid)return "删除后路径仍存在，未计为成功";
     int error=Marshal.GetLastWin32Error();
     if(error!=2&&error!=3)return "无法确认文件已经删除";
    }
    return null;
   }
  }
  internal static DiskResult DeniedClean(DiskSelection selected){
   var r=new DiskResult{Requested=selected.Files.Length,Drives=new List<DiskSpace>(),DiskAccessDenied=true,AccessReason="未能核验同一登录账户的可信普通权限。本次未启动删除。"};
   foreach(var item in selected.Files)r.Outcomes.Add(new DiskOutcome{Path=DiskScope.HasPrefix(item.Path)?item.Path:"其他盘路径（未访问）",Kind=item.Root.Kind,Reason=r.AccessReason,Bytes=DiskScope.HasPrefix(item.Path)?item.Bytes:0,Deleted=false});return r;
  }
  internal static DiskResult Clean(DiskSelection selected,CancellationToken token){
   // Reacquire a verified ordinary token for this independently confirmed operation; no
   // cached authorization from the scan, no elevated fallback, no use of an arbitrary token.
   return DiskAccess.Execute(()=>CleanWithin(selected,token),()=>DeniedClean(selected));
  }
#if RESCUE_TEST
  internal static DiskResult CleanIdentityFixture(DiskSelection selected,CancellationToken token,Dictionary<string,PlatformCache.Proof> testProofs){
   return DiskAccess.Execute(()=>{
    if(!DiskAccess.Verified||!DiskScope.IsReady())return DeniedClean(selected);
    var r=new DiskResult{Requested=selected.Files.Length};var now=DateTime.UtcNow;
    foreach(var f in selected.Files){
     if(token.IsCancellationRequested){r.Cancelled=true;break;}
     string reason="测试身份或C盘路径未核实";
     if(f.Root.TestFixture&&f.Root.TestExternalIdentity&&DiskScope.IsC(f.Path)&&DiskScope.IsC(f.Root.Path)&&PlatformCache.VerifyForDelete(f.Root,testProofs))reason=DeleteFileSnapshot(f,now,token);
     r.Outcomes.Add(new DiskOutcome{Path=DiskScope.HasPrefix(f.Path)?f.Path:"其他盘未访问",Kind=f.Root.Kind,Reason=reason,Bytes=DiskScope.HasPrefix(f.Path)?f.Bytes:0,Deleted=reason==null});
    }
    r.Drives=ReadDisks();return r;
   },()=>DeniedClean(selected));
  }
#endif
  static DiskResult CleanWithin(DiskSelection selected,CancellationToken token){
   if(!DiskAccess.Verified||!DiskScope.IsReady())return DeniedClean(selected);
   var r=new DiskResult{Requested=selected.Files.Length};var before=ReadDisks().FirstOrDefault();if(before!=null&&selected.Files.Any(f=>DiskScope.HasPrefix(f.Path)))r.BeforeAvailable=before.Available;var clock=Stopwatch.StartNew();var now=DateTime.UtcNow;var proofs=PlatformCache.VerifyForDelete(selected.Files.Where(f=>f.Extra==null&&DiskScope.IsC(f.Path)&&DiskScope.IsC(f.Root.Path)&&!WindowsCache.Kind(f.Root.Kind)));
   foreach(var item in selected.Files.Where(x=>x.Extra==null)){
    if(token.IsCancellationRequested){r.Cancelled=true;break;}if(!DiskAccess.Verified){r.DiskAccessDenied=true;r.AccessReason="执行中普通磁盘权限核验失败，已停止后续操作。";break;}if(clock.Elapsed.TotalSeconds>=90){r.Limited=true;break;}
    string reason;try{reason=!DiskScope.IsC(item.Path)||!DiskScope.IsC(item.Root.Path)?"仅扫描C盘，其他磁盘候选已拒绝":(WindowsCache.Kind(item.Root.Kind)?WindowsCache.Allowed(item.Root):PlatformCache.VerifyForDelete(item.Root,proofs))?DeleteFileSnapshot(item,now,token):"未能重新核实关联应用安装身份（仅C盘缓存可清理）";}catch{reason="无法安全核验，已跳过";}
    r.Outcomes.Add(new DiskOutcome{Path=DiskScope.HasPrefix(item.Path)?item.Path:"其他盘路径（未访问）",Kind=item.Root.Kind,Reason=reason,Bytes=DiskScope.HasPrefix(item.Path)?item.Bytes:0,Deleted=reason==null});
   }
   if(!r.Cancelled&&!r.DiskAccessDenied&&!r.Limited)using(ChatDrives.Enter(selected.ConfirmedChat&&selected.Files.Any(f=>f.Extra!=null&&f.Extra.Chat)))DeleteExtra43(selected,r,token,clock);r.Drives=DiskAccess.Verified?ReadDisks():new List<DiskSpace>();return r;
  }
 }
}




