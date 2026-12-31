using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Drawing;using System.Threading;using System.Diagnostics;using System.Reflection;using System.Windows.Forms;
namespace AppRescueLab {
 internal static class ProcessUIVerify39 {
  static int count;const long MB=1048576;
  static void OK(bool b,string msg){Console.WriteLine((b?"PASS ":"FAIL ")+msg);if(!b)throw new Exception(msg);count++;}
  static FieldInfo Field(string name){return typeof(Desk).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);}
  static void Set(Desk d,string name,object v){Field(name).SetValue(d,v);}
  static T Get<T>(Desk d,string name){return (T)Field(name).GetValue(d);}
  static void Spin(Func<bool> f,int ms=60000){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();if(f())return;Thread.Sleep(30);}throw new TimeoutException();}
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
  static void Save(Form f,string name){Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){if(f is RescueModal){bool ok;using(var g=Graphics.FromImage(b)){IntPtr dc=g.GetHdc();try{ok=PrintWindow(f.Handle,dc,2);}finally{g.ReleaseHdc(dc);}}if(!ok)f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));}else f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name));}}
  static Proc P(int pid,long birth,string path,long resident,long priv,bool hung=false){return new Proc{Id=pid,Birth=birth,File=path,Bytes=resident*MB,PrivateBytes=priv<0?-1:priv*MB,Product="Synthetic product",Vendor="Synthetic vendor",Description=Path.GetFileNameWithoutExtension(path),Visible=true,Hung=hung,CanAct=true,Title=""};}
  static App A(string key,params Proc[] ps){var a=new App{Key=key,Exe=ps[0].File,Name=ps[0].Description};a.Items.AddRange(ps);return a;}
  static Snapshot S(params App[] rows){return new Snapshot{Apps=rows.ToList(),Total=16L*1024*MB,Available=8L*1024*MB,Time=DateTime.Now};}
  static string AKey=@"C:\Synthetic\Alpha.exe",BKey=@"C:\Synthetic\Beta.exe";
  static Snapshot Pair(long a,long b,long ap,long bp,bool extra=false,string replacement=null,string origGroup=null){
   var p=P(-901,100,replacement??AKey,a,ap);var q=P(-902,200,BKey,b,bp);
   var ag=A(origGroup??AKey,p);if(extra)ag.Items.Add(P(-903,300,AKey,40,50));
   return S(ag,A(BKey,q));
  }
  static TreeNode Node(Desk d,string key){return d.AppNodes().Single(x=>Engine.CI.Equals(((App)x.Tag).Key,key));}
  static void Quiet(Desk d){Set(d,"overTree",false);Set(d,"interactionUntil",DateTime.MinValue);Set(d,"lastScanRequest",DateTime.UtcNow);}
  [STAThread]static int Main(){Console.OutputEncoding=System.Text.Encoding.UTF8;try{
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var desk=new Desk{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-22000,-22000)}){
    desk.Show();Spin(()=>!Get<bool>(desk,"pending")&&Get<Snapshot>(desk,"current")!=null);Get<System.Windows.Forms.Timer>(desk,"timer").Stop();
    var actual=Get<Snapshot>(desk,"current");OK(actual.Apps.Count>0&&actual.Total>0&&actual.Available>0,"actual Win10 read-only list and physical memory data available");
    OK(actual.Apps.SelectMany(a=>a.Items).Any(p=>p.Bytes>0&&p.PrivateBytes>0),"real native resident and private commit metric reported");Spin(()=>PresentationStore.PendingCount==0&&PresentationStore.IconCount>0,35000);OK(actual.Apps.Any(a=>PresentationStore.HasIcon(a.File)),"actual Windows program icons loaded from verified executable path");Console.WriteLine("REAL visible groups="+actual.Apps.Count+" processes="+actual.Apps.Sum(a=>a.Items.Count)+" privateKnown="+actual.Apps.SelectMany(a=>a.Items).Count(p=>p.PrivateBytes>=0));
    desk.sort.SelectedIndex=1;Save(desk,"actual-resident.png");desk.sort.SelectedIndex=5;Save(desk,"actual-private.png");desk.Navigate(true);desk.filter.SelectedIndex=1;desk.sort.SelectedIndex=0;Application.DoEvents();var wc=desk.AppNodes().Select(n=>(App)n.Tag).FirstOrDefault(a=>a.Items.Any(p=>Engine.CI.Equals(p.Product,"企业微信")&&Engine.CI.Equals(p.Name,"WXWork.exe")));if(wc!=null)Console.WriteLine("REAL WXWORK group size="+wc.Items.Count+" working="+wc.Bytes+" privateCommit="+wc.PrivateBytes+" label="+DisplayOrder.Label(wc));Save(desk,"actual-process-common.png");if(wc!=null){Node(desk,wc.Key).Expand();Save(desk,"actual-process-expanded.png");}
    desk.Navigate(false);desk.filter.SelectedIndex=0;desk.search.Text="";Quiet(desk);desk.Use(Pair(120,90,150,280));desk.sort.SelectedIndex=1;OK(((App)desk.AppNodes().First().Tag).Key==AKey,"resident sort descending");desk.sort.SelectedIndex=5;OK(((App)desk.AppNodes().First().Tag).Key==BKey,"private commit sort uses actual separate metric");
    var header=Get<GridHeader>(desk,"headers");OK((bool)typeof(GridHeader).GetField("privateMetric",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(header),"sort metric header switches to private commit");
    var alphaNode=Node(desk,AKey);alphaNode.Expand();alphaNode.Checked=true;var child=alphaNode.Nodes[0];Set(desk,"overTree",true);string k=((Proc)child.Tag).Key;
    desk.ApplySnapshot(Pair(500,30,600,100),false);
    OK(ReferenceEquals(alphaNode,Node(desk,AKey))&&ReferenceEquals(child,alphaNode.Nodes[0])&&alphaNode.IsExpanded&&child.Checked&&desk.Selected().Count==1&&desk.Selected()[0].P.Key==k,"same shape refresh preserves node, checked child, expansion while interacting");
    OK(((Proc)child.Tag).PrivateBytes==600*MB&&((Proc)child.Tag).Bytes==500*MB&&((App)desk.AppNodes().First().Tag).Key==BKey,"live metric update, no hover reorder");
    desk.ApplySnapshot(Pair(550,30,650,100,true),false);
    OK(alphaNode.Nodes.Count==1&&desk.Selected().Count==1&&desk.Selected()[0].P.PrivateBytes==650*MB&&Get<Snapshot>(desk,"deferred")!=null,"structural arrival deferred; old selected identity metrics refreshed, new child never silently selected");
    desk.ApplySnapshot(Pair(550,30,650,100,false,@"C:\Synthetic\Other\Alpha.exe"),false);
    OK(desk.Selected().Count==0&&!child.Checked&&!desk.trim.Enabled,"same PID birth with changed exact executable path revokes check");
    Quiet(desk);desk.Use(Pair(120,90,150,280));Node(desk,AKey).Checked=true;Set(desk,"overTree",true);
    desk.ApplySnapshot(Pair(120,90,150,280,false,null,AKey+"|different-verified-group"),false);
    OK(desk.Selected().Count==0&&!desk.trim.Enabled,"same PID/path moved to new original group revokes selection (no implicit regroup permission)");
    Quiet(desk);desk.TickRefresh();OK(desk.AppNodes().Any(n=>((App)n.Tag).Key.EndsWith("different-verified-group")),"deferred structure applied when user is idle");
    Quiet(desk);desk.sort.SelectedIndex=1;desk.Use(Pair(100,99,200,200));Quiet(desk);desk.ApplySnapshot(Pair(99,100,200,200),false);OK(((App)desk.AppNodes().First().Tag).Key==AKey,"tiny idle memory oscillation does not shuffle rows");
    Quiet(desk);desk.ApplySnapshot(Pair(90,170,200,200),false);OK(((App)desk.AppNodes().First().Tag).Key==BKey,"large idle ranking change refreshes occupancy sort");
    var missing=P(-904,999,@"C:\Synthetic\unknown.exe",1,-1);OK(A(missing.File,missing).PrivateMemoryText=="—","unknown private commit never displayed as zero");
    var pa=P(-1001,10,@"C:\Synthetic\WXWork.exe",40,80);var pb=P(-1002,20,@"C:\Synthetic\WeChatOCR.exe",20,40);var ps=new List<Pick>{new Pick{AppKey=pa.File,AppName="main",AppPath=pa.File,DisplayKey="visual-work",DisplayName="企业微信",DisplayPath=pa.File,P=pa},new Pick{AppKey=pb.File,AppName="OCR",AppPath=pb.File,DisplayKey="visual-work",DisplayName="企业微信",DisplayPath=pa.File,P=pb}};
    using(var modal=new RescueModal(ps,2)){OK(modal.Details.Text.Contains("企业微信  ·  2 个进程")&&modal.Details.Text.Contains("PID -1001")&&modal.Details.Text.Contains("PID -1002")&&modal.Details.Text.Contains(pb.File)&&modal.AcceptButton==modal.CancelAction,"confirmation shows one visual software, exact original PID/exe and cancel default");OK(modal.Controls.Cast<Control>().SelectMany(AllControls).OfType<Label>().Any(l=>l.Text.Contains("保留 2 个只读")),"pre-confirmation shows unselected readonly component count");modal.StartPosition=FormStartPosition.Manual;modal.Location=new Point(-22000,-22000);modal.Show();Save(modal,"synthetic-confirm-composite.png");modal.Close();}
    var token=new CancellationTokenSource();Set(desk,"busy",true);Set(desk,"operationCancel",token);typeof(Desk).GetMethod("Buttons",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(desk,null);var stop=Get<Button>(desk,"clear");OK(stop.Text=="停止后续"&&stop.Enabled,"busy action exposes explicit stop-following-requests button");stop.PerformClick();OK(token.IsCancellationRequested,"stop cancels only cooperative pending operations");desk.Close();OK(!desk.IsDisposed,"closing while processing does not abandon operation or report");Set(desk,"busy",false);Set(desk,"operationCancel",null);token.Dispose();desk.Close();
   }
   Console.WriteLine("TOTAL "+count);return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}}
  static IEnumerable<Control> AllControls(Control root){yield return root;foreach(Control c in root.Controls)foreach(var child in AllControls(c))yield return child;}
 }
}
