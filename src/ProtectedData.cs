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
 // Read-only application data usage. Never creates a DiskFile or calls the deletion API.
 // Even exact chat/database/media paths are not safe deletion candidates.
 internal sealed class DataUsageGroup {
  internal string Product,Category,Drive,Reason;internal int Files,LargeFiles,Skipped,Dirs;internal long Bytes,LargeBytes;internal bool Partial,Installed;
  internal readonly List<string> MediaRoots=new List<string>();internal readonly HashSet<string> Roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 }
 internal sealed class DataUsageReport {
  internal readonly List<DataUsageGroup> Groups=new List<DataUsageGroup>();internal bool Limited,Cancelled;
  internal int Files{get{return Groups.Sum(g=>g.Files);}}internal long Bytes{get{return Groups.Sum(g=>g.Bytes);}}
  internal int Skipped{get{return Groups.Sum(g=>g.Skipped);}}internal int Dirs{get{return Groups.Sum(g=>g.Dirs);}}
  internal List<string> Lines(){
   var lines=new List<string>{"受保护资料与额外应用数据 · 只读占用 "+DiskCleaner.Fmt(Bytes)+" / "+Files+" 个文件"+(Limited?"（部分扫描）":"")+"。目录 "+Dirs+" 个，跳过 "+Skipped+" 项。","数字仅为C盘文件属性统计，不含其他磁盘上的资料，不代表垃圾、聊天条数或可释放磁盘空间。既没有读取聊天、数据库、附件内容，也没有读取账号/登录信息。聊天、图片、视频及业务资料不可勾选或一键清理。"};
   foreach(var g in Groups.Where(x=>x.Files>0).OrderBy(x=>x.Product).ThenBy(x=>x.Category))
     lines.Add(ProtectedData.ProductName(g.Product)+" · "+g.Category+" · "+g.Drive.TrimEnd('\\')+" · "+g.Files+" 个文件 / "+DiskCleaner.Fmt(g.Bytes)+(g.Partial?"（部分）":"")+"\r\n其中 ≥100 MB： "+g.LargeFiles+" 个 / "+DiskCleaner.Fmt(g.LargeBytes)+"；跳过 "+g.Skipped+" 项。\r\n"+g.Reason+"\r\n"+String.Join("\r\n",g.Roots));
   if(Groups.All(x=>x.Files==0))lines.Add("仅在C盘的已知范围内未识别到可统计的聊天或业务资料；不表示资料为零。若微信/企微或其他软件资料位于D等其他盘，本次未扫描、不计入。请在原应用设置确认存储位置。");
   lines.Add("微信：在电脑微信自身设置中查找存储管理或文件管理，先确认聊天记录、文件和缓存类别后由本人操作。企业微信：在电脑企业微信自身设置中查找文档/文件和存储空间相关管理；具体菜单随版本、权限而异。这里不会自动打开或执行清理。");
   lines.Add("账号、登录、订单、业务资料和文件内容始终不由本工具删除。选择系统存储可手动使用 Windows 的官方入口；聊天资料请在原应用管理。");
   return lines;
  }
 }
 internal static partial class ProtectedData {
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  const int MaxDirs=14000,MaxFiles=150000,MaxPerDir=21000,MaxDepth=15,MaxScopes=180,MaxSeconds=45;
  static readonly Regex QQAccount=new Regex(@"^[0-9]{5,15}$",RegexOptions.CultureInvariant);
  static readonly Regex WxAccount=new Regex(@"^wxid_[a-z0-9_-]{4,120}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex WorkAccount=new Regex(@"^[0-9]{16}$",RegexOptions.CultureInvariant);
  static readonly Regex ChromiumFile=new Regex(@"^(?:index|data_[0-9]{1,3}|f_[0-9a-f]{6,16}|[0-9a-f]{16}_[0-9s]|the-real-index)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly string[] BrowserLeaves={@"Cache\Cache_Data","Cache",@"Code Cache\js",@"Code Cache\wasm","GPUCache","DawnGraphiteCache","DawnWebGPUCache","ShaderCache","GrShaderCache","GraphiteDawnCache"};
  static readonly string[] KnownDataNames={"xwechat_files","WeChat Files","WXWork","Tencent Files","AliWorkbenchData","JDM","kwaishop-seller-platform","doudian"};
  static readonly HashSet<string> RootSkip=new HashSet<string>(new[]{"$Recycle.Bin","System Volume Information","Recovery","Windows","Windows.old","PerfLogs","ProgramData","Program Files","Program Files (x86)","Users","Documents and Settings","WindowsApps","System32","SysWOW64","WinSxS","Windows Defender","backup","backups","Backup","备份","OneDrive","Dropbox","iCloudDrive"},CI);
  static readonly HashSet<string> PrivateSkip=new HashSet<string>(new[]{"Auth","AuthSDK","Login","Login Data","Cookies","Account","Accounts","Password","Passwords","Credentials","Config","config","GlobalConfig","Token","Tokens","Session","Session Storage","Local Storage","IndexedDB","Network","WebStorage","Public","All Users","UserConfig","AppData","CrashDumps"},CI);
  sealed class Scope {internal string Path,Root,Product,Category,Reason;internal bool Browser;internal string SingleFile;internal DataUsageGroup Group;}
  sealed class Node {internal Scope Scope;internal string Dir;internal int Depth;}
  sealed class Work {
   internal DiskScan Scan;internal CancellationToken Token;internal readonly Stopwatch Clock=Stopwatch.StartNew();internal DataUsageReport Report=new DataUsageReport();internal readonly List<Scope> Scopes=new List<Scope>();
   internal readonly HashSet<string> Known=new HashSet<string>(CI),Dirs=new HashSet<string>(CI),Paths=new HashSet<string>(CI),RootPaths=new HashSet<string>(CI);
   internal readonly Dictionary<string,DataUsageGroup> Groups=new Dictionary<string,DataUsageGroup>(CI);
   internal int Files,Visited,ScopeCount;internal int Max;internal long Timeout;internal Action<string> Progress;internal long NextReport;
   internal Work(DiskScan scan,CancellationToken token,int max,long timeout){Scan=scan;Token=token;Max=max;Timeout=timeout;foreach(var c in scan.Categories)foreach(var r in c.Roots){var p=DiskScope.Canonical(r.Path);if(p!=null)Known.Add(p);}}
   internal bool Stop{get{if(Token.IsCancellationRequested){Report.Cancelled=true;return true;}if(Clock.ElapsedMilliseconds>=Timeout||Files>=MaxFiles||Visited>=Max){Report.Limited=true;return true;}return false;}}
   internal bool Existing(string path){for(var p=path;!String.IsNullOrEmpty(p);){if(Known.Contains(p))return true;if(p.Length<=3)break;p=Path.GetDirectoryName(p);}return false;}
   internal void Update(){if(Progress==null||Clock.ElapsedMilliseconds<NextReport)return;NextReport=Clock.ElapsedMilliseconds+400;try{Progress("统计受保护资料 · "+Visited+" 目录 / "+Report.Files+" 个文件");}catch{}}
   internal bool IsInstalled(string product){return Scan.Categories.Any(c=>c.Installed&&c.Kind==product);}
  }
  static bool Eq(string a,string b){return CI.Equals(a,b);}
  static string At(string root,string sub){try{return root==null?null:DiskCleaner.Canonical(Path.Combine(root,sub));}catch{return null;}}
  static string Name(string path){return Path.GetFileName(path.TrimEnd('\\'));}
  static string Local{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));}}
  static string Roam{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,Environment.SpecialFolderOption.DoNotVerify));}}
  static string Docs{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,Environment.SpecialFolderOption.DoNotVerify));}}
  static string Home{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify));}}
  static bool SafeDirectory(string path){
   if(path==null)return false;
   using(var chain=DiskCleaner.OpenChain(path))return chain!=null;
  }
  static bool Owned(string path){
   try{using(var chain=DiskCleaner.OpenChain(path)){if(chain==null)return false;
    // Current-user KnownFolder app roots may be installed by Administrators, e.g. JDM and
    // Electron. Exact canonical app directory under that user's KnownFolder is acceptable
    // for metadata-only observation; arbitrary fixed-drive locations still require ownership.
    if(RootName(path)&&new[]{Docs,Local,Roam}.Any(x=>DiskCleaner.Under(path,x)))return true;
    using(var me=WindowsIdentity.GetCurrent())return me.User.Equals(Directory.GetAccessControl(path,AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)));}}catch{return false;}
  }
  static bool SafeChild(DirectoryInfo d){
   try{return !PrivateSkip.Contains(d.Name)&&!RootSkip.Contains(d.Name)&&!d.Name.StartsWith(".",StringComparison.Ordinal)&&!d.Name.StartsWith("$",StringComparison.Ordinal)&&(d.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System|FileAttributes.Device))==0;}
   catch{return false;}
  }
  static List<string> Children(string path,Work w,int max=150){
   var list=new List<string>();if(path==null||w.Stop)return list;
   using(var chain=DiskCleaner.OpenChain(path)){if(chain==null)return list;
    try{foreach(var d in new DirectoryInfo(path).EnumerateDirectories()){
     if(w.Stop)break;if(list.Count>=max){w.Report.Limited=true;break;}if(!SafeChild(d))continue;
     string p=DiskCleaner.Canonical(d.FullName);if(p!=null&&DiskCleaner.Under(p,path))list.Add(p);
    }}catch{}
   }return list;
  }
  static bool HasDir(string path,string child){return SafeDirectory(At(path,child));}
  static bool HasFile(string path,string child){
   var f=At(path,child);if(f==null)return false;using(var chain=DiskCleaner.OpenChain(path)){if(chain==null)return false;using(var h=DiskCleaner.OpenObserveFile(f)){DiskCleaner.Stamp x;return DiskCleaner.ReadObserveFile(h,f,out x);}}
  }
  static bool RootName(string path){return path!=null&&path.Length>3&&KnownDataNames.Contains(Name(path),CI);}
  static readonly string[] ApprovedPathValues={"FileSavePath","FileStoragePath","FileStorageDir","FileSaveDir","DataPath","DataDir","DataFolder","DataLocation","UserDataPath","UserDataDir","SavePath","StoragePath","StorageDir"};
  static IEnumerable<string> ConfiguredPaths(){
   var paths=new List<string>();foreach(var sub in new[]{@"Software\Tencent\WeChat",@"Software\Tencent\Weixin",@"Software\Tencent\WXWork",@"Software\Alibaba\AliWorkbench",@"Software\Alibaba\Qianniu"})try{
    using(var k=Registry.CurrentUser.OpenSubKey(sub,false)){
      if(k==null)continue;foreach(var n in ApprovedPathValues){var s=k.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;if(String.IsNullOrWhiteSpace(s))continue;string p=DiskCleaner.Canonical(Environment.ExpandEnvironmentVariables(s).Trim().Trim('"'));if(p!=null&&p.Length>3)paths.Add(p);}
    }
   }catch{}return paths.Distinct(CI);
  }
  static void Probe(Work w,string path){
   if(w.Stop||path==null)return;if(RootName(path)&&Owned(path)){w.RootPaths.Add(path);return;}
   // Probe exact product-specific child names only. No general recursion of personal directories.
   if(!SafeDirectory(path))return;
   foreach(var n in KnownDataNames){var p=At(path,n);if(p!=null&&Owned(p))w.RootPaths.Add(p);}
  }
  static void Seeds(Work w){
   foreach(var p in new[]{Docs,Home,Local,Roam,At(Roam,"Tencent"),At(Local,"Tencent")})Probe(w,p);
   foreach(var p in ConfiguredPaths())Probe(w,p);
   foreach(var drive in w.Scan.Drives){
    if(w.Stop)break;var root=DiskScope.Canonical(drive.Drive);if(root==null)continue;Probe(w,root);
    // One level of fixed-drive locations catches e.g. a user-selected data folder, regardless
    // of drive letter/name. Look only for exact app data roots, not files inside other folders.
    foreach(var p in Children(root,w,180)){
     if(w.Stop)break;if(RootSkip.Contains(Name(p))||Name(p).StartsWith("AppRescue",StringComparison.OrdinalIgnoreCase))continue;
     Probe(w,p);
    }
   }
  }
  static void Add(Work w,string product,string category,string root,string path,string why,bool browser=false,string singleFile=null){
   if(w.Stop||path==null||root==null||!DiskCleaner.Under(path,root)&&!Eq(path,root)||w.Existing(path)||!SafeDirectory(path))return;
   if(w.Scopes.Any(x=>Eq(x.Path,path)&&Eq(x.SingleFile,singleFile)))return;
   if(w.ScopeCount>=MaxScopes){w.Report.Limited=true;return;}w.ScopeCount++;
   var s=new Scope{Path=path,Root=root,Product=product,Category=category,Reason=why,Browser=browser,SingleFile=singleFile};
   string drive=Path.GetPathRoot(path);string key=product+"|"+category+"|"+drive;DataUsageGroup g;
   if(!w.Groups.TryGetValue(key,out g)){g=new DataUsageGroup{Product=product,Category=category,Drive=drive,Reason=why,Installed=w.IsInstalled(product)};w.Groups.Add(key,g);w.Report.Groups.Add(g);}
   s.Group=g;g.Roots.Add(root);if(product=="wxwork"&&category=="聊天相关缓存目录")g.MediaRoots.Add(path);w.Scopes.Add(s);
  }
  static void AddRel(Work w,string prod,string cat,string root,string basePath,string rel,string why){Add(w,prod,cat,root,At(basePath,rel),why);}
  static void LocateWeChat(Work w,string root,bool newVersion){
   foreach(var acct in Children(root,w,100)){
    // Legacy IDs are user-chosen, not necessarily wxid_. Prove the account by its exact
    // recognizable message/attachment structures before observing any file metadata.
    if(newVersion){
     if(!WxAccount.IsMatch(Name(acct))||!HasDir(acct,"db_storage")||!HasDir(acct,"msg"))continue;
     AddRel(w,"weixin","聊天数据库目录",root,acct,"db_storage","新版微信数据库目录，仅统计，不读内容、不清理。");
     AddRel(w,"weixin","聊天媒体及附件目录",root,acct,"msg","新版微信消息及媒体附件目录（含图片、视频、文件），仅统计；文件不是垃圾。");
     // Cache in a chat account can contain chat materials; it is not a safe web-cache leaf.
     AddRel(w,"weixin","聊天相关缓存目录",root,acct,"cache","微信账号下的聊天相关缓存用途未逐项核实，仅统计，须通过微信自身管理。");
     foreach(var rel in new[]{"business","temp"})AddRel(w,"weixin","其他聊天应用数据目录",root,acct,rel,"微信账号下的业务表情和临时资料目录，仅统计、不清理。");
    }else{
     if(!HasDir(acct,"Msg")&&!HasDir(acct,"FileStorage"))continue;
     AddRel(w,"weixin","聊天数据库目录",root,acct,"Msg","旧版微信消息目录，仅统计，不读数据库、不清理。");
     foreach(var rel in new[]{@"FileStorage\Image",@"FileStorage\Video",@"FileStorage\File",@"FileStorage\MsgAttach",@"FileStorage\Voice",@"FileStorage\Audio",@"FileStorage\Fav",@"FileStorage\CustomEmotion"})AddRel(w,"weixin","聊天媒体及附件目录",root,acct,rel,"旧版微信附件、媒体、收藏等资料目录，仅统计，不清理。");
     foreach(var rel in new[]{@"FileStorage\Cache",@"FileStorage\Temp"})AddRel(w,"weixin","聊天相关缓存目录",root,acct,rel,"微信聊天资料中的缓存用途未逐项核实，仅统计，须通过原应用管理。");
    }
   }
  }
  static void LocateWxWork(Work w,string root){
   foreach(var acct in Children(root,w,100)){
    if(!WorkAccount.IsMatch(Name(acct))||!HasDir(acct,"Data"))continue;
    AddRel(w,"wxwork","聊天及业务数据目录",root,acct,"Data","企业微信账户 Data 目录，可能含聊天和企业业务资料，仅统计，不读内容，不清理。");
    AddRel(w,"wxwork","聊天相关缓存目录",root,acct,"Cache","企业微信账户 Cache 路径可能含聊天媒体、文件或业务资料，区别于可再生网页/图形缓存，仅统计。");
    AddRel(w,"wxwork","聊天相关缓存目录",root,acct,"Temp","企业微信账户 Temp 路径用途未逐项核实，仅统计。");
   }
  }
  static void LocateQQ(Work w,string root){
   foreach(var acct in Children(root,w,100)){
    if(!QQAccount.IsMatch(Name(acct))||(!HasDir(acct,"FileRecv")&&!HasDir(acct,"Image")&&!HasDir(acct,"Msg")&&!new[]{"Msg3.0.db","Msg2.0.db"}.Any(f=>HasFile(acct,f))))continue;
    foreach(var rel in new[]{"FileRecv","Image","Video","Audio","Voice","CustomFace"})AddRel(w,"qq","聊天媒体及附件目录",root,acct,rel,"QQ 文件接收和聊天媒体目录，保护资料，仅统计。");
    AddRel(w,"qq","聊天数据库目录",root,acct,"Msg","QQ 消息目录，仅统计，不读内容。");
    foreach(var f in new[]{"Msg3.0.db","Msg2.0.db"})if(HasFile(acct,f))Add(w,"qq","聊天数据库目录",root,acct,"QQ 消息数据库文件，仅统计，不读内容。",false,f);
   }
  }
  static void LocateAli(Work w,string root){
   if(!HasDir(root,"NewAppData")||!HasDir(root,"NewQNSDKData")||!HasDir(root,"IMServiceDir")||!HasDir(root,"XNetData"))return;
   foreach(var p in new[]{@"XNetData\TBCache",@"NewAppData\tempImageDir",@"NewAppData\uiImageTemp",@"NewAppData\portraitImage"})AddRel(w,"qianniu","图片及应用缓存目录",root,root,p,"千牛应用数据下的图片、头像或专用缓存目录，未确认可再生性，全部仅统计。");
   foreach(var p in new[]{@"NewAppData\msgImage",@"NewAppData\msgLinkinfo","IMServiceDir"})AddRel(w,"qianniu","聊天及业务数据目录",root,root,p,"千牛消息、图片及业务资料目录，仅统计，不清理。");
   foreach(var p in new[]{@"System\log",@"System\dumps"})AddRel(w,"qianniu","运行日志及转储目录",root,root,p,"应用运行日志或转储，可能含敏感信息，仅统计，不读内容、不清理。");
  }
  static void LocateJingmai(Work w,string root){
   if(!HasDir(root,"ImageCache")||!HasDir(root,"File"))return;
   AddRel(w,"jingmai","图片及业务资料目录",root,root,"ImageCache","京麦图片缓存可能包含业务资料，仅统计，不清理。");
   AddRel(w,"jingmai","图片及业务资料目录",root,root,"File","京麦文件资料目录，仅统计，不清理。");
  }
  static bool CacheSignature(string dir){
   if(dir==null)return false;using(var chain=DiskCleaner.OpenChain(dir)){if(chain==null)return false;
    bool index=HasFile(dir,"index")||HasFile(At(dir,"index-dir"),"the-real-index");if(!index)return false;
    try{return new DirectoryInfo(dir).EnumerateFiles().Take(300).Any(f=>ChromiumFile.IsMatch(f.Name)&&!Eq(f.Name,"index")&&(f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System))==0);}catch{return false;}
   }
  }
  static void LocateBrowserData(Work w,string root,string prod){
   // Product directory is exact, a Chromium index+cache block signature is required.
   // These roots are deliberately read-only until installation and regeneration can be proven.
   var places=new List<string>{root};
   foreach(var p in Children(At(root,"Partitions"),w,32))places.Add(p);
   foreach(var p in Children(root,w,40))if(Name(p)=="Default"||Regex.IsMatch(Name(p),@"^Profile [0-9]{1,5}$",RegexOptions.IgnoreCase))places.Add(p);
   foreach(var place in places)foreach(var leaf in BrowserLeaves){var p=At(place,leaf);if(!CacheSignature(p))continue;
    Add(w,prod,"网页缓存结构目录",root,p,"仅核实该应用数据目录存在 Chromium 缓存文件结构；应用版本/归属或再生性未完全核实，不可清理。",true);
   }
  }
  static void Locate(Work w){
   foreach(var root in w.RootPaths.OrderBy(p=>p,CI)){if(w.Stop)break;
    if(!Owned(root))continue;
    switch(Name(root).ToLowerInvariant()){
     case "xwechat_files":LocateWeChat(w,root,true);break;
     case "wechat files":LocateWeChat(w,root,false);break;
     case "wxwork":LocateWxWork(w,root);break;
     case "tencent files":LocateQQ(w,root);break;
     case "aliworkbenchdata":LocateAli(w,root);break;
     case "jdm":LocateJingmai(w,root);break;
     case "kwaishop-seller-platform":LocateBrowserData(w,root,"kuaishou");break;
     case "doudian":LocateBrowserData(w,root,"douyin");break;
    }
   }
  }
  internal static string ProductName(string key){switch(key){case "weixin":return "微信";case "wxwork":return "企业微信";case "qianniu":return "千牛";case "qq":return "QQ";case "jingmai":return "京麦";case "kuaishou":return "快手小店";case "douyin":return "抖店 / 飞鸽";default:return "应用";}}
  static bool ProtectedFileName(string name){
   return PrivateSkip.Contains(name)||new[]{"Login Data","Cookies","Local State","Preferences","password","passwords","Token","Auth","Account","license","credentials","Credential","key","keychain"}.Contains(name,CI);
  }
  static void RecordFile(Work w,Scope s,string dir,FileInfo f){
   var g=s.Group;if(w.Stop){g.Partial=true;return;}w.Files++;if(w.Files%250==0)w.Update();
   try{
    if(ProtectedFileName(f.Name)||s.Browser&&!ChromiumFile.IsMatch(f.Name)||(f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Offline|FileAttributes.Device|FileAttributes.Directory))!=0){g.Skipped++;return;}
    if(s.SingleFile!=null&&!Eq(s.SingleFile,f.Name))return;
    string path=DiskScope.Canonical(f.FullName);if(path==null||!DiskCleaner.Under(path,dir)){g.Skipped++;g.Partial=w.Report.Limited=true;return;}if(w.Existing(path)||!w.Paths.Add(path)){g.Skipped++;return;}
    using(var h=DiskCleaner.OpenObserveFile(path)){
     DiskCleaner.Stamp info;if(!DiskCleaner.ReadObserveFile(h,path,out info)){g.Skipped++;g.Partial=w.Report.Limited=true;return;}
     g.Files++;g.Bytes+=info.Length;if(info.Length>=100L*1024*1024){g.LargeFiles++;g.LargeBytes+=info.Length;}
    }
   }catch{g.Skipped++;g.Partial=w.Report.Limited=true;}
  }
  static void Run(Work w){
   var q=new Queue<Node>();foreach(var s in w.Scopes)q.Enqueue(new Node{Scope=s,Dir=s.Path,Depth=0});
   while(q.Count>0&&!w.Stop&&DiskAccess.Verified){
    var n=q.Dequeue();var s=n.Scope;var g=s.Group;string dir=n.Dir;
    string visit=dir+(s.SingleFile==null?"":"|"+s.SingleFile);if(!w.Dirs.Add(visit)||w.Existing(dir)){g.Skipped++;continue;}
    w.Visited++;g.Dirs++;w.Update();
    using(var chain=DiskCleaner.OpenChain(dir)){
     if(chain==null){g.Skipped++;g.Partial=w.Report.Limited=true;continue;}
     try{
      if(s.SingleFile!=null){var f=new FileInfo(Path.Combine(dir,s.SingleFile));RecordFile(w,s,dir,f);continue;}
      int count=0;foreach(var f in new DirectoryInfo(dir).EnumerateFiles()){
       if(w.Stop||count>=MaxPerDir){g.Partial=w.Report.Limited=true;break;}count++;RecordFile(w,s,dir,f);
      }
      if(n.Depth>=MaxDepth){g.Partial=w.Report.Limited=true;continue;}
      int children=0;foreach(var d in new DirectoryInfo(dir).EnumerateDirectories()){
       if(w.Stop||children>=3000||q.Count>=17000){g.Partial=w.Report.Limited=true;break;}children++;
       if(!SafeChild(d)||s.Browser&&!Eq(d.Name,"index-dir")){g.Skipped++;continue;}
       var p=DiskScope.Canonical(d.FullName);if(p==null||!DiskCleaner.Under(p,dir)||w.Existing(p)){g.Skipped++;continue;}
       q.Enqueue(new Node{Scope=s,Dir=p,Depth=n.Depth+1});
      }
     }catch{g.Skipped++;g.Partial=w.Report.Limited=true;}
    }
   }
   if(w.Stop||q.Count>0){foreach(var n in q)n.Scope.Group.Partial=true;if(!w.Report.Cancelled)w.Report.Limited=true;}
  }
  static void Merge(Work w){
   var scan=w.Scan;var report=w.Report;scan.DataUsage=report;scan.Cancelled|=report.Cancelled;scan.Limited|=report.Limited;
   if(scan.Cancelled){
    report.Groups.Clear();foreach(var c in scan.Categories){c.Files.Clear();c.ObservedCount=0;c.ObservedBytes=0;c.ReadOnlyCount=0;c.ReadOnlyBytes=0;c.Status="已取消 · 未保留候选";}return;
   }
   foreach(var g in report.Groups.Where(g=>g.Files>0)){
    var c=new DiskCategory{Kind="protected-data",Name=ProductName(g.Product)+" · "+g.Category,Drive=g.Drive,Status=g.Partial?"保护资料 · 部分统计":"保护资料 · 仅统计",Hint=g.Reason+" 其中≥100 MB："+g.LargeFiles+" 个 / "+DiskCleaner.Fmt(g.LargeBytes)+"。点击扫描详情查看统计依据。",Installed=g.Installed,ObservedCount=g.Files,ObservedBytes=g.Bytes,ReadOnlyCount=g.Files,ReadOnlyBytes=g.Bytes,Skipped=g.Skipped,Partial=g.Partial};
    // Show only app-level root, not a private account or filename. Never authorize a file.
    foreach(var root in g.Roots)c.Roots.Add(new CleanRoot(root,"protected-data",0,0){ObserveOnly=true,ObserveReason=g.Reason});
    int index=scan.Categories.FindLastIndex(x=>x.Kind==g.Product||x.Kind=="protected-data"&&x.Name.StartsWith(ProductName(g.Product)+" · ",StringComparison.Ordinal));if(index<0)scan.Categories.Add(c);else scan.Categories.Insert(index+1,c);
   }
  }
  internal static List<string> ChatRoots43(DiskScan scan,CancellationToken token){
   var w=new Work(scan,token,MaxDirs,MaxSeconds*1000);
   Seeds(w);scan.Limited|=w.Report.Limited;
   return w.RootPaths.Where(p=>new[]{"WXWork","WeChat Files","xwechat_files"}.Contains(Name(p),CI)&&Owned(p)).ToList();
  }
  internal static IEnumerable<string> Buckets43(string root){
   var w=new Work(new DiskScan(),CancellationToken.None,MaxDirs,MaxSeconds*1000);
   foreach(var acct in Children(root,w,100)){
    if(!Owned(acct))continue;
    if(Eq(Name(root),"WXWork")&&WorkAccount.IsMatch(Name(acct))&&HasDir(acct,"Data")){foreach(var n in new[]{"Cache","Temp"})if(HasDir(acct,n))yield return At(acct,n);}
    if(Eq(Name(root),"WeChat Files")&&HasDir(acct,"Msg")&&HasDir(acct,"FileStorage"))yield return At(acct,"FileStorage");
    if(Eq(Name(root),"xwechat_files")&&WxAccount.IsMatch(Name(acct))&&HasDir(acct,"db_storage")&&HasDir(acct,"msg"))yield return At(acct,"msg");
   }
  }
  internal static DiskScan Scan(DiskScan scan,CancellationToken t,Action<string> progress=null){
   if(scan.Cancelled)return scan;if(!DiskAccess.Verified)return DiskCleaner.DeniedScan();var w=new Work(scan,t,MaxDirs,MaxSeconds*1000){Progress=progress};w.Update();Seeds(w);Locate(w);Run(w);Merge(w);return scan;
  }
#if RESCUE_TEST
  internal static DiskScan Fixture(DiskScan scan,IEnumerable<string> roots,CancellationToken t,int max=MaxDirs,long timeout=MaxSeconds*1000){
   var w=new Work(scan,t,max,timeout);foreach(var root in roots){string p=DiskScope.Canonical(root);if(RootName(p)&&Owned(p))w.RootPaths.Add(p);}Locate(w);Run(w);Merge(w);return scan;
  }
#endif
 }
}


