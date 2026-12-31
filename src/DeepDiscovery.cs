using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace AppRescueLab {
 // Full-disk safe-area discovery is a separate read-only engine. It never creates a DiskFile
 // or alters the deletion whitelist, even when a directory looks exactly like Chromium.
 internal sealed class DeepFinding {
  internal string Path,Drive,Type,Reason;internal int Count;internal long Bytes;internal bool Partial;
 }
 internal sealed class DeepReport {
  internal readonly List<DeepFinding> Findings=new List<DeepFinding>();
  internal readonly List<string> Drives=new List<string>();
  internal readonly Dictionary<string,int> DriveDirectories=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
  internal int Directories,Entries,Skipped,ExaminedFiles,PendingDirectories;internal double Seconds;internal string LimitReason;internal bool Cancelled,Limited;
  internal long Bytes{get{return Findings.Sum(x=>x.Bytes);}}
  internal int Count{get{return Findings.Sum(x=>x.Count);}}
  internal List<string> Lines(DiskScan snapshot){
   var lines=new List<string>{
    (Cancelled?"扫描已取消":Limited?"发现扫描部分完成（安全上限）":"已完成本次安全范围扫描")+" · "+String.Join(" / ",Drives),
    "核验目录 "+Directories+" 个；"+String.Join(" / ",Drives.Select(d=>d+" "+(DriveDirectories.ContainsKey(d)?DriveDirectories[d]:0)+" 个目录"))+"；检查目录项 "+Entries+" 个；跳过/不可访问 "+Skipped+" 项（含主动保护的目录，不表示垃圾）。",
    "快速扫描识别总占用（含保护资料） "+DiskCleaner.Fmt(snapshot.ObservedBytes-Bytes)+"；本次已核验可选缓存 "+DiskCleaner.Fmt(snapshot.Bytes)+"。",
    "额外发现 "+Findings.Count+" 处缓存或临时文件候选 · "+Count+" 个文件 / "+DiskCleaner.Fmt(Bytes)+"；可选范围见主表各应用的核验结果。",
    "此部分仅统计 C 盘应用缓存。各盘聊天资料单独列出。已主动避开系统、回收站、恢复分区、其他账户、文档、下载、聊天/业务和链接。只读目录及文件属性，不读取文件内容；大小为逻辑文件大小。"};
   lines.Insert(2,"深度发现用时 "+Seconds.ToString("0.0")+" 秒；"+(Cancelled?"用户取消。":Limited?"未遍历队列仍有 "+PendingDirectories+" 个目录；"+(LimitReason??"安全扫描范围或目录上限。"):"本轮受保护范围内队列已处理。"));foreach(var item in Findings.OrderByDescending(x=>x.Bytes)){
    lines.Add(item.Type+" · "+item.Count+" 个 / "+DiskCleaner.Fmt(item.Bytes)+(item.Partial?"（本目录部分扫描）":"")+"\r\n"+item.Path+"\r\n"+item.Reason);
   }
   if(Findings.Count==0)lines.Add("本次未找到新的符合结构的只读候选。仍可查看快速扫描中的已知缓存。");
   return lines;
  }
 }
 internal static class DeepDiscovery {
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  const int MaxDirectories=50000,MaxEntries=300000,MaxFiles=180000,MaxFindings=350,MaxDepth=14,MaxQueue=40000;
  const int MaxSeconds=95;
  static readonly Regex BlockFile=new Regex(@"^(data_[0-9]{1,3}|f_[0-9a-f]{6,16}|[0-9a-f]{16}_[0-9s])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex IconPath=new Regex(@"^""?(.+?\.exe)""?(?:,\s*-?\d+)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly HashSet<string> Ignore=new HashSet<string>(new[]{
   "$Recycle.Bin","System Volume Information","Recovery","Windows","Windows.old","WinSxS","PerfLogs","ProgramData","Documents and Settings","Users","Public","Default User","All Users",
   "WindowsApps","Windows Defender","Windows Defender Advanced Threat Protection","SecurityHealth","Common Files","System32","SysWOW64","Microsoft Defender","Packages","SystemApps","TuringShield","360safe","AweSun","Oray","向日葵","UU远程",
   "Documents","My Documents","Desktop","Downloads","Download","Pictures","Videos","Music","Favorites","Saved Games","OneDrive","iCloudDrive","Dropbox",
   "文档","桌面","下载","图片","照片","视频","音乐","壁纸","我的文档","备份","backup","backups","filehistory",
   "FileStorage","Msg","Message","Messages","MsgAttach","MsgData","Chat","Chats","ChatHistory","ChatRecord","History","FileTransfer","WeChat Files","xwechat_files","wxid","Image","Images","ImageCache","Attachment","Attachments","Media","Video","Audio","Voice","File","Files",
   "Local Storage","Session Storage","IndexedDB","Sessions","Session","Network","Service Worker","Storage","WebStorage","databases","Database","db","Login Data","Cookies","Account","Accounts","UserContent","User Files","UserFiles",
   "聊天","聊天记录","附件","订单","订单数据","客户资料","个人资料","业务资料","业务","记录","项目","工单","管理会评分",
   "node_modules","packages","vendor",".git",".svn",".hg",".venv","venv","python","site-packages","pip","pnpm","pnpm-cache","npm-cache","cache-control","CrashDumps","logs","Log","Logs","Diagnostics",
   "Tencent","微信","企业微信","Weixin","WeChat","WXWork","xwechat","QQ","TIM","WeChatWork","WXDrive","JDM","京麦","PDD","PddCoreService","拼多多","千牛","QianniuTemp","QNCEF1301Temp","AliWorkbenchData","抖店工作台","doudian","aliworkbench","wxworkweb"
  },CI);
  static readonly HashSet<string> Containers=new HashSet<string>(new[]{"Apps","Applications","Programs","Program","Software","Program Files","Program Files (x86)","AppData","LocalAppData","Local","Roaming","Cache","Caches","Temp","tmp","Temporary Files","程序","软件","应用","应用程序","安装","软件安装","缓存","临时文件","临时目录"},CI);
  static readonly HashSet<string> CacheNames=new HashSet<string>(new[]{"Cache","Cache_Data","GPUCache","DawnGraphiteCache","DawnWebGPUCache","ShaderCache","GrShaderCache","GraphiteDawnCache","js","wasm"},CI);
  static readonly HashSet<string> TempNames=new HashSet<string>(new[]{"Temp","tmp","Temporary Files","临时文件","临时目录"},CI);
  static bool Eq(string a,string b){return CI.Equals(a,b);}
  static readonly Regex PrivateDir=new Regex(@"^(?:chat(?:s|history|record|data|backup|log)|message(?:s|history|data|backup|log)|order(?:s|data|history)|personal(?:data|files)|customer(?:data|files|records)|file(?:storage|transfer|backup)|backup(?:s|[_ -].*)|download(?:s|[_ -].*)|dbstorage|account(?:s|data)|wxid[_-].*)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static bool SafeName(string name){
   if(String.IsNullOrWhiteSpace(name)||Ignore.Contains(name)||PrivateDir.IsMatch(name)||name.StartsWith("$",StringComparison.Ordinal)||name.StartsWith(".",StringComparison.Ordinal))return false;
   if(name.StartsWith("AppRescue",StringComparison.OrdinalIgnoreCase)||name.StartsWith("wxid_",StringComparison.OrdinalIgnoreCase)||name.StartsWith("WeChat Files",StringComparison.OrdinalIgnoreCase))return false;
   // Protect common localized business/personal categories, rather than guessing content.
   return !new[]{"聊天","订单","附件","客户资料","个人资料","业务资料","管理会","工单","聊天记录","备份","恢复","下载","图片","照片","视频","密码","数据库","通讯录","安全软件","杀毒"}.Any(x=>name.IndexOf(x,StringComparison.Ordinal)>=0);
  }
  static readonly string LocalRoot=DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));
  static readonly string RoamRoot=DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,Environment.SpecialFolderOption.DoNotVerify));
  static readonly string UserHome=DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify));
  static readonly string[] ProtectedRoots=new[]{Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.MyPictures,Environment.SpecialFolder.MyMusic,Environment.SpecialFolder.MyVideos,Environment.SpecialFolder.CommonDocuments,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.Windows}.Select(x=>DiskScope.Canonical(Environment.GetFolderPath(x,Environment.SpecialFolderOption.DoNotVerify))).Where(x=>x!=null).ToArray();
  static bool ProtectedPath(string path){
   if(path==null||!DiskScope.HasPrefix(path))return true;
   bool local=LocalRoot!=null&&(Eq(path,LocalRoot)||DiskCleaner.Under(path,LocalRoot)),roam=RoamRoot!=null&&(Eq(path,RoamRoot)||DiskCleaner.Under(path,RoamRoot));
   bool appdata=local||roam;
   if(UserHome!=null&&(Eq(path,UserHome)||DiskCleaner.Under(path,UserHome))&&!appdata)return true;
   if(ProtectedRoots.Any(x=>Eq(path,x)||DiskCleaner.Under(path,x)))return true;
   string relative=path.Substring(3);var pieces=relative.Split('\\');
   if(pieces.Length>0&&Eq(pieces[0],"Users")&&!appdata)return true;
   string tail=appdata?path.Substring((local?LocalRoot:RoamRoot).Length).TrimStart('\\'):relative;
   return tail.Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries).Any(x=>!SafeName(x));
  }
  static bool DirectoryEntry(DirectoryInfo info){try{return (info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Device|FileAttributes.System))==0;}catch{return false;}}
  static bool OwnerIsCurrent(string dir){
   try{using(var me=WindowsIdentity.GetCurrent())return me.User.Equals(Directory.GetAccessControl(dir,AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)));}catch{return false;}
  }
  static bool FileAttributeSafe(FileInfo f){try{return (f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Device|FileAttributes.System|FileAttributes.Directory))==0;}catch{return false;}}
  sealed class Work {
   internal readonly DeepReport R=new DeepReport();internal readonly Stopwatch Clock=Stopwatch.StartNew();internal readonly CancellationToken Token;internal readonly Action<string> Progress;
   internal readonly int Limit;internal readonly long TimeLimit;internal readonly HashSet<string> Seen=new HashSet<string>(CI);
   internal readonly HashSet<string> Known=new HashSet<string>(CI);internal readonly HashSet<string> ObservedFiles=new HashSet<string>(CI);
   internal long NextReport;
   internal Work(CancellationToken token,Action<string> progress,int limit,long time){Token=token;Progress=progress;Limit=limit;TimeLimit=time;}
   internal bool Stop{get{if(Token.IsCancellationRequested){R.Cancelled=true;return true;}string reason=Clock.ElapsedMilliseconds>=TimeLimit?"达到深扫时间上限。":R.Directories>=Limit?"达到目录上限。":R.Entries>=MaxEntries?"达到目录条目上限。":R.ExaminedFiles>=MaxFiles?"达到文件观察上限。":R.Findings.Count>=MaxFindings?"达到发现项上限。":null;if(reason!=null){R.Limited=true;R.LimitReason=reason;return true;}return false;}}
   internal void Visit(string drive){R.Directories++;string d=drive.TrimEnd('\\');int previous;R.DriveDirectories.TryGetValue(d,out previous);R.DriveDirectories[d]=previous+1;}
   internal void Update(string drive,bool force=false){
    if(Progress==null||!force&&Clock.ElapsedMilliseconds<NextReport)return;NextReport=Clock.ElapsedMilliseconds+300;
    try{Progress("正在查找应用缓存 · "+R.Directories+" 目录 / "+R.Findings.Count+" 处 · "+Math.Min(TimeLimit/1000,Clock.ElapsedMilliseconds/1000)+"/"+(TimeLimit/1000)+"秒");}catch{}
   }
   internal bool AlreadyKnown(string p){for(string x=p;x!=null&&x.Length>=3;){if(Known.Contains(x))return true;if(x.Length==3)break;x=Path.GetDirectoryName(x);}return false;}
  }
  sealed class Node {internal string Path;internal int Depth;internal Node(string p,int n){Path=p;Depth=n;}} sealed class ScanQueue {readonly Queue<Node> priority=new Queue<Node>(),normal=new Queue<Node>();internal int Count{get{return priority.Count+normal.Count;}}internal void Enqueue(Node n,bool urgent){if(urgent)priority.Enqueue(n);else normal.Enqueue(n);}internal Node Dequeue(){return priority.Count>0?priority.Dequeue():normal.Dequeue();}}
  static List<string> RegisteredRoots(Work w){
   var output=new HashSet<string>(CI);
   foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
    try{using(var b=RegistryKey.OpenBaseKey(hive,view))using(var root=b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall",false)){
     if(root==null)continue;
     foreach(var name in root.GetSubKeyNames().Take(1800)){if(w.Stop||output.Count>=300)break;try{using(var k=root.OpenSubKey(name,false)){
      if(k==null)continue;string title=Convert.ToString(k.GetValue("DisplayName","")),pub=Convert.ToString(k.GetValue("Publisher",""));
      if(String.IsNullOrWhiteSpace(title)||String.IsNullOrWhiteSpace(pub))continue;
      var match=IconPath.Match(Convert.ToString(k.GetValue("DisplayIcon","")).Trim()); if(!match.Success)continue;
      string exe=DiskScope.Canonical(match.Groups[1].Value),install=DiskScope.Canonical(Convert.ToString(k.GetValue("InstallLocation","")).Trim().Trim('"'));
      if(exe==null||ProtectedPath(exe))continue;
      string folder=Path.GetDirectoryName(exe);
      if(install==null||install.Length<=3||!DiskCleaner.Under(exe,install))install=folder;
      if(install==null||install.Length<=3||ProtectedPath(install))continue;
      using(var c=DiskCleaner.OpenChain(folder)){if(c==null)continue;using(var h=DiskCleaner.OpenObserveFile(exe)){DiskCleaner.Stamp info;if(!DiskCleaner.ReadObserveFile(h,exe,out info))continue;}}
      output.Add(install);
     }}catch{}}
    }}catch{}
   return output.Take(300).ToList();
  }
  static bool EligibleLeaf(string dir,out bool temp){
   string name=Path.GetFileName(dir);temp=TempNames.Contains(name);if(temp)return true;
   if(!CacheNames.Contains(name))return false;string p=Path.GetDirectoryName(dir);string parent=p==null?"":Path.GetFileName(p);
   if(Eq(name,"Cache_Data"))return Eq(parent,"Cache");
   if(Eq(name,"js")||Eq(name,"wasm"))return Eq(parent,"Code Cache");
   return true;
  }
  static bool ProbeIndex(string folder,Work w){
   string p=DiskScope.Canonical(Path.Combine(folder,"index-dir"));
   if(p==null)return false;
   using(var chain=DiskCleaner.OpenChain(p)){if(chain==null)return false;
    string marker=Path.Combine(p,"the-real-index");using(var f=DiskCleaner.OpenObserveFile(marker)){DiskCleaner.Stamp stamp;return DiskCleaner.ReadObserveFile(f,marker,out stamp);}
   }
  }
  static void InspectLeaf(string dir,Work w,bool temp){
   if(w.Stop||!OwnerIsCurrent(dir)){w.R.Skipped++;return;}
   bool index=false;int payload=0, count=0;long bytes=0;bool partial=false; DateTime cutoff=DateTime.UtcNow.AddDays(-7);
   // The only file names even enumerated are inside these explicit technical leaves;
   // filenames are never returned except their aggregate directory path. No file content is read.
   try{
    IEnumerable<FileInfo> files=new DirectoryInfo(dir).EnumerateFiles();
    if(temp){var di=new DirectoryInfo(dir);files=di.EnumerateFiles("*.tmp").Concat(di.EnumerateFiles("*.temp"));}
    foreach(var f in files){
     if(w.Stop){partial=true;break;}w.R.ExaminedFiles++;
     string name=f.Name;if(temp){if(!new[]{".tmp",".temp"}.Contains(f.Extension,CI))continue;}
     else if(!Eq(name,"index")&&!BlockFile.IsMatch(name))continue;
     if(!FileAttributeSafe(f)){w.R.Skipped++;continue;}
     string path=DiskScope.Canonical(f.FullName);if(path==null||!DiskCleaner.Under(path,dir)||!w.ObservedFiles.Add(path)){w.R.Skipped++;continue;}
     using(var h=DiskCleaner.OpenObserveFile(path)){
      DiskCleaner.Stamp data;if(!DiskCleaner.ReadObserveFile(h,path,out data)){w.R.Skipped++;continue;}
      if(temp&&(DateTime.FromFileTimeUtc(data.Create)>cutoff||DateTime.FromFileTimeUtc(data.Write)>cutoff))continue;
      if(!temp){if(Eq(name,"index"))index=true;else payload++;}
      count++;bytes+=data.Length;
     }
    }
   }catch{w.R.Skipped++;partial=true;w.R.Limited=true;}
   if(!temp&&!index&&!w.Stop)index=ProbeIndex(dir,w);
   // A recognizable cache signature, not the string "cache", is required.
   // Temp/extension/age is only a candidate, never proof of regenerability.
   if(count==0||!temp&&(!index||payload<1))return;
   w.R.Findings.Add(new DeepFinding{Path=dir,Drive=Path.GetPathRoot(dir),Type=temp?"旧临时文件候选":"Chromium / Electron 缓存结构",Count=count,Bytes=bytes,Partial=partial,Reason=temp?"位于明确临时目录、扩展名匹配并早于 7 天；用途未核实，不可清理。":"检测到索引及缓存块的文件命名结构；可清理的缓存块按所属应用单独列出。"});
  }
  static void Enqueue(Dictionary<string,ScanQueue> queues,Work w,string path,int depth,bool fixture=false){
   if(w.Stop)return;path=DiskScope.Canonical(path);if(path==null||path.Length<=3||!fixture&&ProtectedPath(path)||w.AlreadyKnown(path)){w.R.Skipped++;return;}
   string drive=Path.GetPathRoot(path);ScanQueue q;if(!queues.TryGetValue(drive,out q))return;
   if(!w.Seen.Add(path))return;
   if(depth>MaxDepth||queues.Values.Sum(x=>x.Count)>=MaxQueue){w.R.Limited=true;if(w.R.LimitReason==null)w.R.LimitReason="部分目录超过深度或队列上限。";w.R.Skipped++;return;}
   bool isTemp;string leafName=Path.GetFileName(path);bool urgent=EligibleLeaf(path,out isTemp)||Eq(leafName,"Code Cache")||Eq(leafName,"User Data")||Eq(leafName,"GPUCache");q.Enqueue(new Node(path,depth),urgent);
  }
  static void AddSeeds(Dictionary<string,ScanQueue> queues,Work w){
   foreach(var folder in new[]{Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86}){
    var path=Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);if(!String.IsNullOrWhiteSpace(path))Enqueue(queues,w,path,0);
   }
   // Only C: local fixed disk: inspect top-level directory names and recognized software /
   // temp/cache containers. Do not blindly recurse through arbitrary user-created folders.
   foreach(var drive in queues.Keys.ToArray()){
    w.Update(drive,true);if(w.Stop)break;using(var chain=DiskCleaner.OpenChain(drive)){if(chain==null){w.R.Skipped++;continue;}w.Visit(drive);
     try{foreach(var di in new DirectoryInfo(drive).EnumerateDirectories()){
      if(w.Stop)break;w.R.Entries++;
      if(!Containers.Contains(di.Name)||!SafeName(di.Name)||!DirectoryEntry(di)){w.R.Skipped++;continue;}
      Enqueue(queues,w,di.FullName,0);
     }}catch{w.R.Skipped++;}
    }
   }
   foreach(var dir in RegisteredRoots(w)){if(w.Stop)break;Enqueue(queues,w,dir,0);}
  }
  static void Walk(Dictionary<string,ScanQueue> queues,Work w,bool fixture=false){
   while(!w.Stop&&DiskAccess.Verified&&queues.Values.Any(x=>x.Count>0)){
    foreach(var pair in queues){
     if(w.Stop)break;if(pair.Value.Count==0)continue;var current=pair.Value.Dequeue();w.Update(pair.Key);
     if(w.AlreadyKnown(current.Path)){w.R.Skipped++;continue;}w.Visit(pair.Key);
     using(var chain=DiskCleaner.OpenChain(current.Path)){
      if(chain==null){w.R.Skipped++;continue;}
      bool temp;bool leaf=EligibleLeaf(current.Path,out temp);
      if(leaf)InspectLeaf(current.Path,w,temp);
      // A cache leaf normally consists of files. Only inspect its explicit Cache_Data/index
      // substructure, and don't recurse into temporary or shader cache content.
      if(leaf&&!Eq(Path.GetFileName(current.Path),"Cache"))continue;
      try{foreach(var di in new DirectoryInfo(current.Path).EnumerateDirectories()){
       if(w.Stop)break;w.R.Entries++;
       if(leaf&&!Eq(di.Name,"Cache_Data")||!SafeName(di.Name)||!DirectoryEntry(di)){w.R.Skipped++;continue;}
       Enqueue(queues,w,di.FullName,current.Depth+1,fixture);
      }}catch{w.R.Skipped++;}
     }
    }
   }
   w.R.PendingDirectories=queues.Values.Sum(q=>q.Count);w.R.Seconds=w.Clock.Elapsed.TotalSeconds;if(w.R.PendingDirectories>0&&!w.R.Cancelled){w.R.Limited=true;if(w.R.LimitReason==null)w.R.LimitReason="保留部分扫描结果，未遍历全部队列。";}
   w.Update("",true);
  }
  static void Merge(DiskScan scan,DeepReport report){
   scan.Deep=report;scan.Cancelled|=report.Cancelled;scan.Limited|=report.Limited;
   if(scan.Cancelled){report.Findings.Clear();foreach(var c in scan.Categories){c.Files.Clear();c.ObservedCount=0;c.ObservedBytes=0;c.ReadOnlyCount=0;c.ReadOnlyBytes=0;c.Status="已取消 · 未保留候选";}return;}
   foreach(var group in report.Findings.GroupBy(x=>x.Drive+"|"+x.Type,CI)){
    var first=group.First();var c=new DiskCategory{Kind="deep-readonly",Name=first.Type.StartsWith("旧",StringComparison.Ordinal)?"全盘 · 旧临时文件候选":"全盘 · 其他缓存结构",Drive=first.Drive,Status="待核实 · 不可清理",Hint="额外发现 "+group.Count()+" 处。全盘发现只做观察，未扩大删除白名单；点发现详情查看路径与大小。",ObservedCount=group.Sum(x=>x.Count),ObservedBytes=group.Sum(x=>x.Bytes),ReadOnlyCount=group.Sum(x=>x.Count),ReadOnlyBytes=group.Sum(x=>x.Bytes),Partial=group.Any(x=>x.Partial)};
    foreach(var f in group)c.Roots.Add(new CleanRoot(f.Path,"deep-readonly",7,0){ObserveOnly=true,ObserveReason=f.Reason});
    scan.Categories.Add(c);
   }
  }
  static Work Init(DiskScan scan,CancellationToken token,Action<string> progress,int limit,long time){
   var w=new Work(token,progress,limit,time);
   foreach(var c in scan.Categories)foreach(var root in c.Roots){var path=DiskScope.Canonical(root.Path);if(path!=null)w.Known.Add(path);}
   return w;
  }
  internal static DiskScan Scan(CancellationToken token,Action<string> progress){
   return DiskAccess.Execute(()=>ScanWithin(token,progress),()=>DiskCleaner.DeniedScan());
  }
  internal static DiskScan ScanWithin(CancellationToken token,Action<string> progress,bool combined=false){
   if(!DiskAccess.Verified)return DiskCleaner.DeniedScan();
   if(progress!=null)progress("正在核验 C 盘缓存…");
   var scan=combined?PlatformCache.Scan(token):DiskCleaner.Scan(token,progress==null?(Action<string>)null:x=>progress("1/2 "+x));if(combined&&!scan.DiskAccessDenied&&!scan.Cancelled)WindowsCache.Append(scan,token);if(scan.DiskAccessDenied)return scan;if(scan.Cancelled||token.IsCancellationRequested){Merge(scan,new DeepReport{Cancelled=true});return scan;}
   var w=Init(scan,token,progress,MaxDirectories,MaxSeconds*1000);
   var queues=new Dictionary<string,ScanQueue>(CI);
   foreach(var d in scan.Drives){if(DiskScope.IsC(d.Drive)){queues[d.Drive]=new ScanQueue();w.R.Drives.Add(d.Drive.TrimEnd('\\'));}}
   AddSeeds(queues,w);Walk(queues,w);
   if(token.IsCancellationRequested)w.R.Cancelled=true;if(!DiskAccess.Verified)return DiskCleaner.DeniedScan();Merge(scan,w.R);return DiskScope.FilterSnapshot(scan);
  }
#if RESCUE_TEST
  internal static DiskScan Fixture(DiskScan scan,IEnumerable<string> roots,CancellationToken token,Action<string> progress,int max=MaxDirectories,long time=MaxSeconds*1000){
   var w=Init(scan,token,progress,max,time);var queues=new Dictionary<string,ScanQueue>(CI);
   foreach(var p in roots){if(!DiskScope.IsC(p)){w.R.Skipped++;continue;}string drive=Path.GetPathRoot(p);if(!queues.ContainsKey(drive)){queues[drive]=new ScanQueue();w.R.Drives.Add(drive.TrimEnd('\\'));}Enqueue(queues,w,p,0,true);}
   Walk(queues,w,true);w.Stop.ToString();Merge(scan,w.R);return DiskScope.FilterSnapshot(scan);
  }
#endif
 }
}

