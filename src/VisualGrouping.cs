using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Text;
namespace AppRescueLab {
 // Visual composition ONLY. The original Snapshot.Apps and every original AppKey remain
 // untouched; Selected() still builds Pick from those original engine groups.
 internal static class VisualGrouping {
 sealed class Anchor{public App Source;public Proc Root;public string Family,Dir;}
 sealed class Plan{public List<App> Apps;}
 sealed class Mark{}
 sealed class Bridge{public int Parent,Id;public long Birth;public string File,Product,Vendor;}
 static readonly ConditionalWeakTable<Snapshot,Plan> plans=new ConditionalWeakTable<Snapshot,Plan>();
 static readonly ConditionalWeakTable<App,Mark> composites=new ConditionalWeakTable<App,Mark>();
 internal static bool IsComposite(App a){Mark mark;return a!=null&&composites.TryGetValue(a,out mark);}
 static string Exe(string path){return Path.GetFileNameWithoutExtension(path).ToLowerInvariant();}
 static bool Eq(string a,string b){return Engine.CI.Equals(a??"",b??"");}
 static bool Tencent(string v){return Eq(v,"Tencent")||Eq(v,"Tencent LLC")||Eq(v,"Tencent Technology (Shenzhen) Company Limited")||Eq(v,"腾讯科技（深圳）有限公司");}
 static bool PddVendor(string v){return Eq(v,"上海寻梦信息技术有限公司")||Eq(v,"Pinduoduo")||Eq(v,"Shanghai Xunmeng Information Technology Co., Ltd.");}
 static bool Alibaba(string v){return !String.IsNullOrWhiteSpace(v)&&(v.IndexOf("Alibaba",StringComparison.OrdinalIgnoreCase)>=0||v.Contains("阿里巴巴"));}
 static Anchor MakeAnchor(App a){
 var p=a.Items.Where(x=>Eq(x.File,a.File)).OrderBy(x=>x.Birth).FirstOrDefault();if(p==null)return null;string e=Exe(p.File),family=null;
 if(e=="pddworkbench"&&Eq(p.Product,"拼多多商家工作台")&&PddVendor(p.Vendor))family="pdd";
 else if(e=="wxwork"&&Tencent(p.Vendor)&&(Eq(p.Product,"企业微信")||Eq(p.Product,"WXWork")||Eq(p.Product,"WeCom")))family="wxwork";
 else if((e=="weixin"||e=="wechat")&&Tencent(p.Vendor)&&(Eq(p.Product,"Weixin")||Eq(p.Product,"WeChat")||Eq(p.Product,"微信")))family="weixin";
 else if(e=="aliworkbench"&&Alibaba(p.Vendor)&&(Eq(p.Product,"AliWorkbench")||Eq(p.Description,"AliWorkbench")||Eq(p.Product,"千牛")||Eq(p.Product,"千牛工作台")))family="ali";
 if(family==null)return null;return new Anchor{Source=a,Root=p,Family=family,Dir=Path.GetDirectoryName(p.File)};
 }
 static bool Under(string file,string dir){return !String.IsNullOrEmpty(file)&&!String.IsNullOrEmpty(dir)&&file.StartsWith(dir.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
 static bool AllowedLocation(Anchor a,string file){if(Under(file,a.Dir))return true;string appData=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
 if(a.Family=="wxwork")return Under(file,Path.Combine(appData,@"Tencent\WXWork"));
 if(a.Family=="weixin")return Under(file,Path.Combine(appData,@"Tencent\xwechat"));
 return false;}
  static bool ExactWeComOcr(Anchor a,string file,string product,string vendor){
  if(!Under(file,a.Dir)||!Eq(product,"TencentOCR")||!Eq(vendor,"TENCENT")||
     !Regex.IsMatch(file.Substring(a.Dir.TrimEnd(Path.DirectorySeparatorChar).Length+1),@"^[0-9]+(?:\.[0-9]+){1,5}\\WeChatOCR\\WeChatOCR\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return false;
  // The original name is additional evidence where version resources expose it.
  // It must match the observed vendor binary, never a renamed unrelated executable.
  try{var original=FileVersionInfo.GetVersionInfo(file).OriginalFilename;return String.IsNullOrWhiteSpace(original)||Eq(original,"TencentOCR.exe");}
  catch{return true;}
 }
 static bool ExactPddRuntime(Anchor a,string file){
  if(a==null||a.Family!="pdd"||!Under(file,a.Dir))return false;
  return Regex.IsMatch(file.Substring(a.Dir.TrimEnd(Path.DirectorySeparatorChar).Length+1),@"^pddbrowser[0-9]{2,4}\\pddwebworkbench\.exe$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 }
 static bool Component(Anchor a,string file,string product,string vendor){if(!AllowedLocation(a,file))return false;string e=Exe(file);
 switch(a.Family){
 case "pdd":if(e=="pddwebworkbench")return ExactPddRuntime(a,file)&&Eq(product,"PddBrowser")&&Eq(vendor,"The PddBrowser Authors");if(e=="pddwbgd"||e=="getwinconfigex"||e=="pddservice"||e=="pddworkbench")return Eq(product,"拼多多商家工作台")&&PddVendor(vendor);if(e=="crash_handler")return PddVendor(vendor)&&Eq(product,"crash_handler");return false;
 case "wxwork":if(e=="wechatocr")return ExactWeComOcr(a,file,product,vendor);if(e=="wxworkweb")return Tencent(vendor);if(e=="wecom-agent")return Tencent(vendor)&&Eq(product,"WeComAgent");if(e=="flutterplugins")return Tencent(vendor)&&Eq(product,"企业微信");if(e=="wemailnode_x64")return Eq(product,"企业微信-邮箱");if(e=="wxdrive_x64")return Eq(product,"企业微信-微盘");if(e=="wechatappex")return Tencent(vendor)&&(Eq(product,"WeChat")||Eq(product,"WeChatAppEx x64"));return false;
 case "weixin":return e=="wechatappex"&&Tencent(vendor)&&(Eq(product,"WeChat")||Eq(product,"WeChatAppEx x64"));
 case "ali":return e=="alirender"&&Alibaba(vendor);
 default:return false;
 }}
 static bool Component(Anchor a,Proc p){return Component(a,p.File,p.Product,p.Vendor);}
 static Dictionary<int,int> Parents(){var map=new Dictionary<int,int>();try{using(var h=API.CreateToolhelp32Snapshot(2,0)){if(h.IsInvalid)return map;var row=new API.PE();row.size=(uint)Marshal.SizeOf(typeof(API.PE));if(API.Process32First(h,ref row))do{map[row.pid]=row.ppid;}while(API.Process32Next(h,ref row));}}catch{}return map;}
  static bool BridgeIdentityMatches(string sid,int tokenSession,int processSession,string selfSid,int selfSession){
  return !String.IsNullOrEmpty(sid)&&!String.IsNullOrEmpty(selfSid)&&Eq(sid,selfSid)&&processSession>0&&tokenSession==processSession&&processSession==selfSession;
 }
#if RESCUE_TEST
 internal static bool TestBridgeIdentity(string sid,int tokenSession,int processSession,string selfSid,int selfSession){return BridgeIdentityMatches(sid,tokenSession,processSession,selfSid,selfSession);}
#endif
 static bool SameBridgeOwner(H token,int session){
  if(token==null||token.IsInvalid||session!=PrivilegePolicy.Self.Session)return false;
  try{int tokenSession,needed;if(!API.GetTokenInformation(token,12,out tokenSession,4,out needed)||tokenSession!=session)return false;
   using(var owner=new WindowsIdentity(token.DangerousGetHandle()))return owner.User!=null&&BridgeIdentityMatches(owner.User.Value,tokenSession,session,PrivilegePolicy.Self.Sid,PrivilegePolicy.Self.Session);
  }catch{return false;}
 }
 static Bridge ReadBridge(int id,Dictionary<int,int> parents,Anchor anchor){
  int parent,session;if(id<=4||!parents.TryGetValue(id,out parent)||!API.ProcessIdToSessionId(id,out session)||session!=PrivilegePolicy.Self.Session)return null;
  try{using(var h=API.OpenProcess(0x1000,false,id)){
   if(h.IsInvalid)return null;long birth,exit,k,u;bool critical;var b=new StringBuilder(2048);int length=b.Capacity;
   if(!API.GetProcessTimes(h,out birth,out exit,out k,out u)||exit!=0||!API.IsProcessCritical(h,out critical)||critical||!API.QueryFullProcessImageName(h,0,b,ref length))return null;
   string file=DiskCleaner.Canonical(b.ToString());if(file==null||!ExactPddRuntime(anchor,file))return null;
   // Visibility is not authority. Inaccessible, different-owner or cross-session
   // intermediates may not supply ancestry even for visual grouping.
   H token;if(!API.OpenProcessToken(h,8,out token))return null;
   using(token){if(!SameBridgeOwner(token,session))return null;}
   var meta=FileVersionInfo.GetVersionInfo(file);
   if(!Eq(meta.ProductName,"PddBrowser")||!Eq(meta.CompanyName,"The PddBrowser Authors"))return null;
   long again,ended,k2,u2;if(!API.GetProcessTimes(h,out again,out ended,out k2,out u2)||again!=birth||ended!=0)return null;
   return new Bridge{Id=id,Parent=parent,Birth=birth,File=file,Product=meta.ProductName??"",Vendor=meta.CompanyName??""};
  }}catch{return null;}
 }
 static bool Chain(Anchor a,Proc child,Dictionary<int,Proc> byId,Dictionary<int,int> parents,Dictionary<string,Bridge> bridges,bool allowBridge){
 if(!Component(a,child))return false;var roots=a.Source.Items.ToDictionary(p=>p.Id);long birth=child.Birth;int parent=child.Parent;var seen=new HashSet<int>{child.Id};
 for(int depth=0;depth<32&&parent>4&&seen.Add(parent);depth++){Proc root;if(roots.TryGetValue(parent,out root))return root.Birth<=birth;Proc p;if(byId.TryGetValue(parent,out p)){if(p.Birth>birth||p.Birth<a.Root.Birth||!Component(a,p))return false;birth=p.Birth;parent=p.Parent;continue;}
 // Only the known PddBrowser runtime can bridge an inaccessible intermediate. It remains
 // invisible, unselectable and never enters the original Engine snapshot/action picks.
 if(!allowBridge||a.Family!="pdd")return false;string bridgeKey=a.Dir+"|"+parent;Bridge b;if(!bridges.TryGetValue(bridgeKey,out b)){b=ReadBridge(parent,parents,a);bridges[bridgeKey]=b;}if(b==null||b.Birth>birth||b.Birth<a.Root.Birth||!Component(a,b.File,b.Product,b.Vendor))return false;birth=b.Birth;parent=b.Parent;
 }return false;}
 static List<App> Build(Snapshot s,bool bridgesEnabled){
 if(s==null)return new List<App>();var anchors=s.Apps.Select(MakeAnchor).Where(a=>a!=null).ToList();if(anchors.Count==0)return s.Apps;
 var byId=s.Apps.SelectMany(a=>a.Items).ToDictionary(p=>p.Id);var parents=bridgesEnabled?Parents():new Dictionary<int,int>();var bridges=new Dictionary<string,Bridge>(StringComparer.OrdinalIgnoreCase);var claimed=new Dictionary<App,Anchor>();var anchorSet=new HashSet<App>(anchors.Select(a=>a.Source));
 foreach(var app in s.Apps){if(anchorSet.Contains(app)||app.Items.Count==0)continue;var candidates=anchors.Where(a=>app.Items.All(p=>Chain(a,p,byId,parents,bridges,bridgesEnabled))).ToList();if(candidates.Count==1)claimed[app]=candidates[0];}
 var list=new List<App>();foreach(var app in s.Apps){if(claimed.ContainsKey(app))continue;var a=anchors.FirstOrDefault(k=>ReferenceEquals(k.Source,app));if(a==null){list.Add(app);continue;}var children=claimed.Where(z=>ReferenceEquals(z.Value,a)).Select(z=>z.Key).ToList();if(children.Count==0){list.Add(app);continue;}
 var combined=new App{Key=app.Key,Exe=app.File,Name=String.IsNullOrWhiteSpace(a.Root.Product)?app.Name:a.Root.Product};
 combined.Items.AddRange(app.Items);foreach(var c in children)combined.Items.AddRange(c.Items);composites.Add(combined,new Mark());list.Add(combined);}
 return list;
 }
 internal static void Prepare(Snapshot s){if(s==null)return;try{Plan older;if(plans.TryGetValue(s,out older))return;plans.Add(s,new Plan{Apps=Build(s,true)});}catch{try{plans.Add(s,new Plan{Apps=s.Apps});}catch{}}}
 internal static List<App> For(Snapshot s){if(s==null)return new List<App>();Plan p;if(plans.TryGetValue(s,out p))return p.Apps;var result=new Plan{Apps=Build(s,false)};try{plans.Add(s,result);}catch{}return result.Apps;}
 }
}
