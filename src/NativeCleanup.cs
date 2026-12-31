using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
namespace AppRescueLab {
 // Only constructs a Windows-native interactive command. No automation flags, registry
 // changes, settings changes, or execution until the user explicitly clicks a button.
 internal static class NativeCleanup {
  internal static ProcessStartInfo Plan(bool storage) {
   try {
    string sys=Environment.SystemDirectory;
    if(!DiskScope.IsC(sys)||!DiskScope.IsReady())return null;
    if(storage)return new ProcessStartInfo("ms-settings:storagesense"){UseShellExecute=true};
    string app=Path.Combine(sys,"cleanmgr.exe");
    if(!DiskScope.IsC(app)||!File.Exists(app))return null;
    return new ProcessStartInfo(app,"/d C:"){UseShellExecute=true,WorkingDirectory=sys};
   }catch{return null;}
  }
  internal static readonly string Notice="Windows 原生磁盘清理：系统临时文件、更新、传递优化、旧安装与回收站由 Windows 自己判断。仅打开交互窗口，需你核对选项并自行确认；不自动清除或修改设置。";
  internal static bool Open(bool storage) {
   var plan=Plan(storage);if(plan==null)return false;
   try{using(var p=Process.Start(plan)){}return true;}catch{return false;}
  }
 }
 internal static class CleanupPreview {
  internal static IEnumerable<DiskCategory> Order(DiskScan scan){
   return scan.Categories.OrderBy(c=>c.Files.Count>0&&!c.Running?0:c.DisplayCount>0?1:2)
    .ThenByDescending(c=>c.Files.Count>0&&!c.Running?c.Bytes:0)
    .ThenByDescending(c=>c.DisplayBytes).ThenBy(c=>c.Name,StringComparer.CurrentCulture);
  }
  internal static List<string> Lines(DiskScan scan,IEnumerable<DiskCategory> checkedCategories){
   var selected=new DiskSelection(checkedCategories);
   var lines=new List<string>{
    (scan.ChatMode?"跨盘深度清理":"C 盘普通清理")+" · 已检测 "+scan.ObservedCount+" 个文件 / "+DiskCleaner.Fmt(scan.ObservedBytes)+"（逻辑大小，非全部磁盘占用，也非全部垃圾）。",
    "本次可选择 "+scan.Count+" 个 / "+DiskCleaner.Fmt(scan.Bytes)+"；已选 "+selected.Files.Length+" 个 / "+DiskCleaner.Fmt(selected.Bytes)+"。",
    "聊天资料仅在深度清理中单独勾选，创建及修改时间均须满 90 天。"+(scan.Limited?" 部分批次达到安全扫描/复核上限。":""),
    NativeCleanup.Notice
   };
   if(scan.ChatMode){lines.Add("聊天资料扫描磁盘 "+String.Join("  ",scan.ChatDrives44));lines.AddRange(scan.ChatPaths44);}
   foreach(var c in Order(scan)){
    lines.Add(c.Name+" · "+c.Status+"\r\n检测 "+c.DisplayCount+" 个 / "+DiskCleaner.Fmt(c.DisplayBytes)+"；本次可清理 "+c.Files.Count+" 个 / "+DiskCleaner.Fmt(c.Bytes)+"；近期 "+c.RecentCount+" 个；仅统计 "+c.ReadOnlyCount+" 个；跳过 "+c.Skipped+" 个。"+(c.Partial||c.PartialReady?"\r\n本类别仅部分扫描或部分核验。":"")+"\r\n"+(c.Hint??""));
    // Root paths are exact already-observed C paths, and no file content is read.
    var grouped=c.Files.GroupBy(f=>f.Root.Path,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>new {Count=g.Count(),Bytes=g.Sum(f=>f.Bytes)},StringComparer.OrdinalIgnoreCase);foreach(var root in c.Roots.Take(30)){
     var matching=grouped.ContainsKey(root.Path)?grouped[root.Path]:null;
     lines.Add(root.Path+"\r\n"+(root.ObserveOnly?"仅统计 · "+root.ObserveReason:(matching==null?0:matching.Count)+" 个本次候选 / "+DiskCleaner.Fmt(matching==null?0:matching.Bytes)) );
    }
    if(c.Roots.Count>30)lines.Add("另有 "+(c.Roots.Count-30)+" 处目录；清理确认页展示本类别全部待处理目录。");
   }
   if(selected.Files.Length>0){
    lines.Add("选中快照预览 · 按大小列出最多 100 个文件（仅供核对，实际选择范围为所选类别的全部已核验快照；不是实时扫描授权）。");
    foreach(var file in selected.Files.OrderByDescending(x=>x.Bytes).Take(100))lines.Add(DiskCleaner.Fmt(file.Bytes)+" · "+file.Path);
    if(selected.Files.Length>100)lines.Add("其余 "+(selected.Files.Length-100)+" 个文件已计入所选总数。");
   }
   if(scan.DataUsage!=null)lines.AddRange(scan.DataUsage.Lines());
   if(scan.Deep!=null)lines.AddRange(scan.Deep.Lines(scan));
   return lines;
  }
 }
}


