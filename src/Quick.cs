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
        Quiet(desk);
    var demo=new List<App>();
    foreach(string name in new[]{"Large","Small","WXWork","Front","Hung","ReadOnly"}){
      string path=@"C:\Lab\"+name+".exe";
      var p=P(-700-demo.Count,500,path,name=="Small"?199:200,300,name=="Hung");
      p.Visible=name=="Front"||p.Hung;p.CanAct=name!="ReadOnly";
      demo.Add(A(path,p));
    }
    desk.Use(S(demo.ToArray()));desk.quick.PerformClick();
    OK(desk.Selected().Count==1&&desk.Selected()[0].P.Id==-700,"200 MB inclusive, common, small, visible, hung, restricted excluded");
    OK(desk.AppNodes().Any(n=>n.Checked&&n.IsExpanded&&n.IsVisible),"selected group visible");desk.Size=desk.MinimumSize;Save(desk,"quick.png");
    desk.Navigate(true);desk.quick.PerformClick();
    OK(desk.AppNodes().Single().IsExpanded&&desk.Selected().Count==0&&!desk.end.Enabled,"locate only hung without selection");
    desk.quick.PerformClick();OK(desk.AppNodes().Count()==6,"reset hung filter");
    desk.Navigate(false);desk.search.Text="Small";desk.quick.PerformClick();OK(desk.Selected().Count==0,"respect search");
    desk.Close();
   }
   Console.WriteLine("QUICK PASS");return 0;}catch(Exception e){Console.WriteLine(e);return 1;}} }}

