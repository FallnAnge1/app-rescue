using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
namespace AppRescueLab {
internal sealed class PresentationEntry {
 internal string RegisteredName="",Description="",Product="";
 internal bool Ambiguous;
 internal Bitmap IconImage;
 internal DateTime FileWrite,Checked;
 internal long FileLength;
}
internal static class PresentationStore {
 static readonly object gate=new object();
 static readonly Dictionary<string,PresentationEntry> entries=new Dictionary<string,PresentationEntry>(StringComparer.OrdinalIgnoreCase);
 static readonly HashSet<string> queued=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static readonly Queue<string> queue=new Queue<string>();
 static Dictionary<string,HashSet<string>> startNames;
 static bool working,stopped;static int extractAttempts,startBuildCount;
 internal static event Action<string[]> Updated;
 internal static int PendingCount{get{lock(gate)return queued.Count;}}
 internal static int ExtractAttempts{get{lock(gate)return extractAttempts;}}
 internal static int StartBuildCount{get{lock(gate)return startBuildCount;}}
 internal static int IconCount{get{lock(gate)return entries.Values.Count(x=>x.IconImage!=null);}}
 internal static int EntryCount{get{lock(gate)return entries.Count;}}
 static PresentationStore(){AppDomain.CurrentDomain.ProcessExit+=(o,e)=>Shutdown();}
 [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern uint GetDriveType(string root);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attrs,ref ShellInfo info,uint cb,uint flags);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct ShellInfo{public IntPtr hIcon;public int iIcon;public uint attrs;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;}
 [DllImport("version.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern uint GetFileVersionInfoSizeEx(uint flags,string file,out uint handle);
 [DllImport("version.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool GetFileVersionInfoEx(uint flags,string file,uint handle,uint len,[Out]byte[] buffer);
 [DllImport("version.dll",CharSet=CharSet.Unicode)]static extern bool VerQueryValue(IntPtr buffer,string path,out IntPtr value,out uint len);
 [DllImport("kernel32.dll")]static extern ushort GetUserDefaultUILanguage();
 [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellLinkRead { [PreserveSig]int GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int max,IntPtr findData,uint flags); }
 static string Key(string raw){try{if(String.IsNullOrWhiteSpace(raw))return null;string s=raw.Trim().Trim('"');if(!Path.IsPathRooted(s)||s.StartsWith(@"\\")||!String.Equals(Path.GetExtension(s),".exe",StringComparison.OrdinalIgnoreCase))return null;return Path.GetFullPath(s);}catch{return null;}}
 static bool LocalExe(string path){try{return path!=null&&GetDriveType(Path.GetPathRoot(path))==3;}catch{return false;}}
 static string SafeText(string s){if(String.IsNullOrWhiteSpace(s))return "";return new string(s.Trim().Where(c=>!Char.IsControl(c)).ToArray()).Trim();}
 static void Release(object o){if(o!=null&&Marshal.IsComObject(o))try{Marshal.FinalReleaseComObject(o);}catch{}}
 static void AddName(Dictionary<string,HashSet<string>> map,string target,string name){string key=Key(Environment.ExpandEnvironmentVariables(target??""));name=SafeText(name);if(key==null||String.IsNullOrEmpty(name))return;HashSet<string> names;if(!map.TryGetValue(key,out names)){names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);map.Add(key,names);}names.Add(name);}
 static string ReadShortcut(string link){object obj=null;try{obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));((IPersistFile)obj).Load(link,0);var sb=new StringBuilder(2048);if(((IShellLinkRead)obj).GetPath(sb,sb.Capacity,IntPtr.Zero,4)==0)return sb.ToString();}catch{}finally{Release(obj);}return null;}
 static void ReadStartLinks(Dictionary<string,HashSet<string>> map){
 foreach(var dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)}.Distinct(StringComparer.OrdinalIgnoreCase)){if(String.IsNullOrEmpty(dir))continue;var todo=new Stack<string>();todo.Push(dir);while(todo.Count>0){string here=todo.Pop();try{foreach(var file in Directory.GetFiles(here,"*.lnk",SearchOption.TopDirectoryOnly)){try{AddName(map,ReadShortcut(file),Path.GetFileNameWithoutExtension(file));}catch{}}foreach(var sub in Directory.GetDirectories(here, "*",SearchOption.TopDirectoryOnly)){try{if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)todo.Push(sub);}catch{}}}catch{}}}}
 static void ReadAppsFolder(Dictionary<string,HashSet<string>> map){
 object shell=null,folder=null,items=null;try{var type=Type.GetTypeFromProgID("Shell.Application");if(type==null)return;shell=Activator.CreateInstance(type);folder=((dynamic)shell).NameSpace("shell:AppsFolder");if(folder==null)return;items=((dynamic)folder).Items();int count=(int)((dynamic)items).Count;for(int i=0;i<count;i++){object item=null;try{item=((dynamic)items).Item(i);if(item==null)continue;string path=Convert.ToString(((dynamic)item).Path),name=Convert.ToString(((dynamic)item).Name);AddName(map,path,name);}catch{}finally{Release(item);}}}catch{}finally{Release(items);Release(folder);Release(shell);}}
 static Dictionary<string,HashSet<string>> BuildNames(){var map=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);ReadStartLinks(map);ReadAppsFolder(map);return map;}
 static string Resource(IntPtr data,string sub){IntPtr value;uint len;if(!VerQueryValue(data,sub,out value,out len)||value==IntPtr.Zero||len==0||len>16384)return "";return SafeText(Marshal.PtrToStringUni(value));}
 static void LocalizedVersion(string path,PresentationEntry e){
  try{uint handle;uint size=GetFileVersionInfoSizeEx(1,path,out handle);if(size==0||size>4194304)return;var buffer=new byte[size];if(!GetFileVersionInfoEx(1,path,0,size,buffer))return;var pin=GCHandle.Alloc(buffer,GCHandleType.Pinned);try{IntPtr ptr=pin.AddrOfPinnedObject(),translations;uint len;var langs=new List<Tuple<ushort,ushort>>();if(VerQueryValue(ptr,@"\VarFileInfo\Translation",out translations,out len)&&translations!=IntPtr.Zero&&len<=4096){for(int i=0;i+3<len;i+=4)langs.Add(Tuple.Create((ushort)Marshal.ReadInt16(translations,i),(ushort)Marshal.ReadInt16(translations,i+2)));}ushort ui=GetUserDefaultUILanguage();foreach(var pair in langs.OrderByDescending(p=>p.Item1==ui).ThenByDescending(p=>(p.Item1&1023)==(ui&1023))){string root=@"\StringFileInfo\"+pair.Item1.ToString("X4")+pair.Item2.ToString("X4")+"\\";string d=Resource(ptr,root+"FileDescription"),p=Resource(ptr,root+"ProductName");if(d.Length==0&&p.Length==0)continue;e.Description=d;e.Product=p;break;}}finally{pin.Free();}}
  catch{}
 }
 static Bitmap ReadIcon(string path){var info=new ShellInfo();try{lock(gate)extractAttempts++;if(SHGetFileInfo(path,0,ref info,(uint)Marshal.SizeOf(typeof(ShellInfo)),0x100)==IntPtr.Zero||info.hIcon==IntPtr.Zero)return null;using(var ico=Icon.FromHandle(info.hIcon))return ico.ToBitmap();}catch{return null;}finally{if(info.hIcon!=IntPtr.Zero)DestroyIcon(info.hIcon);}}
 internal static void Warm(IEnumerable<string> files){if(files==null)return;bool launch=false;lock(gate){if(stopped)return;foreach(var file in files){string key=Key(file);if(key==null||queued.Contains(key))continue;PresentationEntry e;if(entries.TryGetValue(key,out e)&&(DateTime.UtcNow-e.Checked).TotalMinutes<5)continue;queued.Add(key);queue.Enqueue(key);}if(!working&&queue.Count>0){working=true;launch=true;}}if(launch){var worker=new Thread(Work){IsBackground=true,Name="App presentation cache"};worker.SetApartmentState(ApartmentState.STA);worker.Start();}}
 static void Work(){try{
 bool build;lock(gate)build=startNames==null;if(build){Dictionary<string,HashSet<string>> names;try{names=BuildNames();}catch{names=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);}lock(gate){startNames=names;startBuildCount++;}}
 while(true){var batch=new List<string>();lock(gate){if(stopped){working=false;return;}while(queue.Count>0&&batch.Count<12)batch.Add(queue.Dequeue());if(batch.Count==0){working=false;return;}}
 var changes=new List<string>();foreach(var key in batch){PresentationEntry prior;lock(gate)entries.TryGetValue(key,out prior);PresentationEntry value=new PresentationEntry{Checked=DateTime.UtcNow};try{
 HashSet<string> names;if(startNames.TryGetValue(key,out names)){value.Ambiguous=names.Count>1;if(names.Count==1)value.RegisteredName=names.First();}
 if(LocalExe(key)&&File.Exists(key)){var fi=new FileInfo(key);value.FileWrite=fi.LastWriteTimeUtc;value.FileLength=fi.Length;
 if(prior!=null&&prior.FileWrite==value.FileWrite&&prior.FileLength==value.FileLength){lock(gate){prior.Checked=value.Checked;queued.Remove(key);}continue;}
 LocalizedVersion(key,value);value.IconImage=ReadIcon(key);}
 }catch{}
 lock(gate){queued.Remove(key);if(stopped){if(value.IconImage!=null)value.IconImage.Dispose();continue;}entries[key]=value;if(prior!=null&&prior.IconImage!=null){prior.IconImage.Dispose();}changes.Add(key);}
 }
 if(changes.Count>0){var notify=Updated;if(notify!=null)try{notify(changes.ToArray());}catch{}}
 }
 }catch{lock(gate){working=false;while(queue.Count>0)queued.Remove(queue.Dequeue());queued.Clear();}}}
 internal static string Registered(string path){lock(gate){PresentationEntry p;var key=Key(path);return key!=null&&entries.TryGetValue(key,out p)?p.RegisteredName:"";}}
 internal static bool Ambiguous(string path){lock(gate){PresentationEntry e;var k=Key(path);return k!=null&&entries.TryGetValue(k,out e)&&e.Ambiguous;}}
 internal static bool HasIcon(string path){lock(gate){PresentationEntry p;var key=Key(path);return key!=null&&entries.TryGetValue(key,out p)&&p.IconImage!=null;}}
 internal static string Description(string path){lock(gate){PresentationEntry p;var key=Key(path);return key!=null&&entries.TryGetValue(key,out p)?p.Description:"";}}
 internal static string Product(string path){lock(gate){PresentationEntry p;var key=Key(path);return key!=null&&entries.TryGetValue(key,out p)?p.Product:"";}}
 internal static bool DrawIcon(Graphics g,string path,Rectangle target){lock(gate){PresentationEntry e;var k=Key(path);if(k==null||!entries.TryGetValue(k,out e)||e.IconImage==null)return false;try{var previous=g.InterpolationMode;try{g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(e.IconImage,target);}finally{g.InterpolationMode=previous;}return true;}catch{return false;}}}
 static void Shutdown(){lock(gate){stopped=true;foreach(var e in entries.Values)if(e.IconImage!=null)e.IconImage.Dispose();entries.Clear();queue.Clear();queued.Clear();}}
}
internal static class DisplayNames {
 static bool Han(string s){return !String.IsNullOrWhiteSpace(s)&&s.Any(c=>(c>=0x3400&&c<=0x4DBF)||(c>=0x4E00&&c<=0x9FFF));}
 static string Clean(string text){return String.IsNullOrWhiteSpace(text)?"":new string(text.Trim().Where(c=>!Char.IsControl(c)).ToArray()).Trim();}
 static string Label(string file,Proc p,string rawName){
  string registered=PresentationStore.Registered(file),d=PresentationStore.Description(file),product=PresentationStore.Product(file);
  if(d.Length==0&&p!=null)d=Clean(p.Description);if(product.Length==0&&p!=null)product=Clean(p.Product);
  // Exact registered Chinese name wins. No role inferred merely from an executable name.
  if(Han(registered))return registered;
  if(Han(d))return d;
  if(Han(product)){if(d.Length>0&&!Engine.CI.Equals(d,product))return product+" · "+d;
   if(d.Length==0){string raw=Path.GetFileNameWithoutExtension(file);return product+" · "+raw;}return product;}
  if(registered.Length>0)return registered;
  // The only fallbacks use conclusively verified product/vendor aliases.
  string exe=Path.GetFileNameWithoutExtension(file),vendor=p==null?"":p.Vendor??"";
  if(Engine.CI.Equals(exe,"Weixin")&&vendor.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)>=0&&(Engine.CI.Equals(product,"Weixin")||Engine.CI.Equals(d,"Weixin")))return "微信";
  if(Engine.CI.Equals(exe,"WXWork")&&vendor.IndexOf("Tencent",StringComparison.OrdinalIgnoreCase)>=0&&(Engine.CI.Equals(product,"WeCom")||Engine.CI.Equals(product,"WXWork")))return "企业微信";
  if(Engine.CI.Equals(exe,"AliWorkbench")&&(vendor.IndexOf("Alibaba",StringComparison.OrdinalIgnoreCase)>=0||vendor.Contains("阿里巴巴"))&&(Engine.CI.Equals(product,"AliWorkbench")||Engine.CI.Equals(d,"AliWorkbench")))return "千牛工作台";
  if(d.Length>0)return d;
  if(product.Length>0)return product+" · "+exe;
  // No evidence: raw executable name only. The status column already identifies background.
  return Path.GetFileName(file)+"（无文件描述）";
 }
 static bool Tencent(string vendor){return new[]{"Tencent","Tencent LLC","Tencent Technology (Shenzhen) Company Limited","腾讯科技（深圳）有限公司","腾讯科技(深圳)有限公司"}.Contains(vendor??"",Engine.CI);}
 // Composites already have a verified product anchor; standard localized brand names
 // should be the same before and after the asynchronous start-menu cache is warmed.
 static string CompositeBrand(Proc p){
  if(p==null)return "";string exe=Path.GetFileNameWithoutExtension(p.File);
  if((Engine.CI.Equals(exe,"Weixin")||Engine.CI.Equals(exe,"WeChat"))&&Tencent(p.Vendor)&&new[]{"Weixin","WeChat","微信"}.Contains(p.Product??"",Engine.CI))return "微信";
  if(Engine.CI.Equals(exe,"WXWork")&&Tencent(p.Vendor)&&new[]{"WXWork","WeCom","企业微信"}.Contains(p.Product??"",Engine.CI))return "企业微信";
  if(Engine.CI.Equals(exe,"PddWorkbench")&&Engine.CI.Equals(p.Product,"拼多多商家工作台")&&(Engine.CI.Equals(p.Vendor,"上海寻梦信息技术有限公司")||Engine.CI.Equals(p.Vendor,"Pinduoduo")))return "拼多多商家工作台";
  return "";
 }
 internal static string AppLabel(App a){
  if(a==null)return "";
  var p=a.Items.Where(x=>Engine.CI.Equals(x.File,a.File)).OrderByDescending(x=>x.Visible).ThenBy(x=>x.Birth).FirstOrDefault();
  if(VisualGrouping.IsComposite(a)){string registered=PresentationStore.Registered(a.File);if(Han(registered))return registered;
   string brand=CompositeBrand(p);if(brand.Length>0)return brand;
   if(!String.IsNullOrWhiteSpace(registered))return registered;
   string product=PresentationStore.Product(a.File);if(String.IsNullOrWhiteSpace(product)&&p!=null)product=Clean(p.Product);if(!String.IsNullOrWhiteSpace(product))return product;
  }
  return Label(a.File,p,a.Name);
 }
 internal static string ProcessLabel(Proc p){return p==null?"":Label(p.File,p,p.Description);}
 internal static string ChildLabel(Proc p){string label=ProcessLabel(p);return label.IndexOf(p.Name,StringComparison.OrdinalIgnoreCase)>=0?label:label+"  ·  "+p.Name;}
 internal static string RegisteredInfo(string file){string n=PresentationStore.Registered(file);return n.Length>0?"\r\nWindows 注册名称："+n:PresentationStore.Ambiguous(file)?"\r\n多个注册入口，使用文件资源名称":"";}
}
}
