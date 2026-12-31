using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AppRescueLab{
 // Separate opt-in same-volume quarantine; no shell recycle or permanent fallback.
 internal sealed class ChatQuarantineRecord{
  internal string Id,OriginalPath,Product,Category,Month,IsolatedPath,Status;
  internal DiskCleaner.Stamp Info;internal DiskCleaner.Stamp[] Parents,VaultParents;
  internal bool Ready,CanRestore,CanPurge;
  internal long Bytes{get{return Info.Length;}}
 }
 internal sealed class ChatQuarantineResult{
  internal int Moved,Restored,Purged,Skipped,Requested;internal long Bytes;
  internal int Untouched{get{return Math.Max(0,Requested-Completed-Skipped);}}
  internal bool Cancelled,Limited;internal List<string> Messages=new List<string>();
  internal int Completed{get{return Moved+Restored+Purged;}}
  internal void Note(string s){if(Messages.Count<150)Messages.Add(s);}
 }
 internal static class ChatQuarantine{
  const uint Attr=0x80,Read=1,Write=2,Delete=0x10000,ReadControl=0x20000;
  const uint ShareRead=1,ShareWrite=2,ShareDelete=4,CreateNew=1,OpenExisting=3,NoFollow=0x00200000,Backup=0x02000000;
  const int MaxRecord=131072,MaxRecords=10000,MaxBatch=1000,TimeLimitMs=45000;
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  static readonly byte[] Entropy=Encoding.UTF8.GetBytes("AppRescue.ChatMedia.Quarantine.Record.v1");
  static readonly object Sync=new object();
  const string VaultName="AppRescue-ChatMedia-Quarantine";
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFileW(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool ReadFile(SafeFileHandle h,byte[] buffer,uint bytes,out uint got,IntPtr overlapped);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool WriteFile(SafeFileHandle h,byte[] buffer,uint bytes,out uint got,IntPtr overlapped);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool FlushFileBuffers(SafeFileHandle h);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetFileInformationByHandle(SafeFileHandle h,int infoClass,IntPtr data,uint size);
  [DllImport("advapi32.dll",SetLastError=true)]static extern uint GetSecurityInfo(SafeFileHandle h,uint objectType,uint securityInfo,out IntPtr owner,out IntPtr group,out IntPtr dacl,out IntPtr sacl,out IntPtr sd);
  [DllImport("advapi32.dll")]static extern uint GetSecurityDescriptorLength(IntPtr sd);
  [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr mem);
#if RESCUE_TEST
  // Only an explicitly named synthetic vault under the test executable directory, never production.
  internal static string FixtureVault;
  internal static int FixtureRecordLimit=MaxRecords,FixtureTimeLimitMs=TimeLimitMs;
#endif
  sealed class Vault:IDisposable{
   internal string Path,Sid;internal DiskCleaner.DirChain Chain;
   public void Dispose(){if(Chain!=null)Chain.Dispose();}
  }
  sealed class Loaded:IDisposable{
   internal SafeFileHandle Handle;internal ChatQuarantineRecord Record;internal DiskCleaner.Stamp ManifestInfo;
   public void Dispose(){if(Handle!=null)Handle.Dispose();}
  }
  static int CapacityLimit(){
#if RESCUE_TEST
   if(!String.IsNullOrEmpty(FixtureVault))return Math.Max(2,Math.Min(MaxRecords,FixtureRecordLimit));
#endif
   return MaxRecords;
  }
  static int LimitMs(){
#if RESCUE_TEST
   if(!String.IsNullOrEmpty(FixtureVault))return Math.Max(1,Math.Min(TimeLimitMs,FixtureTimeLimitMs));
#endif
   return TimeLimitMs;
  }
  static T Locked<T>(Func<T> work,Func<T> busy){if(!Monitor.TryEnter(Sync,0))return busy();try{return work();}finally{Monitor.Exit(Sync);}}
  static bool Scope(){return DiskAccess.InScope&&DiskAccess.Verified&&DiskScope.IsReady();}
  static string Sid(){
   try{using(var i=WindowsIdentity.GetCurrent()){return i.User!=null&&CI.Equals(i.User.Value,PrivilegePolicy.Self.Sid)?i.User.Value:null;}}catch{return null;}
  }
  static bool ExactC(string p){return p!=null&&CI.Equals(DiskScope.Canonical(p),p)&&p.Length>3;}
  static bool Under(string p,string root){return ExactC(p)&&ExactC(root)&&DiskCleaner.Under(p,root);}
  static bool IdOk(string s){Guid id;return s!=null&&s.Length==32&&Guid.TryParseExact(s,"N",out id)&&CI.Equals(id.ToString("N"),s);}
  static string RecordPath(Vault v,string id){return IdOk(id)?DiskScope.Canonical(Path.Combine(v.Path,id+".record")):null;}
  static string DataPath(Vault v,string id){return IdOk(id)?DiskScope.Canonical(Path.Combine(v.Path,id+".media")):null;}
  static string DirectoryPath(){
   string local=DiskScope.Canonical(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolderOption.DoNotVerify));
   if(local==null||local.Length<=3)return null;
#if RESCUE_TEST
   if(!String.IsNullOrEmpty(FixtureVault)){
    string fixture=DiskScope.Canonical(FixtureVault),basePath=DiskScope.Canonical(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
    return fixture!=null&&basePath!=null&&DiskCleaner.Under(fixture,basePath)&&CI.Equals(Path.GetFileName(fixture),"fixture-quarantine")?fixture:null;
   }
#endif
   return DiskScope.Canonical(Path.Combine(local,VaultName));
  }
  // Metadata probes require an already held physical parent; a failed open other than
  // file/path-not-found is not treated as missing. No use of File.Exists for absence.
  static SafeFileHandle Open(string p,uint access,uint share,uint creation=OpenExisting,uint flags=NoFollow){
   if(!Scope()||!ExactC(p)||!DiskScope.ParentHeld(p))return new SafeFileHandle(new IntPtr(-1),true);
   return CreateFileW(p,access,share,IntPtr.Zero,creation,flags,IntPtr.Zero);
  }
  static bool Missing(string p){
   if(!Scope()||!ExactC(p)||!DiskScope.ParentHeld(p))return false;
   using(var h=Open(p,Attr,ShareRead|ShareWrite|ShareDelete,OpenExisting,NoFollow|Backup)){
    if(!h.IsInvalid)return false;int error=Marshal.GetLastWin32Error();return error==2||error==3;
   }
  }
  static bool CheckAcl(FileSystemSecurity security,string sid,bool root,bool allowAdmins){
   if(security==null||String.IsNullOrEmpty(sid)||root&&!security.AreAccessRulesProtected)return false;
   var owner=security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;if(owner==null||!CI.Equals(owner.Value,sid))return false;
   bool own=false;
   foreach(FileSystemAccessRule rule in security.GetAccessRules(true,true,typeof(SecurityIdentifier))){
    var who=rule.IdentityReference as SecurityIdentifier;if(who==null)return false;
    if(rule.AccessControlType!=AccessControlType.Allow)continue;
    if(CI.Equals(who.Value,sid)){own=true;continue;}
    if(CI.Equals(who.Value,"S-1-5-18")||(allowAdmins&&CI.Equals(who.Value,"S-1-5-32-544")))continue;
    return false; // reject all other grants, including inherited broad users or groups
   }
   return own;
  }
  static bool PrivateFile(SafeFileHandle h,string sid,bool allowAdmins){
   IntPtr owner,group,dacl,sacl,sd;sd=IntPtr.Zero;
   try{
    if(h==null||h.IsInvalid||GetSecurityInfo(h,1,5,out owner,out group,out dacl,out sacl,out sd)!=0||sd==IntPtr.Zero||dacl==IntPtr.Zero)return false;
    uint n=GetSecurityDescriptorLength(sd);if(n<20||n>65536)return false;
    var bytes=new byte[(int)n];Marshal.Copy(sd,bytes,0,bytes.Length);var sec=new FileSecurity();sec.SetSecurityDescriptorBinaryForm(bytes,AccessControlSections.Owner|AccessControlSections.Access);
    return CheckAcl(sec,sid,false,allowAdmins);
   }catch{return false;}finally{if(sd!=IntPtr.Zero)LocalFree(sd);}
  }
  static bool PrivateDirectory(string p,string sid){
   // caller holds the exact directory chain, including the final object
   try{return CheckAcl(Directory.GetAccessControl(p,AccessControlSections.Owner|AccessControlSections.Access),sid,true,false);}catch{return false;}
  }
  static Vault OpenVault(bool create,out string reason){
   reason="隔离目录未核验，未访问";
   if(!Scope())return null;string sid=Sid(),path=DirectoryPath();if(sid==null||!ExactC(path))return null;
   string parent=Path.GetDirectoryName(path);
   using(var parents=DiskCleaner.OpenChain(parent)){
    if(parents==null)return null;
    var chain=DiskCleaner.OpenChain(path);
    if(chain==null){
     if(!Missing(path))return null;
     if(!create){reason="";return null;}
     try{
      var user=new SecurityIdentifier(sid);var sec=new DirectorySecurity();sec.SetOwner(user);sec.SetAccessRuleProtection(true,false);
      var inherit=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
      sec.AddAccessRule(new FileSystemAccessRule(user,FileSystemRights.FullControl,inherit,PropagationFlags.None,AccessControlType.Allow));
      sec.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),FileSystemRights.FullControl,inherit,PropagationFlags.None,AccessControlType.Allow));
      if(!Scope())return null;
      // One direct child only, parent held. Reopen final directory without following reparse
      // and verify its private ACL before creating any files under it.
      Directory.CreateDirectory(path,sec);
     }catch{return null;}
     chain=DiskCleaner.OpenChain(path);
    }
    if(chain==null)return null;
    if(!Scope()||!PrivateDirectory(path,sid)){chain.Dispose();return null;}
    reason="";return new Vault{Path=path,Sid=sid,Chain=chain};
   }
  }
  static bool CurrentVault(Vault v){
   if(!Scope()||v==null||!CI.Equals(Sid(),v.Sid))return false;
   using(var check=DiskCleaner.OpenChain(v.Path,v.Chain.Stamps.ToArray()))return check!=null&&PrivateDirectory(v.Path,v.Sid);
  }
  static void StampOut(BinaryWriter w,DiskCleaner.Stamp s){
   w.Write(s.Attributes);w.Write(s.Volume);w.Write(s.Links);w.Write(s.Index);w.Write(s.Create);w.Write(s.Write);w.Write(s.Length);
  }
  static DiskCleaner.Stamp StampIn(BinaryReader r){
   return new DiskCleaner.Stamp{Attributes=r.ReadUInt32(),Volume=r.ReadUInt32(),Links=r.ReadUInt32(),Index=r.ReadUInt64(),Create=r.ReadInt64(),Write=r.ReadInt64(),Length=r.ReadInt64()};
  }
  static void StampsOut(BinaryWriter w,DiskCleaner.Stamp[] a){if(a==null||a.Length<1||a.Length>120)throw new InvalidDataException();w.Write(a.Length);foreach(var s in a)StampOut(w,s);}
  static DiskCleaner.Stamp[] StampsIn(BinaryReader r){int n=r.ReadInt32();if(n<1||n>120)throw new InvalidDataException();var a=new DiskCleaner.Stamp[n];for(int i=0;i<n;i++)a[i]=StampIn(r);return a;}
  static bool ChainMatch(DiskCleaner.Stamp[] a,DiskCleaner.Stamp[] b){return a!=null&&b!=null&&a.Length==b.Length&&a.Zip(b,(x,y)=>x.SameIdentity(y)).All(x=>x);}
  static bool ValidItem(ChatMediaItem x){
   if(x==null||!ExactC(x.Path)||x.Info.Index==0||x.Info.Links!=1||x.Info.Length<0||x.Info.Create<=0||x.Info.Write<=0||x.Parents==null||x.Parents.Length<2||
       (x.Info.Attributes&(1u|4u|16u|64u|1024u|4096u))!=0)return false;
   return (x.Product=="weixin"||x.Product=="wxwork")&&(x.Category=="image"||x.Category=="video")&&!String.IsNullOrWhiteSpace(x.Month)&&x.Month.Length<=32;
  }
  static ChatMediaItem Item(ChatQuarantineRecord r){return new ChatMediaItem{Path=r.OriginalPath,Product=r.Product,Category=r.Category,Month=r.Month,Info=r.Info,Parents=r.Parents};}
  static bool ValidRecord(Vault v,ChatQuarantineRecord r){
   return r!=null&&IdOk(r.Id)&&ValidItem(Item(r))&&CI.Equals(DataPath(v,r.Id),r.IsolatedPath)&&!Under(r.OriginalPath,v.Path)&&ChainMatch(r.VaultParents,v.Chain.Stamps.ToArray())&&r.Info.Volume==v.Chain.Stamps.Last().Volume&&r.Info.Volume==r.Parents.Last().Volume;
  }
  static bool SameRecord(ChatQuarantineRecord a,ChatQuarantineRecord b){
   return a!=null&&b!=null&&CI.Equals(a.Id,b.Id)&&CI.Equals(a.OriginalPath,b.OriginalPath)&&CI.Equals(a.IsolatedPath,b.IsolatedPath)&&CI.Equals(a.Product,b.Product)&&CI.Equals(a.Category,b.Category)&&CI.Equals(a.Month,b.Month)&&a.Info.SameFile(b.Info)&&ChainMatch(a.Parents,b.Parents)&&ChainMatch(a.VaultParents,b.VaultParents);
  }
  static byte[] Encode(Vault v,ChatQuarantineRecord r){
   using(var m=new MemoryStream())using(var w=new BinaryWriter(m,Encoding.UTF8)){
    w.Write("AppRescue.ChatQuarantine.v1");w.Write(v.Sid);w.Write(r.Id);w.Write(r.OriginalPath);w.Write(r.Product);w.Write(r.Category);w.Write(r.Month);StampOut(w,r.Info);StampsOut(w,r.Parents);StampsOut(w,r.VaultParents);w.Flush();
    var plain=m.ToArray();return System.Security.Cryptography.ProtectedData.Protect(plain,Entropy,DataProtectionScope.CurrentUser);
   }
  }
  static ChatQuarantineRecord Decode(Vault v,string id,byte[] raw){
   if(raw==null||raw.Length<16||raw.Length>MaxRecord)return null;
   try{
    var plain=System.Security.Cryptography.ProtectedData.Unprotect(raw,Entropy,DataProtectionScope.CurrentUser);if(plain.Length>MaxRecord)return null;
    using(var m=new MemoryStream(plain,false))using(var r=new BinaryReader(m,Encoding.UTF8)){
     if(r.ReadString()!="AppRescue.ChatQuarantine.v1"||!CI.Equals(r.ReadString(),v.Sid)||!CI.Equals(r.ReadString(),id))return null;
     var item=new ChatQuarantineRecord{Id=id,OriginalPath=r.ReadString(),Product=r.ReadString(),Category=r.ReadString(),Month=r.ReadString(),IsolatedPath=DataPath(v,id),Info=StampIn(r),Parents=StampsIn(r),VaultParents=StampsIn(r)};
     return m.Position==m.Length&&ValidRecord(v,item)?item:null;
    }
   }catch{return null;}
  }
  static Loaded Load(Vault v,string id,bool action=false){
   if(!CurrentVault(v)||!IdOk(id))return null;string path=RecordPath(v,id);
   var h=Open(path,Read|Attr|ReadControl|(action?Delete:0u),action?0u:ShareRead);
   try{
    DiskCleaner.Stamp stamp;if(!DiskCleaner.ReadObserveFile(h,path,out stamp)||stamp.Length<16||stamp.Length>MaxRecord||!PrivateFile(h,v.Sid,false))return null;
    byte[] raw=new byte[(int)stamp.Length];uint got;if(!ReadFile(h,raw,(uint)raw.Length,out got,IntPtr.Zero)||got!=raw.Length)return null;
    DiskCleaner.Stamp after;if(!DiskCleaner.ReadObserveFile(h,path,out after)||!stamp.SameFile(after))return null;
    var r=Decode(v,id,raw);if(r==null)return null;
    var loaded=new Loaded{Handle=h,Record=r,ManifestInfo=stamp};h=null;return loaded;
   }catch{return null;}finally{if(h!=null)h.Dispose();}
  }
  static bool Save(Vault v,ChatQuarantineRecord r){
   if(!CurrentVault(v)||!ValidRecord(v,r))return false;
   try{
    byte[] raw=Encode(v,r);if(raw==null||raw.Length<16||raw.Length>MaxRecord)return false;
    // CREATE_NEW only. A failed/partial manifest remains as forensic evidence, no overwrite.
    string path=RecordPath(v,r.Id);
    using(var h=Open(path,0x40000000u|Attr|ReadControl,0,CreateNew,NoFollow|0x80000000u)){
     DiskCleaner.Stamp st;uint put;
     if(!DiskCleaner.ReadObserveFile(h,path,out st)||!PrivateFile(h,v.Sid,false)||!Scope()||!WriteFile(h,raw,(uint)raw.Length,out put,IntPtr.Zero)||put!=raw.Length||!FlushFileBuffers(h))return false;
     DiskCleaner.Stamp end;return DiskCleaner.ReadObserveFile(h,path,out end)&&st.SameIdentity(end)&&end.Length==raw.Length;
    }
   }catch{return false;}
  }
  static bool Inspect(string path,DiskCleaner.Stamp expected,string sid){
   if(!Scope()||!ExactC(path)||!DiskScope.ParentHeld(path))return false;
   using(var f=Open(path,Attr|ReadControl,0)){
    DiskCleaner.Stamp actual;return DiskCleaner.ReadFile(f,path,out actual)&&expected.SameFile(actual)&&PrivateFile(f,sid,true);
   }
  }
  static SafeFileHandle ActionHandle(string path,DiskCleaner.Stamp expected,string sid){
   var h=Open(path,Attr|Delete|ReadControl,0);DiskCleaner.Stamp st;
   if(!DiskCleaner.ReadFile(h,path,out st)||!expected.SameFile(st)||!PrivateFile(h,sid,true)){h.Dispose();return null;}return h;
  }
  static bool Rename(SafeFileHandle h,string target){
   if(h==null||h.IsInvalid||!Scope()||!ExactC(target)||!DiskScope.ParentHeld(target))return false;
   // FILE_RENAME_INFO, ReplaceIfExists=false; RootDirectory=NULL; absolute target on same C volume.
   byte[] name=Encoding.Unicode.GetBytes(target);int root=IntPtr.Size==8?8:4,len=root+IntPtr.Size,filename=len+4;
   int size=filename+name.Length+2;IntPtr b=Marshal.AllocHGlobal(size);
   try{byte[] zeros=new byte[size];Marshal.Copy(zeros,0,b,size);Marshal.WriteInt32(b,len,name.Length);Marshal.Copy(name,0,IntPtr.Add(b,filename),name.Length);
    return SetFileInformationByHandle(h,3,b,(uint)size);
   }finally{Marshal.FreeHGlobal(b);}
  }
  static bool DisposeSelected(SafeFileHandle h){
   if(!Scope()||h==null||h.IsInvalid)return false;IntPtr p=Marshal.AllocHGlobal(1);
   try{Marshal.WriteByte(p,1);return SetFileInformationByHandle(h,4,p,1);}finally{Marshal.FreeHGlobal(p);}
  }
  static bool PostIdentity(SafeFileHandle h,string path,DiskCleaner.Stamp expected){
   DiskCleaner.Stamp st;return Scope()&&DiskCleaner.ReadFile(h,path,out st)&&expected.SameFile(st);
  }
  static ChatQuarantineResult Denied(int requested=0){return Error("普通磁盘权限或C盘身份无法核验；未执行。",requested);}
  static ChatQuarantineResult Error(string reason,int requested=0){var r=new ChatQuarantineResult{Requested=requested};r.Note(reason);return Finish(r);}
  static ChatQuarantineResult Finish(ChatQuarantineResult r){
   if(r.Cancelled)r.Note("操作已取消。");
   if(r.Limited)r.Note("达到安全时限或容量限制。");
   if(r.Untouched>0)r.Note("未处理 "+r.Untouched+" 项；本次未对这些项目执行文件操作。");
   return r;
  }
  static bool Stop(ChatQuarantineResult r,CancellationToken t,Stopwatch w){
   if(t.IsCancellationRequested){r.Cancelled=true;return true;}
   if(w.ElapsedMilliseconds>=LimitMs()){r.Limited=true;return true;}
   if(!Scope()){r.Note("普通磁盘权限已失效，停止剩余操作。");return true;}
   return false;
  }
  static bool Reserve(Vault v,int selected,CancellationToken t,Stopwatch w,ChatQuarantineResult r){
   if(!CurrentVault(v)||Stop(r,t,w))return false;
   // Every selected item can add one immutable manifest and one isolated payload. Count
   // every existing root entry (including unknown or orphan entries) before admitting a batch.
   int cap=CapacityLimit(),count=0;
   try{
    foreach(var p in Directory.EnumerateFileSystemEntries(v.Path)){
     if(t.IsCancellationRequested||w.ElapsedMilliseconds>=LimitMs()||((count&127)==0&&!Scope())){
      Stop(r,t,w);r.Note("隔离目录容量统计未完成；本批次未移动任何文件。");return false;
     }
     if(!ExactC(p)||!CI.Equals(Path.GetDirectoryName(p),v.Path)){r.Note("隔离目录容量无法核验；本批次未移动任何文件。");return false;}
     if(++count>cap-2*selected){r.Limited=true;r.Note("隔离目录容量不足，本批次未移动任何文件。请先恢复或明确清除已核验隔离记录；未知文件和清单保留。");return false;}
    }
   }catch{r.Note("隔离目录容量无法核验；本批次未移动任何文件。");return false;}
   if(!CurrentVault(v)||Stop(r,t,w))return false;
   if(count+2*selected>cap){r.Limited=true;r.Note("隔离目录已满；本批次未移动任何文件。");return false;}
   return true;
  }
  static bool RemoveCompletedManifest(Vault v,Loaded loaded){
   // Administrative housekeeping for a confirmed successful restore/purge ONLY:
   // the exact authenticated manifest has been kept locked since validation and
   // opened for DELETE, so it can be retired without any path-based delete.
   if(loaded==null||loaded.Handle==null||!CurrentVault(v)||!PostIdentity(loaded.Handle,RecordPath(v,loaded.Record.Id),loaded.ManifestInfo)||!PrivateFile(loaded.Handle,v.Sid,false))return false;
   string path=RecordPath(v,loaded.Record.Id);
   if(!DisposeSelected(loaded.Handle))return false;
   loaded.Handle.Dispose();loaded.Handle=null;
   return Missing(path);
  }
  static ChatQuarantineRecord Notice(string path,string status){return new ChatQuarantineRecord{Id="",IsolatedPath=path,Status=status,Ready=false};}
  static bool Allowed(ChatMediaItem item){try{return Scope()&&ValidItem(item)&&ChatMedia.Allowed(item);}catch{return false;}}
  static void RefreshRecord(Vault v,ChatQuarantineRecord r){
   r.Ready=r.CanRestore=r.CanPurge=false;
   if(!Inspect(r.IsolatedPath,r.Info,v.Sid)){
    if(Missing(r.IsolatedPath)){
     using(var p=DiskCleaner.OpenChain(Path.GetDirectoryName(r.OriginalPath),r.Parents)){
      r.Status=p!=null&&Inspect(r.OriginalPath,r.Info,v.Sid)?"已恢复或尚未移动（原文件身份吻合）":"隔离文件不存在，历史状态未确认";
     }
    }else r.Status="隔离文件在用或身份/权限已变化，保留";
    return;
   }
   // Isolated bytes are verified, but no destructive action until fresh whitelist and
   // application-closed checks on selected items. Restore never recreates missing folders.
   r.Ready=true;r.Status="已隔离；未释放C盘空间";
   using(var p=DiskCleaner.OpenChain(Path.GetDirectoryName(r.OriginalPath),r.Parents)){
    if(p==null){r.Status="已隔离；原目录身份变化，保留";return;}
    if(!Allowed(Item(r))){r.Status="已隔离；软件运行或原路径未核实";return;}
    r.CanPurge=true;r.CanRestore=Missing(r.OriginalPath);
    if(!r.CanRestore)r.Status="已隔离；原位置存在文件，禁止覆盖恢复";
   }
  }
  internal static List<ChatQuarantineRecord> ScanRecords(CancellationToken token){
   return DiskAccess.Execute(()=>Locked(()=>ScanWithin(token),()=>new List<ChatQuarantineRecord>{Notice(null,"隔离目录正在处理，请稍后扫描")}),()=>new List<ChatQuarantineRecord>{Notice(null,"普通磁盘权限未核验，未扫描隔离目录")});
  }
  static List<ChatQuarantineRecord> ScanWithin(CancellationToken token){
   var list=new List<ChatQuarantineRecord>();string error;var watch=Stopwatch.StartNew();bool partial=false;
   using(var v=OpenVault(false,out error)){
    if(v==null){if(!String.IsNullOrEmpty(error))list.Add(Notice(null,error));return list;}
    var media=new HashSet<string>(CI);var manifests=new HashSet<string>(CI);int visited=0;
    try{
     // Enumerate names in the verified, private, single-level directory only. Never
     // recursively visit arbitrary orphan subdirectories or read media contents.
     foreach(var path in Directory.EnumerateFileSystemEntries(v.Path)){
      if(token.IsCancellationRequested||!Scope()||visited++>=CapacityLimit()||watch.ElapsedMilliseconds>=LimitMs()){partial=true;break;}
      if(!ExactC(path)||!CI.Equals(Path.GetDirectoryName(path),v.Path))continue;
      string id=Path.GetFileNameWithoutExtension(path),ext=Path.GetExtension(path);
      if(IdOk(id)&&CI.Equals(ext,".media"))media.Add(id);
      else if(IdOk(id)&&CI.Equals(ext,".record"))manifests.Add(id);
      else list.Add(Notice(path,"未知隔离目录项，保留不处理"));
     }
     foreach(var id in manifests.OrderByDescending(x=>media.Contains(x)).ToArray()){
      if(token.IsCancellationRequested||!Scope()||watch.ElapsedMilliseconds>=LimitMs()){partial=true;break;}
      using(var loaded=Load(v,id)){
       if(loaded==null){list.Add(Notice(DataPath(v,id),"隔离记录无法验证，关联文件保留不处理"));media.Remove(id);continue;}
       var r=loaded.Record;RefreshRecord(v,r);list.Add(r);media.Remove(id);
      }
     }
     foreach(var id in media.Where(x=>!manifests.Contains(x)))list.Add(Notice(DataPath(v,id),partial?"隔离文件记录未完整扫描，保留不处理":"无有效清单的隔离文件，保留不处理"));
     if(partial)list.Add(Notice(null,"隔离记录部分扫描（取消或安全上限）；完成已核验记录后可重新扫描。"));
    }catch{list.Add(Notice(null,"隔离目录读取中断；未知文件保留"));}
   }
   return list;
  }
  internal static ChatQuarantineResult Move(IEnumerable<ChatMediaItem> selected,CancellationToken token){
   var items=(selected??Enumerable.Empty<ChatMediaItem>()).Take(100001).ToList();
   if(items.Count==0)return Error("没有选择聊天媒体。");if(items.Count>MaxBatch)return Error("每次最多处理1000个文件；本次未启动任何移动，请缩小选择范围。",items.Count);
   return DiskAccess.Execute(()=>Locked(()=>MoveWithin(items,token),()=>Error("隔离目录正在处理，本次未启动。",items.Count)),()=>Denied(items.Count));
  }
  static ChatQuarantineResult MoveWithin(List<ChatMediaItem> items,CancellationToken token){
   var result=new ChatQuarantineResult{Requested=items.Count};var watch=Stopwatch.StartNew();if(Stop(result,token,watch))return Finish(result);
   string error;using(var v=OpenVault(true,out error)){
    if(v==null)return Error(error,items.Count);
    if(!Reserve(v,items.Count,token,watch,result))return Finish(result);
    var chosen=new HashSet<string>(CI);
    foreach(var item in items){
     if(Stop(result,token,watch))break;
     if(!ValidItem(item)||!chosen.Add(item.Path)||Under(item.Path,v.Path)||!Allowed(item)){result.Skipped++;result.Note("路径/分类、选择或应用关闭状态未核实，跳过。");continue;}
     try{
      using(var p=DiskCleaner.OpenChain(Path.GetDirectoryName(item.Path),item.Parents)){
       if(p==null||!CurrentVault(v)||item.Info.Volume!=v.Chain.Stamps.Last().Volume||!Allowed(item)){result.Skipped++;result.Note("物理目录、身份或应用状态变化，跳过。");continue;}
       using(var h=ActionHandle(item.Path,item.Info,v.Sid)){
        if(h==null){result.Skipped++;result.Note("文件不可独占、权限或身份变化，跳过。");continue;}
        string id=Guid.NewGuid().ToString("N");
        var r=new ChatQuarantineRecord{Id=id,OriginalPath=item.Path,Product=item.Product,Category=item.Category,Month=item.Month,Info=item.Info,Parents=item.Parents,VaultParents=v.Chain.Stamps.ToArray(),IsolatedPath=DataPath(v,id)};
        if(Stop(result,token,watch))break;
        if(!Missing(r.IsolatedPath)||!Save(v,r)){result.Skipped++;result.Note("持久化隔离清单失败，原文件未移动。");continue;}
        using(var manifest=Load(v,id)){
         // Durable manifest is re-read/validated and held against modification until operation completes.
         if(manifest==null||!SameRecord(r,manifest.Record)||Stop(result,token,watch)||!CurrentVault(v)||!Allowed(item)||!PostIdentity(h,item.Path,item.Info)||!Missing(r.IsolatedPath)){
          result.Skipped++;result.Note("清单、状态或目标变化；原文件未移动。");continue;
         }
         if(!Rename(h,r.IsolatedPath)){result.Skipped++;result.Note("系统拒绝隔离，原文件未移动。");continue;}
         // The only possible mutation is a handle-bound same-volume rename. Never
         // attempt cleanup/rollback if the outcome cannot be proven.
         if(!PostIdentity(h,r.IsolatedPath,item.Info)){result.Skipped++;result.Note("隔离结果待核查：保留清单与文件，禁止自动清理。");continue;}
         result.Moved++;result.Bytes+=item.Info.Length;
         if(!Allowed(item))result.Note("隔离后应用状态已变；停止后续操作，请检查隔离记录。");
        }
       }
       if(!Allowed(item)){result.Note("应用或路径状态已变化，停止剩余操作。");break;}
      }
     }catch{result.Skipped++;result.Note("隔离操作异常；保留现有清单与文件。");}
    }
   }
   return Finish(result);
  }
  internal static ChatQuarantineResult Restore(IEnumerable<ChatQuarantineRecord> selected,CancellationToken token){
   return ActRecords(selected,token,false);
  }
  internal static ChatQuarantineResult Purge(IEnumerable<ChatQuarantineRecord> selected,CancellationToken token){
   return ActRecords(selected,token,true);
  }
  static ChatQuarantineResult ActRecords(IEnumerable<ChatQuarantineRecord> selected,CancellationToken token,bool purge){
   var items=(selected??Enumerable.Empty<ChatQuarantineRecord>()).Take(100001).ToList();
   if(items.Count==0)return Error("没有选择隔离记录。");if(items.Count>MaxBatch)return Error("每次最多处理1000个隔离记录；本次未启动操作，请缩小选择范围。",items.Count);
   return DiskAccess.Execute(()=>Locked(()=>ActWithin(items,token,purge),()=>Error("隔离目录正在处理，本次未启动。",items.Count)),()=>Denied(items.Count));
  }
  static ChatQuarantineResult ActWithin(List<ChatQuarantineRecord> items,CancellationToken token,bool purge){
   var result=new ChatQuarantineResult{Requested=items.Count};var watch=Stopwatch.StartNew();string error;if(Stop(result,token,watch))return Finish(result);
   using(var v=OpenVault(false,out error)){
    if(v==null)return Error(String.IsNullOrEmpty(error)?"隔离目录不存在。":error,items.Count);
    var chosen=new HashSet<string>(CI);
    foreach(var snapshot in items){
     if(Stop(result,token,watch))break;
     if(snapshot==null||!IdOk(snapshot.Id)||!chosen.Add(snapshot.Id)||!ValidRecord(v,snapshot)){
      result.Skipped++;result.Note("不明或重复隔离记录，保留。");continue;}
     try{using(var loaded=Load(v,snapshot.Id,true)){
      if(loaded==null||!SameRecord(snapshot,loaded.Record)){result.Skipped++;result.Note("隔离清单身份已变化，保留。");continue;}
      var r=loaded.Record;var item=Item(r);
      using(var orig=DiskCleaner.OpenChain(Path.GetDirectoryName(r.OriginalPath),r.Parents)){
       if(orig==null||!CurrentVault(v)||!Allowed(item)||(!purge&&!Missing(r.OriginalPath))){
        result.Skipped++;result.Note("原目录/应用/冲突未核实，保留隔离文件。");continue;}
       bool performed=false,verified=false;
       using(var h=ActionHandle(r.IsolatedPath,r.Info,v.Sid)){
        if(h==null||Stop(result,token,watch)||!CurrentVault(v)||!Allowed(item)||!PostIdentity(h,r.IsolatedPath,r.Info)||(!purge&&!Missing(r.OriginalPath))){
         result.Skipped++;result.Note("隔离文件锁定、身份或操作状态变化，保留。");continue;}
        if(purge){
         // Sole permanently destructive instruction, reachable only through explicit
         // Purge(selected records). No path-based deletion or automatic fallback.
         performed=DisposeSelected(h);
        }else{
         performed=Rename(h,r.OriginalPath);
         verified=performed&&PostIdentity(h,r.OriginalPath,r.Info);
        }
       }
       if(!performed){result.Skipped++;result.Note("系统拒绝操作；隔离文件保留。");continue;}
       if(purge)verified=Missing(r.IsolatedPath);
       else verified=verified&&Missing(r.IsolatedPath);
       if(!verified){result.Skipped++;result.Note("操作结果未完整核实；保留清单，需检查记录。");continue;}
       if(purge)result.Purged++;else result.Restored++;
       result.Bytes+=r.Info.Length;
       // Data operation was verified before retiring the authenticated tool manifest.
       if(!RemoveCompletedManifest(v,loaded))result.Note("文件操作已确认，但清单回收未确认；清单保留供核查。");
       if(!Allowed(item)){result.Note("应用状态变化；已完成的操作保留，停止后续。");break;}
      }
     }}catch{result.Skipped++;result.Note("隔离操作异常；不尝试替代操作，保留记录。");}
    }
   }
   return Finish(result);
  }
 }
}