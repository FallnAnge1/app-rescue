using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AppRescueLab {
 internal sealed class DiskGauge:Panel {
  readonly DiskSpace disk;
  internal DiskGauge(DiskSpace d){disk=d;DoubleBuffered=true;BackColor=Skin.Card;Margin=new Padding(0,0,11,1);Height=97;Width=236;SetStyle(ControlStyles.ResizeRedraw,true);}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);
   var r=new Rectangle(1,1,Width-3,Height-3);Skin.Fill(g,r,u(9),Skin.Faint);Skin.Outline(g,r,u(9),Skin.Line);
   string root=disk.Drive.TrimEnd('\\');var icon=new Rectangle(u(13),u(9),u(22),u(22));Skin.Glyph(g,icon,"disk",Skin.Blue);
   using(var font=Skin.F(12,FontStyle.Bold))TextRenderer.DrawText(g,"本地磁盘 "+root,font,new Rectangle(u(42),u(5),Width-u(46),u(32)),Skin.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   using(var font=Skin.F(10))TextRenderer.DrawText(g,DiskCleaner.Fmt(disk.Available)+" 可用 / "+DiskCleaner.Fmt(disk.Total),font,new Rectangle(u(13),u(36),Width-u(26),u(24)),Skin.Sub,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   var track=new Rectangle(u(13),u(74),Math.Max(1,Width-u(26)),u(6));double ratio=disk.Total<=0?0:Math.Max(0,Math.Min(1,1.0-disk.Available/(double)disk.Total));Skin.Fill(g,track,u(3),Skin.Line);
   int w=(int)(track.Width*ratio);if(w>0)Skin.Fill(g,new Rectangle(track.X,track.Y,w,track.Height),u(3),ratio>.92?Skin.Red:Skin.Blue);
  }
 }
 internal sealed class DiskMeasure:Panel {
  readonly string title,value,detail;readonly Color tint;
  internal DiskMeasure(string t,string v,string d,Color c){title=t;value=v;detail=d;tint=c;DoubleBuffered=true;BackColor=Skin.Card;Margin=new Padding(0,0,11,1);Height=97;Width=236;SetStyle(ControlStyles.ResizeRedraw,true);}
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);
   var r=new Rectangle(1,1,Width-3,Height-3);Skin.Fill(g,r,u(9),Skin.Faint);Skin.Outline(g,r,u(9),Skin.Line);
   using(var b=new SolidBrush(tint))g.FillEllipse(b,u(13),u(20),u(8),u(8));
   using(var f=Skin.F(10.5f,FontStyle.Bold))TextRenderer.DrawText(g,title,f,new Rectangle(u(29),u(8),Width-u(39),u(28)),Skin.Ink,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   using(var f=Skin.F(17,FontStyle.Bold))TextRenderer.DrawText(g,value,f,new Rectangle(u(13),u(35),Width-u(26),u(32)),tint,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   using(var f=Skin.F(9))TextRenderer.DrawText(g,detail,f,new Rectangle(u(13),u(69),Width-u(26),u(21)),Skin.Sub,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
  }
 }
 internal sealed class DiskPage:Panel {
  readonly Label state=new Label(),subtitle=new Label(),summary=new Label(),message=new Label(),listInfo=new Label(),driveInfo=new Label();
  readonly FlowLayoutPanel driveStrip=new FlowLayoutPanel();
  internal readonly DataGridView Grid=new DataGridView();
  internal readonly StyledButton SelectAllButton,ScanButton,DeepButton,CancelButton,ClearButton,CleanButton,RecordButton,DiscoveryButton,MoreButton;
  internal readonly ToolStripMenuItem StorageButton,NativeButton,ChatButton,PickFolder44,Locations44,ResetFolders44;
  readonly HashSet<string> manual44=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  readonly ContextMenuStrip more=new ContextMenuStrip();
  bool diskAvailable=true;
  CancellationTokenSource work;
  bool busy,cleaning,rendering,shown;internal bool LastDeep;
  DiskScan scan;DiskResult last;
  internal event Action BusyChanged;
  internal bool IsBusy{get{return busy;}}
  internal DiskScan Current{get{return scan;}}
  internal DiskResult Last{get{return last;}}
#if RESCUE_TEST
  internal Func<CancellationToken,DiskScan> FixtureScanner;
  internal Func<CancellationToken,Action<string>,DiskScan> FixtureDeepScanner;
  internal bool FixtureReadOnly,FixtureImpersonate;
#endif
  internal bool AdministratorDisplay{get{
#if RESCUE_TEST
   if(FixtureImpersonate)return true;
#endif
   return PrivilegePolicy.Self.Admin;
  }}
  internal bool ReadOnlyMode{get{
#if RESCUE_TEST
   if(FixtureReadOnly)return true;
#endif
   return !diskAvailable||(scan!=null&&scan.DiskAccessDenied);
  }}
  static Label L(string text,float size,Color c,bool bold=false){
   return new Label{Text=text,Font=Skin.F(size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=c,Dock=DockStyle.Fill,Margin=Padding.Empty,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
  }
  static void SetLabel(Label l,string text,float size,Color c,bool bold=false){
   l.Text=text;l.Font=Skin.F(size,bold?FontStyle.Bold:FontStyle.Regular);l.ForeColor=c;l.Dock=DockStyle.Fill;l.Margin=Padding.Empty;l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;
  }
  static StyledButton B(string text,Color b,Color f,Color line,string glyph=""){return new StyledButton(text,b,f,line,glyph){Dock=DockStyle.Fill,Margin=new Padding(0,2,0,2)};}
  internal DiskPage(){
   Dock=DockStyle.Fill;BackColor=Skin.Canvas;Margin=Padding.Empty;
   var shell=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(25,19,25,11),Margin=Padding.Empty,ColumnCount=1,RowCount=5,BackColor=Skin.Canvas};Controls.Add(shell);
   shell.RowStyles.Add(new RowStyle(SizeType.Absolute,79));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,155));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,106));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,28));
   var head=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=2};head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,160));head.RowStyles.Add(new RowStyle(SizeType.Absolute,45));head.RowStyles.Add(new RowStyle(SizeType.Percent,100));head.Controls.Add(L("硬盘清理",26,Skin.Ink,true),0,0);
   SetLabel(subtitle,"深度清理自动查找各盘微信、企微满 90 天的聊天资料。",10,Skin.Sub);head.Controls.Add(subtitle,0,1);SetLabel(state,"● 仅本地扫描",9.5f,Skin.Green,true);state.TextAlign=ContentAlignment.MiddleRight;head.Controls.Add(state,1,0);shell.Controls.Add(head,0,0);
   var hero=new Surface{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,10),Padding=new Padding(15,8,15,9)};var diskLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,BackColor=Skin.Card};diskLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,29));diskLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   var diskHead=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};diskHead.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,110));diskHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));diskHead.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,119));diskHead.Controls.Add(L("磁盘空间",13,Skin.Ink,true),0,0);SetLabel(driveInfo,"正在读取磁盘…",9,Skin.Sub);driveInfo.TextAlign=ContentAlignment.MiddleRight;driveInfo.Padding=new Padding(0,0,8,0);diskHead.Controls.Add(driveInfo,1,0);MoreButton=B("更多工具 ▾",Skin.Card,Skin.Blue,Skin.Line);
   StorageButton=new ToolStripMenuItem("Windows 存储设置");NativeButton=new ToolStripMenuItem("Windows 磁盘清理");ChatButton=new ToolStripMenuItem("旧版隔离区 · 恢复与管理");
   PickFolder44=new ToolStripMenuItem("添加聊天目录并深度扫描…");
   Locations44=new ToolStripMenuItem("查看已识别的聊天位置");
   ResetFolders44=new ToolStripMenuItem("清空本次手动目录");
   PickFolder44.Click+=(o,e)=>ChooseFolder44();
   Locations44.Click+=(o,e)=>{if(scan!=null&&scan.ChatMode)using(var dlg=new RescueModal(LocationsText44(scan),"聊天存储位置"))dlg.ShowDialog(FindForm());};
   ResetFolders44.Click+=(o,e)=>{if(!busy){manual44.Clear();StartScan(true);}};
   more.Items.AddRange(new ToolStripItem[]{PickFolder44,Locations44,ResetFolders44,new ToolStripSeparator(),StorageButton,NativeButton,ChatButton});more.Font=Skin.F(10);
   StorageButton.Click+=(o,e)=>{if(!busy&&!NativeCleanup.Open(true))message.Text="请从 Windows 设置打开存储管理。";};
   NativeButton.Click+=(o,e)=>{if(!busy&&!NativeCleanup.Open(false))message.Text="请从 Windows 设置打开磁盘清理。";};
   ChatButton.Click+=(o,e)=>{if(busy)return;using(var dialog=new ChatMediaDialog())dialog.ShowDialog(FindForm());};
   MoreButton.Click+=(o,e)=>more.Show(MoreButton,new Point(MoreButton.Width,MoreButton.Height),ToolStripDropDownDirection.BelowLeft);
   diskHead.Controls.Add(MoreButton,2,0);diskLayout.Controls.Add(diskHead,0,0);
   driveStrip.Dock=DockStyle.Fill;driveStrip.BackColor=Skin.Card;driveStrip.Margin=Padding.Empty;driveStrip.Padding=Padding.Empty;driveStrip.AutoScroll=false;driveStrip.WrapContents=false;driveStrip.FlowDirection=FlowDirection.LeftToRight;driveStrip.SizeChanged+=(o,e)=>FitDriveStrip();diskLayout.Controls.Add(driveStrip,0,1);hero.Controls.Add(diskLayout);shell.Controls.Add(hero,0,1);
   var listOuter=new Surface{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(15,8,15,10)};
   var list=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=Padding.Empty,BackColor=Skin.Card};list.RowStyles.Add(new RowStyle(SizeType.Absolute,43));list.RowStyles.Add(new RowStyle(SizeType.Percent,100));list.RowStyles.Add(new RowStyle(SizeType.Absolute,29));
   var tools=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=Padding.Empty,Padding=new Padding(0,0,0,5)};tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,78));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,105));tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,119));tools.Controls.Add(L("存储清理项",13,Skin.Ink,true),0,0);SetLabel(listInfo,"点击扫描查看候选项目",9.5f,Skin.Sub);listInfo.TextAlign=ContentAlignment.MiddleRight;listInfo.Padding=new Padding(0,0,8,0);tools.Controls.Add(listInfo,1,0);
   CancelButton=B("取消任务",Skin.Card,Skin.Sub,Skin.Line);CancelButton.Margin=new Padding(0,2,7,2);tools.Controls.Add(CancelButton,2,0);ScanButton=B("普通清理",Skin.Blue,Color.White,Skin.Blue,"refresh");ScanButton.Margin=new Padding(0,2,7,2);tools.Controls.Add(ScanButton,3,0);DeepButton=B("深度清理",Skin.Card,Skin.Blue,Skin.Line,"refresh");DeepButton.AccessibleName="深度清理 · 含满 90 天的聊天资料";tools.Controls.Add(DeepButton,4,0);list.Controls.Add(tools,0,0);
   SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Grid.Dock=DockStyle.Fill;Grid.Margin=Padding.Empty;Grid.BackgroundColor=Skin.Card;Grid.BorderStyle=BorderStyle.None;Grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;Grid.GridColor=Skin.Line;Grid.EnableHeadersVisualStyles=false;Grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;Grid.RowHeadersVisible=false;Grid.AllowUserToAddRows=false;Grid.AllowUserToDeleteRows=false;Grid.AllowUserToResizeRows=false;Grid.AllowUserToResizeColumns=false;Grid.AllowUserToOrderColumns=false;Grid.MultiSelect=false;Grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;Grid.AutoGenerateColumns=false;Grid.ColumnHeadersHeight=34;Grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;Grid.RowTemplate.Height=42;Grid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Skin.Card,ForeColor=Skin.Ink,SelectionBackColor=Skin.BlueBg,SelectionForeColor=Skin.Ink,Font=Skin.F(10),Padding=new Padding(3,0,3,0)};Grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Skin.Faint,ForeColor=Skin.Sub,Font=Skin.F(9.5f),SelectionBackColor=Skin.Faint,SelectionForeColor=Skin.Sub,Alignment=DataGridViewContentAlignment.MiddleLeft,Padding=new Padding(3,0,3,0)};
   Grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="",Width=40,MinimumWidth=35,ThreeState=false,FlatStyle=FlatStyle.Standard,SortMode=DataGridViewColumnSortMode.NotSortable});
   Col("项目类别",180,true);Col("磁盘",57,false);Col("文件数",73,false);Col("检测占用",100,false);Col("本次可清理",100,false);Col("状态",185,true);
   Grid.CurrentCellDirtyStateChanged+=(o,e)=>{if(Grid.IsCurrentCellDirty)Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
   Grid.CellValueChanged+=(o,e)=>{if(!rendering&&e.RowIndex>=0&&e.ColumnIndex==0)Buttons();};
   Grid.DataError+=(o,e)=>{e.ThrowException=false;};
   Grid.CellPainting+=(o,e)=>{if(e.RowIndex<0||e.ColumnIndex!=0)return;var c=Grid.Rows[e.RowIndex].Tag as DiskCategory;if(c!=null&&c.Files.Count>0&&!c.Running&&!ReadOnlyMode)return;e.PaintBackground(e.CellBounds,true);int x=e.CellBounds.Left+e.CellBounds.Width/2,y=e.CellBounds.Top+e.CellBounds.Height/2;using(var p=new Pen(Skin.Line,2))e.Graphics.DrawLine(p,x-5,y,x+5,y);e.Handled=true;};
   list.Controls.Add(Grid,0,1);
   list.Controls.Add(L("双击可清理行查看文件。聊天资料须单独勾选，文字记录请在微信或企业微信内管理。",9,Skin.Sub),0,2);listOuter.Controls.Add(list);shell.Controls.Add(listOuter,0,2);
   var action=new Surface{Dock=DockStyle.Fill,Margin=new Padding(0,10,0,0),Padding=new Padding(16,6,16,10)};var ac=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=2,BackColor=Skin.Card};ac.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));ac.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,286));ac.RowStyles.Add(new RowStyle(SizeType.Percent,56));ac.RowStyles.Add(new RowStyle(SizeType.Percent,44));SetLabel(summary,"未选择清理项",12,Skin.Ink,true);SetLabel(message,"先扫描，再勾选。请提前备份重要附件。",9.5f,Skin.Sub);ac.Controls.Add(summary,0,0);ac.Controls.Add(message,0,1);
   var actionTools=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1};actionTools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,101));actionTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));ClearButton=B("取消选择",Skin.Card,Skin.Sub,Skin.Line);ClearButton.Margin=new Padding(0,2,9,2);CleanButton=B("清理选中",Skin.Blue,Color.White,Skin.Blue,"trash");actionTools.Controls.Add(ClearButton,0,0);actionTools.Controls.Add(CleanButton,1,0);ac.Controls.Add(actionTools,1,0);var detailTools=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=3,RowCount=1};detailTools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));detailTools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));detailTools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));DiscoveryButton=B("清理预览",Skin.Card,Skin.Blue,Skin.Card);DiscoveryButton.AccessibleName="查看扫描详情与已选文件预览（不执行清理）";RecordButton=B("清理记录",Skin.Card,Skin.Sub,Skin.Card);SelectAllButton=B("全选缓存",Skin.Card,Skin.Blue,Skin.Card);SelectAllButton.Click+=(o,e)=>SelectReady();detailTools.Controls.Add(SelectAllButton,0,0);detailTools.Controls.Add(DiscoveryButton,1,0);detailTools.Controls.Add(RecordButton,2,0);ac.Controls.Add(detailTools,1,1);action.Controls.Add(ac);shell.Controls.Add(action,0,3);
   shell.Controls.Add(L("普通清理仅查 C 盘  ·  深度清理自动查找各本地固定盘的聊天资料  ·  更多工具可添加目录",9,Skin.Sub),0,4);
   Grid.CellDoubleClick+=(o,e)=>{if(busy||e.RowIndex<0||e.ColumnIndex==0)return;var c=Grid.Rows[e.RowIndex].Tag as DiskCategory;if(c!=null&&c.Files.Count>0)Review43.ShowFiles(FindForm(),c.Files,c.Name,false);};ScanButton.Click+=(o,e)=>StartScan();DeepButton.Click+=(o,e)=>StartScan(true);DiscoveryButton.Click+=(o,e)=>{if(scan!=null&&!scan.Cancelled&&!scan.DiskAccessDenied)using(var m=new RescueModal(CleanupPreview.Lines(scan,Checked()),"清理预览及扫描详情"))m.ShowDialog(FindForm());};CancelButton.Click+=(o,e)=>CancelWork();CleanButton.Click+=(o,e)=>ConfirmAndClean();ClearButton.Click+=(o,e)=>Uncheck();RecordButton.Click+=(o,e)=>{if(last!=null)using(var m=new RescueModal(last.Report()))m.ShowDialog(FindForm());};Buttons();
   shell.SizeChanged+=(o,e)=>{if(shell.Height<640){shell.RowStyles[0].Height=67;shell.RowStyles[1].Height=155;shell.RowStyles[3].Height=96;}else{shell.RowStyles[0].Height=79;shell.RowStyles[1].Height=155;shell.RowStyles[3].Height=106;}};
  }
  static List<string> LocationsText44(DiskScan s){
   var lines=new List<string>{"本地固定磁盘  "+String.Join("  ",s.ChatDrives44),"识别到 "+s.ChatPaths44.Count+" 个数据目录 · 仅处理创建与修改时间均满 90 天的聊天资料。"};
   foreach(var root in s.ChatPaths44)lines.Add(root);
   foreach(var g in s.Categories.Where(c=>c.ChatOnly44).GroupBy(c=>c.Drive)){
    lines.Add(g.Key+"  聊天资料占用 "+DiskCleaner.Fmt(g.Sum(c=>c.DisplayBytes))+" · 可选 "+DiskCleaner.Fmt(g.Sum(c=>c.Bytes)));
    lines.AddRange(g.Select(c=>c.Name+"  ·  "+c.Status+"  ·  "+DiskCleaner.Fmt(c.Bytes)));
   }
   lines.Add("自定义位置可通过「更多工具 → 添加聊天目录并深度扫描」补充。本次手动选择保留到程序关闭。");
   return lines;
  }
  async void ChooseFolder44(){
   if(busy)return;
   string selected;
   using(var dialog=new FolderBrowserDialog{Description="选择本地的 WXWork、WeChat Files、xwechat_files 目录，或其上一级文件夹。",ShowNewFolderButton=false,RootFolder=Environment.SpecialFolder.Desktop}){
    if(dialog.ShowDialog(FindForm())!=DialogResult.OK)return;
    selected=dialog.SelectedPath;
   }
   if(busy)return;
   Busy(true);message.Text="正在核验聊天目录…";
   List<string> paths=null;
   try{paths=await Task.Run(()=>DiskAccess.Execute(()=>{using(ChatDrives.Enter(true))return ProtectedData.Resolve44(selected);},()=>new List<string>()));}
   catch(Exception){paths=null;}
   finally{if(!IsDisposed)Busy(false);}
   if(IsDisposed||Disposing)return;
   if(paths==null||paths.Count==0){message.Text="请选择本地磁盘中包含当前用户账号资料的微信或企微目录。";return;}
   foreach(var path in paths)manual44.Add(path);
   StartScan(true);
  }
  void Col(string name,int width,bool stretch){Grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=name,Width=width,MinimumWidth=stretch?112:width,ReadOnly=true,AutoSizeMode=stretch?DataGridViewAutoSizeColumnMode.Fill:DataGridViewAutoSizeColumnMode.None,FillWeight=width,SortMode=DataGridViewColumnSortMode.NotSortable});}
  void Ui(Action f){try{if(!IsDisposed&&!Disposing&&IsHandleCreated)BeginInvoke((MethodInvoker)delegate{if(!IsDisposed&&!Disposing)f();});}catch(InvalidOperationException){}}
  internal void Open(){if(shown)return;shown=true;diskAvailable=DiskAccess.Available;Buttons();subtitle.Text=AdministratorDisplay?"深度清理自动查找各盘微信、企微满 90 天的聊天资料。":"深度清理自动查找各盘微信、企微满 90 天的聊天资料。";if(ReadOnlyMode){state.Text="● 磁盘权限未核验";message.Text="暂未核验同一桌面账户的普通权限，请重试扫描。不会使用高权限删除。";}else if(!String.IsNullOrEmpty(LaunchPolicy.StartupNotice))message.Text=LaunchPolicy.StartupNotice;Task.Run(()=>DiskAccess.Execute(()=>DiskCleaner.ReadDisks(),()=>new List<DiskSpace>())).ContinueWith(t=>Ui(delegate{if(t.Status==TaskStatus.RanToCompletion&&scan==null&&!busy)SetDrives(t.Result);}));}
  void FitDriveStrip(){int w=Math.Max(170,Math.Min(266,(driveStrip.ClientSize.Width-36)/3));foreach(Control c in driveStrip.Controls)if(c.Width!=w)c.Width=w;} void SetDrives(IEnumerable<DiskSpace> drives,DiskScan data=null){
   driveStrip.SuspendLayout();try{foreach(Control c in driveStrip.Controls.Cast<Control>().ToArray())c.Dispose();driveStrip.Controls.Clear();var list=drives.Where(d=>DiskScope.HasPrefix(d.Drive)).ToList();int w=Math.Max(170,Math.Min(266,(driveStrip.ClientSize.Width-36)/3));foreach(var disk in list)driveStrip.Controls.Add(new DiskGauge(disk){Width=w});if(list.Count>0){bool ready=data!=null&&!data.Cancelled&&!data.DiskAccessDenied;driveStrip.Controls.Add(new DiskMeasure("本次可清理",ready?DiskCleaner.Fmt(data.Bytes):"—",ready?data.Count+" 个可选文件":"扫描后核验",Skin.Green){Width=w});driveStrip.Controls.Add(new DiskMeasure("已检测占用",ready?DiskCleaner.Fmt(data.ObservedBytes):"—",ready?"逻辑大小 · 非全部垃圾":"含只读与保护资料",Skin.Blue){Width=w});}driveInfo.Text=list.Count==0?"C盘不可访问 · 未扫描其他盘":data!=null&&data.ChatMode?"聊天扫描 "+String.Join("  ",data.ChatDrives44)+" · "+data.ChatPaths44.Count+" 个位置":"应用缓存 · C 盘";}finally{driveStrip.ResumeLayout();}
  }
  void Busy(bool on,bool deleting=false){busy=on;cleaning=on&&deleting;Buttons();if(BusyChanged!=null)BusyChanged();}
  List<DiskCategory> Checked(){var result=new List<DiskCategory>();foreach(DataGridViewRow r in Grid.Rows){var c=r.Tag as DiskCategory;if(!ReadOnlyMode&&c!=null&&!c.Running&&c.Files.Count>0&&r.Cells[0].Value is bool&&(bool)r.Cells[0].Value)result.Add(c);}return result;}
  internal int SelectedCount{get{return Checked().Sum(x=>x.Files.Count);}}
  void Buttons(){PickFolder44.Enabled=!busy;Locations44.Enabled=!busy&&scan!=null&&scan.ChatMode&&!scan.Cancelled;ResetFolders44.Enabled=!busy&&manual44.Count>0;var selected=Checked();int count=selected.Sum(x=>x.Files.Count);long bytes=selected.Sum(x=>x.Bytes);summary.Text=count==0?"未选择清理项":"已选 "+selected.Count+" 类 / "+count+" 个文件  ·  "+DiskCleaner.Fmt(bytes);ScanButton.Enabled=DeepButton.Enabled=ChatButton.Enabled=!busy;DiscoveryButton.Enabled=!busy&&scan!=null&&!scan.Cancelled&&!scan.DiskAccessDenied;MoreButton.Enabled=StorageButton.Enabled=NativeButton.Enabled=!busy;CancelButton.Enabled=busy&&work!=null&&!work.IsCancellationRequested;SelectAllButton.Enabled=!busy&&!ReadOnlyMode&&scan!=null&&!scan.Cancelled&&!scan.DiskAccessDenied&&Grid.Rows.Cast<DataGridViewRow>().Any(r=>!r.Cells[0].ReadOnly&&!IsChat(r.Tag as DiskCategory)&&!Object.Equals(r.Cells[0].Value,true));ClearButton.Enabled=!busy&&count>0;CleanButton.Enabled=!ReadOnlyMode&&!busy&&count>0&&scan!=null&&!scan.Cancelled;RecordButton.Enabled=!busy&&last!=null;Grid.Enabled=!busy;}
  static bool IsChat(DiskCategory c){return c!=null&&c.Files.Any(f=>f.Extra!=null&&f.Extra.Chat);}
  internal void SelectReady(){
   if(busy||ReadOnlyMode||scan==null||scan.Cancelled||scan.DiskAccessDenied)return;
   Grid.EndEdit();rendering=true;
   try{
    foreach(DataGridViewRow row in Grid.Rows){
     var c=row.Tag as DiskCategory;
     if(IsChat(c))continue;row.Cells[0].Value=!row.Cells[0].ReadOnly&&c!=null&&!c.Running&&c.Files.Count>0;
    }
   }finally{rendering=false;Buttons();}
  }
  internal void Uncheck(){rendering=true;try{foreach(DataGridViewRow r in Grid.Rows)r.Cells[0].Value=false;}finally{rendering=false;}Buttons();}
  internal void CancelWork(){if(work==null||!busy)return;work.Cancel();state.Text="● 正在取消";state.ForeColor=Skin.Sub;message.Text=cleaning?"正在停止；已完成的删除不会撤销。":"正在取消扫描，不会删除任何文件。";Buttons();}
  internal void StartScan(){StartScan(false);}
  internal void StartScan(bool deep){
   if(busy)return;LastDeep=deep;ScanButton.HighlightMode(!deep);DeepButton.HighlightMode(deep);if(scan!=null)SetDrives(scan.Drives);diskAvailable=DiskAccess.Available;scan=null;Grid.Rows.Clear();state.Text=deep?"● 深度扫描中":"● 正在扫描";state.ForeColor=Skin.Blue;listInfo.Text=deep?"正在核验…":"正在核验安全路径…";message.Text=deep?"正在查找应用缓存和满 90 天的聊天资料…":"正在查找系统、浏览器和其他应用缓存…";work=new CancellationTokenSource();var cts=work;var folders=manual44.ToArray();Busy(true);
   Action<string> progress=value=>Ui(delegate{if(ReferenceEquals(work,cts)&&!cts.IsCancellationRequested){listInfo.Text=value;listInfo.AccessibleName=value;message.Text=value+"；仅查看，不会删除文件。";}});
   Task.Run(()=>{
#if RESCUE_TEST
    if(deep&&FixtureDeepScanner!=null)return FixtureDeepScanner(cts.Token,progress);
    if(!deep&&FixtureScanner!=null)return FixtureScanner(cts.Token);
#endif
    return DiskCleaner.Unified43(deep,cts.Token,progress,folders);
   }).ContinueWith(t=>Ui(delegate{
    try{if(t.Status!=TaskStatus.RanToCompletion){state.Text="● 扫描失败";state.ForeColor=Skin.Red;listInfo.Text="未生成清理快照";message.Text="没有删除任何文件，请重试。";return;}
    RenderSnapshot(t.Result);
    }finally{if(ReferenceEquals(work,cts))work=null;cts.Dispose();Busy(false);}
   }));
  }
  void RenderSnapshot(DiskScan data){
   scan=DiskScope.FilterSnapshot(data);if(data.DiskAccessDenied){state.Text="● 磁盘权限未核验";state.ForeColor=Skin.Red;listInfo.Text="未生成清理快照";message.Text=data.AccessReason??"本次未操作任何磁盘文件。";Grid.Rows.Clear();Buttons();return;}diskAvailable=true;subtitle.Text=AdministratorDisplay?"深度清理自动查找各盘微信、企微满 90 天的聊天资料。":"深度清理自动查找各盘微信、企微满 90 天的聊天资料。";SetDrives(data.Drives,data);rendering=true;try{Grid.Rows.Clear();foreach(var c in CleanupPreview.Order(data)){int i=Grid.Rows.Add(false,c.Name,c.Drive.TrimEnd('\\'),c.DisplayCount.ToString(),c.DisplayCount>0?DiskCleaner.Fmt(c.DisplayBytes):"—",c.Files.Count>0&&!c.Running&&!ReadOnlyMode?DiskCleaner.Fmt(c.Bytes):"—",ReadOnlyMode&&c.Files.Count>0?"权限未核验 · 仅查看":c.Status);var row=Grid.Rows[i];row.Tag=c;row.Cells[0].ReadOnly=ReadOnlyMode||c.Files.Count==0||c.Running;row.Cells[6].Style.ForeColor=c.Running?Color.FromArgb(167,103,40):c.Files.Count>0&&!ReadOnlyMode?Skin.Green:Skin.Sub;row.Cells[5].Style.ForeColor=c.Files.Count>0&&!ReadOnlyMode?Skin.Green:Skin.Sub;row.Cells[0].Style.BackColor=c.Files.Count>0&&!c.Running&&!ReadOnlyMode?Skin.Card:Skin.Faint;row.Cells[1].ToolTipText=c.Name+"\r\n"+(c.Hint??"")+"\r\n"+String.Join(Environment.NewLine,c.Roots.Select(x=>x.Path));row.Cells[6].ToolTipText=(ReadOnlyMode?"普通磁盘权限未核验，需重新扫描。":c.Status)+"；"+(c.Activity??"")+"\r\n"+(c.Hint??"")+"\r\n已检测 "+DiskCleaner.Fmt(c.DisplayBytes)+"；本次可清理 "+DiskCleaner.Fmt(ReadOnlyMode?0:c.Bytes)+"；未核实/仅统计 "+c.ReadOnlyCount+" 个 ("+DiskCleaner.Fmt(c.ReadOnlyBytes)+")；近期 "+c.RecentCount+" 个；跳过/不可访问 "+c.Skipped+" 个。"+(c.Partial||c.PartialReady?" 本次扫描或核验批次有安全上限。":"")+"\r\n"+String.Join("\r\n",c.Roots.Where(x=>x.ObserveOnly&&!String.IsNullOrWhiteSpace(x.ObserveReason)).Select(x=>x.ObserveReason).Distinct());row.Cells[5].ToolTipText="只显示本次已逐文件安全复核、可选的批次；不包含运行中或仅统计文件。";row.Cells[4].ToolTipText="检测到的逻辑文件占用，包含近期、只读及保护资料，不等于垃圾。";}Grid.ClearSelection();Grid.CurrentCell=null;}finally{rendering=false;}
   state.Text=data.Cancelled?"● 已取消":ReadOnlyMode?"● 磁盘权限未核验":AdministratorDisplay?(data.Limited?"● 管理员 · 分批核验":"● 管理员 · 安全清理"):data.Limited?"● 分批核验":"● 扫描完成";state.ForeColor=data.Cancelled||data.Limited?Skin.Sub:Skin.Green;listInfo.Text=data.Cancelled?"未保留清理结果":"已发现 "+data.ObservedCount+" 个 · "+DiskCleaner.Fmt(data.ObservedBytes);message.Text=data.Cancelled?"扫描已取消，没有删除任何文件。":ReadOnlyMode?"普通磁盘权限未核验，请重试。":data.Limited?"安全分批核验；显示缓存占用，实际只清理本次已核验批次。":data.Count==0&&data.ObservedCount>0?"发现缓存占用；运行中、近期、只读或未知项不删除。悬停状态查看原因。":data.Count==0?"本次可选文件为 0 个，请查看各项状态。":"勾选本次可清理类别；运行中或仅统计项不可选。悬停状态查看原因。";if(data.Deep!=null&&!data.Cancelled){var r=data.Deep;state.Text=ReadOnlyMode?"● 磁盘权限未核验":AdministratorDisplay?(data.Limited?"● 管理员 · 部分完成":"● 管理员 · 安全清理"):data.Limited?"● 部分完成":"● 安全范围完成";state.ForeColor=ReadOnlyMode||data.Limited?Skin.Sub:Skin.Green;listInfo.Text=(data.ChatMode?"深度清理":"普通清理")+" · "+DiskCleaner.Fmt(data.Bytes);message.Text=data.ChatMode?(data.Categories.Any(x=>x.Running&&x.Kind.StartsWith("43:")&&(x.Name.StartsWith("企业微信")||x.Name.StartsWith("微信")))?"请完全退出运行中的微信或企微，再点深度清理。":"满 90 天的聊天资料须单独勾选，删除前请备份。"):"含其他应用缓存 · 退出相关软件后可重新扫描。";}else if(data.DataUsage!=null&&!data.Cancelled){listInfo.Text="保护资料 "+DiskCleaner.Fmt(data.DataUsage.Bytes);message.Text="可选缓存 "+DiskCleaner.Fmt(data.Bytes)+(data.Limited?" · 部分项目分批核验，查看预览":" · 默认未选中任何文件");}if(ReadOnlyMode&&!data.Cancelled){state.Text="● 磁盘权限未核验";state.ForeColor=Skin.Sub;subtitle.Text="普通磁盘权限未核验；不会使用管理员权限删除。";message.Text="权限未核验，本次仅查看；请重新扫描。";}Buttons();
  }
  void ConfirmAndClean(){
   if(ReadOnlyMode||busy||scan==null||scan.Cancelled)return;var selected=new DiskSelection(Checked());if(selected.Files.Length==0)return;
   var media=selected.Files.Where(x=>x.Extra!=null&&x.Extra.Chat).ToList();
   if(media.Count>0){
    if(!Review43.ShowFiles(FindForm(),selected.Files.ToList(),"全部所选文件 · 含 "+media.Count+" 个满 90 天的聊天文件，请核对后继续。",true))return;
    if(!Review43.FinalApproval(FindForm(),media))return;
    selected.ConfirmedChat=true;
   }else using(var modal=new RescueModal(selected)){if(modal.ShowDialog(FindForm())!=DialogResult.Yes||!modal.Confirmed)return;}
   work=new CancellationTokenSource();var cts=work;state.Text="● 正在清理";state.ForeColor=Skin.Blue;message.Text="逐文件重新核验，跳过正在使用或已变化的文件。";Busy(true,true);
   Task.Run(()=>{
#if RESCUE_TEST
    if(FixtureImpersonate)return DiskAccess.ExecuteImpersonationFixture(()=>DiskCleaner.Clean(selected,cts.Token),()=>DiskCleaner.DeniedClean(selected));
#endif
    return DiskCleaner.Clean(selected,cts.Token);
   }).ContinueWith(t=>Ui(delegate{
    try{
     if(t.Status==TaskStatus.RanToCompletion){last=t.Result;SetDrives(last.Drives);state.Text=last.DiskAccessDenied?"● 普通权限未核验":last.Cancelled?"● 已停止":"● 清理完成";state.ForeColor=last.DiskAccessDenied?Skin.Sub:Skin.Green;message.Text=last.DiskAccessDenied?(last.AccessReason??"磁盘权限未核验，已停止。"):"已核实删除 "+last.Deleted+" 个 · "+DiskCleaner.Fmt(last.Bytes)+"；跳过 "+last.Skipped+" 个；未处理 "+Math.Max(0,last.Requested-last.Outcomes.Count)+" 个。";listInfo.Text="请重扫新快照；可用空间变化见清理记录";}
     else{state.Text="● 清理中断";state.ForeColor=Skin.Red;message.Text="无法确认完整结果，请重新扫描；未核实的删除不计入成功。";listInfo.Text="快照失效";}
     // Always invalidate the old authorization snapshot, even on a partial failure.
     scan=null;rendering=true;try{foreach(DataGridViewRow r in Grid.Rows){r.Tag=null;r.Cells[0].Value=false;r.Cells[0].ReadOnly=true;r.Cells[2].Value="—";r.Cells[3].Value="—";r.Cells[5].Value="—";r.Cells[6].Value="需重新扫描";}}finally{rendering=false;}
    }finally{if(ReferenceEquals(work,cts))work=null;cts.Dispose();Busy(false);}
   }));
  }
  protected override void Dispose(bool disposing){if(disposing){if(work!=null)work.Cancel();more.Dispose();}base.Dispose(disposing);}
 }
}







