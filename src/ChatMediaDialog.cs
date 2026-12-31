using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace AppRescueLab {
 // A deliberately independent workflow: chat media never enters DiskSelection / routine cache cleanup.
 internal sealed class ChatMediaDialog : Form {
  internal readonly DataGridView MediaGrid=NewGrid(false), VaultGrid=NewGrid(true);
  internal readonly StyledButton ScanAction, MoveAction, RefreshAction, RestoreAction, PurgeAction, CancelTask, CloseAction;
  internal readonly Label Info=new Label(), Selection=new Label();
  const int BatchLimit=1000; readonly TabControl tabs=new TabControl();readonly Label mediaHint=new Label(),vaultHint=new Label();
  List<ChatQuarantineRecord> records=new List<ChatQuarantineRecord>();ChatMediaReport report;
  CancellationTokenSource work;bool busy,rendering,closeRequested;
#if RESCUE_TEST
  internal Func<CancellationToken,ChatMediaReport> FixtureScan;
  internal Func<CancellationToken,List<ChatQuarantineRecord>> FixtureRecords;
  internal Func<List<ChatMediaItem>,CancellationToken,ChatQuarantineResult> FixtureMove;
  internal Func<List<ChatQuarantineRecord>,CancellationToken,ChatQuarantineResult> FixtureRestore,FixturePurge;
#endif
  sealed class VaultGroup {internal List<ChatQuarantineRecord> Entries; internal string Product,Category,Month,Status;internal bool Ready; internal bool CanRestore,CanPurge;}
  internal ChatMediaDialog(){
   Text="微信 / 企业微信 · 聊天媒体专项";AccessibleName=Text;AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=Skin.F(10);BackColor=Skin.Canvas;ForeColor=Skin.Ink;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;ClientSize=new Size(850,630);MinimumSize=new Size(760,570);MaximizeBox=false;MinimizeBox=false;try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
   var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(20,15,20,12),ColumnCount=1,RowCount=6,BackColor=Skin.Canvas,Margin=Padding.Empty};Controls.Add(root);
   root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.RowStyles.Add(new RowStyle(SizeType.Absolute,88));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,43));root.RowStyles.Add(new RowStyle(SizeType.Absolute,40));root.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
   var title=LabelOf("旧版隔离区",21,true);root.Controls.Add(title,0,0);
   var risk=new ModalCard(Skin.RedBg,Color.FromArgb(247,217,219)){Dock=DockStyle.Fill,Padding=new Padding(13,6,13,6),Margin=new Padding(0,1,0,9)};
   var r=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty,BackColor=Skin.RedBg};r.RowStyles.Add(new RowStyle(SizeType.Absolute,23));r.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   var warning=LabelOf("这些是聊天资料，不是普通垃圾。",11,true);warning.ForeColor=Skin.Red;r.Controls.Add(warning,0,0);
   var explanation=LabelOf("此处仅管理旧版本已隔离的图片和视频。可选择恢复到原路径，或在备份后永久删除。",9.3f,false);explanation.ForeColor=Skin.Ink;r.Controls.Add(explanation,0,1);risk.Controls.Add(r);root.Controls.Add(risk,0,1);
   tabs.Dock=DockStyle.Fill;tabs.Font=Skin.F(10);tabs.Margin=Padding.Empty;
   var a=new TabPage("  ①  选择聊天媒体  "){BackColor=Skin.Card,Padding=new Padding(10,6,10,6)};var b=new TabPage("  隔离区 / 恢复 / 删除  "){BackColor=Skin.Card,Padding=new Padding(10,6,10,6)};
   AddTab(a,mediaHint,MediaGrid,"只读扫描 C 盘；媒体按月份和类型显示，只可选择已复核、旧于30天且软件退出的批次。");
   AddTab(b,vaultHint,VaultGrid,"隔离区文件仍占 C 盘。恢复不会覆盖已有文件；永久删除后不可恢复。");
   tabs.TabPages.Add(b);tabs.SelectedIndex=0;root.Controls.Add(tabs,0,2);
   InitLabel(Selection,"未选择",11,Skin.Ink,true);root.Controls.Add(Selection,0,3);
   InitLabel(Info,"先点击扫描。普通网页/图形缓存仍在硬盘清理主表独立处理。",9.5f,Skin.Sub,false);root.Controls.Add(Info,0,4);
   var actions=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,RowCount=1,ColumnCount=7};actions.RowStyles.Add(new RowStyle(SizeType.Percent,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,120));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,140));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,135));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,86));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,86));root.Controls.Add(actions,0,5);
   ScanAction=Btn("扫描 C 盘",Skin.Blue,Color.White,Skin.Blue,"refresh");MoveAction=Btn("移入隔离区",Skin.Blue,Color.White,Skin.Blue,"shield");RefreshAction=Btn("刷新隔离区",Skin.Card,Skin.Blue,Skin.Line,"refresh");
   RestoreAction=Btn("恢复选中",Skin.Blue,Color.White,Skin.Blue);PurgeAction=Btn("永久删除选中",Skin.Red,Color.White,Skin.Red,"trash");CancelTask=Btn("取消任务",Skin.Card,Skin.Sub,Skin.Line);CloseAction=Btn("关闭",Skin.Card,Skin.Sub,Skin.Line);
   actions.Controls.Add(ScanAction,0,0);var middle=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};middle.Controls.Add(MoveAction);middle.Controls.Add(RestoreAction);actions.Controls.Add(middle,1,0);actions.Controls.Add(RefreshAction,2,0);actions.Controls.Add(PurgeAction,3,0);actions.Controls.Add(CancelTask,5,0);actions.Controls.Add(CloseAction,6,0);
   ScanAction.Click+=(s,e)=>StartScan();MoveAction.Click+=(s,e)=>Operate("move");RefreshAction.Click+=(s,e)=>StartRecords();RestoreAction.Click+=(s,e)=>Operate("restore");PurgeAction.Click+=(s,e)=>Operate("purge");CancelTask.Click+=(s,e)=>{if(work!=null)work.Cancel();Info.Text="正在停止；已完成的移动 / 恢复 / 删除仍生效。";};CloseAction.Click+=(s,e)=>Close();CancelButton=CloseAction;
   tabs.SelectedIndexChanged+=(s,e)=>{Uncheck(MediaGrid);Uncheck(VaultGrid);Buttons();if(tabs.SelectedIndex==0&&!busy)StartRecords();};
   foreach(var g in new[]{MediaGrid,VaultGrid}){g.CurrentCellDirtyStateChanged+=(s,e)=>{if(g.IsCurrentCellDirty)g.CommitEdit(DataGridViewDataErrorContexts.Commit);};g.CellValueChanged+=(s,e)=>{if(!rendering&&e.RowIndex>=0&&e.ColumnIndex==0)Buttons();};g.DataError+=(s,e)=>e.ThrowException=false;}
   Buttons();
  }
  static Label LabelOf(string text,float size,bool bold){var l=new Label();InitLabel(l,text,size,Skin.Ink,bold);return l;}
  static void InitLabel(Label l,string t,float z,Color color,bool bold){l.Text=t;l.ForeColor=color;l.Font=Skin.F(z,bold?FontStyle.Bold:FontStyle.Regular);l.Dock=DockStyle.Fill;l.Margin=Padding.Empty;l.TextAlign=ContentAlignment.MiddleLeft;l.UseMnemonic=false;}
  static StyledButton Btn(string s,Color b,Color f,Color line,string glyph=""){return new StyledButton(s,b,f,line,glyph){Dock=DockStyle.Fill,Margin=new Padding(0,2,7,2)};}
  static void AddTab(TabPage p,Label hint,DataGridView grid,string text){var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};t.RowStyles.Add(new RowStyle(SizeType.Absolute,38));t.RowStyles.Add(new RowStyle(SizeType.Percent,100));InitLabel(hint,text,9.5f,Skin.Sub,false);t.Controls.Add(hint,0,0);t.Controls.Add(grid,0,1);p.Controls.Add(t);}
  static DataGridView NewGrid(bool vault){var g=new DataGridView{Dock=DockStyle.Fill,Margin=Padding.Empty,BackgroundColor=Skin.Card,BorderStyle=BorderStyle.None,RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToOrderColumns=false,AllowUserToResizeRows=false,AllowUserToResizeColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,EnableHeadersVisualStyles=false,AutoGenerateColumns=false,ColumnHeadersHeight=33};g.RowTemplate.Height=38;g.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;g.GridColor=Skin.Line;
   g.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Skin.Card,ForeColor=Skin.Ink,SelectionBackColor=Skin.BlueBg,SelectionForeColor=Skin.Ink,Font=Skin.F(9.7f),Padding=new Padding(3,0,3,0)};g.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Skin.Faint,ForeColor=Skin.Sub,Font=Skin.F(9.4f),SelectionBackColor=Skin.Faint,SelectionForeColor=Skin.Sub,Alignment=DataGridViewContentAlignment.MiddleLeft};g.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
   g.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="",Width=37,MinimumWidth=37,SortMode=DataGridViewColumnSortMode.NotSortable});Column(g,"软件",84);Column(g,"类别",78);Column(g,"月份",80);Column(g,"文件数",70);Column(g,vault?"隔离占用":"检测占用",94);if(!vault)Column(g,"可选批次",100);Column(g,"状态",170,true);
   g.CellPainting+=(s,e)=>{if(e.RowIndex>=0&&e.ColumnIndex==0&&g.Rows[e.RowIndex].Cells[0].ReadOnly){e.PaintBackground(e.CellBounds,true);int x=e.CellBounds.Left+e.CellBounds.Width/2,y=e.CellBounds.Top+e.CellBounds.Height/2;using(var pen=new Pen(Skin.Line,2))e.Graphics.DrawLine(pen,x-5,y,x+5,y);e.Handled=true;}};return g;}
  static void Column(DataGridView g,string text,int w,bool fill=false){g.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=text,Width=w,MinimumWidth=fill?110:w,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable,AutoSizeMode=fill?DataGridViewAutoSizeColumnMode.Fill:DataGridViewAutoSizeColumnMode.None});}
  static string Product(string p){return p=="weixin"?"微信":p=="wxwork"?"企业微信":"未识别";}
  static string Category(string p){return p=="image"?"图片":p=="video"?"视频":"—";}
  static IEnumerable<object> SelectedRows(DataGridView grid){foreach(DataGridViewRow row in grid.Rows)if(!row.Cells[0].ReadOnly&&row.Cells[0].Value is bool&&(bool)row.Cells[0].Value)yield return row.Tag;}
  internal List<ChatMediaItem> SelectedMedia(){return SelectedRows(MediaGrid).OfType<ChatMediaGroup>().Where(g=>!g.Running).SelectMany(g=>g.Items).ToList();}
  internal List<ChatQuarantineRecord> SelectedRecords(){return SelectedRows(VaultGrid).OfType<VaultGroup>().Where(g=>g.Ready).SelectMany(g=>g.Entries.Where(x=>x.Ready)).ToList();}
  void Uncheck(DataGridView g){rendering=true;try{foreach(DataGridViewRow row in g.Rows)row.Cells[0].Value=false;}finally{rendering=false;}}
  void Buttons(){bool media=tabs.SelectedIndex!=0;ScanAction.Visible=MoveAction.Visible=media;RefreshAction.Visible=RestoreAction.Visible=PurgeAction.Visible=!media;MediaGrid.Enabled=VaultGrid.Enabled=tabs.Enabled=!busy;ScanAction.Enabled=RefreshAction.Enabled=!busy;CancelTask.Enabled=busy&&work!=null;CloseAction.Enabled=true;var m=SelectedMedia();var r=SelectedRecords();MoveAction.Enabled=!busy&&media&&m.Count>0&&m.Count<=BatchLimit;RestoreAction.Enabled=!busy&&!media&&r.Count>0&&r.Count<=BatchLimit&&r.All(x=>x.CanRestore);PurgeAction.Enabled=!busy&&!media&&r.Count>0&&r.Count<=BatchLimit&&r.All(x=>x.CanPurge);Selection.Text=media?(m.Count==0?"未选择媒体":"已选 "+m.Count+" 个 · "+DiskCleaner.Fmt(m.Sum(x=>x.Info.Length))+"（移动暂不释放空间）"):(r.Count==0?"未选择隔离记录":"已选 "+r.Count+" 个 · "+DiskCleaner.Fmt(r.Sum(x=>x.Info.Length))); if((media?m.Count:r.Count)>BatchLimit)Selection.Text+=" · 单批最多1000个，请减少选择"; }
  void Ui(Action action){try{if(!IsDisposed&&!Disposing&&IsHandleCreated)BeginInvoke((MethodInvoker)delegate{if(!IsDisposed&&!Disposing)action();});}catch(InvalidOperationException){}}
  void Run<T>(Func<CancellationToken,T> func,Action<T> complete,string status){if(busy)return;busy=true;work=new CancellationTokenSource();var current=work;Info.Text=status;Buttons();Task.Run(()=>func(current.Token)).ContinueWith(t=>Ui(delegate{try{if(t.Status==TaskStatus.RanToCompletion)complete(t.Result);else Info.Text="操作未得到完整结果，请重新扫描 / 刷新；没有把不明结果计为成功。";}finally{if(ReferenceEquals(work,current))work=null;current.Dispose();busy=false;Buttons();if(closeRequested)Close();}}));}
  internal void StartScan(){if(busy)return;report=null;MediaGrid.Rows.Clear();Run(token=>{
#if RESCUE_TEST
    if(FixtureScan!=null)return FixtureScan(token);
#endif
    return ChatMedia.Scan(token,t=>Ui(delegate{if(busy)Info.Text=t+" · 仅读取属性";}));
  },RenderMedia,"正在核验 C 盘微信、企业微信聊天媒体…");}
  internal void RenderMedia(ChatMediaReport result){report=result;rendering=true;try{MediaGrid.Rows.Clear();if(result!=null&&!result.Cancelled&&!result.Denied){foreach(var source in result.Groups.OrderBy(x=>x.Product).ThenBy(x=>x.Category).ThenBy(x=>x.Month)){int parts=Math.Max(1,(source.Items.Count+BatchLimit-1)/BatchLimit);for(int part=0;part<parts;part++){var g=source;if(parts>1){g=new ChatMediaGroup{Product=source.Product,Category=source.Category,Month=source.Month,Running=source.Running,ObservedCount=part==0?source.ObservedCount:0,ObservedBytes=part==0?source.ObservedBytes:0,Status="同月第"+(part+1)+"/"+parts+"批 · "+source.Status};g.Items.AddRange(source.Items.Skip(part*BatchLimit).Take(BatchLimit));}bool ok=!g.Running&&g.Items.Count>0;int i=MediaGrid.Rows.Add(false,Product(g.Product),Category(g.Category),g.Month,part==0&&g.Month!="—"?g.ObservedCount.ToString():"—",g.Month=="—"?"—":part==0?DiskCleaner.Fmt(g.ObservedBytes):"同月续批",ok?g.Items.Count+" · "+DiskCleaner.Fmt(g.Items.Sum(x=>x.Info.Length)):"—",g.Status);var row=MediaGrid.Rows[i];row.Tag=g;row.Cells[0].ReadOnly=!ok;row.Cells[6].Style.ForeColor=ok?Skin.Green:Skin.Sub;row.Cells[7].ToolTipText=g.Status;}}}MediaGrid.ClearSelection();MediaGrid.CurrentCell=null;}finally{rendering=false;}
   if(result==null){Info.Text="扫描未完成。";return;}Info.Text=result.Denied?(result.Reason??"普通磁盘权限未核验。"):result.Cancelled?"扫描已取消，没有保留可处理快照。":(result.Limited?"部分扫描 · ":"")+"C盘检测 "+DiskCleaner.Fmt(result.Groups.Sum(x=>x.ObservedBytes))+"；可选风险媒体批次 "+DiskCleaner.Fmt(result.Groups.Sum(x=>x.Items.Sum(f=>f.Info.Length)))+"。"+(result.Reason??"");Buttons();}
  internal void StartRecords(){if(busy)return;records.Clear();VaultGrid.Rows.Clear();Run(token=>{
#if RESCUE_TEST
   if(FixtureRecords!=null)return FixtureRecords(token);
#endif
   return ChatQuarantine.ScanRecords(token);},RenderRecords,"正在读取本人 C 盘隔离区的身份清单…");}
  internal void RenderRecords(List<ChatQuarantineRecord> list){records=list??new List<ChatQuarantineRecord>();rendering=true;try{VaultGrid.Rows.Clear();foreach(var part in records.GroupBy(x=>new{x.Product,x.Category,x.Month,x.Status,x.Ready,x.CanRestore,x.CanPurge}).OrderBy(x=>x.Key.Product).ThenBy(x=>x.Key.Month)){var entries=part.ToList();int parts=Math.Max(1,(entries.Count+BatchLimit-1)/BatchLimit);for(int num=0;num<parts;num++){var g=new VaultGroup{Product=part.Key.Product,Category=part.Key.Category,Month=part.Key.Month,Status=(parts>1?"第"+(num+1)+"/"+parts+"批 · ":"")+part.Key.Status,Ready=part.Key.Ready&&(part.Key.CanRestore||part.Key.CanPurge),CanRestore=part.Key.CanRestore,CanPurge=part.Key.CanPurge,Entries=entries.Skip(num*BatchLimit).Take(BatchLimit).ToList()};int i=VaultGrid.Rows.Add(false,Product(g.Product),Category(g.Category),g.Month,g.Entries.Count,part.Key.Ready?DiskCleaner.Fmt(g.Entries.Sum(x=>x.Info.Length)):"—",g.Status);var row=VaultGrid.Rows[i];row.Tag=g;row.Cells[0].ReadOnly=!g.Ready;row.Cells[6].Style.ForeColor=g.Ready?Skin.Green:Skin.Red;row.Cells[6].ToolTipText=g.Status;}}VaultGrid.ClearSelection();VaultGrid.CurrentCell=null;}finally{rendering=false;}Info.Text=records.Count==0?"未核实到可查看的隔离记录；权限或清单异常时不会操作。":"隔离记录 "+records.Count(x=>x.Ready)+" 个已核实文件 · "+DiskCleaner.Fmt(records.Where(x=>x.Ready).Sum(x=>x.Info.Length))+"（仍占 C 盘）";Buttons();}
  internal void Operate(string action){if(busy)return;var media=SelectedMedia();var vault=SelectedRecords();bool move=action=="move",purge=action=="purge";if(move?media.Count==0||media.Count>BatchLimit:vault.Count==0||vault.Count>BatchLimit||vault.Any(x=>purge?!x.CanPurge:!x.CanRestore))return;
   var count=move?media.Count:vault.Count;var bytes=move?media.Sum(x=>x.Info.Length):vault.Sum(x=>x.Info.Length);
   var detail=move?media.GroupBy(m=>new{m.Product,m.Category,m.Month}).Select(g=>Product(g.Key.Product)+" · "+Category(g.Key.Category)+" · "+g.Key.Month+"　"+g.Count()+" 个 / "+DiskCleaner.Fmt(g.Sum(x=>x.Info.Length))).ToList():vault.GroupBy(m=>new{m.Product,m.Category,m.Month}).Select(g=>Product(g.Key.Product)+" · "+Category(g.Key.Category)+" · "+g.Key.Month+"　"+g.Count()+" 个 / "+DiskCleaner.Fmt(g.Sum(x=>x.Info.Length))).ToList();
   using(var confirm=new ChatRiskConfirm(action,count,bytes,detail)){if(confirm.ShowDialog(this)!=DialogResult.Yes||!confirm.Confirmed)return;}
   Uncheck(MediaGrid);Uncheck(VaultGrid);if(move){report=null;MediaGrid.Rows.Clear();}else {records.Clear();VaultGrid.Rows.Clear();}
   Run(token=>{
#if RESCUE_TEST
     if(move&&FixtureMove!=null)return FixtureMove(media,token);if(purge&&FixturePurge!=null)return FixturePurge(vault,token);if(!move&&!purge&&FixtureRestore!=null)return FixtureRestore(vault,token);
#endif
     return move?ChatQuarantine.Move(media,token):purge?ChatQuarantine.Purge(vault,token):ChatQuarantine.Restore(vault,token);
   },result=>{string outcome="移入 "+result.Moved+" 个 · 恢复 "+result.Restored+" 个 · 永久删除 "+result.Purged+" 个 · 跳过 "+result.Skipped+" 个 · 未处理 "+result.Untouched+" 个 · "+DiskCleaner.Fmt(result.Bytes)+(result.Cancelled?" · 已停止":result.Limited?" · 达到安全批次时限":"");Info.Text=outcome+"。请重新扫描 / 刷新隔离区。";
    var lines=new List<string>{outcome,move?"移入隔离区仍占 C 盘；可选择恢复。":purge?"仅成功永久删除的隔离文件可能释放 C 盘；数据无法恢复。":"恢复不会覆盖同名现有文件。"};if(result.Messages!=null)lines.AddRange(result.Messages.Take(40));using(var modal=new RescueModal(lines,"聊天媒体处理结果"))modal.ShowDialog(this);
   },move?"正在逐文件核验并原子移入隔离区…":purge?"正在逐个核验隔离文件并永久删除…":"正在逐文件恢复，不覆盖已有文件…");}
  protected override void OnShown(EventArgs e){base.OnShown(e);Buttons();PerformLayout();StartRecords();} protected override void OnFormClosing(FormClosingEventArgs e){if(busy){e.Cancel=true;closeRequested=true;if(work!=null)work.Cancel();Info.Text="正在停止任务，等待安全结束…";}base.OnFormClosing(e);}
 }
 internal sealed class ChatRiskConfirm:Form {
  internal readonly StyledButton ConfirmAction,CancelAction;internal readonly CheckBox Acknowledge;internal bool Confirmed;
  internal ChatRiskConfirm(string action,int count,long bytes,List<string> detail){
   bool purge=action=="purge",move=action=="move";Text=purge?"确认永久删除隔离媒体":move?"确认移入聊天媒体隔离区":"确认恢复聊天媒体";AccessibleName=Text;FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterParent;ClientSize=new Size(590,455);ShowInTaskbar=false;MaximizeBox=false;MinimizeBox=false;try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;BackColor=Skin.Card;Font=Skin.F(10);
   var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(19),ColumnCount=1,RowCount=6};Controls.Add(panel);panel.RowStyles.Add(new RowStyle(SizeType.Absolute,45));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,38));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,87));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,50));panel.RowStyles.Add(new RowStyle(SizeType.Absolute,45));
   panel.Controls.Add(L(Text,18, Skin.Ink,true),0,0);panel.Controls.Add(L(count+" 个文件 · "+DiskCleaner.Fmt(bytes)+"（逻辑大小）",11,Skin.Sub,false),0,1);
   var alert=L(purge?"此操作不可恢复，不进入Windows回收站。旧聊天的图片或视频可能永久打不开。确认业务及个人资料已另行保留，只删除已在隔离区的选中记录。":move?"移入后微信/企业微信旧聊天中的图片或视频可能无法打开。隔离区仍占 C 盘；可在原位置无冲突时恢复。此操作不会删除聊天记录数据库。":"恢复只把核验一致的隔离媒体移回原位置，不覆盖新文件，不在软件运行时执行。",10,Skin.Red,true);alert.BackColor=Skin.RedBg;alert.Padding=new Padding(9);panel.Controls.Add(alert,0,2);
   var list=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Skin.Faint,BorderStyle=BorderStyle.FixedSingle,Font=Skin.F(10),Text=String.Join(Environment.NewLine,detail),TabStop=false};panel.Controls.Add(list,0,3);
   Acknowledge=new CheckBox{Dock=DockStyle.Fill,Text=purge?"我确认已备份有用资料，愿意永久删除这些隔离媒体。":move?"我理解媒体可能是唯一副本，同意移入隔离区（暂不释放空间）。":"我同意仅恢复到原位置，不覆盖任何已有文件。",AutoSize=false,Font=Skin.F(10),ForeColor=Skin.Ink,TabIndex=1};panel.Controls.Add(Acknowledge,0,4);
   var buttons=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};buttons.RowStyles.Add(new RowStyle(SizeType.Percent,100));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,117));buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,177));panel.Controls.Add(buttons,0,5);
   CancelAction=new StyledButton("取消",Skin.Card,Skin.Sub,Skin.Line){Dock=DockStyle.Fill,Margin=new Padding(0,2,9,0),TabIndex=0,DialogResult=DialogResult.Cancel};
   ConfirmAction=new StyledButton(purge?"确认永久删除":move?"确认移入隔离区":"确认恢复",purge?Skin.Red:Skin.Blue,Color.White,purge?Skin.Red:Skin.Blue,purge?"trash":"shield"){Dock=DockStyle.Fill,Margin=new Padding(0,2,0,0),TabIndex=2,Enabled=false};
   buttons.Controls.Add(CancelAction,1,0);buttons.Controls.Add(ConfirmAction,2,0);AcceptButton=CancelAction;CancelButton=CancelAction;
   Acknowledge.CheckedChanged+=(o,e)=>ConfirmAction.Enabled=Acknowledge.Checked;ConfirmAction.Click+=(o,e)=>{if(!Acknowledge.Checked)return;Confirmed=true;DialogResult=DialogResult.Yes;Close();};
  }
  static Label L(string text,float size,Color color,bool bold){return new Label{Dock=DockStyle.Fill,Text=text,Font=Skin.F(size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0,0,0,5),UseMnemonic=false};}
  protected override void OnShown(EventArgs e){base.OnShown(e);ActiveControl=CancelAction;CancelAction.Focus();}
  protected override void OnFormClosing(FormClosingEventArgs e){if(!Confirmed)DialogResult=DialogResult.Cancel;base.OnFormClosing(e);}
 }
}


