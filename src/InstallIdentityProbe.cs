using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace AppRescueLab {
 // Exception to the C-only DISK DATA scope for narrowly supplied application identity
 // evidence only. Callers must first 1) obtain exact executable path from recognized
 // registration or verified live process, 2) verify the expected exact executable name,
 // 3) verify its product/publisher. Never call this for caches, user data, arbitrary
 // discovery, wildcard enumeration, modification or execution.
 internal static class InstallIdentityProbe {
  static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
  const uint ReadAttr=0x80,ReadData=1,ShareRead=1,OpenExisting=3,OpenReparse=0x00200000,Backup=0x02000000;
  const uint DirectoryAttr=0x10,Forbidden=0x400|0x1000|0x40;
  static readonly HashSet<string> Reserved=new HashSet<string>(new[]{
   "CON","PRN","AUX","NUL","CONIN$","CONOUT$",
   "COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9",
   "LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9",
   "COM\u00b9","COM\u00b2","COM\u00b3","LPT\u00b9","LPT\u00b2","LPT\u00b3"
  },CI);
  [StructLayout(LayoutKind.Sequential)]struct NativeStamp{
   internal uint Attributes,CLow,CHigh,ALow,AHigh,WLow,WHigh,Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle CreateFileW(string path,uint access,uint sharing,IntPtr security,uint disposition,uint flags,IntPtr template);
  [DllImport("kernel32.dll",SetLastError=true)]static extern bool GetFileInformationByHandle(SafeFileHandle h,out NativeStamp info);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern uint GetFinalPathNameByHandleW(SafeFileHandle h,StringBuilder path,uint capacity,uint flags);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern uint GetDriveTypeW(string root);
  static bool Scope(){return DiskAccess.InScope&&DiskAccess.Verified;}
  // Strict syntax only: this method never checks existence, attributes, drive type,
  // links or ownership. Physical verification occurs only inside TryVersion.
  static string Lexical(string input){
   try{
    if(String.IsNullOrWhiteSpace(input)||input.Length>240||input.Length<3||
       !((input[0]>='A'&&input[0]<='Z')||(input[0]>='a'&&input[0]<='z'))||
       input[1]!=':'||input[2]!='\\'||input.IndexOf(':',2)>=0||input.IndexOf('/')>=0)return null;
    string full=Path.GetFullPath(input),drive=Path.GetPathRoot(full);
    if(drive==null||drive.Length!=3||!CI.Equals(full.TrimEnd('\\'),input.TrimEnd('\\')))return null;
    var rel=full.Substring(3);
    if(rel.Length!=0){
     foreach(string part in rel.TrimEnd('\\').Split('\\')){
      if(part.Length==0||part=="."||part==".."||part.EndsWith(".")||part.EndsWith(" ")||part.Any(Char.IsControl)||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
      string stem=part.Split('.')[0].TrimEnd(' ');if(Reserved.Contains(stem))return null;
     }
    }
    return full.Length==3?full:full.TrimEnd('\\');
   }catch{return null;}
  }
  internal static string CanonicalDirectory(string path){return Lexical(path);}
  internal static string CanonicalExe(string path){
   if(path==null||path.EndsWith("\\",StringComparison.Ordinal))return null;
   string p=Lexical(path);return p!=null&&p.Length>3&&CI.Equals(Path.GetExtension(p),".exe")&&!CI.Equals(Path.GetFileName(p),".exe")?p:null;
  }
  static long Long(uint h,uint l){return unchecked((long)(((ulong)h<<32)|l));}
  static bool ReadStamp(SafeFileHandle h,out DiskCleaner.Stamp st){
   st=new DiskCleaner.Stamp();NativeStamp n;
   if(h==null||h.IsInvalid||!GetFileInformationByHandle(h,out n))return false;
   st=new DiskCleaner.Stamp{Attributes=n.Attributes,Volume=n.Volume,Links=n.Links,Index=((ulong)n.IndexHigh<<32)|n.IndexLow,Create=Long(n.CHigh,n.CLow),Write=Long(n.WHigh,n.WLow),Length=Long(n.SizeHigh,n.SizeLow)};
   return st.Index!=0&&st.Create>=0&&st.Write>=0&&st.Length>=0;
  }
  static bool SamePhysicalPath(SafeFileHandle h,string expected){
   var b=new StringBuilder(1024);uint size=GetFinalPathNameByHandleW(h,b,(uint)b.Capacity,0);
   if(size==0||size>=b.Capacity)return false;
   string final=b.ToString();if(!final.StartsWith(@"\\?\",StringComparison.Ordinal)||final.StartsWith(@"\\?\UNC\",StringComparison.OrdinalIgnoreCase))return false;
   return CI.Equals(expected,Lexical(final.Substring(4)));
  }
  static bool VerifyDirectory(SafeFileHandle h,string expected,DiskCleaner.Stamp? original,out DiskCleaner.Stamp st){
   if(!ReadStamp(h,out st)||(st.Attributes&DirectoryAttr)==0||(st.Attributes&Forbidden)!=0||!SamePhysicalPath(h,expected))return false;
   return !original.HasValue||original.Value.SameIdentity(st);
  }
  static bool VerifyExe(SafeFileHandle h,string expected,uint volume,DiskCleaner.Stamp? original,out DiskCleaner.Stamp st){
   if(!ReadStamp(h,out st)||st.Volume!=volume||st.Links!=1||(st.Attributes&(DirectoryAttr|Forbidden|4u))!=0||
      !SamePhysicalPath(h,expected))return false;
   return !original.HasValue||original.Value.SameFile(st);
  }
  static bool WithVerifiedExe(string path,Func<string,SafeFileHandle,bool> examine,out DiskCleaner.Stamp stamp){
   stamp=new DiskCleaner.Stamp();
   // An independently verified medium identity token is mandatory, even for C:\ metadata.
   if(!Scope())return false;
   string exact=CanonicalExe(path);if(exact==null)return false;
   var handles=new List<SafeFileHandle>();var paths=new List<string>();var ids=new List<DiskCleaner.Stamp>();
   try{
    string root=Path.GetPathRoot(exact);if(root==null||!Scope()||GetDriveTypeW(root)!=3)return false;
    // Only the precise ancestor chain of this approved EXE, no enumerations.
    string dir=Path.GetDirectoryName(exact),walk=root;paths.Add(root);
    foreach(string part in dir.Substring(3).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){walk=Path.Combine(walk,part);paths.Add(walk);}
    uint volume=0;
    for(int i=0;i<paths.Count;i++){
     if(!Scope())return false;
     // Deny write/delete sharing while validating each directory, so concurrent
     // directory renames, replacements and mutable reparse-point conversions fail closed.
     var h=CreateFileW(paths[i],ReadAttr|ReadData,ShareRead,IntPtr.Zero,OpenExisting,OpenReparse|Backup,IntPtr.Zero);
     if(h==null||h.IsInvalid){if(h!=null)h.Dispose();return false;}
     handles.Add(h);DiskCleaner.Stamp st;
     if(!VerifyDirectory(h,paths[i],null,out st))return false;
     if(i==0)volume=st.Volume;else if(st.Volume!=volume)return false;
     ids.Add(st);
    }
    if(!Scope())return false;
    // ReadData is required to engage real Windows share-mode arbitration (ReadAttr
    // alone can bypass an existing exclusive writer). This read-only handle grants
    // no execute/write/delete, and is held during authorized version/signature checks.
    using(var exe=CreateFileW(exact,ReadAttr|ReadData,ShareRead,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero)){
     DiskCleaner.Stamp first;
     if(exe==null||exe.IsInvalid||!VerifyExe(exe,exact,volume,null,out first)||!Scope())return false;
     for(int i=0;i<handles.Count;i++){DiskCleaner.Stamp again;if(!VerifyDirectory(handles[i],paths[i],ids[i],out again)||again.Volume!=volume)return false;}
     // The exact no-follow executable and all physical ancestors are still held
     // against write/delete/rename. FileVersionInfo is a metadata API, not launch.
     if(!examine(exact,exe))return false;
     DiskCleaner.Stamp last;if(!Scope()||!VerifyExe(exe,exact,volume,first,out last))return false;
     for(int i=0;i<handles.Count;i++){DiskCleaner.Stamp again;if(!VerifyDirectory(handles[i],paths[i],ids[i],out again)||again.Volume!=volume)return false;}
     if(!Scope())return false;stamp=last;return true;
    }
   }catch{return false;}finally{
    for(int i=handles.Count-1;i>=0;i--)handles[i].Dispose();
   }
  }

  internal static bool TryVersion(string path,out FileVersionInfo version,out DiskCleaner.Stamp stamp){
   FileVersionInfo value=null;
   bool ok=WithVerifiedExe(path,(exact,h)=>{value=FileVersionInfo.GetVersionInfo(exact);return value!=null;},out stamp);
   version=ok?value:null;return ok;
  }
  // Optional, specifically authorized launcher identity proof. Windows must hash the
  // exact EXE locally to authenticate its embedded signature. No content is exported,
  // no execution, no network retrieval, and no current-revocation claim.
  [StructLayout(LayoutKind.Sequential)]struct TrustFile{
   internal uint Size;internal IntPtr Path,Handle,KnownSubject;
  }
  [StructLayout(LayoutKind.Sequential)]struct TrustData{
   internal uint Size;internal IntPtr Callback,Sip;
   internal uint Ui,Revocation,Choice;internal IntPtr File;
   internal uint Action;internal IntPtr State,Url;
   internal uint Flags,Context;internal IntPtr SignatureSettings;
  }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryExW(string path,IntPtr file,uint flags);
  [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]static extern IntPtr GetProcAddress(IntPtr module,string name);
  [DllImport("kernel32.dll")]static extern bool FreeLibrary(IntPtr module);
  [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate int VerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
  [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate IntPtr ProviderData(IntPtr state);
  [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate IntPtr ProviderSigner(IntPtr data,uint signer,[MarshalAs(UnmanagedType.Bool)]bool countersigner,uint counter);
  [UnmanagedFunctionPointer(CallingConvention.Winapi)]delegate IntPtr ProviderCert(IntPtr signer,uint index);
  [UnmanagedFunctionPointer(CallingConvention.Winapi,CharSet=CharSet.Unicode)]delegate uint CertificateName(IntPtr certificate,uint nameType,uint flags,IntPtr parameter,StringBuilder name,uint length);
  static T Export<T>(IntPtr module,string name) where T:class{
   IntPtr f=module==IntPtr.Zero?IntPtr.Zero:GetProcAddress(module,name);
   return f==IntPtr.Zero?null:Marshal.GetDelegateForFunctionPointer(f,typeof(T)) as T;
  }
  static string Attribute(CertificateName get,IntPtr cert,string oid){
   IntPtr arg=Marshal.StringToHGlobalAnsi(oid);try{
    uint n=get(cert,3,0,arg,null,0);if(n<=1||n>2048)return null;
    var text=new StringBuilder((int)n);uint got=get(cert,3,0,arg,text,n);
    return got==n?text.ToString():null;
   }finally{Marshal.FreeHGlobal(arg);}
  }
  static string OfflineSigner(string exact,SafeFileHandle file){
   if(!Scope()||!CI.Equals(Path.GetFileName(exact),"AliWorkbench.exe"))return null;
   // Resolve provider functions from System32 only (no application-directory DLL search).
   IntPtr trust=IntPtr.Zero,crypto=IntPtr.Zero,name=IntPtr.Zero,info=IntPtr.Zero;
   VerifyTrust verify=null;var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");var data=new TrustData();
   try{
    trust=LoadLibraryExW("wintrust.dll",IntPtr.Zero,0x800);
    crypto=LoadLibraryExW("crypt32.dll",IntPtr.Zero,0x800);
    verify=Export<VerifyTrust>(trust,"WinVerifyTrust");var getData=Export<ProviderData>(trust,"WTHelperProvDataFromStateData");
    var getSigner=Export<ProviderSigner>(trust,"WTHelperGetProvSignerFromChain");var getCert=Export<ProviderCert>(trust,"WTHelperGetProvCertFromChain");
    var getName=Export<CertificateName>(crypto,"CertGetNameStringW");
    if(verify==null||getData==null||getSigner==null||getCert==null||getName==null)return null;
    name=Marshal.StringToHGlobalUni(exact);
    var f=new TrustFile{Size=(uint)Marshal.SizeOf(typeof(TrustFile)),Path=name,Handle=file.DangerousGetHandle()};
    info=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustFile)));Marshal.StructureToPtr(f,info,false);
    data=new TrustData{Size=(uint)Marshal.SizeOf(typeof(TrustData)),Ui=2,Revocation=0,Choice=1,File=info,Action=1,
     Flags=0x1000|0x10}; // WTD_CACHE_ONLY_URL_RETRIEVAL | WTD_REVOCATION_CHECK_NONE
    if(!Scope()||verify(new IntPtr(-1),ref action,ref data)!=0||data.State==IntPtr.Zero||!Scope())return null;
    IntPtr provider=getData(data.State);if(provider==IntPtr.Zero)return null;
    IntPtr signer=getSigner(provider,0,false,0);if(signer==IntPtr.Zero)return null;
    IntPtr cert=getCert(signer,0);if(cert==IntPtr.Zero)return null;
    // First members of CRYPT_PROVIDER_CERT: DWORD cbStruct, PCCERT_CONTEXT pCert.
    int off=IntPtr.Size==8?8:4;int cb=Marshal.ReadInt32(cert);
    if(cb<off+IntPtr.Size||cb>16384)return null;
    IntPtr context=Marshal.ReadIntPtr(cert,off);if(context==IntPtr.Zero)return null;
    string cn=Attribute(getName,context,"2.5.4.3"),organization=Attribute(getName,context,"2.5.4.10");
    // For this narrowly authorized Ali launcher only, require both validated CN and O
    // equal to the expected legal vendor. Never accept a generic/self-reported name.
    const string expected="TAOBAO (CHINA) SOFTWARE CO.,LTD.";
    return CI.Equals(cn,expected)&&CI.Equals(organization,expected)?cn:null;
   }catch{return null;}finally{
    if(verify!=null&&data.State!=IntPtr.Zero){try{data.Action=2;verify(new IntPtr(-1),ref action,ref data);}catch{}}
    if(info!=IntPtr.Zero)Marshal.FreeHGlobal(info);
    if(name!=IntPtr.Zero)Marshal.FreeHGlobal(name);
    if(crypto!=IntPtr.Zero)FreeLibrary(crypto);
    if(trust!=IntPtr.Zero)FreeLibrary(trust);
   }
  }
  internal static bool TryAuthenticodePublisher(string path,out string publisher,out DiskCleaner.Stamp stamp){
   publisher=null;stamp=new DiskCleaner.Stamp();string canonical=CanonicalExe(path);
   if(canonical==null||!CI.Equals(Path.GetFileName(canonical),"AliWorkbench.exe"))return false;
   string signer=null;bool ok=WithVerifiedExe(canonical,(exact,h)=>{signer=OfflineSigner(exact,h);return signer!=null;},out stamp);
   if(ok)publisher=signer;return ok;
  }
 }
}
