using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AppRescueLab {
sealed class Proc {
 public int Id,Parent; public long Birth,Bytes; public long PrivateBytes=-1; public string File,Product,Vendor,Description,Title; public bool Visible,Hung,NeedsAdmin; public bool CanAct=true; public string Restriction="";
 public string Key {get{return Id.ToString()+":"+Birth.ToString();}}
 public string Name {get{return Path.GetFileName(File);}}
}
sealed class App {
 public string Key,Name,Exe; public List<Proc> Items=new List<Proc>(); public string File {get{return String.IsNullOrEmpty(Exe)?Key:Exe;}} public int Actionable {get{return Items.Count(p=>p.CanAct);}}
 public long Bytes {get{return Items.Sum(x=>Math.Max(0,x.Bytes));}} public long PrivateBytes {get{return Items.Sum(x=>Math.Max(0,x.PrivateBytes));}} public string PrivateMemoryText {get{return !Items.Any(x=>x.PrivateBytes>=0)?"—":(Items.Any(x=>x.PrivateBytes<0)?"≥ ":"")+Engine.Fmt(PrivateBytes);}} public string MemoryText {get{return !Items.Any(x=>x.Bytes>=0)?"—":(Items.Any(x=>x.Bytes<0)?"≥ ":"")+Engine.Fmt(Bytes);}}
}
sealed class Snapshot {public List<App> Apps=new List<App>(); public long Total,Available; public DateTime Time;}
sealed class Pick {public Proc P; public string AppKey,AppName,AppPath; public string DisplayKey,DisplayName,DisplayPath;}
sealed class Stats {
 public int Done,Skipped,Unknown,NewInstances,StillPresent,Requested,Measured,MetricsMissing;
 public bool Limited,Cancelled,PostcheckComplete;public long Before,After,SystemBeforeAvailable=-1,SystemAfterAvailable=-1;
 public int Unprocessed{get{return Math.Max(0,Requested-Done-Skipped-Unknown);}}
 public List<string> Lines=new List<string>();
 internal void RecordTrim(long before,long after){Done++;if(before<0||after<0){MetricsMissing++;return;}Measured++;Before+=before;After+=after;}
}
sealed class H : SafeHandleZeroOrMinusOneIsInvalid {
 public H():base(true){} protected override bool ReleaseHandle(){return API.CloseHandle(handle);}
}
static class API {
 [DllImport("kernel32")] internal static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32",SetLastError=true)] internal static extern H OpenProcess(uint a,bool i,int pid);
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern bool QueryFullProcessImageName(H h,uint f,StringBuilder sb,ref int size);
 [DllImport("kernel32",SetLastError=true)] internal static extern bool GetProcessTimes(H h,out long create,out long exit,out long kernel,out long user);
 [DllImport("kernel32")] internal static extern bool IsProcessCritical(H h,out bool critical);
 [DllImport("kernel32")] internal static extern bool ProcessIdToSessionId(int id,out int session);
 [DllImport("kernel32",SetLastError=true)] internal static extern bool TerminateProcess(H h,uint code);
 [DllImport("kernel32",SetLastError=true)] internal static extern uint WaitForSingleObject(H h,uint timeout);
 [DllImport("advapi32",SetLastError=true)] internal static extern bool OpenProcessToken(H h,uint access,out H token);
 [DllImport("advapi32",SetLastError=true)] internal static extern bool GetTokenInformation(H t,int type,out int result,int size,out int got);
 [DllImport("psapi",SetLastError=true)] internal static extern bool EmptyWorkingSet(H h);
 [StructLayout(LayoutKind.Sequential)] internal struct Mem {public uint Size,Faults;public UIntPtr Peak,Working,QuotaPP,QuotaP,QuotaNPP,QuotaNP,Page,PeakPage,PrivateUsage;}
 [DllImport("psapi",SetLastError=true)] internal static extern bool GetProcessMemoryInfo(H h,ref Mem mem,uint size);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] internal struct PE {
  public uint size,usage; public int pid; public UIntPtr heap; public uint module,threads;public int ppid,priority;public uint flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string file;
 }
 [DllImport("kernel32",SetLastError=true)] internal static extern H CreateToolhelp32Snapshot(uint flags,uint pid);
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern bool Process32First(H h,ref PE e);
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern bool Process32Next(H h,ref PE e);
 [StructLayout(LayoutKind.Sequential)] internal struct SystemMem {public uint Size,Load;public ulong Total,Avail,PF,APF,Virt,AVirt,Extended;}
 [DllImport("kernel32",SetLastError=true)] internal static extern bool GlobalMemoryStatusEx(ref SystemMem m);
 [DllImport("user32")]internal static extern bool IsHungAppWindow(IntPtr w);
 [DllImport("user32")]internal static extern bool IsWindowVisible(IntPtr w);
 [DllImport("user32",CharSet=CharSet.Unicode,SetLastError=true)]internal static extern int GetWindowTextW(IntPtr w,StringBuilder text,int max);
 [DllImport("user32")]internal static extern uint GetWindowThreadProcessId(IntPtr w,out int id);
 internal static void ReadMemory(H h,out long working,out long privateCommit){
  working=privateCommit=-1;if(h==null||h.IsInvalid)return;
  // PROCESS_MEMORY_COUNTERS_EX.PrivateUsage is private committed bytes, not
  // private working set. Keep the old working-set-only fallback on API failure.
  Mem m=new Mem();m.Size=(uint)Marshal.SizeOf(typeof(Mem));
  if(GetProcessMemoryInfo(h,ref m,m.Size)){working=SafeBytes(m.Working);privateCommit=SafeBytes(m.PrivateUsage);return;}
  m=new Mem();m.Size=(uint)(Marshal.SizeOf(typeof(Mem))-IntPtr.Size);
  if(GetProcessMemoryInfo(h,ref m,m.Size))working=SafeBytes(m.Working);
 }
 static long SafeBytes(UIntPtr amount){ulong value=amount.ToUInt64();return value<=Int64.MaxValue?(long)value:-1;}
 internal static long ReadBytes(H h){long w,p;ReadMemory(h,out w,out p);return w;}
 internal static long AvailableMemory(){var m=new SystemMem();m.Size=(uint)Marshal.SizeOf(typeof(SystemMem));return GlobalMemoryStatusEx(ref m)&&m.Total>0&&m.Avail<=m.Total&&m.Avail<=Int64.MaxValue?(long)m.Avail:-1;}

 internal static string Error(){return new Win32Exception(Marshal.GetLastWin32Error()).Message;}
}
sealed class Guard {
 static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
 static readonly string Windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\')+"\\";
 static readonly string ProgramData=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData).TrimEnd('\\')+"\\";
 static readonly string SelfPath=System.Windows.Forms.Application.ExecutablePath;
 static readonly string SelfSID=WindowsIdentity.GetCurrent().User.Value;
 static readonly int Self=Process.GetCurrentProcess().Id, Session=Process.GetCurrentProcess().SessionId;
 static readonly HashSet<string> Names=new HashSet<string>(("system idle registry secure_system smss csrss wininit winlogon services lsass lsaiso svchost dwm explorer sihost taskmgr runtimebroker applicationframehost searchhost searchapp shellexperiencehost startmenuexperiencehost securityhealthservice securityhealthsystray securityhealthhost mssense senseir mpdefendercoreservice msmpeng nissrv smartscreen fontdrvhost conhost audiodg ctfmon logonui systemsettings lockapp textinputhost winlogon userinit dllhost taskhostw backgroundtaskhost werfault rundll32 powershell pwsh cmd windowsterminal openconsole gameviewer gameviewerhealthd gameviewerserver todesk todesk_service todeskservice sunloginclient sunloginservice sunloginremote anydesk rustdesk teamviewer teamviewer_service teamviewer_desktop splashtop streamer parsecd mstsc msrdc quickassist wscript cscript mshta").Split(' '),CI);
 static readonly string[] Defense={@"\windows defender",@"\microsoft defender",@"\windows security",@"\windowsapps\microsoft.sechealthui",@"\360safe",@"\360sd",@"\360total",@"\huorong",@"\hrsword",@"\sangfor",@"\kingsoft antivirus",@"\kaspersky",@"\bitdefender",@"\crowdstrike",@"\sentinelone",@"\malwarebytes",@"\symantec",@"\mcafee",@"\eset",@"\avast",@"\avg antivirus",@"\sophos",@"\tencent\qqpcmgr",@"\qax",@"\trend micro",@"\gameviewer",@"\todesk",@"\sunlogin",@"\anydesk",@"\rustdesk",@"\teamviewer",@"\splashtop",@"\parsec",@"\向日葵",@"\UU远程",@"\火绒"};
 internal HashSet<int> Services=new HashSet<int>();internal HashSet<string> SecDirs=new HashSet<string>(CI);
 static List<Dictionary<string,string>> Query(string scope,string query){
  var rows=new List<Dictionary<string,string>>();
  using(var search=new ManagementObjectSearcher(scope,query)){search.Options.Timeout=TimeSpan.FromSeconds(5);search.Options.ReturnImmediately=true;
   using(var results=search.Get())foreach(ManagementObject row in results)using(row){var d=new Dictionary<string,string>(CI);foreach(PropertyData prop in row.Properties)d[prop.Name]=Convert.ToString(prop.Value);rows.Add(d);}
  }return rows;
 }
 internal static Guard Load(){var g=new Guard();foreach(var row in Query(@"root\cimv2","SELECT ProcessId FROM Win32_Service WHERE ProcessId <> 0")){int pid;if(Int32.TryParse(row["ProcessId"],out pid))g.Services.Add(pid);}
  foreach(var row in Query(@"root\SecurityCenter2","SELECT pathToSignedProductExe,pathToSignedReportingExe FROM AntiVirusProduct"))foreach(string raw in row.Values){
    try{string f=Environment.ExpandEnvironmentVariables((raw??"").Trim().Trim('"'));if(Path.IsPathRooted(f)){string dir=Path.GetDirectoryName(Path.GetFullPath(f));if(!String.IsNullOrEmpty(dir))g.SecDirs.Add(dir.TrimEnd('\\')+"\\");}}catch{}
  }return g;
 }
 internal bool PathOK(int id,string file){
  if(!PrivilegePolicy.Self.Allowed||id<=4||id==Self||Services.Contains(id)||String.IsNullOrWhiteSpace(file)||!Path.IsPathRooted(file)||file.StartsWith(@"\\")||CI.Equals(SelfPath,file)||file.StartsWith(Windows,StringComparison.OrdinalIgnoreCase)||file.StartsWith(ProgramData+"Microsoft\\",StringComparison.OrdinalIgnoreCase)||file.IndexOf(@"\WindowsApps\Microsoft.Windows.",StringComparison.OrdinalIgnoreCase)>=0||file.IndexOf(@"\WindowsApps\Microsoft.AAD.BrokerPlugin",StringComparison.OrdinalIgnoreCase)>=0||Names.Contains(Path.GetFileNameWithoutExtension(file)))return false;
  return !SecDirs.Any(x=>file.StartsWith(x,StringComparison.OrdinalIgnoreCase))&&!Defense.Any(x=>file.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0);
 }
 internal bool SharedData(string file){return file.StartsWith(ProgramData,StringComparison.OrdinalIgnoreCase);}
 internal Proc Identity(H h,int pid,int parent) {
  if(h==null||h.IsInvalid||pid==Self||Services.Contains(pid)||!PrivilegePolicy.Self.Allowed)return null;
  long born,exit,k,u;int sess;bool critical;
  if(!API.ProcessIdToSessionId(pid,out sess)||sess!=Session||!API.GetProcessTimes(h,out born,out exit,out k,out u)||exit!=0||!API.IsProcessCritical(h,out critical)||critical)return null;
  int len=2048;var sb=new StringBuilder(len);if(!API.QueryFullProcessImageName(h,0,sb,ref len))return null;
  string file=sb.ToString();if(!PathOK(pid,file))return null;
  H token;if(!API.OpenProcessToken(h,8,out token))return null;
  bool canAct=false,needsAdmin=false;string restriction="";
  using(token){int tokenSession,got;if(!API.GetTokenInformation(token,12,out tokenSession,4,out got)||tokenSession!=Session)return null;using(var ident=new WindowsIdentity(token.DangerousGetHandle()))if(ident.User==null||ident.User.Value!=SelfSID)return null;
   var facts=PrivilegePolicy.Read(token);bool high=facts.Known&&(facts.Elevated||facts.Integrity>=0x3000);
   bool ordinaryHigh=high&&PrivilegePolicy.ProvedOrdinaryFile(file);
   var decision=PrivilegePolicy.Decide(PrivilegePolicy.Self,true,true,false,facts,ordinaryHigh);
   if(decision==PermissionDecision.Hide)return null;
   canAct=decision==PermissionDecision.Allow;needsAdmin=decision==PermissionDecision.NeedsAdmin;
   if(needsAdmin)restriction="需管理员权限：请以同一账户重新打开急救台";
   else if(!canAct)restriction=!facts.Known?"无法确认权限等级，仅显示":high&&!ordinaryHigh?"高权限程序归属未核实，仅显示":"当前完整性或权限不满足，仅显示";
  }
  if(SharedData(file)){canAct=false;needsAdmin=false;restriction="共享数据目录程序，仅显示";}
  return new Proc{Id=pid,Parent=parent,Birth=born,File=file,Title="",Product="",Vendor="",Description="",CanAct=canAct,NeedsAdmin=needsAdmin,Restriction=restriction};
 }
 internal bool StillIdentity(H h,Proc p){
  if(h==null||h.IsInvalid||p==null||!PathOK(p.Id,p.File))return false;
  long born,exit,k,u;int sess;bool critical;
  if(!API.GetProcessTimes(h,out born,out exit,out k,out u)||born!=p.Birth||exit!=0||!API.ProcessIdToSessionId(p.Id,out sess)||sess!=Session||!API.IsProcessCritical(h,out critical)||critical)return false;
  var path=new StringBuilder(2048);int len=path.Capacity;if(!API.QueryFullProcessImageName(h,0,path,ref len)||!CI.Equals(p.File,path.ToString()))return false;
  H token;if(!API.OpenProcessToken(h,8,out token))return false;
  using(token){int tokenSession,got;if(!API.GetTokenInformation(token,12,out tokenSession,4,out got)||tokenSession!=Session)return false;
   using(var identity=new WindowsIdentity(token.DangerousGetHandle()))if(identity.User==null||identity.User.Value!=SelfSID)return false;
  }
  return API.GetProcessTimes(h,out born,out exit,out k,out u)&&born==p.Birth&&exit==0;
 }
 internal bool HasOperationAccess(Proc p){using(var h=API.OpenProcess(0x1000u|0x0100u|0x0001u,false,p.Id)){return StillIdentity(h,p);}}

}
static class Engine {
 internal static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
 internal static bool Match(Proc a,Proc b){return a!=null&&b!=null&&a.Id==b.Id&&a.Birth==b.Birth&&CI.Equals(a.File,b.File);}
 // Shared interpreters and WebView/crash helpers may serve unrelated apps. They do not
 // merge by executable path alone; a verified live parent chain is required.
 static readonly HashSet<string> SharedHosts=new HashSet<string>(("python pythonw node java javaw dotnet ruby perl electron msedgewebview2 webviewhost wechatappex crashpad_handler chrome_crashpad_handler qtwebengineprocess cefsubprocess cef_helper flutterplugins conhost").Split(' '),CI);
 internal static bool SharedHost(Proc p){return SharedHosts.Contains(Path.GetFileNameWithoutExtension(p.File));}
 internal static bool Helper(Proc p,Proc parent){if(!p.CanAct||!parent.CanAct||p.Birth<parent.Birth)return false;if(CI.Equals(p.File,parent.File))return true;
  if(String.IsNullOrWhiteSpace(p.Product)||String.IsNullOrWhiteSpace(p.Vendor)||!CI.Equals(p.Product,parent.Product)||!CI.Equals(p.Vendor,parent.Vendor))return false;
  string dir=Path.GetDirectoryName(parent.File).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;return p.File.StartsWith(dir,StringComparison.OrdinalIgnoreCase);
 }
 static string RootKey(Proc p){return (!p.CanAct||SharedHost(p))?p.File+"|"+p.Key:p.File;}
 static App MakeRoot(Proc p,Dictionary<string,App> roots){string key=RootKey(p);App a;if(!roots.TryGetValue(key,out a)){a=new App{Key=key,Exe=p.File,Name=String.IsNullOrWhiteSpace(p.Description)?Path.GetFileNameWithoutExtension(p.File):p.Description};roots.Add(key,a);}return a;}
 internal static List<App> Group(List<Proc> ps){
  var map=ps.ToDictionary(x=>x.Id);var roots=new Dictionary<string,App>(CI);var owner=new Dictionary<int,App>();
  // Prefer actual window owners first, then exact executable identity. Read-only and
  // shared hosts are isolated unless a verified helper ancestry can safely bind a host.
  foreach(var p in ps.Where(x=>x.Visible))owner[p.Id]=MakeRoot(p,roots);
  foreach(var p in ps.Where(p=>p.CanAct&&!SharedHost(p))){App a;if(!owner.ContainsKey(p.Id)&&roots.TryGetValue(p.File,out a))owner[p.Id]=a;}
  for(int i=0;i<32;i++){bool changed=false;foreach(var p in ps){if(owner.ContainsKey(p.Id))continue;Proc parent;App a;if(map.TryGetValue(p.Parent,out parent)&&owner.TryGetValue(parent.Id,out a)&&Helper(p,parent)){owner[p.Id]=a;changed=true;}}if(!changed)break;}
  // Ordinary background/tray applications do not need a visible or titled window.
  // Resolve older parents before descendants, then give every independently verified
  // user process a conservative exact-file (or isolated PID+birth) application group.
  foreach(var p in ps.OrderBy(p=>p.Birth).ThenBy(p=>p.Id)){if(owner.ContainsKey(p.Id))continue;Proc parent;App a;
   if(map.TryGetValue(p.Parent,out parent)&&owner.TryGetValue(parent.Id,out a)&&Helper(p,parent)){owner[p.Id]=a;continue;}
   owner[p.Id]=MakeRoot(p,roots);
  }
  foreach(var p in ps){App a;if(owner.TryGetValue(p.Id,out a))a.Items.Add(p);}return roots.Values.Where(x=>x.Items.Count>0).OrderByDescending(x=>x.Bytes).ThenBy(x=>x.Name).ToList();
 }
 internal static Snapshot Scan(Guard g){
  var ps=new List<Proc>();var meta=new Dictionary<string,string[]>(CI);
  using(var snap=API.CreateToolhelp32Snapshot(2,0)){if(snap.IsInvalid)throw new Exception("无法读取进程列表");var pe=new API.PE();pe.size=(uint)Marshal.SizeOf(typeof(API.PE));
   if(!API.Process32First(snap,ref pe))throw new Exception("无法读取进程列表");
   do{try{using(var h=API.OpenProcess(0x1000,false,pe.pid)){var p=g.Identity(h,pe.pid,pe.ppid);if(p==null)continue;API.ReadMemory(h,out p.Bytes,out p.PrivateBytes);if(p.Bytes<0){p.CanAct=false;if(String.IsNullOrEmpty(p.Restriction))p.Restriction="无法读取驻留内存";}if(p.CanAct&&!g.HasOperationAccess(p)){p.CanAct=false;p.NeedsAdmin=false;p.Restriction="操作权限不足，仅显示";}
     using(var proc=Process.GetProcessById(p.Id)){var w=proc.MainWindowHandle;int wid;if(w!=IntPtr.Zero&&API.GetWindowThreadProcessId(w,out wid)!=0&&wid==p.Id&&API.IsWindowVisible(w)){
      var title=new StringBuilder(256);API.GetWindowTextW(w,title,title.Capacity);bool hung=API.IsHungAppWindow(w);
      if(API.GetWindowThreadProcessId(w,out wid)!=0&&wid==p.Id&&API.IsWindowVisible(w)){p.Visible=true;p.Hung=hung;p.Title=title.ToString();}
     }}
     string[] m;if(!meta.TryGetValue(p.File,out m)){try{var f=FileVersionInfo.GetVersionInfo(p.File);m=new[]{f.ProductName??"",f.CompanyName??"",f.FileDescription??""};}catch{m=new[]{"","",""};}meta[p.File]=m;}p.Product=m[0];p.Vendor=m[1];p.Description=m[2];if(g.SharedData(p.File)&&(String.IsNullOrWhiteSpace(p.Product)||String.IsNullOrWhiteSpace(p.Vendor)))continue;if(p.Vendor.IndexOf("Microsoft",StringComparison.OrdinalIgnoreCase)>=0&&p.Product.IndexOf("Windows",StringComparison.OrdinalIgnoreCase)>=0&&p.Product.IndexOf("Operating System",StringComparison.OrdinalIgnoreCase)>=0)continue;if(g.StillIdentity(h,p))ps.Add(p);
    }}catch(Win32Exception){}catch(InvalidOperationException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   }while(API.Process32Next(snap,ref pe));
   int terminal=Marshal.GetLastWin32Error();if(terminal!=18)throw new Win32Exception(terminal,"进程快照不完整，安全列表不可用");
  }
  var result=new Snapshot{Apps=Group(ps),Time=DateTime.Now};var sys=new API.SystemMem();sys.Size=(uint)Marshal.SizeOf(typeof(API.SystemMem));if(API.GlobalMemoryStatusEx(ref sys)){result.Total=(long)sys.Total;result.Available=(long)sys.Avail;}return result;
 }
 const int ActionLimitMs=45000;
 internal static bool ValidPick(Pick t,Dictionary<int,Pick> allow){
  Pick f;return t!=null&&t.P!=null&&t.P.CanAct&&allow.TryGetValue(t.P.Id,out f)&&f.P.CanAct&&CI.Equals(t.AppKey,f.AppKey)&&Match(t.P,f.P);
 }
 internal static List<Pick> OrderedPicks(List<Pick> picks,Dictionary<int,Pick> allow,bool end){
  if(!end)return picks.OrderBy(x=>x==null||x.P==null?2:x.P.Visible?1:0).ThenByDescending(x=>x==null||x.P==null?0:x.P.Birth).ToList();
  // A verified selected parent must precede its selected child. A PID reused as a
  // parent (born on/after child) is not an ancestry edge. This changes order only.
  var chosen=new Dictionary<int,Proc>();
  foreach(var t in picks)if(ValidPick(t,allow))chosen[t.P.Id]=allow[t.P.Id].P;
  Func<Pick,int> depth=t=>{
   if(!ValidPick(t,allow))return Int32.MaxValue;
   Proc child=allow[t.P.Id].P,parent;int d=0;var seen=new HashSet<int>{child.Id};
   while(chosen.TryGetValue(child.Parent,out parent)&&parent.Birth<child.Birth&&seen.Add(parent.Id)){d++;child=parent;if(d>=chosen.Count)break;}
   return d;
  };
  return picks.OrderBy(depth).ThenBy(x=>x==null||x.P==null?2:x.P.Visible?0:1).ThenBy(x=>x==null||x.P==null?0:x.P.Birth).ToList();
 }
 static bool Stop(Stats s,CancellationToken token,Stopwatch watch){
  if(token.IsCancellationRequested){s.Cancelled=true;return true;}
  if(watch.ElapsedMilliseconds>=ActionLimitMs){s.Limited=true;return true;}
  return false;
 }
 internal static Stats Apply(List<Pick> picks,bool end){return Apply(picks,end,CancellationToken.None);}
 internal static Stats Apply(List<Pick> selected,bool end,CancellationToken token){
  var picks=selected==null?new List<Pick>():selected.ToList();
  var s=new Stats{Requested=picks.Count};var watch=Stopwatch.StartNew();
  var requestedFiles=new Dictionary<string,long>(CI);Guard guard=null;
  s.SystemBeforeAvailable=API.AvailableMemory();
  try{
   if(picks.Count==0||Stop(s,token,watch))return s;
   Snapshot fresh=null;
   try{guard=Guard.Load();if(Stop(s,token,watch))return s;fresh=Scan(guard);}
   catch(Exception e){s.Lines.Add("保护信息或进程快照未能完整核实；本次未发出任何操作请求。"+e.Message);return s;}
   if(Stop(s,token,watch))return s;
   // Refresh system availability immediately before the operation loop; report
   // these as separate system observations, never as bytes freed by this tool.
   s.SystemBeforeAvailable=API.AvailableMemory();
   var allow=fresh.Apps.SelectMany(a=>a.Items.Where(p=>p.CanAct).Select(p=>new Pick{P=p,AppKey=a.Key,AppName=a.Name,AppPath=a.File})).ToDictionary(x=>x.P.Id);
   var handled=new HashSet<string>(CI);
   foreach(var t in OrderedPicks(picks,allow,end)){
    if(Stop(s,token,watch))break;
    var p=t==null?null:t.P;string prefix=p==null?"无效选择：":p.Name+" · "+p.Id+"：";
    try{
     if(!ValidPick(t,allow)||!handled.Add(p.Key))throw new Exception("已退出、重复、已变化或不在安全范围");
     uint rights=0x1000u|(end?0x00100001u:0x0100u);
     using(var h=API.OpenProcess(rights,false,p.Id)){
      if(h.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
      var now=guard.Identity(h,p.Id,0);if(!Match(p,now)||!now.CanAct||!guard.StillIdentity(h,now))throw new Exception("身份或权限已变化");
      if(Stop(s,token,watch))break;
      if(end){
       long when=DateTime.UtcNow.ToFileTimeUtc();if(!API.TerminateProcess(h,1))throw new Win32Exception(Marshal.GetLastWin32Error());
       if(!SharedHost(p)&&!requestedFiles.ContainsKey(p.File))requestedFiles.Add(p.File,when);
       // Once requested, cancellation cannot undo termination. Keep a bounded native
       // wait, classify timeout/failure as unknown rather than claiming success.
       uint ms=(uint)Math.Max(0,Math.Min(1200,ActionLimitMs-watch.ElapsedMilliseconds));
       uint w=API.WaitForSingleObject(h,ms);
       if(w==0){s.Done++;s.Lines.Add(prefix+"已确认退出");}
       else{s.Unknown++;s.Lines.Add(prefix+(w==258?"已请求结束，等待超时，尚未确认退出":"已请求结束，退出核对不可用"));}
      }else{
       long before=API.ReadBytes(h);if(Stop(s,token,watch))break;
       if(!API.EmptyWorkingSet(h))throw new Win32Exception(Marshal.GetLastWin32Error());
       long after=API.ReadBytes(h);s.RecordTrim(before,after);
       s.Lines.Add(prefix+(before>=0&&after>=0?Fmt(before)+" → "+Fmt(after):"已请求整理，配对工作集读数不可用"));
      }
     }
    }catch(Exception e){s.Skipped++;s.Lines.Add(prefix+"跳过（"+e.Message+"）");}
   }
   // Read-only bounded observations; no further terminate requests, including for
   // any new instance. Only paths for which this run actually requested an exit
   // are monitored for new instances.
   if(end){s.Lines.Add("仅对原选中且逐个复核通过的普通进程发出请求；未选、只读与系统服务未操作。");ObserveAfterEnd(picks,guard,requestedFiles,watch,token,s);}
   return s;
  }finally{
   s.SystemAfterAvailable=API.AvailableMemory();
   Stop(s,token,watch);
   if(s.Cancelled||s.Limited)s.Lines.Add((s.Cancelled?"已停止后续请求":"达到本次安全时限")+"；已发出的请求不可撤回。");
   if(s.Unprocessed>0)s.Lines.Add("未处理 "+s.Unprocessed+" 个原选中进程，未向它们发出操作请求。");
   if(!end)s.Lines.Add("工作集配对合计可能重复计入共享页，且暂时变动不等于物理内存释放、进程速度提升或永久节省。");
   if(s.SystemBeforeAvailable>=0&&s.SystemAfterAvailable>=0)s.Lines.Add("系统可用内存观察值："+Fmt(s.SystemBeforeAvailable)+" → "+Fmt(s.SystemAfterAvailable)+"（全系统变化，不归因于本次操作）");
  }
 }
 static bool ObservePass(List<Pick> picks,Guard guard,Dictionary<string,long> requestedFiles,Stopwatch watch,HashSet<string> survivors,Dictionary<string,string> newSeen){
  var original=picks.Where(x=>x!=null&&x.P!=null).Select(x=>x.P).GroupBy(x=>x.Key).ToDictionary(g=>g.Key,g=>g.First(),CI);
  var names=new HashSet<string>(original.Values.Select(p=>p.Name),CI);var newThis=new Dictionary<string,string>(CI);
  try{
   using(var snap=API.CreateToolhelp32Snapshot(2,0)){
    if(snap.IsInvalid)return false;var pe=new API.PE();pe.size=(uint)Marshal.SizeOf(typeof(API.PE));if(!API.Process32First(snap,ref pe))return false;
    do{
     if(watch.ElapsedMilliseconds>=ActionLimitMs)return false;
     if(!names.Contains(pe.file))continue;
     try{using(var h=API.OpenProcess(0x1000,false,pe.pid)){
      if(h.IsInvalid){
       // If a still-listed original PID cannot be opened, do not claim a complete
       // check. PID may already have exited; only confirmed survivors are counted.
       if(original.Values.Any(x=>x.Id==pe.pid))return false;
       continue;
      }
      var p=guard.Identity(h,pe.pid,pe.ppid);if(p==null){if(original.Values.Any(x=>x.Id==pe.pid))return false;continue;}
      if(!guard.StillIdentity(h,p)){if(original.Values.Any(x=>x.Id==pe.pid))return false;continue;}
      Proc old;if(original.TryGetValue(p.Key,out old)&&Match(old,p)){survivors.Add(p.Key);continue;}
      long when;if(requestedFiles.TryGetValue(p.File,out when)&&p.Birth>=when&&!newSeen.ContainsKey(p.Key)&&!newThis.ContainsKey(p.Key))
       newThis[p.Key]="观察到请求后同一路径的新实例："+p.Name+" / PID "+p.Id+"（软件或用户可能重新启动）";
     }}catch{return false;}
    }while(API.Process32Next(snap,ref pe));
    if(Marshal.GetLastWin32Error()!=18)return false;
   }
   foreach(var kv in newThis)newSeen[kv.Key]=kv.Value;
   return true;
  }catch{return false;}
 }
 static void ObserveAfterEnd(List<Pick> picks,Guard guard,Dictionary<string,long> requestedFiles,Stopwatch watch,CancellationToken token,Stats s){
  var survivors=new HashSet<string>(CI);var newSeen=new Dictionary<string,string>(CI);
  bool anyComplete=false,allComplete=true;int rounds=0;
  // Immediate pass then a short delayed pass, bounded by remaining operation time
  // and cancellation. Keep distinct new identities across complete passes.
  for(int i=0;i<3;i++){
   if(watch.ElapsedMilliseconds>=ActionLimitMs){allComplete=false;break;}
   if(i>0){if(token.IsCancellationRequested){allComplete=false;break;}
    int delay=(int)Math.Min(i==1?200:350,Math.Max(0,ActionLimitMs-watch.ElapsedMilliseconds));
    if(delay<=0||token.WaitHandle.WaitOne(delay)){allComplete=false;break;}
   }
   var here=new HashSet<string>(CI);
   if(ObservePass(picks,guard,requestedFiles,watch,here,newSeen)){survivors=here;anyComplete=true;rounds++;}
   else allComplete=false;
  }
  s.PostcheckComplete=anyComplete&&allComplete&&rounds==3;
  s.StillPresent=survivors.Count;s.NewInstances=newSeen.Count;
  foreach(string line in newSeen.Values.Take(80))s.Lines.Add(line);
  if(newSeen.Count>80)s.Lines.Add("仅列出前80个新实例；计数含全部已核实观察。");
  if(s.StillPresent>0)s.Lines.Add("最近一次完整观察仍见 "+s.StillPresent+" 个原选中进程存在。");
  if(s.NewInstances>0)s.Lines.Add("新实例均未被勾选，不会自动结束。");
  if(!s.PostcheckComplete)s.Lines.Add("结束后的只读状态核对未完整完成；未观察到不代表没有新实例，请刷新列表核对。");
 }
 internal static string Fmt(long x){if(x<0)return "—";return x>=1073741824L?(x/1073741824d).ToString("0.00")+" GB":(x/1048576d).ToString("0.0")+" MB";}
}
}