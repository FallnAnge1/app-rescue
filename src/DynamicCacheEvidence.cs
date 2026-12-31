using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace AppRescueLab {
 internal sealed class DynamicProfile {
  internal string Kind,BasePath,ProofExe,Reason;
  internal List<string> LeafPaths=new List<string>();
  internal bool AllowDelete;
 }
 // Only a product runtime that is verified as belonging to the current owner's installed application
 // can supply an explicit data root. No contents, credentials, or full command lines are retained.
 internal static class DynamicCacheEvidence {
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly object Gate=new object();
  static readonly Dictionary<string,List<Evidence>> Known=new Dictionary<string,List<Evidence>>(CI);
  static readonly string[] Leaves={@"Cache\Cache_Data","Cache",@"Code Cache\js",@"Code Cache\wasm","GPUCache","DawnWebGPUCache","DawnGraphiteCache","GrShaderCache","ShaderCache","GraphiteDawnCache"};
  static readonly Regex CacheName=new Regex(@"^(?:index|data_[0-9]{1,3}|f_[0-9a-f]{6,16}|[0-9a-f]{16}_[0-9s])$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  static readonly Regex StandardProfile=new Regex(@"^(?:Default|Profile [0-9]{1,5}|[0-9a-f]{12,64}|[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}|[a-z0-9]{1,24}[_-][0-9a-f]{16,64}|webview-(?:daren-)?[0-9]{1,5}|StaticPddBrowser|multitab|web_shell|game)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  sealed class Evidence {
   internal string Kind,BasePath,ProofExe,Runtime,ProofFingerprint,RuntimeFingerprint,Reason;
   internal bool AllowDelete;
   internal DiskCleaner.Stamp[] Chain;
   internal readonly Dictionary<string,DiskCleaner.Stamp[]> LeafIdentities=new Dictionary<string,DiskCleaner.Stamp[]>(CI);
  }
  [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CommandLineToArgvW(string command,out int count);
  [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr mem);
  static string[] RuntimeNames(string kind){
   switch(kind){
    case "wxwork":return new[]{"WXWork.exe","WXWorkWeb.exe","WeChatAppEx.exe"};
    case "weixin":return new[]{"Weixin.exe","WeChat.exe","WeChatAppEx.exe"};
    case "jingmai":return new[]{"JMAccountCenter.exe","JMWorkStation.exe","JMCefSubProcess.exe"};
    case "pdd":return new[]{"PddWorkbench.exe","pddwebworkbench.exe"};
    case "qianniu":return new[]{"AliWorkbench.exe","Qianniu.exe","AliRender.exe"};
    case "douyin":return new[]{"doudian.exe","抖店工作台.exe"};
    case "qq":return new[]{"QQ.exe"};
    default:return new string[0];
   }
  }
  static string DataArg(string command) {
   if(String.IsNullOrWhiteSpace(command)||command.Length>32768)return null;
   int n;IntPtr args=CommandLineToArgvW(command,out n);
   if(args==IntPtr.Zero)return null;
   try{
    if(n<2||n>256)return null;
    string value=null;int found=0;
    for(int i=1;i<n;i++){
     string a=Marshal.PtrToStringUni(Marshal.ReadIntPtr(args,i*IntPtr.Size));
     if(a=="--user-data-dir"){
      if(++i>=n)return null;
      value=Marshal.PtrToStringUni(Marshal.ReadIntPtr(args,i*IntPtr.Size));found++;
     }else if(a!=null&&a.StartsWith("--user-data-dir=",StringComparison.Ordinal)){
      value=a.Substring("--user-data-dir=".Length);found++;
     }
    }
    return found==1?DiskScope.Canonical(value):null;
   }finally{LocalFree(args);}
  }
    static string FormatFingerprint(string p,FileVersionInfo v,DiskCleaner.Stamp stamp){return p+"|"+stamp.Volume+"|"+stamp.Index+"|"+stamp.Length+"|"+stamp.Create+"|"+stamp.Write+"|"+(v.ProductName??"")+"|"+(v.CompanyName??"");}
#if RESCUE_TEST
  internal static int TestFingerprintProbes;
#endif
  static string Fingerprint(string exe){
   try{string p=InstallIdentityProbe.CanonicalExe(exe);if(p==null)return null;
    #if RESCUE_TEST
    System.Threading.Interlocked.Increment(ref TestFingerprintProbes);
#endif
    FileVersionInfo v;DiskCleaner.Stamp stamp;if(!InstallIdentityProbe.TryVersion(p,out v,out stamp))return null;
    return FormatFingerprint(p,v,stamp);
   }catch{return null;}
  }
  static bool KnownPluginPath(string kind,string runtime){
   if(!DiskScope.IsC(runtime)||!CI.Equals(Path.GetFileName(runtime),"WeChatAppEx.exe"))return false;
   string roaming=DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,Environment.SpecialFolderOption.DoNotVerify));if(roaming==null)return false;
   if(kind=="weixin"){
    string b=DiskScope.Canonical(Path.Combine(roaming,@"Tencent\xwechat\xplugin\plugins\RadiumWMPF"));
    return b!=null&&DiskCleaner.Under(runtime,b)&&(CI.Equals(runtime,Path.Combine(b,"WeChatAppEx.exe"))||Regex.IsMatch(runtime.Substring(b.Length+1),@"^[0-9]{1,12}\\extracted\\runtime\\WeChatAppEx\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant));
   }
   if(kind=="wxwork"){
    string b=DiskScope.Canonical(Path.Combine(roaming,@"Tencent\WXWork\wmpf_Applet"));
    return b!=null&&DiskCleaner.Under(runtime,b)&&Regex.IsMatch(runtime.Substring(b.Length+1),@"^[0-9]+(?:\.[0-9]+){1,5}\\wmpf_Applet\\runtime\\WeChatAppEx\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
   }
   return false;
  }
  static bool TrustedRuntime(string kind,PlatformCache.Proof proof,string runtime,out string fingerprint){fingerprint=null;
   try{
    if(proof==null||!CI.Equals(kind,proof.Kind)||!RuntimeNames(kind).Contains(Path.GetFileName(runtime),CI))return false;
    string run=InstallIdentityProbe.CanonicalExe(runtime),exe=InstallIdentityProbe.CanonicalExe(proof.Exe),dir=InstallIdentityProbe.CanonicalDirectory(proof.Directory);
    if(run==null||exe==null||dir==null||!CI.Equals(Path.GetDirectoryName(exe),dir))return false;
    if(CI.Equals(run,exe)){fingerprint=Fingerprint(run);return fingerprint!=null;}
    string name=Path.GetFileName(run);
        // The native identity and exact product-specific path relationship were checked first.
    // Do not open arbitrary same-named executables elsewhere on a non-C drive.
    bool relative=DiskCleaner.Under(run,dir);
    bool knownPlugin=KnownPluginPath(kind,run);
    if(!relative&&!knownPlugin)return false;
    if(relative&&kind=="wxwork"&&(!CI.Equals(name,"WXWorkWeb.exe")||!Regex.IsMatch(run.Substring(dir.Length+1),@"^[0-9]+(?:\.[0-9]+){1,5}\\updated_web\\WXWorkWeb\.exe$",RegexOptions.IgnoreCase)))return false;
    if(relative&&kind=="pdd"&&(!CI.Equals(name,"pddwebworkbench.exe")||!Regex.IsMatch(run.Substring(dir.Length+1),@"^pddbrowser[0-9]{2,4}\\pddwebworkbench\.exe$",RegexOptions.IgnoreCase)))return false;
    if(relative&&kind=="jingmai"&&!CI.Equals(name,"JMCefSubProcess.exe")&&!CI.Equals(name,"JMWorkStation.exe"))return false;
    if(relative&&kind=="qianniu"&&!CI.Equals(name,"AliRender.exe"))return false;
    if(relative&&kind=="weixin"&&!CI.Equals(name,"WeChatAppEx.exe"))return false;
    if(relative&&kind=="douyin"&&!CI.Equals(name,"doudian.exe"))return false;
    if(relative&&kind=="qq")return false;
    FileVersionInfo meta;DiskCleaner.Stamp stamp;if(!InstallIdentityProbe.TryVersion(run,out meta,out stamp))return false;fingerprint=FormatFingerprint(run,meta,stamp);
    string product=meta.ProductName??"",vendor=meta.CompanyName??"";
    bool tencent=CI.Equals(vendor,"Tencent")||CI.Equals(vendor,"Tencent LLC")||CI.Equals(vendor,"Tencent Technology (Shenzhen) Company Limited")||CI.Equals(vendor,"腾讯科技(深圳)有限公司")||CI.Equals(vendor,"腾讯科技（深圳）有限公司");
    // Most child runtimes must be in the exact product installation (verified proof).
    if(DiskCleaner.Under(run,dir)){
     switch(kind){
      case "wxwork":return CI.Equals(name,"WXWorkWeb.exe")&&tencent&&Regex.IsMatch(run.Substring(dir.Length+1),@"^[0-9]+(?:\.[0-9]+){1,5}\\updated_web\\WXWorkWeb\.exe$",RegexOptions.IgnoreCase)&&(CI.Equals(product,"企业微信")||CI.Equals(product,"WXWorkWeb")||CI.Equals(product,"WeCom")||(String.IsNullOrWhiteSpace(product)&&CI.Equals(meta.OriginalFilename,"WeWorkWeb.exe")));
      case "jingmai":return (CI.Equals(name,"JMCefSubProcess.exe")||CI.Equals(name,"JMWorkStation.exe"))&&(CI.Equals(vendor,"京东JD.com")||CI.Equals(vendor,"北京京东尚科信息技术有限公司"))&&(CI.Equals(product,"京东浏览器")||CI.Equals(product,"京东-京麦")||CI.Equals(product,"京麦"));
      case "pdd":return CI.Equals(name,"pddwebworkbench.exe")&&CI.Equals(product,"PddBrowser")&&CI.Equals(vendor,"The PddBrowser Authors")&&Regex.IsMatch(run.Substring(dir.Length+1),@"^pddbrowser[0-9]{2,4}\\pddwebworkbench\.exe$",RegexOptions.IgnoreCase);
      case "qianniu":return CI.Equals(name,"AliRender.exe")&&(!String.IsNullOrWhiteSpace(product)&&!String.IsNullOrWhiteSpace(vendor))&&(vendor.Contains("阿里巴巴")||vendor.IndexOf("Alibaba",StringComparison.OrdinalIgnoreCase)>=0)&&(product.Contains("千牛")||CI.Equals(product,"AliRender"));
      case "douyin":return CI.Equals(name,"doudian.exe")&&CI.Equals(product,"doudian")&&(CI.Equals(vendor,"GitHub, Inc.")||CI.Equals(vendor,"ByteDance"));
      case "weixin":return CI.Equals(name,"WeChatAppEx.exe")&&tencent&&(CI.Equals(product,"WeChat")||CI.Equals(product,"WeChatAppEx x64")||CI.Equals(product,"Weixin"));
      default:return false;
     }
    }
    // The two clients have distinct exact current-user plugin layouts. Never
    // cross-attribute the shared EXE name to the other client's cache profile.
    return knownPlugin&&tencent&&CI.Equals(meta.OriginalFilename,"WeChatAppEx.exe")&&(CI.Equals(product,"WeChat")||CI.Equals(product,"WeChatAppEx x64")||CI.Equals(product,"Weixin"));
   }catch{return false;}
  }
  static string[] ProductComponents(string kind){
   switch(kind){
    case "wxwork":return new[]{"WXWork","WXWorkWeb","WXWorkData","企业微信","WeCom","WeComData"};
    case "weixin":return new[]{"Weixin","WeChat","xwechat","WeixinData","微信"};
    case "jingmai":return new[]{"JDM","JingMai","JingMaiData","京麦","京麦数据"};
    case "pdd":return new[]{"PDD","PddWorkbench","PddBrowser","拼多多","拼多多商家工作台"};
    case "qianniu":return new[]{"QianniuTemp","Qianniu","AliWorkbench","AliWorkbenchData","千牛"};
    case "douyin":return new[]{"doudian","抖店工作台","抖店"};
    case "qq":return new[]{"QQ","QQNT","腾讯QQ"};
    default:return new string[0];
   }
  }
  static bool AppSpecific(string kind,string path){
   if(!DiskScope.IsC(path))return false;
   var parts=path.Substring(3).Split('\\');
   return parts.Any(n=>ProductComponents(kind).Contains(n,CI)||(kind=="pdd"&&Regex.IsMatch(n,@"^PddBrowser[0-9]{2,4}$",RegexOptions.IgnoreCase)));
  }
  static bool BroadOrProtected(string path,string install){
   if(!DiskScope.IsC(path)||path.Length<=3)return true;
   foreach(var folder in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.UserProfile,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData}){
    string p=DiskScope.Canonical(Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify));
    if(p==null)continue;
    if(CI.Equals(path,p)||DiskCleaner.Under(p,path))return true;
    if((folder==Environment.SpecialFolder.Windows||folder==Environment.SpecialFolder.ProgramFiles||folder==Environment.SpecialFolder.ProgramFilesX86||folder==Environment.SpecialFolder.CommonApplicationData||folder==Environment.SpecialFolder.DesktopDirectory)&&DiskCleaner.Under(path,p))return true;
   }
   string profile=DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,Environment.SpecialFolderOption.DoNotVerify));
   if(profile!=null){string dl=DiskScope.Canonical(Path.Combine(profile,"Downloads"));if(CI.Equals(path,dl)||DiskCleaner.Under(path,dl))return true;}
   return install!=null&&(CI.Equals(path,install)||DiskCleaner.Under(path,install)||DiskCleaner.Under(install,path));
  }
  static bool Owned(string p){
   p=DiskScope.Canonical(p);if(p==null)return false;
   try{using(var physical=DiskCleaner.OpenChain(p)){
    if(physical==null)return false;
    var sid=Directory.GetAccessControl(p,System.Security.AccessControl.AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
    return sid!=null&&CI.Equals(sid.Value,PrivilegePolicy.Self.Sid);
   }}catch{return false;}
  }
  static bool Marker(string profile,string name){
   string p=DiskScope.Canonical(Path.Combine(profile,name));if(p==null)return false;
   using(var physical=DiskCleaner.OpenChain(profile)){if(physical==null)return false;using(var h=DiskCleaner.OpenObserveFile(p)){DiskCleaner.Stamp s;return DiskCleaner.ReadObserveFile(h,p,out s);}}
  }
  static bool IsExpectedLeaf(string p){
   p=DiskScope.Canonical(p);if(p==null)return false;
   try{
    using(var chain=DiskCleaner.OpenChain(p)){
     if(chain==null)return false;
     int n=0;foreach(string f in Directory.EnumerateFiles(p)){
      if(++n>96)break;
      if(CacheName.IsMatch(Path.GetFileName(f))){
       string local=DiskScope.Canonical(f);if(local==null)continue;
       using(var h=DiskCleaner.OpenObserveFile(local)){DiskCleaner.Stamp s;if(DiskCleaner.ReadObserveFile(h,local,out s))return true;}
      }
     }
    }
   }catch{}
   return false;
  }
  static IEnumerable<string> Profiles(string root){
   root=DiskScope.Canonical(root);if(root==null)yield break;
   yield return root;
   var output=new List<string>();try{
    using(var h=DiskCleaner.OpenChain(root)){if(h!=null){int visits=0;foreach(var p in Directory.EnumerateDirectories(root)){
     if(++visits>256||output.Count>=32)break;
     if(!StandardProfile.IsMatch(Path.GetFileName(p)))continue;
     string c=DiskScope.Canonical(p);if(c!=null&&DiskCleaner.Under(c,root))output.Add(c);
    }}}
   }catch{}
   foreach(string p in output)yield return p;
  }
  static Evidence Capture(string kind,PlatformCache.Proof proof,string basePath,string runtime,string fingerprint,string runtimeFingerprint){
   basePath=DiskScope.Canonical(basePath);if(basePath==null||proof==null||InstallIdentityProbe.CanonicalExe(proof.Exe)==null||InstallIdentityProbe.CanonicalDirectory(proof.Directory)==null||InstallIdentityProbe.CanonicalExe(runtime)==null||BroadOrProtected(basePath,proof.Directory)||!AppSpecific(kind,basePath))return null;
   using(var chain=DiskCleaner.OpenChain(basePath)){
    if(chain==null)return null;
        if(String.IsNullOrEmpty(runtimeFingerprint)||!CI.Equals(runtimeFingerprint,Fingerprint(runtime))||!CI.Equals(fingerprint,Fingerprint(proof.Exe)))return null;
    var e=new Evidence{Kind=kind,BasePath=basePath,ProofExe=proof.Exe,Runtime=runtime,ProofFingerprint=fingerprint,RuntimeFingerprint=runtimeFingerprint,AllowDelete=Owned(basePath),Chain=chain.Stamps.ToArray()};
    foreach(string profile in Profiles(basePath)){
     var recognized=new Dictionary<string,DiskCleaner.Stamp[]>(CI);
     bool rootOwned=Owned(profile);
     foreach(string leaf in Leaves){
      string p=DiskScope.Canonical(Path.Combine(profile,leaf));if(p==null||!DiskCleaner.Under(p,profile)||!IsExpectedLeaf(p))continue;
      using(var h=DiskCleaner.OpenChain(p)){if(h!=null){recognized[p]=h.Stamps.ToArray();if(!Owned(p))rootOwned=false;}}
     }
     // Do not elevate a single ambiguous directory called Cache: require at least two
     // separate known cache families or cache markers in a conventional profile.
     bool marker=false;
     try{marker=Marker(profile,"Preferences")||Marker(profile,"Local State");}catch{}
     if(recognized.Count==0)continue;
     bool structure=recognized.Keys.Select(p=>p.Substring(profile.Length+1).Split('\\')[0]).Distinct(CI).Count()>=2||marker;
     if(!structure||!rootOwned)e.AllowDelete=false;
     foreach(var x in recognized)e.LeafIdentities[x.Key]=x.Value;
    }
    if(e.LeafIdentities.Count==0)return null;
    e.Reason=e.AllowDelete?"运行参数与当前用户目录结构已核验":"运行参数已核验，目录归属或结构不完整，仅统计";
    return e;
   }
  }
  static bool Current(Evidence e,string fingerprint){
   if(e==null||!DiskScope.IsC(e.BasePath)||InstallIdentityProbe.CanonicalExe(e.ProofExe)==null||InstallIdentityProbe.CanonicalExe(e.Runtime)==null||string.IsNullOrEmpty(fingerprint)||!CI.Equals(e.ProofFingerprint,fingerprint)||e.RuntimeFingerprint==null||!CI.Equals(e.RuntimeFingerprint,Fingerprint(e.Runtime)))return false;
   using(var chain=DiskCleaner.OpenChain(e.BasePath,e.Chain))return chain!=null;
  }
  static List<Evidence> ReadLive(string kind,PlatformCache.Proof proof,string fp){
   var list=new List<Evidence>();var names=RuntimeNames(kind);if(names.Length==0||!PrivilegePolicy.Self.Allowed)return list;
   bool present=false;try{using(var snapshot=API.CreateToolhelp32Snapshot(2,0)){if(snapshot.IsInvalid)return list;var row=new API.PE();row.size=(uint)Marshal.SizeOf(typeof(API.PE));if(API.Process32First(snapshot,ref row))do{if(names.Contains(row.file,CI)){present=true;break;}}while(API.Process32Next(snapshot,ref row));}}catch{return list;}if(!present)return list;
   string filter=String.Join(" OR ",names.Select(x=>"Name='"+x+"'"));
   try{
    var options=new EnumerationOptions{ReturnImmediately=true,Timeout=TimeSpan.FromSeconds(3)};
    using(var finder=new ManagementObjectSearcher(@"root\cimv2","SELECT ProcessId,Name,ExecutablePath,CreationDate,CommandLine FROM Win32_Process WHERE "+filter,options))
    using(var rows=finder.Get()){
     int visits=0;foreach(ManagementObject row in rows)using(row){
      if(++visits>48)break;
      try{
       int pid=Convert.ToInt32(row["ProcessId"]),session;
       if(pid<=4||!API.ProcessIdToSessionId(pid,out session)||session!=PrivilegePolicy.Self.Session)continue;
       using(var p=API.OpenProcess(0x1000,false,pid)){
        if(p.IsInvalid)continue;
        long born,exit,k,u;if(!API.GetProcessTimes(p,out born,out exit,out k,out u)||exit!=0)continue;
        var stamp=ManagementDateTimeConverter.ToDateTime(Convert.ToString(row["CreationDate"])).ToUniversalTime();
        if(Math.Abs((DateTime.FromFileTimeUtc(born)-stamp).TotalSeconds)>1)continue;
        var name=new StringBuilder(2048);int len=name.Capacity;
        if(!API.QueryFullProcessImageName(p,0,name,ref len))continue;
        // Native process identity, same owner and session precede all executable metadata reads.
        string runtime=InstallIdentityProbe.CanonicalExe(name.ToString());
        if(runtime==null||!CI.Equals(runtime,InstallIdentityProbe.CanonicalExe(Convert.ToString(row["ExecutablePath"])))||!names.Contains(Path.GetFileName(runtime),CI))continue;
        H token;if(!API.OpenProcessToken(p,8,out token))continue;
        using(token)using(var owner=new WindowsIdentity(token.DangerousGetHandle())){
         int tokenSession,needed;
         if(owner.User==null||!CI.Equals(owner.User.Value,PrivilegePolicy.Self.Sid)||!API.GetTokenInformation(token,12,out tokenSession,4,out needed)||tokenSession!=session)continue;
        }
        // No executable metadata is needed if the live process provides no single
        // explicit C-drive user-data-dir argument.
        string basePath=DataArg(Convert.ToString(row["CommandLine"]));
        if(basePath==null)continue;
        string runtimeFingerprint;if(!TrustedRuntime(kind,proof,runtime,out runtimeFingerprint))continue;
        long born2,exit2,k2,u2;if(!API.GetProcessTimes(p,out born2,out exit2,out k2,out u2)||born2!=born||exit2!=0)continue;
        if(list.Any(e=>CI.Equals(e.BasePath,basePath)))continue;
        var captured=Capture(kind,proof,basePath,runtime,fp,runtimeFingerprint);if(captured!=null)list.Add(captured);
       }
      }catch{}
     }
    }
   }catch{}
   return list;
  }
  internal static List<DynamicProfile> Get(string kind,PlatformCache.Proof proof){
   if(proof==null||InstallIdentityProbe.CanonicalExe(proof.Exe)==null||InstallIdentityProbe.CanonicalDirectory(proof.Directory)==null||!CI.Equals(Path.GetDirectoryName(proof.Exe),proof.Directory)||!CI.Equals(kind,proof.Kind)||RuntimeNames(kind).Length==0){
    lock(Gate)Known.Remove(kind??"");return new List<DynamicProfile>();
   }
   FileVersionInfo meta;DiskCleaner.Stamp identity;if(!InstallIdentityProbe.TryVersion(proof.Exe,out meta,out identity)||!proof.Identity.SameFile(identity)){lock(Gate)Known.Remove(kind);return new List<DynamicProfile>();} string fp=FormatFingerprint(proof.Exe,meta,identity);
   var live=ReadLive(kind,proof,fp);
   lock(Gate){
    List<Evidence> existing;if(!Known.TryGetValue(kind,out existing))existing=new List<Evidence>();
    existing=existing.Where(e=>CI.Equals(e.ProofExe,proof.Exe)&&Current(e,fp)).ToList();
    foreach(var e in live){existing.RemoveAll(old=>CI.Equals(old.BasePath,e.BasePath));existing.Add(e);}
    Known[kind]=existing.Take(8).ToList();
    return Known[kind].Select(e=>new DynamicProfile{Kind=kind,BasePath=e.BasePath,ProofExe=e.ProofExe,Reason=e.Reason,AllowDelete=e.AllowDelete,LeafPaths=e.LeafIdentities.Keys.ToList()}).ToList();
   }
  }
  internal static bool Allows(string kind,string path,string proofExe){
   string safe=DiskScope.Canonical(path);if(safe==null||String.IsNullOrWhiteSpace(kind)||String.IsNullOrWhiteSpace(proofExe))return false;
   lock(Gate){
    List<Evidence> list;if(!Known.TryGetValue(kind,out list))return false;
    foreach(var e in list){
     DiskCleaner.Stamp[] leaf;
     // Require existing exact captured proof+leaf before any non-C EXE metadata probe.
     if(!e.AllowDelete||!CI.Equals(e.ProofExe,proofExe)||!e.LeafIdentities.TryGetValue(safe,out leaf))continue;
     string fp=Fingerprint(e.ProofExe);if(fp==null||!Current(e,fp)||!Owned(e.BasePath)||!Owned(safe))continue;
     using(var h=DiskCleaner.OpenChain(safe,leaf)){if(h!=null)return true;}
    }
   }
   return false;
  }
#if RESCUE_TEST
  internal static string TestDataArg(string cmd){return DataArg(cmd);}
  internal static bool TestAppSpecific(string kind,string path){return AppSpecific(kind,path);} internal static bool TestPluginPath(string kind,string path){return KnownPluginPath(kind,path);}
#endif
 }
}