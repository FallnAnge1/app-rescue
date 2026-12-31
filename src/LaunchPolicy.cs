using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace AppRescueLab {
 internal sealed class ShellIdentity {
  internal bool Known;internal string Sid;internal int Session,Integrity,Pid;internal bool Elevated;
 }
 internal enum LaunchDecision { Reject, RunOrdinary, RunAdministrator, RequestAdministrator }
 internal static class LaunchPolicy {
  [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
  internal const string AdminName="软件急救台-精致版V4.4.exe";
  internal static string StartupNotice="";
  internal static bool AutoEdition{get{return true;}}
  // A true interactive Explorer window, not a username from arguments/environment. Require the
  // actual shell executable, token SID, integrity and session. Failure is closed.
  internal static ShellIdentity ReadShell(){
   var result=new ShellIdentity{Session=-1,Integrity=-1};
   try{
    IntPtr hwnd=GetShellWindow();if(hwnd==IntPtr.Zero)return result;
    int pid;if(API.GetWindowThreadProcessId(hwnd,out pid)==0||pid<=0)return result;
    int session;if(!API.ProcessIdToSessionId(pid,out session)||session<=0)return result;
    using(var h=API.OpenProcess(0x1000,false,pid)){
     if(h.IsInvalid)return result;int size=2048;var exe=new StringBuilder(size);
     if(!API.QueryFullProcessImageName(h,0,exe,ref size))return result;
     string actual=DiskCleaner.Canonical(exe.ToString()),expected=DiskCleaner.Canonical(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"));
     if(actual==null||expected==null||!String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))return result;
     using(var chain=DiskCleaner.OpenChain(Path.GetDirectoryName(actual))){
      if(chain==null)return result;var attrs=File.GetAttributes(actual);if((attrs&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Directory))!=0)return result;
     }
     H token;if(!API.OpenProcessToken(h,8,out token))return result;
     using(token){var facts=PrivilegePolicy.Read(token);if(!facts.Known||facts.Integrity<0x2000||facts.Integrity>=0x4000)return result;
      using(var identity=new WindowsIdentity(token.DangerousGetHandle())){
       if(identity.User==null)return result; // match the query-only token SID; IsAuthenticated can require additional rights
       var sid=identity.User;
       if(sid.IsWellKnown(WellKnownSidType.LocalSystemSid)||sid.IsWellKnown(WellKnownSidType.LocalServiceSid)||sid.IsWellKnown(WellKnownSidType.NetworkServiceSid)||sid.IsWellKnown(WellKnownSidType.AnonymousSid))return result;
       int again;if(GetShellWindow()!=hwnd||API.GetWindowThreadProcessId(hwnd,out again)==0||again!=pid)return result;
       result.Known=true;result.Pid=pid;result.Sid=sid.Value;result.Session=session;result.Integrity=facts.Integrity;result.Elevated=facts.Elevated;
      }
     }
    }
   }catch{result.Known=false;}
   return result;
  }
  internal static bool SameInteractiveOwner(PrivilegeContext own,ShellIdentity shell){
   return own!=null&&own.Allowed&&own.Known&&own.Session>0&&own.Integrity>=0x2000&&own.Integrity<0x4000&&shell!=null&&shell.Known&&shell.Session==own.Session&&shell.Integrity>=0x2000&&shell.Integrity<0x4000&&!String.IsNullOrWhiteSpace(own.Sid)&&String.Equals(own.Sid,shell.Sid,StringComparison.Ordinal);
  }
  internal static bool IsOrdinary(PrivilegeContext own){return own!=null&&own.Allowed&&own.Known&&!own.Admin&&!own.Elevated&&own.Integrity>=0x2000&&own.Integrity<0x3000;}
  internal static LaunchDecision Decide(string[] args,PrivilegeContext own,ShellIdentity shell,bool auto){
   if(!SameInteractiveOwner(own,shell))return LaunchDecision.Reject;
   bool admin=own.Admin&&own.Elevated&&own.Integrity>=0x3000;
   bool ordinary=IsOrdinary(own);
   if(!admin&&!ordinary)return LaunchDecision.Reject;
   // The explicit non-default ordinary policy never runs elevated, even if launched by an
   // administrator. Production uses the single default-admin edition only.
   if(!auto&&!ordinary)return LaunchDecision.Reject;
   if(args==null||args.Length==0){
    if(admin)return LaunchDecision.RunAdministrator;
    return auto?LaunchDecision.RequestAdministrator:LaunchDecision.RunOrdinary;
   }
   if(args.Length==1&&args[0]=="--ordinary"&&ordinary)return LaunchDecision.RunOrdinary;
   if(auto&&admin&&PrivilegePolicy.ValidateResume(args,own))return LaunchDecision.RunAdministrator;
   return LaunchDecision.Reject;
  }
  internal static bool AttemptRequest(PrivilegeContext own,string exe,Func<ProcessStartInfo,bool> execute){
   // The caller has already checked the live interactive shell. A single OS request only;
   // refusal/cancellation continues in the original ordinary process without a retry.
   StartupNotice="";
   try{if(execute!=null&&execute(PrivilegePolicy.BuildAdminStartInfo(own,exe)))return true;StartupNotice="管理员授权未成功，当前为普通模式。";}
   catch(System.ComponentModel.Win32Exception e){StartupNotice=e.NativeErrorCode==1223?"已取消UAC。当前为普通模式，仍可清理本人缓存。":"管理员授权未成功，当前为普通模式。";}
   catch{StartupNotice="管理员授权未成功，当前为普通模式。";}
   return false;
  }
  internal static bool CanRequest(PrivilegeContext own){return IsOrdinary(own)&&SameInteractiveOwner(own,ReadShell());}
  internal static bool CanOrdinaryDisk(PrivilegeContext own){return IsOrdinary(own)&&SameInteractiveOwner(own,ReadShell());}
 }
}



