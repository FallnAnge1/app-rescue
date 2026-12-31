using System;
using System.IO;
using Microsoft.Win32;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
namespace AppRescueLab {
internal sealed class Batch42 {
 internal string Dir,Owner,Category,Kind,Root;internal bool Chat{get{return Kind=="wxwork"||Kind=="weixin";}}
 internal long Bytes;internal int Count;
 internal bool Active;
 internal List<DiskFile> Items=new List<DiskFile>();
 internal static bool Old(DiskCleaner.Stamp s,long limit){return s.Create>0&&s.Write>0&&Math.Max(s.Create,s.Write)<=limit;}
}
internal static partial class DiskCleaner {
 const string Pic="图片",Vid="视频",Tmp="临时文件",Doc="文件附件",Web="网页缓存块";
 static readonly Regex Block42=new Regex(@"^(f_[0-9a-f]{6,16}|[0-9a-f]{16}_[0-9s])$",RegexOptions.IgnoreCase);
 static Batch42 Inspect42(string dir,string root,string category,string kind,string owner,CancellationToken token){
  var b=new Batch42{Dir=dir,Root=root,Owner=owner,Category=category,Kind=kind};
  var r=new CleanRoot(dir,kind,category==Web?7:90,0);
  using(var chain=OpenChain(dir)){
   if(chain==null)return b;
   var parents=chain.Stamps.ToArray();
   foreach(var f in Directory.EnumerateFiles(dir)){
    token.ThrowIfCancellationRequested();
    if((b.Chat?DiskCleaner.Canonical(f):DiskScope.Canonical(f))==null||!Match42(b,f)||!DiskScope.ParentHeld(f))continue;
    using(var h=CreateFileW(f,ReadAttr|0x20000,7,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero)){
     Stamp info;
     if(!ReadFile(h,f,out info)||!WindowsCache.SameUserOwner(h))continue;
     b.Items.Add(new DiskFile(r,f,info,parents){Extra=b});b.Count++;b.Bytes+=info.Length;
    }
   }
  }
  return b;
 }
 internal static List<Batch42> Review42(DiskScan scan,CancellationToken token){
  if(!DiskAccess.Verified||scan==null||scan.Cancelled||scan.DiskAccessDenied)throw new InvalidOperationException();
  var list=new List<Batch42>();
  var names=scan.Deep==null?null:InstalledNames42(token);
  if(scan.Deep!=null)foreach(var f in scan.Deep.Findings){
   token.ThrowIfCancellationRequested();string owner;string kind=Identify42(f.Path,out owner);
   if(kind==null)owner=Resolve42(owner,names);
   var fallback=new Batch42{Dir=f.Path,Owner=owner,Category=f.Type.StartsWith("旧")?"临时目录":"缓存目录",Count=f.Count,Bytes=f.Bytes};
   list.Add(fallback);
   if(kind==null||!f.Type.StartsWith("Chromium")||!DiskScope.IsC(f.Path))continue;
   try{
    var b=Inspect42(f.Path,f.Path,Web,kind,owner,token);
    if(b.Count>0){list.Add(b);fallback.Count-=b.Count;fallback.Bytes-=b.Bytes;if(fallback.Count<=0||fallback.Bytes<0)list.Remove(fallback);else fallback.Category="索引等保护项";}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  foreach(var g in list.Where(x=>x.Items.Count>0).GroupBy(x=>x.Kind)){
   bool active=!Closed42(g.First());foreach(var b in g)b.Active=active;
  }
  token.ThrowIfCancellationRequested();return list;
 }
 // Local product names supplement known application patterns for display only.
 static string ProductKey42(string name){
  return new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
 }
 static Dictionary<string,string> InstalledNames42(CancellationToken token){
  var result=new Dictionary<string,string>(CI);
  foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
  foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
   try{
    using(var h=RegistryKey.OpenBaseKey(hive,view))
    using(var root=h.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall",false)){
     if(root==null)continue;
     foreach(var id in root.GetSubKeyNames().Take(2000)){
      token.ThrowIfCancellationRequested();
      try{using(var key=root.OpenSubKey(id,false)){
       if(key==null)continue;
       var title=key.GetValue("DisplayName",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
       if(String.IsNullOrWhiteSpace(title)||title.Length>72||title.Any(char.IsControl))continue;
       string k=ProductKey42(title);if(k.Length<3)continue;
       string prior;if(result.TryGetValue(k,out prior)&&!CI.Equals(prior,title))result[k]=null;else result[k]=title;
      }}catch(System.Security.SecurityException){}catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
   }catch(OperationCanceledException){throw;}catch{}
  }
  return result;
 }
 internal static string Resolve42(string label,Dictionary<string,string> names){
  string title;
  if(label.EndsWith("（目录）")&&names.TryGetValue(ProductKey42(label.Substring(0,label.Length-4)),out title)&&title!=null)return title+"（推测）";
  return label;
 }
 internal static string Identify42(string dir,out string owner){
  return IdentifyIn42(dir,new[]{Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)},out owner);
 }
 internal static string IdentifyIn42(string dir,IEnumerable<string> roots,out string owner){
  owner="来源待核实";
  foreach(var parent in roots){
   if(String.IsNullOrEmpty(parent)||!Under(dir,parent))continue;
   string path=dir.Substring(parent.Length+1).ToLowerInvariant()+"\\";
   owner=path.Split('\\')[0]+"（目录）";
      if(path.StartsWith(@"bravesoftware\brave-browser\user data\")){owner="Brave";return "brave";}
   if(path.StartsWith(@"vivaldi\user data\")){owner="Vivaldi";return "vivaldi";}
   if(path.StartsWith(@"opera software\opera stable\")){owner="Opera";return "opera";}
   if(path.StartsWith(@"tencent\qqbrowser\user data\")){owner="QQ 浏览器";return "qqbrowser";}
   if(path.StartsWith(@"codex\web\")){owner="Codex";return "codex42";}
   if(path.StartsWith(@"kingsoft\wps\")){owner="WPS";return "wps42";}
   if(path.StartsWith(@"@deepseek-ai\dsh-desktop\")){owner="DeepSeek";return "deep42";}
   if(path.StartsWith(@"io.github.clash-verge-rev.clash-verge-rev\")){owner="Clash Verge";return "clash42";}
   if(path.StartsWith(@"microsoft\edge\user data\")){owner="Microsoft Edge";return "edge";}
   if(path.StartsWith(@"google\chrome\user data\")){owner="Chrome";return "chrome";}
   break;
  }
  return null;
 }

 static bool Match42(Batch42 b,string file){
  if(!CI.Equals(Path.GetDirectoryName(file),b.Dir))return false;
  if(!b.Chat)return b.Category==Web&&Block42.IsMatch(Path.GetFileName(file));
  if(!Under(file,b.Root))return false;
  string rel=file.Substring(b.Root.Length+1);
  if(Regex.IsMatch(Path.GetFileName(file),@"^(login|account|cookies?|password|session|token|auth|config|database|key|history|user|db)([._-]|$)",RegexOptions.IgnoreCase))return false;
  string type=b.Category==Doc?"File":b.Category==Vid?"Video":"Image";
  if(b.Category==Tmp)return Regex.IsMatch(rel,@"^(?:(?:Image|Video)\\)?(?:Temp\\)?[a-z0-9_-]+\.(tmp|temp|cdncomtdl)$",RegexOptions.IgnoreCase);
  if(!Regex.IsMatch(rel,@"^(?:"+type+@"\\(?:\d{4}-(?:0[1-9]|1[0-2])\\)?|attach\\[a-f0-9]{16,64}\\\d{4}-(?:0[1-9]|1[0-2])\\"+(b.Category==Pic?"Img":type)+@"\\)[^\\]+$",RegexOptions.IgnoreCase))return false;
  string ext=Path.GetExtension(file).ToLowerInvariant();
  if(b.Category==Pic)return new[]{".png",".jpg",".jpeg",".webp",".gif",".bmp"}.Contains(ext);
  if(b.Category==Vid)return new[]{".mp4",".mov",".m4v",".webm",".avi",".mkv"}.Contains(ext);
  return b.Category==Doc&&new[]{".doc",".docx",".xls",".xlsx",".ppt",".pptx",".pdf",".csv",".txt",".wps",".et",".dps",".zip",".rar",".7z",".ofd"}.Contains(ext);
 }
 static bool Closed42(Batch42 b){
  return b.Chat?ChatMedia.Closed(b.Kind,Path.GetDirectoryName(Path.GetDirectoryName(b.Root))):BrowserClosed(b.Kind);
 }
 internal static List<Batch42> ChatRows43(string root,DiskScan scan,CancellationToken token){
  var rows=new List<Batch42>();string kind=CI.Equals(Path.GetFileName(root),"WXWork")?"wxwork":"weixin";
  string owner=ProtectedData.ProductName(kind);
  foreach(var bucket in ProtectedData.Buckets43(root)){
   var dirs=new Queue<string>();dirs.Enqueue(bucket);
   int visits=0;
   while(dirs.Count>0){
    token.ThrowIfCancellationRequested();
    if(++visits>3500){scan.Limited=true;break;}
    var dir=dirs.Dequeue();
    string rel=dir==bucket?"":dir.Substring(bucket.Length+1).ToLowerInvariant();
    try{
     using(var chain=OpenChain(dir)){
      if(chain==null)continue;
      foreach(var child in Directory.EnumerateDirectories(dir)){
       token.ThrowIfCancellationRequested();
       if(dirs.Count>=3500){scan.Limited=true;break;}
       if(DiskCleaner.Canonical(child)==null)continue;
       string part=child.Substring(bucket.Length+1);
       if(Regex.IsMatch(part,@"^(?:(?:Image|Video|File)(?:\\(?:\d{4}-\d{2}|Temp))?|Temp|attach(?:\\[a-f0-9]{16,64}(?:\\\d{4}-\d{2}(?:\\(?:Img|Video|File))?)?)?)$",RegexOptions.IgnoreCase))dirs.Enqueue(child);
      }
     }
     string cat=rel==""||rel.EndsWith("temp")?Tmp:rel.StartsWith("image")||rel.EndsWith(@"\img")?Pic:rel.StartsWith("video")||rel.EndsWith(@"\video")?Vid:rel.StartsWith("file")||rel.EndsWith(@"\file")?Doc:null;
     if(cat==null)continue;
     var b=Inspect42(dir,bucket,cat,kind,owner,token);
     if(b.Count>0)rows.Add(b);
    }catch(IOException){scan.Limited=true;}catch(UnauthorizedAccessException){scan.Limited=true;}
   }
  }
  if(rows.Count>0){bool active=!Closed42(rows[0]);foreach(var b in rows)b.Active=active;}
  return rows;
 }
 internal static void Merge43(DiskScan scan,IEnumerable<Batch42> batches,bool chat){
  scan.ChatMode=chat;
  scan.Categories.RemoveAll(c=>c.Kind=="deep-readonly");
  var seen=new HashSet<string>(scan.Categories.SelectMany(c=>c.Files).Select(f=>f.Path),CI);
  var now=DateTime.UtcNow;
  var all=batches.Where(b=>chat||!b.Chat).ToList();
  var accounts=all.Where(b=>b.Chat).GroupBy(b=>b.Kind).ToDictionary(g=>g.Key,g=>g.Select(b=>Path.GetDirectoryName(b.Root)).Distinct(CI).OrderBy(x=>x,CI).ToList());
  foreach(var g in all.GroupBy(b=>b.Owner+(b.Chat&&accounts[b.Kind].Count>1?" "+(accounts[b.Kind].IndexOf(Path.GetDirectoryName(b.Root))+1):"")+" · "+b.Category)){
   var a=g.First();bool running=g.Any(b=>b.Active);
   var c=new DiskCategory{ChatOnly44=a.Chat,Kind="43:"+g.Key,Name=g.Key,Drive=a.Chat?Path.GetPathRoot(a.Root).Substring(0,2).ToUpperInvariant():"C:",Running=running,Installed=true,Hint=a.Chat?"聊天资料 · 创建及修改时间均满 90 天。双击核对文件，删除前请备份。":a.Category==Web?"其他应用缓存 · 已核验的独立缓存块，保留最近 7 天。":"来源或结构待核验，保留原文件。"};
   long cutoff=now.AddDays(a.Chat?-90:-7).ToFileTimeUtc();
   foreach(var b in g){
    c.ObservedCount+=b.Count;c.ObservedBytes+=b.Bytes;
    c.Roots.Add(b.Items.Count==0?new CleanRoot(b.Dir,"deep-readonly",7,0){ObserveOnly=true,ObserveReason=c.Hint}:b.Items[0].Root);
    foreach(var f in b.Items){
     if(!Batch42.Old(f.Info,cutoff)){c.RecentCount++;continue;}
     if(!running&&seen.Add(f.Path))c.Files.Add(f);
    }
   }
   c.ReadOnlyBytes=Math.Max(0,c.ObservedBytes-c.Bytes);c.ReadOnlyCount=c.ObservedCount-c.Files.Count;
   c.Status=running?"退出软件后重扫":c.Files.Count>0?(a.Chat?"90 天以上 · 需确认":"可清理"):a.Items.Count==0?"仅统计":a.Chat?"保留近 90 天":"保留近 7 天";
   scan.Categories.Add(c);
  }
 }
 internal static DiskScan Unified43(bool chat,CancellationToken token,Action<string> progress,string[] manual=null){
  return DiskAccess.Execute(()=>{
   var s=DeepDiscovery.ScanWithin(token,progress,true);
   if(s.DiskAccessDenied||s.Cancelled)return s;
   try{
    if(progress!=null)progress("正在核验其他应用缓存…");
    var rows=Review42(s,token);
    if(chat){
     if(progress!=null)progress("正在筛选 90 天以上的微信和企业微信资料…");
     using(ChatDrives.Enter(true)){
      foreach(var root in ProtectedData.Locate44(s,token,manual,progress)){
       token.ThrowIfCancellationRequested();
       if(progress!=null)progress("核验 "+root.Substring(0,2)+" 聊天资料…");
       rows.AddRange(ChatRows43(root,s,token));
      }
     }
    }
    Merge43(s,rows,chat);token.ThrowIfCancellationRequested();
    return DiskAccess.Verified?DiskScope.FilterSnapshot(s):DeniedScan();
   }catch(OperationCanceledException){return new DiskScan{Cancelled=true,Drives=s.Drives};}
  },()=>DeniedScan());
 }
 static void DeleteExtra43(DiskSelection set,DiskResult r,CancellationToken token,System.Diagnostics.Stopwatch watch){
  foreach(var group in set.Files.Where(x=>x.Extra!=null).GroupBy(x=>x.Extra)){
   var b=group.Key;
   if(token.IsCancellationRequested){r.Cancelled=true;return;}
   var first=group.First();var known=new HashSet<DiskFile>(b.Items);
   string owner;bool approved=!b.Active&&(b.Chat?set.ConfirmedChat&&ChatDrives.Allows(b.Root)&&ProtectedData.Buckets43(Path.GetDirectoryName(Path.GetDirectoryName(b.Root))).Contains(b.Root,CI):Identify42(b.Dir,out owner)==b.Kind&&CI.Equals(b.Dir,b.Root));
   using(var chain=OpenChain(b.Dir,first.Parents)){
    long limit=DateTime.UtcNow.AddDays(b.Chat?-90:-7).ToFileTimeUtc();
    long next=0;
    foreach(var f in group){
     if(token.IsCancellationRequested){r.Cancelled=true;return;}
     if(watch.Elapsed.TotalSeconds>=90){r.Limited=true;return;}
     if(!DiskAccess.Verified){r.DiskAccessDenied=true;return;}
     if(approved&&watch.ElapsedMilliseconds>=next){approved=Closed42(b);next=watch.ElapsedMilliseconds+200;}
     var outcome=new DiskOutcome{Path=f.Path,Kind="43:"+b.Owner+" · "+b.Category,Bytes=f.Bytes,Reason="文件变化、占用或权限受限"};
     r.Outcomes.Add(outcome);
     if(!approved||chain==null||!known.Contains(f)||f.Parents!=first.Parents||!DiskScope.ParentHeld(f.Path)||!Match42(b,f.Path)){outcome.Reason="应用运行中或路径复核已变化";continue;}
     using(var h=CreateFileW(f.Path,ReadAttr|DeleteAccess|0x20000,0,IntPtr.Zero,OpenExisting,OpenReparse,IntPtr.Zero)){
      Stamp s;if(!ReadFile(h,f.Path,out s)||!f.Info.SameFile(s)||!WindowsCache.SameUserOwner(h)||!Batch42.Old(s,limit))continue;
      if(token.IsCancellationRequested||!DiskAccess.Verified)continue;
      var d=new Disposition{DeleteFile=true};if(!SetFileInformationByHandle(h,4,ref d,1))continue;
     }
     using(var verify=OpenObserveFile(f.Path)){
      if(verify.IsInvalid&&Marshal.GetLastWin32Error()==2){outcome.Deleted=true;outcome.Reason=null;}
     }
    }
   }
  }
 }
}

internal static class Review43 { internal static bool ShowFiles(Form host,List<DiskFile> files,string title,bool confirm){
  using(var win=new Form{Text=confirm?"第 1 步  ·  核对永久删除清单":"文件预览",Size=new Size(900,520),MinimumSize=new Size(700,400),StartPosition=FormStartPosition.CenterParent,Font=host.Font,BackColor=Skin.Canvas}){
   var box=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(15),ColumnCount=1,RowCount=3};
   foreach(var h in new[]{70,-1,50})box.RowStyles.Add(h<0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));
   win.Controls.Add(box);
   box.Controls.Add(new TextBox{Text=title+Environment.NewLine+files.Count+" 个文件  ·  "+DiskCleaner.Fmt(files.Sum(f=>f.Bytes)),ReadOnly=true,Multiline=true,Dock=DockStyle.Fill,BackColor=Skin.Canvas,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical},0,0);
   var items=new ListView{View=View.Details,Dock=DockStyle.Fill,VirtualMode=true,FullRowSelect=true};
   items.Columns.Add("修改日期",115);items.Columns.Add("大小",100);items.Columns.Add("完整路径",1600);
   items.RetrieveVirtualItem+=(o,e)=>{var f=files[e.ItemIndex];e.Item=new ListViewItem(new[]{DateTime.FromFileTimeUtc(f.Info.Write).ToLocalTime().ToString("yyyy-MM-dd"),DiskCleaner.Fmt(f.Bytes),f.Path});};
   items.VirtualListSize=files.Count;box.Controls.Add(items,0,1);
   var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};
   var cancel=new Button{Text=confirm?"取消":"返回",DialogResult=DialogResult.Cancel,Width=105,Height=35};buttons.Controls.Add(cancel);win.AcceptButton=win.CancelButton=cancel;
   if(confirm)buttons.Controls.Add(new Button{Text="已核对，继续",Width=160,Height=35,DialogResult=DialogResult.OK});
   box.Controls.Add(buttons,0,2);return win.ShowDialog(host)==DialogResult.OK;
  }
 }
 internal static bool FinalApproval(Form host,List<DiskFile> files){
  using(var win=new Form{Text="第 2 步  ·  确认删除聊天资料",Font=host.Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(550,225),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=Skin.Card}){
   var title=new Label{Left=20,Top=18,Width=510,Height=38,Font=Skin.F(14,FontStyle.Bold),ForeColor=Skin.Red,Text="永久删除 "+files.Count+" 个聊天文件（"+DiskCleaner.Fmt(files.Sum(f=>f.Bytes))+"）？"};
   var warning=new Label{Left=20,Top=62,Width=510,Height=51,ForeColor=Skin.Ink,Text="涉及磁盘 "+String.Join("  ",files.Select(f=>f.Path.Substring(0,2)).Distinct(StringComparer.OrdinalIgnoreCase))+"。永久删除会跳过回收站。聊天附件可能是唯一副本，请先备份。"};
   var agree=new CheckBox{Left=20,Top=115,Width=510,Height=32,Text="我已核对路径、备份重要资料，同意永久删除所选文件。"};
   var cancel=new Button{Left=280,Top=165,Width=100,Height=40,DialogResult=DialogResult.Cancel,Text="取消",TabIndex=0};
   var yes=new Button{Left=395,Top=165,Width=130,Height=40,ForeColor=Skin.Red,Enabled=false,Text="永久删除",DialogResult=DialogResult.Yes};
   agree.CheckedChanged+=(o,e)=>yes.Enabled=agree.Checked;
   win.Controls.AddRange(new Control[]{title,warning,agree,cancel,yes});win.AcceptButton=win.CancelButton=cancel;win.Shown+=(o,e)=>cancel.Focus();
   return win.ShowDialog(host)==DialogResult.Yes&&agree.Checked;
  }
 }
}}



