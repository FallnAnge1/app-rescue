using System;using System.IO;using System.Linq;using System.Drawing;using System.Threading;using System.Diagnostics;using System.Collections.Generic;using System.Windows.Forms;
namespace AppRescueLab {
 internal static class CleanPolishVerify40 {
  static int n;static void OK(bool b,string s){Console.WriteLine((b?"PASS ":"FAIL ")+s);if(!b)throw new Exception(s);n++;}
  static string Put(string dir,string name,int bytes){Directory.CreateDirectory(dir);var p=Path.Combine(dir,name);File.WriteAllBytes(p,new byte[bytes]);File.SetCreationTimeUtc(p,DateTime.UtcNow.AddDays(-15));File.SetLastWriteTimeUtc(p,DateTime.UtcNow.AddDays(-15));return p;}
  static void Spin(Func<bool> f,int ms=30000){var s=Stopwatch.StartNew();while(s.ElapsedMilliseconds<ms){Application.DoEvents();if(f())return;Thread.Sleep(40);}throw new TimeoutException();}
  static DiskScan Sim(Func<DiskScan> f){return DiskAccess.ExecuteImpersonationFixture(f,()=>DiskCleaner.DeniedScan());}
  static DiskScan Empty(){return new DiskScan{Time=DateTime.Now,Drives=DiskCleaner.ReadDisks()};}
  [STAThread]static int Main(){Console.OutputEncoding=System.Text.Encoding.UTF8;try{
   string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixtures");Directory.CreateDirectory(root);
   var a=Path.Combine(root,"a");var b=Path.Combine(root,"b");var small=Put(a,"small.tmp",100);var big=Put(b,"large.tmp",1300);var original=Put(b,"account.db",6000);
   var scan=Sim(()=>DiskCleaner.ScanFixture(a,"temp",CancellationToken.None));var second=Sim(()=>DiskCleaner.ScanFixture(b,"temp",CancellationToken.None));
   scan.Categories[0].Name="Small";second.Categories[0].Name="Big";scan.Categories.AddRange(second.Categories);
   OK(scan.Count==2&&scan.Bytes==1400,"synthetic safe candidates measured, personal data excluded");
   var dc=Path.Combine(root,"discovery");Directory.CreateDirectory(dc);for(int i=0;i<45;i++)Directory.CreateDirectory(Path.Combine(dc,"Noise"+i.ToString("D2")));
   string cache=Path.Combine(dc,"GPUCache");var idx=Put(cache,"index",100);var block=Put(cache,"data_0",300);var cookies=Put(cache,"Cookies",40000);var linkDir=Path.Combine(dc,"junction");var secret=Path.Combine(dc,@"Documents\Private\Cache");var privateFile=Put(secret,"data_0",700);
   var deep=Sim(()=>DeepDiscovery.Fixture(Empty(),new[]{dc},CancellationToken.None,null,3,10000));
   OK(deep.Deep!=null&&deep.Deep.Findings.Any(x=>Engine.CI.Equals(x.Path,cache)&&x.Count==2&&x.Bytes==400),"prioritized technical leaf observed before large ordinary subtree");
   OK(deep.Deep.Limited&&deep.Deep.PendingDirectories>0&&deep.Deep.LimitReason!=null&&deep.Deep.Seconds>=0,"bounded partial deep scan has explicit cause and pending queue");
   OK(deep.Count==0&&deep.Categories.All(x=>x.Files.Count==0&&x.Roots.All(y=>y.ObserveOnly&&!DiskCleaner.AllowedRoot(y))),"unknown cache remains permanently read-only");
   OK(deep.Deep.Findings.All(x=>!DiskCleaner.Under(x.Path,secret)),"protected directory not observed");
   scan.Categories.AddRange(deep.Categories);scan.Deep=deep.Deep;
   var lines=CleanupPreview.Lines(scan,new[]{second.Categories[0]});OK(lines.Any(x=>x.Contains(big))&&!lines.Any(x=>x.Contains(original))&&lines.Any(x=>x.Contains("本次可选择")),"preview displays exact selected snapshot not personal file");
   OK(lines.Any(x=>x.Contains("系统临时文件")&&x.Contains("不自动清除")),"native system categories clearly separated from candidate totals");
   var native=NativeCleanup.Plan(false);OK(native!=null&&native.Arguments=="/d C:"&&native.FileName.EndsWith(@"\cleanmgr.exe",StringComparison.OrdinalIgnoreCase)&&DiskScope.IsC(native.FileName),"native plan is exact trusted Windows executable and only interactive C drive switch");
   OK(NativeCleanup.Plan(true).FileName=="ms-settings:storagesense","storage settings plan is official URI; test does not launch native tools");
   using(var cts=new CancellationTokenSource()){cts.Cancel();var cancel=Sim(()=>DeepDiscovery.Fixture(Empty(),new[]{dc},cts.Token,null));OK(cancel.Cancelled&&cancel.Count==0&&cancel.Deep.Findings.Count==0,"cancelled scan has no snapshot authority");}
   var known=Empty();known.Categories.AddRange(scan.Categories.Take(2));known.Categories.Add(new DiskCategory{Kind="chrome",Name="known",Drive="C:",ObservedCount=2,ObservedBytes=400,Roots=new List<CleanRoot>{new CleanRoot(cache,"chrome",1,0)}});
   var dedup=Sim(()=>DeepDiscovery.Fixture(known,new[]{dc},CancellationToken.None,null,150,10000));OK(!dedup.Deep.Findings.Any(x=>Engine.CI.Equals(x.Path,cache)),"deep excludes already observed cache roots");
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   using(var f=new Desk{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-22000,-22000)}){
    f.Show();f.NavigateDisk();Application.DoEvents();var p=f.DiskView;p.FixtureImpersonate=true;p.FixtureScanner=t=>{Thread.Sleep(200);return scan;};p.StartScan();
    OK(p.IsBusy&&!p.NativeButton.Enabled&&!p.CleanButton.Enabled&&p.CancelButton.Enabled,"native action disabled during asynchronous scan");
    Spin(()=>!p.IsBusy);OK(p.Grid.Rows.Count==3&&((DiskCategory)p.Grid.Rows[0].Tag).Name=="Big"&&((DiskCategory)p.Grid.Rows[1].Tag).Name=="Small"&&p.Grid.Rows[2].Cells[0].ReadOnly,"actionable first by real bytes then readonly; readonly checkbox disabled");
    OK(p.SelectedCount==0&&!p.CleanButton.Enabled&&p.DiscoveryButton.Enabled&&p.NativeButton.Enabled,"preview, native buttons available without default choice");
        p.FixtureReadOnly=true;p.SelectReady();OK(p.SelectedCount==0,"read only blocked");p.FixtureReadOnly=false;
    p.SelectAllButton.PerformClick();OK(p.SelectedCount==2&&!p.SelectAllButton.Enabled&&!(bool)p.Grid.Rows[2].Cells[0].Value,"select verified only");
    p.Uncheck();p.Grid.Rows[0].Cells[0].Value=true;OK(p.SelectedCount==1&&p.CleanButton.Enabled,"explicit selection only");
    string details="";using(var timer=new System.Windows.Forms.Timer{Interval=60}){timer.Tick+=(o,e)=>{var m=Application.OpenForms.OfType<RescueModal>().FirstOrDefault(x=>x.Visible&&!x.IsConfirmation);if(m==null)return;timer.Stop();details=m.Details.Text;m.CancelAction.PerformClick();};timer.Start();p.DiscoveryButton.PerformClick();timer.Stop();}
    OK(details.Contains(big)&&details.Contains("清理")&&File.Exists(big),"preview click opens read-only dialog with selected exact path, no deletion");
    p.Uncheck();OK(!p.CleanButton.Enabled&&p.SelectedCount==0,"cancel selection leaves candidates unselected");
    f.Size=f.MinimumSize;Application.DoEvents();
    var trip=p.Controls.Cast<Control>().SelectMany(x=>x.Controls.Cast<Control>()).ToList();
    using(var im=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(im,new Rectangle(Point.Empty,im.Size));im.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"clean40-minimum-fixture.png"));}
    f.Close();
   }
   var denied=DiskCleaner.CUnavailable();OK(denied.DiskAccessDenied&&denied.Count==0&&denied.Drives.Count==0,"missing C never falls back to other drives");
   OK(new[]{small,big,original,idx,block,cookies,privateFile}.All(File.Exists),"all non-cleaned synthetic files remain intact; no real file touched");
   Console.WriteLine("PASSED "+n);return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}}
 }
}

