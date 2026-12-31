using System;using System.IO;using System.Linq;using System.Threading;using System.Drawing;using System.Collections.Generic;using System.Windows.Forms;
namespace AppRescueLab {class Test44 {
 static int n;
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);n++;}
 static string Put(string root,string sub,int days){
  string path=Path.Combine(root,sub);Directory.CreateDirectory(Path.GetDirectoryName(path));
  File.WriteAllText(path,"test");File.SetCreationTimeUtc(path,DateTime.UtcNow.AddDays(-days));File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddDays(-days));return path;
 }
 static void Wait(DiskPage p){var until=DateTime.UtcNow.AddSeconds(10);do{Application.DoEvents();Thread.Sleep(20);}while(p.IsBusy&&DateTime.UtcNow<until);Check(!p.IsBusy,"scan completed");}
 [STAThread]static void Main(){try{Run();}catch(Exception e){Console.WriteLine("FAIL "+e.Message+" "+e.StackTrace);Environment.ExitCode=1;}}
 static void Run(){
 Application.EnableVisualStyles();
 string sandbox=Path.Combine(Environment.GetEnvironmentVariable("APPRESCUE_TEST_VOLUME"),"work","多账号 资料");
 foreach(var layout in new[]{"WXWork","WeChat Files","xwechat_files"}){
 string wx=ChatMedia.FixtureRoot=Path.Combine(sandbox,layout);
 string acct=Path.Combine(wx,layout=="WXWork"?"1234567890123456":"wxid_abcdefgh");
 Directory.CreateDirectory(Path.Combine(acct,layout=="WXWork"?"Data":layout=="WeChat Files"?"Msg":"db_storage"));
 string root=Path.Combine(acct,layout=="WXWork"?"Cache":layout=="WeChat Files"?"FileStorage":"msg");
 var old=Put(root,@"Image\2025-01\pic.jpg",120);
 var fresh=Put(root,@"Image\2025-01\new.png",89);
 var changed=Put(root,@"Image\2025-01\changed.png",120);
 var locked=Put(root,@"Image\2025-01\locked.png",120);
 var video=Put(root,@"Video\2025-01\clip.mp4",91);
 var doc=Put(root,@"File\2025-01\sheet.xlsx",100);
 var modern=Put(root,@"attach\0123456789abcdef\2025-01\Img\image.png",100);
 var recent=Put(root,@"File\2025-01\recent.pdf",140);File.SetLastWriteTimeUtc(recent,DateTime.UtcNow.AddDays(-1));
 var safe=new[]{Put(root,@"File\login.txt",120),Put(root,@"File\msg.db",120),Put(root,@"File\a.exe",120),Put(root,@"Image\2025-01\secret.pdf",120),Put(root,@"Data\a.docx",120)};
 Func<List<Batch42>> scan=()=>DiskAccess.Execute(()=>{using(ChatDrives.Enter(true))return DiskCleaner.ChatRows43(wx,new DiskScan(),CancellationToken.None);},()=>null);
 ChatMedia.FixtureClosed=false;var running=scan();Check(running.Count>0&&running.All(b=>b.Active),layout+" running");ChatMedia.FixtureClosed=true;
 var rows=scan();
 var ordinary=new DiskScan();DiskCleaner.Merge43(ordinary,rows,false);Check(ordinary.Count==0,layout+" ordinary excludes chat");
 var deep=new DiskScan{Drives=DiskCleaner.ReadDisks(),Deep=new DeepReport()}; DiskAccess.Execute(()=>{
  Check(DiskCleaner.Canonical(wx)==null,"other drives blocked outside chat");
  using(ChatDrives.Enter(true)){
   Check(!DiskScope.IsC(wx)&&DiskCleaner.Canonical(wx)!=null,"C-only cache guard");
   Check(ProtectedData.Resolve44(root).Contains(wx)&&ProtectedData.Resolve44(sandbox).Contains(wx),"account and parent manual lookup");
   Check(ProtectedData.Resolve44(@"\\example\share\WXWork").Count==0,"network excluded");
   if(layout=="WXWork"){
    ProtectedData.Locate44(deep,CancellationToken.None,null,null);
    Check(deep.ChatPaths44.Contains(wx),"automatic fixed disk lookup");
    deep.ChatPaths44.Clear();
   }
   deep.ChatPaths44.Add(wx);if(!deep.ChatDrives44.Contains("D:"))deep.ChatDrives44.Add("D:");
  }
  Check(DiskCleaner.Canonical(wx)==null,"scope reset");
  return true;
 },()=>false);
 DiskCleaner.Merge43(deep,rows,true);
 deep.Categories.Add(new DiskCategory{Name="foreign",Drive="D:",Kind="temp"});
 DiskScope.FilterSnapshot(deep);
 Check(deep.Categories.Count==3&&deep.Categories.All(c=>c.Drive=="D:"&&c.ChatOnly44),"only verified chat rows retained");
 Console.WriteLine(String.Join(" ",deep.Categories.Select(c=>c.Name+" "+c.Files.Count)));
 Check(deep.Count==6&&deep.Categories.Count==3,layout+" date, type, allowlist");
 var choice=new DiskSelection(deep.Categories);Check(DiskCleaner.Clean(choice,CancellationToken.None).Deleted==0,"requires extra approval");
 if(layout=="WXWork"){
 using(var form=new Desk{ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-20000,-20000)}){
  form.Show();form.NavigateDisk();var p=form.DiskView;p.FixtureImpersonate=true;p.FixtureScanner=t=>ordinary;p.FixtureDeepScanner=(t,x)=>deep;
  p.ScanButton.PerformClick();Wait(p);Check(p.Grid.Rows.Count==0&&p.ScanButton.Text=="普通清理","ordinary UI");
  p.DeepButton.PerformClick();Wait(p);Check(p.Grid.Rows.Count==3&&p.SelectedCount==0&&p.DeepButton.Text=="深度清理","deep UI");
  Check(p.Locations44.Enabled&&p.PickFolder44.Enabled&&p.Grid.Rows.Cast<DataGridViewRow>().All(r=>(string)r.Cells[2].Value=="D:"),"location menu and drive labels");p.SelectReady();Check(p.SelectedCount==0,"bulk excludes chat");
  p.Grid.Rows[0].Cells[0].Value=true;Check(p.SelectedCount>0,"manual selection");
  form.Size=form.MinimumSize;Application.DoEvents();using(var img=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("preview44.png");}
  for(int stop=1;stop<=2;stop++){
   int count=0;bool valid=true;
   using(var timer=new System.Windows.Forms.Timer{Interval=90}){
    timer.Tick+=(o,e)=>{
     var sub=Application.OpenForms.Cast<Form>().FirstOrDefault(w=>w.Text.StartsWith("第 "));if(sub==null)return;
     count++;valid&=sub.AcceptButton==sub.CancelButton;
     if(count==2){var yes=sub.Controls.OfType<Button>().First(x=>x.DialogResult==DialogResult.Yes);valid&=!yes.Enabled;sub.Controls.OfType<CheckBox>().Single().Checked=true;valid&=yes.Enabled;}
     if(count>=stop){timer.Stop();sub.DialogResult=DialogResult.Cancel;}else sub.DialogResult=DialogResult.OK;
    };
    timer.Start();p.CleanButton.PerformClick();timer.Stop();
   }
   Check(count==stop&&valid&&File.Exists(old)&&p.SelectedCount>0,"cancel confirmation "+stop);
  }
  p.Uncheck();
  var extra=Path.Combine(wx,@"2345678901234567");
  Directory.CreateDirectory(Path.Combine(extra,"Data"));
  Put(extra,@"Cache\Image\2025-01\a.png",130);
  var both=new DiskScan();DiskCleaner.Merge43(both,scan(),true);
  Check(both.Categories.Count==4&&both.Categories.Select(c=>c.Name).Distinct().Count()==4,"independent accounts");
  form.Close();
 }}
 choice.ConfirmedChat=true;
 ChatMedia.FixtureClosed=false;Check(DiskCleaner.Clean(choice,CancellationToken.None).Deleted==0,"app restart");ChatMedia.FixtureClosed=true;
 Check(DiskCleaner.Clean(choice,new CancellationToken(true)).Deleted==0,"cancel");
 File.AppendAllText(changed,"changed");
 using(var l=File.Open(locked,FileMode.Open,FileAccess.Read,FileShare.None)){var result=DiskCleaner.Clean(choice,CancellationToken.None);Check(result.Deleted==4&&result.Skipped==2,"verified result");}
 Check(new[]{old,video,doc,modern}.All(p=>!File.Exists(p)),"eligible deleted");
 Check(new[]{changed,locked,fresh,recent}.Concat(safe).All(File.Exists),"locked changed new and protected retained");
 }
 string owner;
 foreach(string profile in new[]{@"C:\Users\小林\AppData\Local",@"C:\Users\Work User 02\Roaming",@"C:\自定义目录\软件配置"}){
  Check(DiskCleaner.IdentifyIn42(profile+@"\Google\Chrome\User Data\Default\Cache",new[]{profile},out owner)=="chrome","dynamic local profile");
  Check(DiskCleaner.IdentifyIn42(profile+@"2\Google\Chrome\User Data\Default\Cache",new[]{profile},out owner)==null,"adjacent profile excluded");
 }
 Check(DiskCleaner.Resolve42("sample-app（目录）",new Dictionary<string,string>{{"sampleapp","Sample App"}})=="Sample App（推测）","dynamic installed product");
 Console.WriteLine("TOTAL "+n);
 }}}


