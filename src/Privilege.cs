using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppRescueLab {
 internal enum PermissionDecision { Hide,ReadOnly,NeedsAdmin,Allow }
 internal sealed class PrivilegeContext{
  internal string Sid;internal int Session,Integrity;internal bool Known,Elevated,Admin,Allowed;
 }
 internal struct TokenFacts{internal bool Known,Elevated;internal int Integrity;}
 internal static class PrivilegePolicy{
  [DllImport("advapi32",SetLastError=true)]static extern bool GetTokenInformation(H token,int type,IntPtr output,int size,out int got);
  [DllImport("advapi32")]static extern bool IsValidSid(IntPtr sid);
  [DllImport("advapi32")]static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
  [DllImport("advapi32")]static extern IntPtr GetSidSubAuthority(IntPtr sid,uint index);
  static readonly PrivilegeContext self=ReadSelf();
  internal static PrivilegeContext Self{get{return self;}}
  internal static TokenFacts Read(H token){
   var facts=new TokenFacts{Integrity=-1};
   if(token==null||token.IsInvalid)return facts;
   int elevated,needed;if(!API.GetTokenInformation(token,20,out elevated,4,out needed))return facts;
   facts.Elevated=elevated!=0;
   GetTokenInformation(token,25,IntPtr.Zero,0,out needed);if(needed<=0||needed>65536)return facts;
   IntPtr b=Marshal.AllocHGlobal(needed);try{
    if(!GetTokenInformation(token,25,b,needed,out needed))return facts;
    IntPtr sid=Marshal.ReadIntPtr(b);if(sid==IntPtr.Zero||!IsValidSid(sid))return facts;
    IntPtr count=GetSidSubAuthorityCount(sid);if(count==IntPtr.Zero)return facts;byte n=Marshal.ReadByte(count);if(n==0)return facts;
    IntPtr rid=GetSidSubAuthority(sid,(uint)(n-1));if(rid==IntPtr.Zero)return facts;
    facts.Integrity=Marshal.ReadInt32(rid);facts.Known=facts.Integrity>=0&&facts.Integrity<=0x5000;return facts;
   }catch{return facts;}finally{Marshal.FreeHGlobal(b);}
  }
  static PrivilegeContext ReadSelf(){
   var v=new PrivilegeContext{Integrity=-1,Session=-1};
   try{using(var ident=WindowsIdentity.GetCurrent()){
    var sid=ident.User;if(sid==null)return v;v.Sid=sid.Value;v.Session=Process.GetCurrentProcess().SessionId;
    if(v.Session<=0||!ident.IsAuthenticated||sid.IsWellKnown(WellKnownSidType.LocalSystemSid)||sid.IsWellKnown(WellKnownSidType.LocalServiceSid)||sid.IsWellKnown(WellKnownSidType.NetworkServiceSid)||sid.IsWellKnown(WellKnownSidType.AnonymousSid)||v.Sid.StartsWith("S-1-5-80-",StringComparison.Ordinal)||v.Sid.StartsWith("S-1-5-82-",StringComparison.Ordinal))return v;
    using(var own=API.OpenProcess(0x1000,false,Process.GetCurrentProcess().Id)){
     H token;if(own.IsInvalid||!API.OpenProcessToken(own,8,out token))return v;
     using(token){var facts=Read(token);v.Known=facts.Known;v.Elevated=facts.Elevated;v.Integrity=facts.Integrity;
      v.Allowed=facts.Known&&facts.Integrity<0x4000;
      v.Admin=v.Allowed&&facts.Elevated&&facts.Integrity>=0x3000&&new WindowsPrincipal(ident).IsInRole(WindowsBuiltInRole.Administrator);
     }
    }
   }}catch{v.Allowed=false;v.Admin=false;}
   return v;
  }
  // Pure policy used by the actual Guard and by synthetic tests. No privilege is enabled.
  internal static PermissionDecision Decide(PrivilegeContext own,bool sameOwner,bool sameSession,bool protectedTarget,TokenFacts other,bool provedOrdinaryHigh){
   if(own==null||!own.Allowed||!sameOwner||!sameSession||protectedTarget)return PermissionDecision.Hide;
   if(!other.Known||!own.Known)return PermissionDecision.ReadOnly;
   if(other.Integrity>=0x4000)return PermissionDecision.Hide;
   bool high=other.Elevated||other.Integrity>=0x3000;
   if(high){
    // A high target must itself have coherent administrator token evidence and trusted ordinary
    // executable metadata, and our current process must actually possess a high admin token.
    if(!other.Elevated||other.Integrity<0x3000||!provedOrdinaryHigh)return PermissionDecision.ReadOnly;
    if(!own.Admin||!own.Elevated||own.Integrity<0x3000)return PermissionDecision.NeedsAdmin;
    return own.Integrity>=other.Integrity?PermissionDecision.Allow:PermissionDecision.ReadOnly;
   }
   return own.Integrity>=other.Integrity?PermissionDecision.Allow:PermissionDecision.ReadOnly;
  }
  internal static bool ProvedOrdinaryFile(string file){
   // Higher-privilege operation is deliberately narrower than ordinary management:
   // fixed local canonical executable, physical ancestor chain, non-system product and real vendor.
   string safe=DiskCleaner.Canonical(file);if(safe==null||!Engine.CI.Equals(Path.GetExtension(safe),".exe"))return false;
   try{using(var chain=DiskCleaner.OpenChain(Path.GetDirectoryName(safe))){
    if(chain==null)return false;var attr=File.GetAttributes(safe);
    if((attr&(FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.System|FileAttributes.Directory|FileAttributes.Device))!=0)return false;
    var meta=FileVersionInfo.GetVersionInfo(safe);string product=meta.ProductName??"",vendor=meta.CompanyName??"";
    if(String.IsNullOrWhiteSpace(product)||String.IsNullOrWhiteSpace(vendor))return false;
    if(vendor.IndexOf("Microsoft",StringComparison.OrdinalIgnoreCase)>=0&&(product.IndexOf("Windows",StringComparison.OrdinalIgnoreCase)>=0&&product.IndexOf("Operating System",StringComparison.OrdinalIgnoreCase)>=0))return false;
    return true;
   }}catch{return false;}
  }
  internal static ProcessStartInfo BuildAdminStartInfo(PrivilegeContext from,string exe){
   if(from==null||!from.Allowed||from.Admin||String.IsNullOrWhiteSpace(from.Sid)||from.Session<=0)throw new InvalidOperationException("当前账户无法重新以管理员身份打开。");
   // SID/session are evidence to prevent accepting a different user's UAC credentials.
   var sid=new SecurityIdentifier(from.Sid);
   return new ProcessStartInfo{FileName=exe,WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=true,Verb="runas",Arguments="--resume-sid "+sid.Value+" --resume-session "+from.Session.ToString(System.Globalization.CultureInfo.InvariantCulture)};
  }
  internal static bool ValidateResume(string[] args,PrivilegeContext own){
   if(args==null||args.Length==0)return own!=null&&own.Allowed;
   if(args.Length!=4||args[0]!="--resume-sid"||args[2]!="--resume-session"||own==null||!own.Admin||!own.Allowed||!own.Known||!own.Elevated||own.Integrity<0x3000||own.Integrity>=0x4000)return false;
   int session;return Int32.TryParse(args[3],out session)&&session==own.Session&&String.Equals(args[1],own.Sid,StringComparison.Ordinal);
  }
 }
}
