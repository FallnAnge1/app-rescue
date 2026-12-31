using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace AppRescueLab {
 internal static class DiskAccess {
  const uint Query=8, Duplicate=2, Impersonate=4;
  const int NoToken=1008, Primary=1, Impersonation=2, SecurityImpersonation=2;
  [StructLayout(LayoutKind.Sequential)]struct Luid { internal uint Low;internal int High; }
  [StructLayout(LayoutKind.Sequential)]struct Statistics {
   internal Luid TokenId,AuthenticationId;internal long Expiration;
   internal int TokenType,ImpersonationLevel;internal uint DynamicCharged,DynamicAvailable,GroupCount,PrivilegeCount;internal Luid ModifiedId;
  }
  sealed class Lease { internal bool Impersonating;internal string Sid;internal int Session;internal Luid Auth; }
  [ThreadStatic]static Lease current;
  internal static bool InScope{get{return current!=null;}}
  [DllImport("kernel32.dll")]static extern IntPtr GetCurrentThread();
  [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool OpenThreadToken(IntPtr thread,uint access,bool openAsSelf,out H token);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool DuplicateTokenEx(H existing,uint access,IntPtr attrs,int level,int type,out H token);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool SetThreadToken(IntPtr thread,H token);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool RevertToSelf();
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool GetTokenInformation(H token,int type,out Statistics output,int size,out int got);
  static bool Eq(Luid a,Luid b){return a.Low==b.Low&&a.High==b.High;}
  static bool Absent(){H h;if(OpenThreadToken(GetCurrentThread(),Query,true,out h)){if(h!=null)h.Dispose();return false;}int error=Marshal.GetLastWin32Error();if(h!=null)h.Dispose();return error==NoToken;}
  static bool Facts(H token,string sid,int session,int type,out Statistics stats) {
   stats=new Statistics();
   if(token==null||token.IsInvalid)return false;
   var f=PrivilegePolicy.Read(token);
   int sess,n,elevationType;
   if(!f.Known||f.Elevated||f.Integrity!=0x2000||!API.GetTokenInformation(token,12,out sess,4,out n)||sess!=session||!API.GetTokenInformation(token,18,out elevationType,4,out n)||(elevationType!=1&&elevationType!=3))return false;
   if(!GetTokenInformation(token,10,out stats,Marshal.SizeOf(typeof(Statistics)),out n)||stats.TokenType!=type||
      (type==Impersonation&&stats.ImpersonationLevel!=SecurityImpersonation))return false;
   using(var identity=new WindowsIdentity(token.DangerousGetHandle()))return identity.User!=null&&String.Equals(identity.User.Value,sid,StringComparison.Ordinal);
  }
  static bool ShellMatches(PrivilegeContext own,ShellIdentity shell) {
   return LaunchPolicy.SameInteractiveOwner(own,shell)&&shell!=null&&shell.Known&&!shell.Elevated&&shell.Integrity==0x2000;
  }
  // Retain the native process handle while acquiring the token, verify the actual
  // Explorer image and shell window again, then duplicate only query/impersonation rights.
  static bool Acquire(PrivilegeContext own,out H copy,out Lease lease) {
   copy=null;lease=null;
   try {
    var shell=LaunchPolicy.ReadShell();
    if(!ShellMatches(own,shell))return false;
    int pid;IntPtr wnd=GetShellWindow();
    if(wnd==IntPtr.Zero||API.GetWindowThreadProcessId(wnd,out pid)==0||pid!=shell.Pid)return false;
    using(var proc=API.OpenProcess(0x1000,false,pid)){
     int sess;long born,exit,k,u;
     if(proc.IsInvalid||!API.ProcessIdToSessionId(pid,out sess)||sess!=own.Session||!API.GetProcessTimes(proc,out born,out exit,out k,out u)||exit!=0)return false;
     int len=32768;var sb=new StringBuilder(len);
     if(!API.QueryFullProcessImageName(proc,0,sb,ref len))return false;
     string actual=DiskCleaner.Canonical(sb.ToString()),expected=DiskCleaner.Canonical(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"));
     if(actual==null||expected==null||!String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))return false;
     using(var chain=DiskCleaner.OpenChain(Path.GetDirectoryName(actual))){
      if(chain==null||(File.GetAttributes(actual)&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Offline))!=0)return false;
     }
     H token;if(!API.OpenProcessToken(proc,Query|Duplicate,out token))return false;
     using(token){
      Statistics original,duplicate;
      if(!Facts(token,own.Sid,own.Session,Primary,out original))return false;
      if(!DuplicateTokenEx(token,Query|Impersonate,IntPtr.Zero,SecurityImpersonation,Impersonation,out copy))return false;
      if(!Facts(copy,own.Sid,own.Session,Impersonation,out duplicate)||!Eq(original.AuthenticationId,duplicate.AuthenticationId))return false;
      var again=LaunchPolicy.ReadShell();int againPid;
      if(!ShellMatches(own,again)||again.Pid!=pid||GetShellWindow()!=wnd||API.GetWindowThreadProcessId(wnd,out againPid)==0||againPid!=pid)return false;
      lease=new Lease{Impersonating=true,Sid=own.Sid,Session=own.Session,Auth=original.AuthenticationId};
      return true;
     }
    }
   }catch{return false;}finally{if(lease==null&&copy!=null){copy.Dispose();copy=null;}}
  }
  static bool Ordinary(PrivilegeContext own) {
   return LaunchPolicy.IsOrdinary(own)&&own.Integrity==0x2000&&Absent()&&ShellMatches(own,LaunchPolicy.ReadShell());
  }
  static bool ThreadFacts(Lease lease){
   if(lease==null)return false;
   if(!lease.Impersonating)return Absent()&&PrivilegePolicy.Self.Integrity==0x2000&&LaunchPolicy.IsOrdinary(PrivilegePolicy.Self);
   H token;if(!OpenThreadToken(GetCurrentThread(),Query,true,out token))return false;
   using(token){Statistics stats;return Facts(token,lease.Sid,lease.Session,Impersonation,out stats)&&Eq(stats.AuthenticationId,lease.Auth);}
  }
  internal static bool Verified {
   get { try{return current==null?Ordinary(PrivilegePolicy.Self):ThreadFacts(current);}catch{return false;} }
  }
  internal static bool Available {
   get {
    try {
     if(current!=null)return ThreadFacts(current);
     var own=PrivilegePolicy.Self;
     if(Ordinary(own))return true;
     if(!own.Admin||!own.Elevated||own.Integrity!=0x3000||!Absent())return false;
     H token;Lease lease;
     if(!Acquire(own,out token,out lease))return false;
     using(token)return true;
    }catch{return false;}
   }
  }
  internal static T Execute<T>(Func<T> action,Func<T> denied){return ExecuteCore(action,denied,false);}
  static T ExecuteCore<T>(Func<T> action,Func<T> denied,bool fixture){
   if(action==null||denied==null)throw new ArgumentNullException();
   if(typeof(System.Threading.Tasks.Task).IsAssignableFrom(typeof(T)))throw new ArgumentException("Disk scope must be synchronous.");
   if(current!=null)return Verified?action():denied();
   var own=PrivilegePolicy.Self;
   if(!Absent())return denied();
   if(!fixture&&Ordinary(own)){
    DiskScope.ResetHeld();current=new Lease{Sid=own.Sid,Session=own.Session};
    try{return action();}
    finally{current=null;DiskScope.ResetHeld();if(!Absent())Environment.FailFast("Unexpected thread token after ordinary disk scope.");}
   }
   if(!fixture&&(!own.Admin||!own.Elevated||own.Integrity!=0x3000))return denied();
   if(fixture&&!LaunchPolicy.IsOrdinary(own))return denied();
   H token;Lease lease;
   if(!Acquire(own,out token,out lease))return denied();
   using(token){
    // Never allow the shell token to flow to Task.Run/async continuations. Disk action is synchronous.
    AsyncFlowControl flow=default(AsyncFlowControl);bool suppressed=false,impersonated=false;
    T result=default(T);bool ran=false;
    try{
     if(!ExecutionContext.IsFlowSuppressed()){flow=ExecutionContext.SuppressFlow();suppressed=true;}
     DiskScope.ResetHeld();if(SetThreadToken(IntPtr.Zero,token)){
      impersonated=true;current=lease;
      if(ThreadFacts(lease)){result=action();ran=true;}
     }
    }finally{
     current=null;DiskScope.ResetHeld();
     if(impersonated&&(!RevertToSelf()||!Absent()))Environment.FailFast("Unable to restore original disk thread token.");
     if(!impersonated&&!Absent())Environment.FailFast("Unexpected token on denied disk scope.");
     if(suppressed)flow.Undo();
    }
    // denied executes only after original context is restored; callers provide a side-effect-free result.
    return ran?result:denied();
   }
  }
#if RESCUE_TEST
  internal static T ExecuteImpersonationFixture<T>(Func<T> action,Func<T> denied){return ExecuteCore(action,denied,true);}
#endif
 }
}
