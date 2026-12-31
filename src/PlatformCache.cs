using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace AppRescueLab {
 // Each supported cache root is a known product-specific, regenerable Chromium/Firefox
 // cache leaf. No arbitrary "cache" directory discovery and no user-data content reads.
 internal static class PlatformCache {
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly Dictionary<string,Proof> liveProofs=new Dictionary<string,Proof>(CI);
  static readonly Regex VersionDir=new Regex(@"^[0-9]+(?:\.[0-9]+){1,5}[a-zA-Z]?$",RegexOptions.CultureInvariant);
  static readonly Regex StandardProfile=new Regex(@"^(Default|Profile [0-9]{1,5})$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex AliProfile=new Regex(@"^[0-9a-fA-F]{12,32}$",RegexOptions.CultureInvariant);
  // Qianniu CEF releases use a versioned, product-owned LocalAppData root and numbered instances.
  static readonly Regex QnCefRoot=new Regex(@"^QNCEF[0-9]{2,8}Temp$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex QnCefInstance=new Regex(@"^instance_[0-9]{1,5}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex QnCefProfile=new Regex(@"^(?:Default|[0-9a-fA-F]{12,32})$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex DouyinProfile=new Regex(@"^(?:[0-9a-fA-F]{12,64}|[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}|webview-(?:daren-)?[0-9]{1,5})$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex PddProfile=new Regex(@"^(?:[a-zA-Z0-9]{1,24}[_-][0-9a-fA-F]{16,64}|[0-9a-fA-F]{16,64}|StaticPddBrowser|Default|Profile [0-9]{1,5})$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex TencentWebProfile=new Regex(@"^(?:[a-zA-Z0-9]{1,24}[_-][0-9a-fA-F]{16,64}|[0-9a-fA-F]{16,64}|multitab|web_shell|game)$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
  static readonly Regex FirefoxProfile=new Regex(@"^[a-z0-9_-]{5,40}\.[a-z0-9._-]{1,60}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex ChromiumFile=new Regex(@"^(?:index|data_[0-9]{1,3}|f_[0-9a-f]{6,16}|[0-9a-f]{16}_[0-9s])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex FirefoxFile=new Regex(@"^[0-9a-f]{40}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex PddBrowserDir=new Regex(@"^pddbrowser[0-9]{2,4}$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly string[] CacheLeaves={@"Cache\Cache_Data","Cache",@"Code Cache\js",@"Code Cache\wasm","GPUCache","DawnGraphiteCache","DawnWebGPUCache"};
  static readonly string[] GlobalLeaves={"ShaderCache","GrShaderCache","GraphiteDawnCache",@"ShaderCache\GPUCache",@"GrShaderCache\GPUCache",@"GraphiteDawnCache\GPUCache"};
  static readonly string[] PersistentLeaves={@"GPUPersistentCache\GPUCache",@"GPUPersistentCache\DawnGraphiteCache"};
  static readonly Regex DigitsProfile=new Regex(@"^[0-9]{1,8}$",RegexOptions.CultureInvariant);
  static readonly Regex HexCacheDir=new Regex(@"^[0-9a-fA-F]{8,64}$",RegexOptions.CultureInvariant);
  const int MaxObserved=400000,MaxProfiles=256,MaxSamples=30000,MaxReadyPerCategory=20000,MaxReadyGlobal=65000;const double MaxReadySeconds=60,MaxReadyCategorySeconds=30;
  internal sealed class Proof {internal string Kind,Exe,Directory;internal bool Live;internal DiskCleaner.Stamp Identity;internal List<string> BrowserVersions=new List<string>();}
  sealed class Entry {internal string Name,Publisher,Install,Icon;internal bool Machine;}
  sealed class Observation {
   internal CleanRoot Root;internal string Path,Directory;internal long Bytes,Create,Write;internal DiskCleaner.Stamp[] Parents;
  }
  sealed class SampleComparer:IComparer<Observation>{public int Compare(Observation a,Observation b){int c=a.Bytes.CompareTo(b.Bytes);return c!=0?c:CI.Compare(a.Path,b.Path);}}
  sealed class ScanClock {
   internal readonly Stopwatch Clock=Stopwatch.StartNew();internal readonly CancellationToken Token;internal int Observed,Ready,Profiles;internal bool Limited;
   internal ScanClock(CancellationToken t){Token=t;}internal bool Stop{get{if(Token.IsCancellationRequested)return true;if(Clock.Elapsed.TotalSeconds>=78||Observed>=MaxObserved)Limited=true;return Limited;}}
  }
  static string Local{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));}}
  static string Roaming{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,Environment.SpecialFolderOption.DoNotVerify));}}
  static string Docs{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments,Environment.SpecialFolderOption.DoNotVerify));}}
  static string PublicDocs{get{return DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments,Environment.SpecialFolderOption.DoNotVerify));}}
  static string At(string basePath,string relative){try{return basePath==null?null:DiskScope.Canonical(Path.Combine(basePath,relative));}catch{return null;}}
  static bool Eq(string a,string b){return CI.Equals(a,b);}
  static string Unquote(string s){return (s??"").Trim().Trim('"').Trim();}
  static string IconPath(string s){var m=Regex.Match((s??"").Trim(),@"^""?(.+?\.exe)""?(?:,\s*-?\d+)?$",RegexOptions.IgnoreCase);return m.Success?InstallIdentityProbe.CanonicalExe(m.Groups[1].Value):null;}
  static bool Named(string actual,string product){
   if(Eq(actual,product))return true;
   if(actual==null||!actual.StartsWith(product+" ",StringComparison.OrdinalIgnoreCase))return false;
   var suffix=actual.Substring(product.Length+1).Trim();if(suffix.StartsWith("v",StringComparison.OrdinalIgnoreCase))suffix=suffix.Substring(1);
   return VersionDir.IsMatch(suffix);
  }
  static List<Entry> Entries(){
   var list=new List<Entry>();foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})try{
    using(var h=RegistryKey.OpenBaseKey(hive,view))using(var root=h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",false)){
     if(root==null)continue;
     foreach(var name in root.GetSubKeyNames())try{using(var k=root.OpenSubKey(name,false)){if(k==null)continue;string title=Convert.ToString(k.GetValue("DisplayName",""));if(!new[]{"千牛工作台","千牛","抖店工作台","拼多多商家工作台","微信","企业微信","京麦","QQ","腾讯QQ","QQ NT","QQ浏览器","360安全浏览器","360极速浏览器","Brave","Brave Browser","Opera","Opera Stable","Vivaldi"}.Any(product=>Named(title,product)))continue;list.Add(new Entry{Name=title,Machine=hive==RegistryHive.LocalMachine,Publisher=Convert.ToString(k.GetValue("Publisher","")),Install=Unquote(Convert.ToString(k.GetValue("InstallLocation",""))),Icon=IconPath(Convert.ToString(k.GetValue("DisplayIcon","")))});}}catch{}
    }
   }catch{}return list;
  }
  static bool Registrered(Entry e,string kind){
   string p=(e.Publisher??"").Replace("（","(").Replace("）",")");
   switch(kind){
    case "qianniu":return (Named(e.Name,"千牛工作台")||Named(e.Name,"千牛"))&&(Eq(p,"阿里巴巴(中国)有限公司")||Eq(p,"Alibaba (China) Co., Ltd."));
    case "douyin":return Named(e.Name,"抖店工作台")&&(Eq(p,"ByteDance")||Eq(p,"北京字节跳动科技有限公司")||Eq(p,"北京抖音科技有限公司"));
    case "pdd":return Named(e.Name,"拼多多商家工作台")&&(Eq(p,"拼多多")||Eq(p,"上海寻梦信息技术有限公司")||Eq(p,"Pinduoduo"));
    case "weixin":return Named(e.Name,"微信")&&(Eq(p,"腾讯科技(深圳)有限公司")||Eq(p,"Tencent"));
    case "wxwork":return Named(e.Name,"企业微信")&&(Eq(p,"腾讯科技(深圳)有限公司")||Eq(p,"Tencent"));
    case "jingmai":return Named(e.Name,"京麦")&&Eq(p,"北京京东尚科信息技术有限公司");
    case "qq":return (Named(e.Name,"QQ")||Named(e.Name,"腾讯QQ")||Named(e.Name,"QQ NT"))&&(Eq(p,"Tencent")||p.Contains("腾讯"));
    case "qqbrowser":return Named(e.Name,"QQ浏览器")&&(Eq(p,"Tencent")||p.Contains("腾讯"));
    case "360browser":return (Named(e.Name,"360安全浏览器")||Named(e.Name,"360极速浏览器"))&&(p.Contains("360")||p.IndexOf("Qihoo",StringComparison.OrdinalIgnoreCase)>=0||p.Contains("奇虎"));
    case "brave":return (Named(e.Name,"Brave")||Named(e.Name,"Brave Browser"))&&p.IndexOf("Brave",StringComparison.OrdinalIgnoreCase)>=0;
    case "opera":return (Named(e.Name,"Opera")||Named(e.Name,"Opera Stable"))&&p.IndexOf("Opera",StringComparison.OrdinalIgnoreCase)>=0;
    case "vivaldi":return Named(e.Name,"Vivaldi")&&p.IndexOf("Vivaldi",StringComparison.OrdinalIgnoreCase)>=0;
    default:return false;
   }
  }
  static string[] MainNames(string kind){switch(kind){
   case "qianniu":return new[]{"AliWorkbench.exe","Qianniu.exe"};
   case "douyin":return new[]{"doudian.exe","抖店工作台.exe"};
   case "pdd":return new[]{"PddWorkbench.exe"};
   case "weixin":return new[]{"Weixin.exe","WeChat.exe"};
   case "wxwork":return new[]{"WXWork.exe"};
   case "jingmai":return new[]{"JMAccountCenter.exe","JingMai.exe","JMWorkStation.exe"};case "qq":return new[]{"QQ.exe","QQNT.exe"};case "qqbrowser":return new[]{"QQBrowser.exe"};case "360browser":return new[]{"360se.exe","360chrome.exe","360chromex.exe"};case "brave":return new[]{"brave.exe"};case "opera":return new[]{"opera.exe","launcher.exe"};case "vivaldi":return new[]{"vivaldi.exe"};
   case "chrome":return new[]{"chrome.exe"};case "edge":return new[]{"msedge.exe"};case "firefox":return new[]{"firefox.exe"};default:return new string[0];
  }}
  // C-drive-only identity probing. Hold every physical ancestor and the exact, non-reparse
  // executable against rename/replacement while Windows reads version resources.
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,EntryPoint="CreateFileW")]
  static extern SafeFileHandle OpenVersionFile(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
  internal static bool TryLocalVersion(string path,out FileVersionInfo version,out DiskCleaner.Stamp stamp){
   version=null;stamp=new DiskCleaner.Stamp();path=DiskScope.Canonical(path);if(path==null)return false;
   try{using(var chain=DiskCleaner.OpenChain(Path.GetDirectoryName(path))){
    if(chain==null||!DiskScope.ParentHeld(path)||!DiskAccess.Verified)return false;
    using(var h=OpenVersionFile(path,0x80,3,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
     if(!DiskCleaner.ReadObserveFile(h,path,out stamp))return false;
     version=FileVersionInfo.GetVersionInfo(path);
     DiskCleaner.Stamp again;return version!=null&&DiskCleaner.ReadObserveFile(h,path,out again)&&stamp.SameFile(again);
    }
   }}catch{return false;}
  }
  static string IdentityAt(string root,string name){
   try{return root==null||root.Length<=3?null:InstallIdentityProbe.CanonicalExe(Path.Combine(root,name));}catch{return null;}
  }
  static bool TaobaoPublisher(string p){return Eq((p??"").Trim(),"TAOBAO (CHINA) SOFTWARE CO.,LTD.")||Eq((p??"").Trim(),"TAOBAO (CHINA) SOFTWARE CO., LTD.")||Eq((p??"").Trim(),"淘宝（中国）软件有限公司")||Eq((p??"").Trim(),"淘宝(中国)软件有限公司");}
  static bool TencentPublisher(string p){return new[]{"Tencent","Tencent Technology (Shenzhen) Company Limited","Tencent Technology (Shenzhen) Co., Ltd.","Tencent Technology (Shenzhen) Co.,Ltd.","腾讯科技(深圳)有限公司","腾讯科技（深圳）有限公司","深圳市腾讯计算机系统有限公司"}.Contains(p,CI);}
  // The sole exception for disk operations: a tightly identified, exact executable's
  // version/signature metadata. Cache and file operations never call this path helper.
  internal static bool TryIdentityVersion(string path,out FileVersionInfo version,out DiskCleaner.Stamp stamp){
   version=null;stamp=new DiskCleaner.Stamp();
   string p=InstallIdentityProbe.CanonicalExe(path);if(p==null||!DiskAccess.InScope||!DiskAccess.Verified)return false;
   return DiskScope.HasPrefix(p)?TryLocalVersion(p,out version,out stamp):InstallIdentityProbe.TryVersion(p,out version,out stamp);
  }
  static bool ExistsTrustedExe(string path,string kind,bool registry,bool machineAli,out DiskCleaner.Stamp stamp){
   stamp=new DiskCleaner.Stamp();path=InstallIdentityProbe.CanonicalExe(path);
   if(path==null||!MainNames(kind).Contains(Path.GetFileName(path),CI))return false;
   FileVersionInfo v;if(!TryIdentityVersion(path,out v,out stamp))return false;
   try{string p=v.ProductName??"",c=v.CompanyName??"";bool foreign=!DiskScope.HasPrefix(path);
     switch(kind){
      case "pdd":return Eq(p,"拼多多商家工作台")&&(Eq(c,"上海寻梦信息技术有限公司")||Eq(c,"Pinduoduo"));
      case "weixin":return (Eq(p,"Weixin")||Eq(p,"WeChat")||Eq(p,"微信"))&&(foreign?TencentPublisher(c):Eq(c,"Tencent")||c.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)>=0||c.Contains("腾讯"));
      case "wxwork":return (Eq(p,"企业微信")||Eq(p,"WXWork")||Eq(p,"WeCom"))&&(foreign?TencentPublisher(c):Eq(c,"Tencent")||c.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)>=0||c.Contains("腾讯"));
      // For a blank Ali launcher outside C the old registry-only fallback is insufficient.
      // Require exact machine registration + verified local Authenticode vendor on that specific file.
      case "qianniu":{
       if(!foreign)return registry&&(String.IsNullOrWhiteSpace(p)||Eq(p,"AliWorkbench")||p.Contains("千牛"));
       if((Eq(p,"AliWorkbench")||Eq(p,"千牛")||Eq(p,"千牛工作台"))&&(Eq(c,"Alibaba (China) Co., Ltd.")||Eq(c,"阿里巴巴(中国)有限公司")||Eq(c,"阿里巴巴（中国）有限公司")||TaobaoPublisher(c)))return true;
       if(!registry||!machineAli||!String.IsNullOrWhiteSpace(p)||!String.IsNullOrWhiteSpace(c)||!Eq(Path.GetFileName(path),"AliWorkbench.exe"))return false;
       string signer;DiskCleaner.Stamp signed;
       return InstallIdentityProbe.TryAuthenticodePublisher(path,out signer,out signed)&&stamp.SameFile(signed)&&TaobaoPublisher(signer);
      }
      case "douyin":return registry&&(Eq(p,"doudian")||p.Contains("抖店"));
      case "jingmai":return (!foreign&&registry)||((Eq(p,"京麦")||Eq(p,"京东-京麦"))&&(Eq(c,"京东JD.com")||Eq(c,"北京京东尚科信息技术有限公司")||Eq(c,"JD.com")));
      case "qq":return (Eq(p,"QQ")||Eq(p,"腾讯QQ")||Eq(p,"QQ NT"))&&(foreign?TencentPublisher(c):c.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)>=0||c.Contains("腾讯"));
      case "qqbrowser":return (Eq(p,"QQBrowser")||Eq(p,"QQ浏览器"))&&(foreign?TencentPublisher(c):c.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)>=0||c.Contains("腾讯"));
      case "360browser":return p.Contains("360")&&(c.Contains("360")||c.IndexOf("Qihoo",StringComparison.OrdinalIgnoreCase)>=0||c.Contains("奇虎"));
      case "brave":return p.IndexOf("Brave",StringComparison.OrdinalIgnoreCase)>=0&&c.IndexOf("Brave",StringComparison.OrdinalIgnoreCase)>=0;
      case "opera":return p.IndexOf("Opera",StringComparison.OrdinalIgnoreCase)>=0&&c.IndexOf("Opera",StringComparison.OrdinalIgnoreCase)>=0;
      case "vivaldi":return p.IndexOf("Vivaldi",StringComparison.OrdinalIgnoreCase)>=0&&c.IndexOf("Vivaldi",StringComparison.OrdinalIgnoreCase)>=0;
      case "chrome":return foreign?Eq(p,"Google Chrome")&&Eq(c,"Google LLC"):Eq(p,"Google Chrome")||Eq(c,"Google LLC");
      case "edge":return Eq(p,"Microsoft Edge")&&c.IndexOf("Microsoft",StringComparison.OrdinalIgnoreCase)>=0;
      case "firefox":return foreign?Eq(p,"Firefox")&&c.IndexOf("Mozilla",StringComparison.OrdinalIgnoreCase)>=0:Eq(p,"Firefox")||c.IndexOf("Mozilla",StringComparison.OrdinalIgnoreCase)>=0;
      default:return false;
     }
   }catch{return false;}
  }
  static List<string> Children(string dir,Regex pattern,int max=MaxProfiles){
   var result=new List<string>();dir=DiskScope.Canonical(dir);if(dir==null)return result;
   using(var chain=DiskCleaner.OpenChain(dir)){
    if(chain==null)return result;try{foreach(var info in new DirectoryInfo(dir).EnumerateDirectories()){
     if(result.Count>=max)break;if(!pattern.IsMatch(info.Name)||(info.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)continue;
     string child=DiskScope.Canonical(info.FullName);if(child!=null&&DiskCleaner.Under(child,dir))result.Add(child);
    }}catch{}
   }return result;
  }
  static IEnumerable<string> AppPaths(string exe){
   var result=new List<string>();foreach(var hive in new[]{RegistryHive.LocalMachine,RegistryHive.CurrentUser})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})try{using(var h=RegistryKey.OpenBaseKey(hive,view))using(var k=h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+exe,false)){if(k==null)continue;string path=IconPath(Convert.ToString(k.GetValue(null,"")));if(path!=null)result.Add(path);}}catch{}return result.Distinct(CI);
  }
  static bool MachineAliPath(Entry e,string path){
   if(e==null||!e.Machine||!Registrered(e,"qianniu"))return false;string install=InstallIdentityProbe.CanonicalDirectory(e.Install);if(install==null||install.Length<=3||!Eq(path,IdentityAt(install,"AliWorkbench.exe")))return false;
   // Independent machine-level App Paths registration must agree with the exact uninstall installation root.
   foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})try{
    using(var h=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))using(var k=h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\AliWorkbench.exe",false)){
     if(k==null)continue;string value=IconPath(Convert.ToString(k.GetValue(null,"")));
     string dir=InstallIdentityProbe.CanonicalDirectory(Unquote(Convert.ToString(k.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames))));
     if(Eq(value,path)||Eq(dir,install))return true;
    }
   }catch{}
   return false;
  }
  static Proof MakeProof(string kind,string path,bool live,DiskCleaner.Stamp stamp){
   return new Proof{Kind=kind,Exe=path,Directory=Path.GetDirectoryName(path),Live=live,Identity=stamp};
  }
  static Proof Verify(string kind,List<Entry> entries){
   if(kind=="temp"||kind=="winshader")return new Proof{Kind=kind};
   DiskCleaner.Stamp stamp;
   if(new[]{"chrome","edge","firefox","brave","vivaldi","opera","qqbrowser","360browser"}.Contains(kind)){
    string rel=kind=="chrome"?@"Google\Chrome\Application\chrome.exe":kind=="edge"?@"Microsoft\Edge\Application\msedge.exe":kind=="firefox"?@"Mozilla Firefox\firefox.exe":kind=="brave"?@"BraveSoftware\Brave-Browser\Application\brave.exe":kind=="vivaldi"?@"Vivaldi\Application\vivaldi.exe":kind=="opera"?@"Opera\launcher.exe":kind=="qqbrowser"?@"Tencent\QQBrowser\QQBrowser.exe":@"360\360Chrome\Chrome\Application\360chrome.exe";
    foreach(var path in AppPaths(MainNames(kind)[0]))if(ExistsTrustedExe(path,kind,false,false,out stamp))return MakeProof(kind,path,false,stamp);
    foreach(var basePath in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolderOption.DoNotVerify),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolderOption.DoNotVerify),Local}){
     // Standard default-directory probes remain C-only. Outside C, only exact registered/live paths.
     string path=At(basePath,rel);if(ExistsTrustedExe(path,kind,false,false,out stamp))return MakeProof(kind,path,false,stamp);
    }
   }
   foreach(var e in entries.Where(x=>Registrered(x,kind))){
    var paths=new List<string>();if(e.Icon!=null)paths.Add(e.Icon);
    string install=InstallIdentityProbe.CanonicalDirectory(e.Install);
    if(install!=null&&install.Length>3){
     foreach(var n in MainNames(kind)){
      paths.Add(IdentityAt(install,n));
      // Prior known version subfolder discovery may run only on C. Never walk D/E etc.
      if(DiskScope.HasPrefix(install))foreach(var version in Children(install,VersionDir,24))paths.Add(At(version,n));
     }
    }
    foreach(var path in paths.Where(x=>x!=null).Distinct(CI).Take(64)){
     if(!ExistsTrustedExe(path,kind,true,kind=="qianniu"&&!DiskScope.HasPrefix(path)&&MachineAliPath(e,path),out stamp))continue;
     var p=MakeProof(kind,path,false,stamp);
     if(kind=="pdd")PopulateBrowserVersions(p,install);
     return p;
    }
   }
   // Exact Windows App Paths values are another supported, non-enumerating registration.
   foreach(var n in MainNames(kind))foreach(var path in AppPaths(n))
    if(ExistsTrustedExe(path,kind,false,false,out stamp)){var p=MakeProof(kind,path,false,stamp);if(kind=="pdd")PopulateBrowserVersions(p,null);return p;}
   return VerifyLive(kind);
  }
  static List<string> VerifiedLivePaths(IEnumerable<string> names){
   var result=new List<string>();
   foreach(var name in names)try{foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name)))using(p){using(var h=API.OpenProcess(0x1000,false,p.Id)){
    if(h.IsInvalid)continue;int session;if(!API.ProcessIdToSessionId(p.Id,out session)||session!=PrivilegePolicy.Self.Session)continue;
    long born,exit,k,u;if(!API.GetProcessTimes(h,out born,out exit,out k,out u)||exit!=0)continue;
    H token;if(!API.OpenProcessToken(h,8,out token))continue;
    using(token)using(var ident=new System.Security.Principal.WindowsIdentity(token.DangerousGetHandle())){int tokenSession,needed;if(ident.User==null||ident.User.Value!=PrivilegePolicy.Self.Sid||!API.GetTokenInformation(token,12,out tokenSession,4,out needed)||tokenSession!=session)continue;}
    var sb=new System.Text.StringBuilder(2048);int n=sb.Capacity;if(!API.QueryFullProcessImageName(h,0,sb,ref n))continue;
    long born2,exit2,k2,u2;if(!API.GetProcessTimes(h,out born2,out exit2,out k2,out u2)||born2!=born||exit2!=0)continue;
    string path=InstallIdentityProbe.CanonicalExe(sb.ToString());if(path!=null&&Eq(Path.GetFileName(path),name))result.Add(path);
   }}}catch{}
   return result.Distinct(CI).Take(24).ToList();
  }
  static Proof VerifyLive(string kind){
   DiskCleaner.Stamp stamp;
   foreach(var path in VerifiedLivePaths(MainNames(kind)))if(ExistsTrustedExe(path,kind,false,false,out stamp)){
    var proof=MakeProof(kind,path,true,stamp);if(kind=="pdd")PopulateBrowserVersions(proof,null);lock(liveProofs)liveProofs[kind]=proof;return proof;
   }
   lock(liveProofs){Proof proof;if(liveProofs.TryGetValue(kind,out proof)&&ExistsTrustedExe(proof.Exe,kind,false,false,out stamp)&&proof.Identity.SameFile(stamp)){if(kind=="pdd")PopulateBrowserVersions(proof,null);return proof;}liveProofs.Remove(kind);}return null;
  }
  static bool BrowserProof(string exe,string parent,out string variant){
   variant=null;var path=InstallIdentityProbe.CanonicalExe(exe);if(path==null||!Eq(Path.GetFileName(path),"pddwebworkbench.exe"))return false;
   string dir=Path.GetDirectoryName(path);
   if(!Eq(Path.GetDirectoryName(dir),parent)||!PddBrowserDir.IsMatch(Path.GetFileName(dir)))return false;
   FileVersionInfo v;DiskCleaner.Stamp stamp;if(!TryIdentityVersion(path,out v,out stamp)||!Eq(v.ProductName,"PddBrowser")||!Eq(v.CompanyName,"The PddBrowser Authors"))return false;
   variant=Path.GetFileName(dir);return true;
  }
  static void PopulateBrowserVersions(Proof p,string install){
   if(p==null||p.Kind!="pdd")return;
   var roots=new List<string>{p.Directory};
   if(install!=null&&DiskScope.HasPrefix(install)){roots.Add(install);roots.AddRange(Children(install,VersionDir,32));}
   var variants=Children(At(PublicDocs,"PDD"),PddBrowserDir,24).Select(Path.GetFileName).Distinct(CI).ToList();
   var live=VerifiedLivePaths(new[]{"pddwebworkbench.exe"});
   var verified=new List<string>();
   foreach(var root in roots.Where(x=>x!=null).Distinct(CI).Take(32)){
    var exact=new List<string>();
    if(DiskScope.HasPrefix(root))foreach(var b in Children(root,PddBrowserDir,12))exact.Add(At(b,"pddwebworkbench.exe"));
    // Foreign-volume candidate is the exact runtime executable under a verified installed app,
    // using variant names already observed on C or a same-user live runtime; never enumerate D.
    else foreach(var variant in variants)exact.Add(IdentityAt(root,variant+@"\pddwebworkbench.exe"));
    exact.AddRange(live.Where(x=>DiskCleaner.Under(x,root)));
    foreach(var path in exact.Where(x=>x!=null).Distinct(CI).Take(48)){string variant;if(BrowserProof(path,root,out variant))verified.Add(variant);}
   }
   p.BrowserVersions=verified.Distinct(CI).ToList();
  }
  static bool Leaf(string path,string profile){
   if(profile==null||path==null)return false;
   return CacheLeaves.Any(x=>Eq(At(profile,x),path));
  }
  static bool GlobalLeaf(string path,string basePath){return basePath!=null&&GlobalLeaves.Any(x=>Eq(At(basePath,x),path));}
  static bool PersistentLeaf(string path,string basePath){return basePath!=null&&PersistentLeaves.Any(x=>Eq(At(basePath,x),path));}
  static bool ProfileLeaf(string path,string basePath,Regex pattern){
   if(basePath==null||!DiskCleaner.Under(path,basePath))return false;string part=path.Substring(basePath.Length+1).Split('\\')[0];
   return pattern.IsMatch(part)&&Leaf(path,At(basePath,part));
  }
  // Keep the exact instance and profile boundaries; no matching a generic cache name elsewhere.
  static string QnCefInstancePath(string path,string local){
   if(local==null||!DiskCleaner.Under(path,local))return null;
   var parts=path.Substring(local.Length+1).Split('\\');
   if(parts.Length<3||!QnCefRoot.IsMatch(parts[0])||!QnCefInstance.IsMatch(parts[1]))return null;
   return At(local,parts[0]+@"\"+parts[1]);
  }
  static bool QnCefLeaf(string path,string local){
   var instance=QnCefInstancePath(path,local);
   return instance!=null&&(GlobalLeaf(path,instance)||ProfileLeaf(path,instance,QnCefProfile));
  }
  static string PddVariant(string path){return PddVariant(path,PublicDocs);}
  static string PddVariant(string path,string publicDocs){
   string b=At(publicDocs,"PDD");if(b==null||!DiskCleaner.Under(path,b))return null;var parts=path.Substring(b.Length+1).Split('\\');
   if(parts.Length<3||!PddBrowserDir.IsMatch(parts[0])||!Eq(parts[1],"User Data"))return null;var basePath=At(b,parts[0]+@"\User Data");return GlobalLeaf(path,basePath)||(parts.Length>=4&&PddProfile.IsMatch(parts[2])&&Leaf(path,At(basePath,parts[2])))?parts[0]:null;
  }
  internal static bool Allowed(CleanRoot root){return AllowedAt(root,Local,Roaming,Docs,PublicDocs);}
  static bool AllowedAt(CleanRoot root,string local,string roam,string docs,string pub){
   if(root==null||root.AgeDays<1||!Eq(DiskScope.Canonical(root.Path),root.Path))return false;
   string p=root.Path;switch(root.Kind){
    case "qianniu":return ProfileLeaf(p,At(local,"QianniuTemp"),AliProfile)||GlobalLeaf(p,At(local,"QianniuTemp"))||QnCefLeaf(p,local);
    case "douyin":return Leaf(p,At(roam,"抖店工作台"))||GlobalLeaf(p,At(roam,"抖店工作台"))||ProfileLeaf(p,At(roam,@"抖店工作台\Partitions"),DouyinProfile);
    case "pdd":return PddVariant(p,pub)!=null;
    case "weixin":return ProfileLeaf(p,At(roam,@"Tencent\xwechat\radium\web\profiles"),TencentWebProfile)||GlobalLeaf(p,At(roam,@"Tencent\xwechat\radium\web"));
    case "wxwork":return Leaf(p,At(docs,@"WXWork\Default"))||Leaf(p,At(docs,@"WXWork\qtCef"))||GlobalLeaf(p,At(docs,"WXWork"))||ProfileLeaf(p,At(local,@"wxworkweb\User Data"),StandardProfile)||GlobalLeaf(p,At(local,@"wxworkweb\User Data"))||ProfileLeaf(p,At(roam,@"Tencent\WXWork\radium\web\profiles"),TencentWebProfile)||GlobalLeaf(p,At(roam,@"Tencent\WXWork\radium\web"));
    case "chrome":return BrowserLeaf(p,At(local,@"Google\Chrome\User Data"));
    case "edge":return BrowserLeaf(p,At(local,@"Microsoft\Edge\User Data"));
    case "brave":return BrowserLeaf(p,At(local,@"BraveSoftware\Brave-Browser\User Data"));
    case "vivaldi":return BrowserLeaf(p,At(local,@"Vivaldi\User Data"));
    case "qqbrowser":return BrowserLeaf(p,At(local,@"Tencent\QQBrowser\User Data"));
    case "360browser":return BrowserLeaf(p,At(local,@"360Chrome\Chrome\User Data"))||BrowserLeaf(p,At(roam,@"360se6\User Data"));
    case "opera":return Leaf(p,At(roam,@"Opera Software\Opera Stable"))||Leaf(p,At(local,@"Opera Software\Opera Stable"))||GlobalLeaf(p,At(roam,@"Opera Software\Opera Stable"))||GlobalLeaf(p,At(local,@"Opera Software\Opera Stable"));
    case "qq":{var baseQQ=At(roam,@"Tencent\QQ\webkit_cache");if(baseQQ==null||!DiskCleaner.Under(p,baseQQ))return false;string part=p.Substring(baseQQ.Length+1);return DigitsProfile.IsMatch(part)&&Eq(p,At(baseQQ,part));}
    case "firefox":{
     var b=At(local,@"Mozilla\Firefox\Profiles");if(b==null||!DiskCleaner.Under(p,b))return false;
     var a=p.Substring(b.Length+1).Split('\\');return a.Length==3&&FirefoxProfile.IsMatch(a[0])&&Eq(a[1],"cache2")&&Eq(a[2],"entries");
    }
    default:return false;
   }
  }
  static bool BrowserLeaf(string path,string basePath){return ProfileLeaf(path,basePath,StandardProfile)||GlobalLeaf(path,basePath);}
  internal static bool DynamicLeaf(CleanRoot root){if(root==null||!DiskScope.IsC(root.Path)||String.IsNullOrEmpty(root.DynamicBase)||root.AgeDays<1)return false;var b=DiskScope.Canonical(root.DynamicBase);if(b==null||!Eq(b,root.DynamicBase))return false;if(Leaf(root.Path,b)||GlobalLeaf(root.Path,b)||ProfileLeaf(root.Path,b,StandardProfile)||ProfileLeaf(root.Path,b,PddProfile)||ProfileLeaf(root.Path,b,TencentWebProfile)||ProfileLeaf(root.Path,b,AliProfile))return true;return ProfileLeaf(root.Path,At(b,"Partitions"),DouyinProfile);}
  internal static bool FileAllowed(CleanRoot root,string path){
   if(root==null||!DiskScope.IsC(root.Path)||!DiskScope.IsC(path)||!DiskCleaner.Under(path,root.Path))return false;
   string relative=path.Substring(root.Path.Length+1);if(root.Kind=="firefox")return FirefoxFile.IsMatch(relative);
   return ChromiumFile.IsMatch(relative)||Eq(relative,@"index-dir\the-real-index");
  }
  internal static bool VerifyForDelete(CleanRoot root,Dictionary<string,Proof> proofs){
   if(root==null||!DiskScope.IsC(root.Path)||(root.DynamicBase!=null&&!DiskScope.IsC(root.DynamicBase)))return false;
#if RESCUE_TEST
   if(root.TestFixture&&!root.TestExternalIdentity)return true;
#endif
   if(root.Kind=="temp")return true;Proof p;if(!proofs.TryGetValue(root.Kind,out p)||p==null||InstallIdentityProbe.CanonicalExe(p.Exe)==null||InstallIdentityProbe.CanonicalDirectory(p.Directory)==null||!root.InstallStamp.HasValue||!Eq(root.ProofExe,p.Exe)||!root.InstallStamp.Value.SameFile(p.Identity))return false;
   if(!String.IsNullOrEmpty(root.DynamicBase))return Eq(root.ProofExe,p.Exe)&&DynamicLeaf(root)&&DynamicCacheEvidence.Allows(root.Kind,root.Path,root.ProofExe);return root.Kind!="pdd"||p.BrowserVersions.Contains(PddVariant(root.Path),CI);
  }
  internal static Dictionary<string,Proof> VerifyForDelete(IEnumerable<DiskFile> files){
   var entries=Entries();var all=new Dictionary<string,Proof>(CI);
   foreach(var kind in files.Select(f=>f.Root.Kind).Distinct(CI)){
#if RESCUE_TEST
    if(files.Where(f=>f.Root.Kind==kind).All(f=>f.Root.TestFixture&&!f.Root.TestExternalIdentity)){all[kind]=new Proof{Kind=kind};continue;}
#endif
    try{all[kind]=Verify(kind,entries);}catch{all[kind]=null;}
   }return all;
  }
  static void AddRoot(DiskCategory c,string path,bool readOnly=false,string reason=null,bool unknown=false,DynamicProfile dyn=null,int depth=0){
   path=DiskScope.Canonical(path);if(path==null)return;
   using(var physical=DiskCleaner.OpenChain(path)){if(physical==null)return;}
   var root=new CleanRoot(path,c.Kind,c.Kind=="temp"?7:1,depth){ObserveOnly=readOnly,ObserveReason=reason,UnknownFormatFolder=unknown};
   if(dyn!=null){root.DynamicBase=dyn.BasePath;root.ProofExe=dyn.ProofExe;root.ObserveOnly|=!dyn.AllowDelete||!DynamicCacheEvidence.Allows(c.Kind,path,dyn.ProofExe);root.ObserveReason=root.ObserveOnly?dyn.Reason:null;}
   if(!c.Installed&&!c.Universal){root.ObserveOnly=true;root.ObserveReason="未核实明确的安装身份，仅统计；只扫描C盘缓存。";}
   if(CanObserve(root))c.Roots.Add(root);
  }
  static void AddProfile(DiskCategory c,string profile,DynamicProfile dyn=null){
   if(profile==null)return;
   foreach(string leaf in CacheLeaves)AddRoot(c,At(profile,leaf),false,null,false,dyn);
   // Older ambiguous shader name: report only recognized cache formats, never delete.
   AddRoot(c,At(profile,"DawnCache"),true,"旧版图形缓存格式待核实，仅统计",false,dyn);
  }
  static void AddGlobal(DiskCategory c,string profile,DynamicProfile dyn=null){
   if(profile==null)return;
   foreach(string leaf in GlobalLeaves)AddRoot(c,At(profile,leaf),false,null,false,dyn);
   foreach(string leaf in PersistentLeaves)AddRoot(c,At(profile,leaf),true,"持久图形缓存数据库，仅统计",true,dyn);
  }
  static void AddChildren(DiskCategory c,string path,Regex names,ScanClock clock,DynamicProfile dyn=null){
   if(path==null)return;foreach(var profile in Children(path,names)){if(clock.Stop||clock.Profiles>=MaxProfiles){c.Partial=true;break;}clock.Profiles++;AddProfile(c,profile,dyn);}
  }
  static void AddBrowser(DiskCategory c,string path,ScanClock clock){AddGlobal(c,path);AddChildren(c,path,StandardProfile,clock);}
  static bool ExactReadOnly(CleanRoot root){
   string p=root.Path;
   if(root.Kind=="winshader"){string b=At(Local,"D3DSCache");return b!=null&&DiskCleaner.Under(p,b)&&HexCacheDir.IsMatch(p.Substring(b.Length+1));}
   if(root.Kind=="weixin"&&Eq(p,At(Roaming,@"Tencent\xwechat\radium\cache")))return true;
   if(root.Kind=="wxwork"&&(Eq(p,At(Roaming,@"Tencent\WXWork\radium\cache"))||Eq(p,At(Docs,@"WXWork\Global\CefCache"))))return true;
   var basePaths=new List<string>();switch(root.Kind){
    case "qianniu":basePaths.Add(At(Local,"QianniuTemp"));basePaths.Add(QnCefInstancePath(p,Local));break;
    case "douyin":basePaths.Add(At(Roaming,"抖店工作台"));break;
    case "pdd":{string basePdd=At(PublicDocs,"PDD");if(basePdd!=null&&DiskCleaner.Under(p,basePdd)){string part=p.Substring(basePdd.Length+1).Split('\\')[0];if(PddBrowserDir.IsMatch(part))basePaths.Add(At(basePdd,part+@"\User Data"));}break;}
    case "weixin":basePaths.Add(At(Roaming,@"Tencent\xwechat\radium\web"));break;
    case "wxwork":basePaths.Add(At(Docs,"WXWork"));basePaths.Add(At(Local,@"wxworkweb\User Data"));basePaths.Add(At(Roaming,@"Tencent\WXWork\radium\web"));break;
    case "chrome":basePaths.Add(At(Local,@"Google\Chrome\User Data"));break;
    case "edge":basePaths.Add(At(Local,@"Microsoft\Edge\User Data"));break;
    case "brave":basePaths.Add(At(Local,@"BraveSoftware\Brave-Browser\User Data"));break;
    case "vivaldi":basePaths.Add(At(Local,@"Vivaldi\User Data"));break;
    case "opera":basePaths.Add(At(Roaming,@"Opera Software\Opera Stable"));basePaths.Add(At(Local,@"Opera Software\Opera Stable"));break;
    case "qqbrowser":basePaths.Add(At(Local,@"Tencent\QQBrowser\User Data"));break;
    case "360browser":basePaths.Add(At(Local,@"360Chrome\Chrome\User Data"));basePaths.Add(At(Roaming,@"360se6\User Data"));break;
   }
   return basePaths.Any(b=>PersistentLeaf(p,b));
  }
  static bool LegacyDawn(CleanRoot root){
   if(!Eq(Path.GetFileName(root.Path),"DawnCache"))return false;
   string profile=Path.GetDirectoryName(root.Path);
   // Authorize the observation only if the exact sibling leaf could have been verified
   // for this product. Never authorize deletion of this older format itself.
   var sibling=new CleanRoot(At(profile,"GPUCache"),root.Kind,1,0){DynamicBase=root.DynamicBase,ProofExe=root.ProofExe};
   return sibling.Path!=null&&(Allowed(sibling)||(!String.IsNullOrEmpty(root.DynamicBase)&&DynamicLeaf(sibling)));
  }
  static bool CanObserve(CleanRoot root){
   if(root==null||!Eq(DiskScope.Canonical(root.Path),root.Path))return false;
#if RESCUE_TEST
   if(root.TestFixture)return true;
#endif
   if(!root.ObserveOnly)return DiskCleaner.AllowedRoot(root);
   if(Allowed(root)||ExactReadOnly(root)||LegacyDawn(root))return true;
   if(!String.IsNullOrEmpty(root.DynamicBase))return DynamicLeaf(root);
   return false;
  }
  static void Discover(DiskCategory c,Proof proof,ScanClock clock){
   c.Installed=proof!=null;c.Universal=c.Kind=="temp"||c.Kind=="winshader";
   switch(c.Kind){
    case "temp":{string root=At(Local,"Temp");if(root!=null)c.Roots.Add(new CleanRoot(root,c.Kind,7,2));c.Hint="Windows 当前用户 Temp；只识别临时后缀，不碰其他文件。";break;}
    case "winshader":foreach(var dir in Children(At(Local,"D3DSCache"),HexCacheDir,128))AddRoot(c,dir,true,"Windows管理的图形缓存，使用系统存储清理",true);c.Hint="DirectX 着色器缓存由 Windows 管理，使用「Windows 存储」手动清理。";break;
    case "qianniu":
     AddChildren(c,At(Local,"QianniuTemp"),AliProfile,clock);AddGlobal(c,At(Local,"QianniuTemp"));
     foreach(var cef in Children(Local,QnCefRoot,24)){if(clock.Stop){c.Partial=true;break;} foreach(var instance in Children(cef,QnCefInstance,48)){
      if(clock.Stop||clock.Profiles>=MaxProfiles){c.Partial=true;break;}AddGlobal(c,instance);AddChildren(c,instance,QnCefProfile,clock);
     }}
     c.Hint="识别千牛 QianniuTemp 及版本化 QNCEF 临时网页缓存。只清理明确缓存叶与已核实文件；聊天、IM、账号和业务资料不纳入清理。";break;
    case "douyin":AddProfile(c,At(Roaming,"抖店工作台"));AddGlobal(c,At(Roaming,"抖店工作台"));AddChildren(c,At(Roaming,@"抖店工作台\Partitions"),DouyinProfile,clock);break;
    case "pdd":{
     List<string> variants=Children(At(PublicDocs,"PDD"),PddBrowserDir,12).Select(Path.GetFileName).Concat(proof==null?Enumerable.Empty<string>():proof.BrowserVersions).Distinct(CI).ToList();
     foreach(var v in variants){int before=c.Roots.Count;var b=At(PublicDocs,@"PDD\"+v+@"\User Data");AddGlobal(c,b);AddChildren(c,b,PddProfile,clock);if(proof==null||!proof.BrowserVersions.Contains(v,CI))foreach(var r in c.Roots.Skip(before)){r.ObserveOnly=true;r.ObserveReason="尚未核实对应 PDD 网页运行组件，仅统计";}}c.Hint="正常退出商家工作台及网页组件；守护服务仍在运行时保持只读，不会停止系统服务。";break;
    }
    case "weixin":{
     var baseWeb=At(Roaming,@"Tencent\xwechat\radium\web");AddGlobal(c,baseWeb);AddChildren(c,At(baseWeb,"profiles"),TencentWebProfile,clock);
     AddRoot(c,At(Roaming,@"Tencent\xwechat\radium\cache"),true,"微信运行时格式未确认的缓存，仅统计",true);
     c.Hint="仅网页/图形可重建缓存。聊天记录、图片视频、附件、数据库、账号和小程序持久数据保护；其他空间请在微信自身设置/存储管理手动处理。";break;
    }
    case "wxwork":{
     var root=At(Docs,"WXWork");AddProfile(c,At(root,"Default"));AddProfile(c,At(root,"qtCef"));AddGlobal(c,root);
     AddBrowser(c,At(Local,@"wxworkweb\User Data"),clock);var web=At(Roaming,@"Tencent\WXWork\radium\web");AddGlobal(c,web);AddChildren(c,At(web,"profiles"),TencentWebProfile,clock);
     AddRoot(c,At(Docs,@"WXWork\Global\CefCache"),true,"旧CEF缓存格式未确认，仅统计",true);AddRoot(c,At(Roaming,@"Tencent\WXWork\radium\cache"),true,"企微运行时格式未确认的缓存，仅统计",true);
     c.Hint="仅网页/图形可重建缓存。聊天、文件传输、客户及业务数据保护；其他空间使用企业微信自身设置/存储管理。";break;
    }
    case "jingmai":c.Hint="京麦 JDM 的图片、文件及账户业务资料保护；若未识别网页缓存，可在京麦运行时扫描可信网页运行目录。不猜测聊天缓存。";break;
    case "qq":foreach(var p in Children(At(Roaming,@"Tencent\QQ\webkit_cache"),DigitsProfile,32))AddRoot(c,p);c.Hint="仅 QQ 的明确网页缓存；聊天记录、腾讯文件、账号资料不处理。";break;
    case "chrome":AddBrowser(c,At(Local,@"Google\Chrome\User Data"),clock);break;
    case "edge":AddBrowser(c,At(Local,@"Microsoft\Edge\User Data"),clock);break;
    case "brave":AddBrowser(c,At(Local,@"BraveSoftware\Brave-Browser\User Data"),clock);break;
    case "vivaldi":AddBrowser(c,At(Local,@"Vivaldi\User Data"),clock);break;
    case "qqbrowser":AddBrowser(c,At(Local,@"Tencent\QQBrowser\User Data"),clock);break;
    case "360browser":AddBrowser(c,At(Local,@"360Chrome\Chrome\User Data"),clock);AddBrowser(c,At(Roaming,@"360se6\User Data"),clock);break;
    case "opera":foreach(var b in new[]{At(Roaming,@"Opera Software\Opera Stable"),At(Local,@"Opera Software\Opera Stable")}){AddProfile(c,b);AddGlobal(c,b);}break;
    case "firefox":foreach(var p in Children(At(Local,@"Mozilla\Firefox\Profiles"),FirefoxProfile)){if(clock.Stop||clock.Profiles>=MaxProfiles){c.Partial=true;break;}clock.Profiles++;AddRoot(c,At(p,@"cache2\entries"));}break;
   }
   if(proof!=null&&new[]{"qianniu","douyin","pdd","weixin","wxwork","jingmai","qq"}.Contains(c.Kind))foreach(var dyn in DynamicCacheEvidence.Get(c.Kind,proof)){
    if(clock.Stop)break;foreach(var leaf in dyn.LeafPaths){if(clock.Stop)break;AddRoot(c,leaf,!dyn.AllowDelete,dyn.Reason,false,dyn);}
   }
   if(proof!=null&&!c.Universal){
    foreach(var r in c.Roots){r.ProofExe=proof.Exe;r.InstallStamp=proof.Identity;}
    if(!DiskScope.HasPrefix(proof.Exe))c.Hint=(c.Hint??"")+" 安装身份已通过其他本地盘精确程序核实；只扫描、统计和清理C盘缓存。";
   }
  }

  static bool OldEnough(CleanRoot root,FileInfo file,DateTime now){try{return file.LastWriteTimeUtc<=now.AddDays(-root.AgeDays)&&file.CreationTimeUtc<=now.AddDays(-root.AgeDays);}catch{return false;}}
  static bool ProtectedName(string name){
   string n=name??"";string ext=Path.GetExtension(n);
   return new[]{"Cookies","Login Data","History","Web Data","Preferences","Local State","Network Persistent State","Visited Links","Bookmarks","Session Storage","Local Storage","IndexedDB"}.Contains(n,CI)||new[]{".jpg",".jpeg",".png",".gif",".webp",".mp4",".mov",".doc",".docx",".xls",".xlsx",".pdf",".db",".sqlite",".sqlite3",".ldb"}.Contains(ext,CI);
  }
  static bool ObserveFile(CleanRoot root,string path,out bool known){
   known=false;if(!DiskCleaner.Under(path,root.Path))return false;
   string relative=path.Substring(root.Path.Length+1);
   if(root.Kind=="temp"){known=new[]{".tmp",".temp"}.Contains(Path.GetExtension(path),CI);return known;}
   if(root.Kind=="winshader")return relative.IndexOf('\\')<0&&new[]{".idx",".val",".lock"}.Contains(Path.GetExtension(path),CI);
   if(root.UnknownFormatFolder)return relative.IndexOf('\\')<0; // exact dedicated readonly technical root
   known=FileAllowed(root,path);if(known)return true;
   if(root.ObserveOnly&&root.ObserveReason!=null&&(root.ObserveReason.Contains("残留")||root.ObserveReason.Contains("身份未核实")))return false;
   // Unknown names in a proven cache leaf are never action candidates. Explicitly
   // protected/personal/database names are not even counted as cache.
   return relative.IndexOf('\\')<0&&!ProtectedName(relative);
  }
  static void ObserveDirectory(CleanRoot root,string folder,DiskCategory c,SortedSet<Observation> samples,ScanClock clock,DateTime now,bool running,Stopwatch slice,ref bool recognized,HashSet<string> paths){
   if(!DiskScope.IsC(folder)||!DiskAccess.Verified||clock.Stop||slice.Elapsed.TotalSeconds>20){c.Partial=true;return;}
   using(var chain=DiskCleaner.OpenChain(folder)){if(chain==null){c.Skipped++;return;}
    var stamp=chain.Stamps.ToArray();try{
     IEnumerable<FileInfo> files=new DirectoryInfo(folder).EnumerateFiles();
     if(root.Kind=="temp"){var info=new DirectoryInfo(folder);files=info.EnumerateFiles("*.tmp").Concat(info.EnumerateFiles("*.temp"));}
     int tick=0;foreach(var f in files){
      if(clock.Stop||slice.Elapsed.TotalSeconds>20||((tick++ & 127)==0&&!DiskAccess.Verified)){c.Partial=true;return;}
      string path=DiskScope.Canonical(f.FullName);bool known;if(path==null||!ObserveFile(root,path,out known)||!paths.Add(path))continue;
      try{
       var attr=f.Attributes;if((attr&(FileAttributes.Directory|FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Offline|FileAttributes.Device))!=0){c.Skipped++;continue;}
       bool old=OldEnough(root,f,now);long len=f.Length;if(len<0)continue;
       recognized=true;clock.Observed++;c.ObservedCount++;c.ObservedBytes+=len;
       if(root.ObserveOnly||!known){c.ReadOnlyCount++;c.ReadOnlyBytes+=len;if(!known)c.UnknownFormatCount++;continue;}
       if(!old){c.RecentCount++;c.RecentBytes+=len;continue;}
       if(!running&&(attr&FileAttributes.ReadOnly)==0){
        if(samples.Count>=MaxSamples){c.PartialReady=true;if(samples.Min.Bytes>=len)continue;samples.Remove(samples.Min);}
        samples.Add(new Observation{Root=root,Path=path,Directory=folder,Bytes=len,Create=f.CreationTimeUtc.ToFileTimeUtc(),Write=f.LastWriteTimeUtc.ToFileTimeUtc(),Parents=stamp});
       }else if((attr&FileAttributes.ReadOnly)!=0)c.Skipped++;
      }catch{c.Skipped++;}
     }
    }catch{c.Skipped++;}
   }
  }
  static List<string> OldTempDirs(string path,DateTime now,int max,DiskCategory c){
   var result=new List<string>();path=DiskScope.Canonical(path);if(path==null)return result;using(var chain=DiskCleaner.OpenChain(path)){if(chain==null)return result;try{
    var dirs=new DirectoryInfo(path).EnumerateDirectories().Where(x=>(x.Attributes&(FileAttributes.ReparsePoint|FileAttributes.System|FileAttributes.Offline))==0&&x.CreationTimeUtc<=now.AddDays(-7)&&x.LastWriteTimeUtc<=now.AddDays(-7)).OrderByDescending(x=>x.LastWriteTimeUtc).Take(max+1).ToList();
    if(dirs.Count>max)c.Partial=true;
    foreach(var dir in dirs.Take(max)){string p=DiskScope.Canonical(dir.FullName);if(p!=null&&DiskCleaner.Under(p,path))result.Add(p);}
   }catch{c.Skipped++;}}return result;
  }
  static void ObserveTemp(CleanRoot root,DiskCategory c,SortedSet<Observation> samples,ScanClock clock,DateTime now,Stopwatch time,ref bool recognized,HashSet<string> paths){
   ObserveDirectory(root,root.Path,c,samples,clock,now,false,time,ref recognized,paths);
   int walked=0;foreach(var folder in OldTempDirs(root.Path,now,650,c)){
    if(clock.Stop||time.Elapsed.TotalSeconds>12||walked>=900){c.Partial=true;break;}
    walked++;ObserveDirectory(root,folder,c,samples,clock,now,false,time,ref recognized,paths);
    foreach(var sub in OldTempDirs(folder,now,24,c)){
     if(clock.Stop||time.Elapsed.TotalSeconds>12||walked>=900){c.Partial=true;break;}
     walked++;ObserveDirectory(root,sub,c,samples,clock,now,false,time,ref recognized,paths);
    }
   }
  }
  static void Observe(DiskCategory c,ScanClock clock,DateTime now,SortedSet<Observation> samples,HashSet<string> paths){
   c.Running=!DiskCleaner.BrowserClosed(c.Kind);c.Activity=DiskCleaner.ActivityReason(c.Kind);var time=Stopwatch.StartNew();var actual=new List<CleanRoot>();
   foreach(var root in c.Roots.Distinct(new RootComparer()).ToArray()){
    if(clock.Stop||time.Elapsed.TotalSeconds>22){c.Partial=true;break;}if(!CanObserve(root))continue;bool seen=false;
    if(root.Kind=="temp")ObserveTemp(root,c,samples,clock,now,time,ref seen,paths);
    else{
     ObserveDirectory(root,root.Path,c,samples,clock,now,c.Running,time,ref seen,paths);
     if(root.Kind!="firefox"&&!root.UnknownFormatFolder){string child=At(root.Path,"index-dir");if(child!=null)ObserveDirectory(root,child,c,samples,clock,now,c.Running,time,ref seen,paths);}
    }
    if(seen)actual.Add(root);
   }
   c.Roots=actual;if(!DiskCleaner.BrowserClosed(c.Kind)){c.Running=true;c.Activity=DiskCleaner.ActivityReason(c.Kind);samples.Clear();}
  }
  sealed class RootComparer:IEqualityComparer<CleanRoot>{public bool Equals(CleanRoot a,CleanRoot b){return Eq(a.Path,b.Path);}public int GetHashCode(CleanRoot a){return CI.GetHashCode(a.Path);}}
  // Fair, bounded allocation: smaller categories obtain their actual demand first,
  // remaining capacity is shared between busy categories (max 20k each).
  static int[] FairReadyQuotas(int[] counts){
   int[] result=new int[counts.Length];int remaining=MaxReadyGlobal;
   var wanted=Enumerable.Range(0,counts.Length).Where(i=>counts[i]>0).OrderBy(i=>Math.Min(MaxReadyPerCategory,counts[i])).ThenBy(i=>i).ToArray();
   for(int i=0;i<wanted.Length;i++){
    int k=wanted[i],available=Math.Max(0,remaining/(wanted.Length-i));
    int actual=Math.Min(Math.Min(MaxReadyPerCategory,counts[k]),available);
    result[k]=actual;remaining-=actual;
   }
   return result;
  }
  static void ClearReady(DiskCategory c,ScanClock clock,HashSet<string> ids){
   foreach(var f in c.Files)ids.Remove(f.Info.Volume+":"+f.Info.Index);
   clock.Ready=Math.Max(0,clock.Ready-c.Files.Count);c.Files.Clear();
  }
  static void MarkRunning(DiskCategory c,ScanClock clock,HashSet<string> ids){
   c.Running=true;c.Activity=DiskCleaner.ActivityReason(c.Kind);ClearReady(c,clock,ids);
  }
  static void Ready(DiskCategory c,SortedSet<Observation> samples,ScanClock clock,DateTime now,HashSet<string> ids,int quota,Stopwatch globalReady,double seconds){
   if(!DiskAccess.Verified||c.Running||!c.Installed||samples.Count==0||clock.Token.IsCancellationRequested)return;
   quota=Math.Min(Math.Min(MaxReadyPerCategory,quota),Math.Max(0,MaxReadyGlobal-clock.Ready));
   if(quota<=0||seconds<=0){c.PartialReady=true;return;}
   // Verify as many actual successful snapshots as the fair quota permits. A locked,
   // changed or duplicate large file no longer consumes a slot before validation.
   if(quota<samples.Count)c.PartialReady=true;
   var sorted=samples.OrderByDescending(x=>x.Bytes).ThenBy(x=>x.Path,CI).ToArray();
   var timer=Stopwatch.StartNew();int checkedFiles=0,offset=0;
   while(offset<sorted.Length){
    if(clock.Token.IsCancellationRequested||timer.Elapsed.TotalSeconds>=seconds||globalReady.Elapsed.TotalSeconds>=MaxReadySeconds||clock.Ready>=MaxReadyGlobal||c.Files.Count>=quota){c.PartialReady=true;break;}
    // Preserve the previous version's top-7000 global priority batch before
    // widening the candidate list. Group only within that tranche, never the
    // entire 30k list: otherwise the first large file's directory would consume
    // its tiny files ahead of larger files in other directories under the time cap.
    int take=Math.Min(sorted.Length-offset,offset==0?Math.Min(7000,quota):2000);
    var tranche=sorted.Skip(offset).Take(take);offset+=take;
    foreach(var dir in tranche.GroupBy(x=>x.Directory,CI)){
     if(clock.Token.IsCancellationRequested||timer.Elapsed.TotalSeconds>=seconds||globalReady.Elapsed.TotalSeconds>=MaxReadySeconds||clock.Ready>=MaxReadyGlobal||c.Files.Count>=quota){c.PartialReady=true;break;}
     if(!DiskCleaner.BrowserClosed(c.Kind)){MarkRunning(c,clock,ids);break;}
     var first=dir.First();using(var chain=DiskCleaner.OpenChain(first.Directory,first.Parents)){if(chain==null){c.Skipped+=dir.Count();continue;}
      foreach(var sample in dir){
       if(clock.Token.IsCancellationRequested||timer.Elapsed.TotalSeconds>=seconds||globalReady.Elapsed.TotalSeconds>=MaxReadySeconds||clock.Ready>=MaxReadyGlobal||c.Files.Count>=quota){c.PartialReady=true;break;}
       if((++checkedFiles&255)==0&&!DiskCleaner.BrowserClosed(c.Kind)){MarkRunning(c,clock,ids);break;}
       using(var h=DiskCleaner.OpenScanFile(sample.Path)){
        DiskCleaner.Stamp info;if(!DiskCleaner.ReadFile(h,sample.Path,out info)||!DiskCleaner.Eligible(sample.Path,sample.Root,info,now)||info.Length!=sample.Bytes||info.Create!=sample.Create||info.Write!=sample.Write){c.Skipped++;continue;}
        string key=info.Volume+":"+info.Index;if(!ids.Add(key)){c.Skipped++;continue;}
        c.Files.Add(new DiskFile(sample.Root,sample.Path,info,sample.Parents));clock.Ready++;
       }
      }
     }
     if(c.Running)break;
    }
    if(c.Running)break;
   }
   if(!DiskCleaner.BrowserClosed(c.Kind))MarkRunning(c,clock,ids);
  }
  static void Status(DiskCategory c){
   if(c.Kind=="winshader"){c.Status=c.ObservedCount>0?"系统管理 · 仅统计":"暂无已识别着色器缓存";return;}
   if(!c.Installed){c.Status=c.ObservedCount>0?"身份未核实 · 仅统计":"未核实安装身份";c.Hint=(c.Hint??"")+" 仅定点核实明确登记/在运行的程序身份；未取得有效证据，不清理。";return;}
   if(!DiskAccess.Verified){c.Status="普通磁盘权限未核验 · 仅统计";return;}
   if(c.Running){c.Status=c.Activity!=null&&c.Activity.StartsWith("后台守护",StringComparison.Ordinal)?"后台守护仍运行 · 仅统计":"运行中 · 退出后重扫";return;}
   if(c.Files.Count>0){c.Status=c.Partial||c.PartialReady?"可清理 · 分批":"可清理";return;}
   if(c.ObservedCount>0){c.Status=c.ReadOnlyCount==c.ObservedCount?"未核实重建 · 仅统计":c.RecentCount>0?"近期/占用 · 暂无旧项":"权限/身份限制 · 仅统计";return;}
   if(c.Kind=="temp"){c.Status=c.Partial?"部分扫描 · 暂无旧项":"无符合条件临时文件";return;}
   c.Status=c.Partial?"部分扫描 · 暂无候选":"已安装 · 未识别安全缓存";
  }
  static DiskScan ScanCategories(List<DiskCategory> categories,ScanClock clock,DateTime now){
   var scan=new DiskScan{Time=DateTime.Now,Drives=DiskCleaner.ReadDisks(),Categories=categories};
   var candidates=new Dictionary<DiskCategory,SortedSet<Observation>>();var paths=new HashSet<string>(CI);
   foreach(var c in categories){var list=new SortedSet<Observation>(new SampleComparer());candidates[c]=list;
    if(c.Roots.Count==0){c.Running=!DiskCleaner.BrowserClosed(c.Kind);c.Activity=DiskCleaner.ActivityReason(c.Kind);continue;}
    if(clock.Stop){c.Partial=true;continue;}
    Observe(c,clock,now,list,paths);
   }
      var ids=new HashSet<string>();
   var counts=categories.Select(c=>!c.Running&&c.Installed?candidates[c].Count:0).ToArray();var quotas=FairReadyQuotas(counts);
   int remainingCategories=quotas.Count(x=>x>0);var readyClock=Stopwatch.StartNew();
   for(int i=0;i<categories.Count;i++){
    if(clock.Token.IsCancellationRequested)break;var c=categories[i];
    // Use a separate validation clock so discovery/observation can't starve all
    // candidates. Reserve time for later categories rather than first-row priority.
    if(quotas[i]>0){
     double left=Math.Max(0,MaxReadySeconds-readyClock.Elapsed.TotalSeconds);
     double share=Math.Min(MaxReadyCategorySeconds,left/Math.Max(1,remainingCategories));
     Ready(c,candidates[c],clock,now,ids,quotas[i],readyClock,share);remainingCategories--;
    }else if(counts[i]>0)c.PartialReady=true;
   }
   // Earlier categories may have reopened while later categories were verified.
   foreach(var c in categories){if(c.Files.Count>0&&!DiskCleaner.BrowserClosed(c.Kind))MarkRunning(c,clock,ids);Status(c);}
   scan.Cancelled=clock.Token.IsCancellationRequested;scan.Limited=clock.Limited||categories.Any(c=>c.Partial||c.PartialReady);
   if(scan.Cancelled)foreach(var c in categories){c.Files.Clear();c.ObservedBytes=0;c.ObservedCount=0;c.ReadOnlyCount=0;c.ReadOnlyBytes=0;c.Status="已取消 · 未保留候选";}
   scan.Categories=categories.Where(c=>c.Universal||c.Installed||c.ObservedCount>0).ToList();return scan;
  }
  internal static DiskScan Scan(CancellationToken token){
   var clock=new ScanClock(token);var entries=Entries();string[] kinds={"qianniu","douyin","pdd","jingmai","weixin","wxwork","qq","temp","winshader","chrome","edge","firefox","brave","opera","vivaldi","qqbrowser","360browser"};var list=new List<DiskCategory>();
   foreach(var k in kinds){
    var c=new DiskCategory{Kind=k,Name=DiskCleaner.Title(k),Drive="—",Status="待扫描",Universal=k=="temp"||k=="winshader"};list.Add(c);if(clock.Stop){c.Partial=true;continue;}
    Proof proof=null;try{proof=Verify(k,entries);}catch{}
    Discover(c,proof,clock);if(c.Roots.Count>0)c.Drive=String.Join("/",c.Roots.Select(x=>Path.GetPathRoot(x.Path).TrimEnd('\\')).Distinct(CI));
   }
   return ScanCategories(list,clock,DateTime.UtcNow);
  }
#if RESCUE_TEST
  internal static int[] TestFairReadyQuotas(int[] counts){return FairReadyQuotas(counts);} internal static DiskScan ScanMixedFixture(List<DiskCategory> categories,CancellationToken token){return ScanCategories(categories,new ScanClock(token),DateTime.UtcNow);}
  internal static bool AllowedForFixture(CleanRoot root,string local,string roam,string docs,string pub){return AllowedAt(root,local,roam,docs,pub);}
  internal static Proof VerifyInstallFixture(string kind,string name,string publisher,string install,string icon){return Verify(kind,new List<Entry>{new Entry{Name=name,Publisher=publisher,Install=install,Icon=icon}});} internal static bool VerifyExactIdentityFixture(string kind,string path,bool registry,out DiskCleaner.Stamp stamp){return ExistsTrustedExe(path,kind,registry,false,out stamp);}
  internal static DiskScan ScanMultiFixture(IEnumerable<string> paths,string kind,CancellationToken token){
   var roots=paths.Select(DiskScope.Canonical).Where(path=>path!=null).Select(path=>new CleanRoot(path,kind,1,0){TestFixture=true,TestPlatform=true}).ToList();
   var c=new DiskCategory{Kind=kind,Name=DiskCleaner.Title(kind),Drive="—",Installed=true,Roots=roots};
   return ScanCategories(new List<DiskCategory>{c},new ScanClock(token),DateTime.UtcNow);
  }
  internal static DiskScan ScanFixture(string path,string kind,CancellationToken token){
   var root=DiskScope.Canonical(path);if(root==null)throw new ArgumentException("fixture");
   var c=new DiskCategory{Kind=kind,Name=DiskCleaner.Title(kind),Drive=Path.GetPathRoot(root),Installed=true,Roots=new List<CleanRoot>{new CleanRoot(root,kind,kind=="temp"?7:1,0){TestFixture=true,TestPlatform=true}}};
   return ScanCategories(new List<DiskCategory>{c},new ScanClock(token),DateTime.UtcNow);
  }
#endif
 }
}