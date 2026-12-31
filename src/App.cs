using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
[assembly:AssemblyTitle("软件急救台")]
[assembly:AssemblyDescription("本地应用内存与进程管理")]
[assembly:AssemblyProduct("软件急救台")]
[assembly:AssemblyCompany("AppRescue")]
[assembly:AssemblyVersion("4.4.0.0")]
[assembly:AssemblyFileVersion("4.4.0.0")]
namespace AppRescueLab {
static class Skin {
 public static readonly Color Canvas=Color.FromArgb(246,247,250),Card=Color.White,Ink=Color.FromArgb(26,32,45),Sub=Color.FromArgb(105,116,134),Line=Color.FromArgb(232,235,241),Blue=Color.FromArgb(49,112,234),BlueBg=Color.FromArgb(233,242,255),Green=Color.FromArgb(18,142,123),GreenBg=Color.FromArgb(231,247,242),Red=Color.FromArgb(203,70,80),RedBg=Color.FromArgb(255,239,239),NavBg=Color.FromArgb(249,250,252),NavHover=Color.FromArgb(237,240,246),Faint=Color.FromArgb(248,250,253);
 public static Font F(float s,FontStyle style=FontStyle.Regular){return new Font("Microsoft YaHei UI",s,style);}
 public static GraphicsPath Round(Rectangle r,int rad){int d=Math.Min(rad*2,Math.Min(r.Width,r.Height));var p=new GraphicsPath();if(d<=0){p.AddRectangle(r);return p;}p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
 public static void Fill(Graphics g,Rectangle r,int rad,Color c){using(var p=Round(r,rad))using(var b=new SolidBrush(c))g.FillPath(b,p);}
 public static void Outline(Graphics g,Rectangle r,int rad,Color c){using(var p=Round(r,rad))using(var b=new Pen(c))g.DrawPath(b,p);}
 public static void TXT(Graphics g,string s,Font f,Color c,Rectangle r,TextFormatFlags extra=TextFormatFlags.Left){if(r.Width>0&&r.Height>0)TextRenderer.DrawText(g,s??"",f,r,c,extra|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);}
 public static void Glyph(Graphics g,Rectangle r,string name,Color c){g.SmoothingMode=SmoothingMode.AntiAlias;float x=r.X,y=r.Y,w=r.Width,h=r.Height;using(var p=new Pen(c,Math.Max(1.5f,w/12f))){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   if(name=="shield"){g.DrawLines(p,new[]{new PointF(x+w*.50f,y+h*.08f),new PointF(x+w*.85f,y+h*.20f),new PointF(x+w*.82f,y+h*.57f),new PointF(x+w*.69f,y+h*.76f),new PointF(x+w*.50f,y+h*.92f),new PointF(x+w*.31f,y+h*.76f),new PointF(x+w*.18f,y+h*.57f),new PointF(x+w*.15f,y+h*.20f),new PointF(x+w*.50f,y+h*.08f)});g.DrawLines(p,new[]{new PointF(x+w*.31f,y+h*.49f),new PointF(x+w*.45f,y+h*.63f),new PointF(x+w*.69f,y+h*.36f)});}
   else if(name=="memory"){g.DrawRectangle(p,x+w*.12f,y+h*.22f,w*.76f,h*.53f);for(int i=0;i<4;i++){g.DrawLine(p,x+w*(.26f+i*.16f),y+h*.13f,x+w*(.26f+i*.16f),y+h*.22f);g.DrawLine(p,x+w*(.26f+i*.16f),y+h*.75f,x+w*(.26f+i*.16f),y+h*.86f);}g.DrawLine(p,x+w*.31f,y+h*.48f,x+w*.69f,y+h*.48f);}
   else if(name=="disk"){g.DrawRectangle(p,x+w*.10f,y+h*.23f,w*.80f,h*.55f);g.DrawLine(p,x+w*.12f,y+h*.58f,x+w*.89f,y+h*.58f);g.DrawEllipse(p,x+w*.67f,y+h*.64f,w*.08f,h*.08f);}
   else if(name=="trash"){g.DrawLine(p,x+w*.16f,y+h*.25f,x+w*.84f,y+h*.25f);g.DrawLine(p,x+w*.39f,y+h*.12f,x+w*.61f,y+h*.12f);g.DrawRectangle(p,x+w*.26f,y+h*.32f,w*.48f,h*.51f);g.DrawLine(p,x+w*.43f,y+h*.44f,x+w*.43f,y+h*.70f);g.DrawLine(p,x+w*.57f,y+h*.44f,x+w*.57f,y+h*.70f);}
   else if(name=="apps"){for(int i=0;i<2;i++)for(int j=0;j<2;j++){g.DrawRectangle(p,x+w*(.10f+i*.46f),y+h*(.10f+j*.46f),w*.32f,h*.32f);}}
   else if(name=="search"){g.DrawEllipse(p,x+w*.13f,y+h*.13f,w*.50f,h*.50f);g.DrawLine(p,x+w*.57f,y+h*.57f,x+w*.87f,y+h*.87f);}
   else if(name=="refresh"){g.DrawArc(p,x+w*.13f,y+h*.13f,w*.74f,h*.74f,-75,300);g.DrawLines(p,new[]{new PointF(x+w*.72f,y+h*.13f),new PointF(x+w*.88f,y+h*.34f),new PointF(x+w*.62f,y+h*.37f)});}
   else if(name=="chevron"){g.DrawLines(p,new[]{new PointF(x+w*.35f,y+h*.20f),new PointF(x+w*.65f,y+h*.5f),new PointF(x+w*.35f,y+h*.8f)});}
   else if(name=="down"){g.DrawLines(p,new[]{new PointF(x+w*.2f,y+h*.35f),new PointF(x+w*.5f,y+h*.65f),new PointF(x+w*.8f,y+h*.35f)});}
   else if(name=="power"){g.DrawArc(p,x+w*.16f,y+h*.16f,w*.68f,h*.68f,-55,290);g.DrawLine(p,x+w*.5f,y+h*.05f,x+w*.5f,y+h*.50f);}
   else if(name=="leaf"){g.DrawLines(p,new[]{new PointF(x+w*.12f,y+h*.52f),new PointF(x+w*.37f,y+h*.75f),new PointF(x+w*.88f,y+h*.20f)});}
 }} 
}

sealed class Surface:Panel {
 public Surface(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);BackColor=Skin.Card;Padding=new Padding(9,7,9,11);}
 protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.Canvas);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);
  Skin.Fill(g,new Rectangle(u(1),u(3),Width-u(2),Height-u(3)),u(16),Color.FromArgb(238,241,246));Skin.Fill(g,new Rectangle(u(2),u(1),Width-u(4),Height-u(6)),u(15),Skin.Card);Skin.Outline(g,new Rectangle(u(2),u(1),Width-u(4),Height-u(6)),u(15),Color.FromArgb(236,238,243));}
}
sealed class Brand:Control {
 readonly Font name=Skin.F(15,FontStyle.Bold),sub=Skin.F(8.5f);
 public Brand(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);Text="软件急救台";AccessibleName=Text;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.NavBg);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);int side=u(40),pad=u(7);var r=new Rectangle(pad,(Height-side)/2,side,side);
 using(var path=Skin.Round(r,u(12)))using(var b=new LinearGradientBrush(r,Color.FromArgb(80,149,252),Color.FromArgb(44,103,220),45f))g.FillPath(b,path);Skin.Glyph(g,Rectangle.Inflate(r,-u(9),-u(9)),"shield",Color.White);
 int l=r.Right+u(10);Skin.TXT(g,"软件急救台",name,Skin.Ink,new Rectangle(l,r.Y,Width-l,u(25)));Skin.TXT(g,"APP RESCUE",sub,Skin.Sub,new Rectangle(l,r.Y+u(25),Width-l,u(18)));}
 protected override void Dispose(bool d){if(d){name.Dispose();sub.Dispose();}base.Dispose(d);}
}
sealed class Nav:Button {
 public bool Active;readonly string icon;bool hover;
 public Nav(string label,string glyph){icon=glyph;Text=label;AccessibleName=label;Font=Skin.F(11,FontStyle.Bold);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;TextAlign=ContentAlignment.MiddleLeft;}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.NavBg);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);var col=Active?Skin.Blue:Skin.Sub;var r=new Rectangle(0,u(2),Width-1,Height-u(4));
 if(Active||hover){Skin.Fill(g,r,u(11),Active?Skin.BlueBg:Skin.NavHover);if(Active)Skin.Fill(g,new Rectangle(u(1),Height/4,u(3),Height/2),u(2),Skin.Blue);}
 int sz=u(21),pad=u(15);Skin.Glyph(g,new Rectangle(pad,(Height-sz)/2,sz,sz),icon,col);Skin.TXT(g,Text,Font,Active?Skin.Blue:Skin.Ink,new Rectangle(pad+sz+u(13),0,Width-pad-sz-u(13),Height));if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-u(4),-u(4)),col,Skin.NavBg);}
}
sealed class SafetyPanel:Control {
 readonly Font h=Skin.F(10,FontStyle.Bold),t=Skin.F(8.7f);
 public SafetyPanel(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.NavBg);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);var r=new Rectangle(0,0,Width-1,Height-u(4));Skin.Fill(g,r,u(13),Skin.GreenBg);var chip=new Rectangle(u(12),u(13),u(30),u(30));Skin.Fill(g,chip,u(9),Color.FromArgb(214,242,232));Skin.Glyph(g,Rectangle.Inflate(chip,-u(6),-u(6)),"shield",Skin.Green);
 Skin.TXT(g,"安全保护",h,Skin.Green,new Rectangle(chip.Right+u(8),u(9),Width-chip.Right-u(12),u(25)));Skin.TXT(g,"仅处理已选安全目标",t,Skin.Sub,new Rectangle(u(12),u(47),Width-u(22),u(23)));}
 protected override void Dispose(bool d){if(d){h.Dispose();t.Dispose();}base.Dispose(d);}
}
sealed class Overview:Control {
 long total,available; readonly Font hint=Skin.F(10),metric=Skin.F(21,FontStyle.Bold),secondary=Skin.F(18,FontStyle.Bold),percent=Skin.F(21,FontStyle.Bold),fine=Skin.F(9),head=Skin.F(10,FontStyle.Bold);
 public Overview(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);AccessibleName="实时物理内存总览";}
 public void Set(Snapshot s){long nextTotal=s.Total,nextAvailable=Math.Min(Math.Max(0,s.Available),Math.Max(0,s.Total));if(total==nextTotal&&Engine.Fmt(available)==Engine.Fmt(nextAvailable)&&total>0&&Math.Round(100d*available/total)==Math.Round(100d*nextAvailable/total))return;total=nextTotal;available=nextAvailable;AccessibleDescription=total>0?Engine.Fmt(total)+" 物理内存；"+Engine.Fmt(total-available)+" 已使用；"+Engine.Fmt(available)+" 可用":"内存数据不可用";Invalidate();}
 void Metric(Graphics g,Rectangle r,string label,string val,string note,double frac,Color col,Func<int,int> u){
  Skin.Fill(g,new Rectangle(r.X,r.Y+u(9),u(8),u(8)),u(4),col);Skin.TXT(g,label,head,Skin.Sub,new Rectangle(r.X+u(15),r.Y,r.Width-u(15),u(26)));Skin.TXT(g,val,secondary,Skin.Ink,new Rectangle(r.X,r.Y+u(32),r.Width,u(37)));Skin.TXT(g,note,fine,Skin.Sub,new Rectangle(r.X,r.Y+u(76),r.Width,u(21)));
  int y=r.Bottom-u(8);if(frac>=0){Skin.Fill(g,new Rectangle(r.X,y,r.Width,u(5)),u(2),Skin.Line);Skin.Fill(g,new Rectangle(r.X,y,(int)(r.Width*Math.Min(1,Math.Max(0,frac))),u(5)),u(2),col);}}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.Card);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);double used=total>0?(double)(total-available)/total:-1;
 int side=Math.Min(u(110),Height-u(24)),ringX=u(13),ringY=(Height-side)/2;var ring=new Rectangle(ringX,ringY,side,side);var arc=Rectangle.Inflate(ring,-u(9),-u(9));
 using(var pen=new Pen(Skin.Line,u(9))){g.DrawEllipse(pen,arc);}
 if(used>0)using(var pen=new Pen(Skin.Blue,u(9))){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,arc,-90,Math.Min(359.9f,(float)(used*360)));}
 Skin.TXT(g,used>=0?Math.Round(used*100)+"%":"—",percent,Skin.Ink,new Rectangle(ring.X,ring.Y+side/4,side,side/3),TextFormatFlags.HorizontalCenter);Skin.TXT(g,"已使用",fine,Skin.Sub,new Rectangle(ring.X,ring.Y+side/2+u(9),side,u(21)),TextFormatFlags.HorizontalCenter);
 int first=ring.Right+u(18),left=Math.Max(first+u(105),(int)(Width*.43f));int top=Math.Max(u(6),(Height-u(112))/2);Skin.TXT(g,"物理内存",head,Skin.Sub,new Rectangle(first,top,left-first-u(12),u(25)));Skin.TXT(g,total>0?Engine.Fmt(total):"—",metric,Skin.Ink,new Rectangle(first,top+u(33),left-first-u(12),u(40)));Skin.TXT(g,"设备内存总量",fine,Skin.Sub,new Rectangle(first,top+u(78),left-first-u(12),u(22)));
 int right=Width-u(18),mid=left+(right-left)/2;using(var p=new Pen(Skin.Line)){g.DrawLine(p,left,top+u(4),left,Math.Min(Height-u(10),top+u(106)));g.DrawLine(p,mid,top+u(4),mid,Math.Min(Height-u(10),top+u(106)));}
 int l=left+u(18),r=mid+u(18);Metric(g,new Rectangle(l,top,Math.Max(1,mid-l-u(16)),Math.Min(u(110),Height-top-u(3))),"正在使用",total>0?Engine.Fmt(total-available):"—",used>=0?Math.Round(used*100)+"% 已占用":"等待读取",used,Skin.Blue,u);
 Metric(g,new Rectangle(r,top,Math.Max(1,right-r),Math.Min(u(110),Height-top-u(3))),"当前可用",total>0?Engine.Fmt(available):"—",used>=0?Math.Round((1-used)*100)+"% 可用":"等待读取",used>=0?1-used:-1,Skin.Green,u);
 }
 protected override void Dispose(bool d){if(d){hint.Dispose();metric.Dispose();secondary.Dispose();percent.Dispose();fine.Dispose();head.Dispose();}base.Dispose(d);}
}
sealed class SearchShell:Panel {
 readonly TextBox input;[DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wp,string text);
 public SearchShell(TextBox b){input=b;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);BackColor=Skin.Card;input.BorderStyle=BorderStyle.None;input.BackColor=Skin.Card;input.ForeColor=Skin.Ink;input.Font=Skin.F(10);input.AccessibleName="搜索软件名称、标题或PID";input.HandleCreated+=(o,e)=>SendMessage(input.Handle,0x1501,IntPtr.Zero,"搜索应用、PID");input.GotFocus+=(o,e)=>Invalidate();input.LostFocus+=(o,e)=>Invalidate();Controls.Add(input);}
 protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);using(var g=CreateGraphics()){float s=g.DpiX/96f;int x=(int)Math.Round(38*s),w=(int)Math.Round(13*s);input.SetBounds(x,Math.Max(0,(Height-input.PreferredHeight)/2),Math.Max(0,Width-x-w),input.PreferredHeight);}}
 protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.Card);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);var r=new Rectangle(0,0,Width-1,Height-1);Skin.Fill(g,r,u(9),Skin.Card);Skin.Outline(g,r,u(9),input.Focused?Skin.Blue:Skin.Line);Skin.Glyph(g,new Rectangle(u(12),(Height-u(17))/2,u(17),u(17)),"search",Skin.Sub);}
}
class StyledButton:Button {
 Color normal,fore,border;readonly string icon;
 internal void HighlightMode(bool active){normal=active?Skin.Blue:Skin.Card;fore=active?Color.White:Skin.Blue;border=active?Skin.Blue:Skin.Line;Invalidate();}bool hover,down;
 public StyledButton(string label,Color back,Color ink,Color line,string glyph=""){icon=glyph;Text=label;normal=back;fore=ink;border=line;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Skin.Card;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Font=Skin.F(10,FontStyle.Bold);Cursor=Cursors.Hand;AccessibleName=label;UseVisualStyleBackColor=false;}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=false;down=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();Cursor=Enabled?Cursors.Hand:Cursors.Default;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Parent==null?Skin.Card:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);Color back=!Enabled?Skin.Faint:normal,ink=Enabled?fore:Color.FromArgb(154,164,180),line=!Enabled?Skin.Line:border;
 if(Enabled&&(hover||down))back=normal==Skin.Card?Skin.BlueBg:Color.FromArgb(Math.Max(0,normal.R-(down?20:8)),Math.Max(0,normal.G-(down?20:8)),Math.Max(0,normal.B-(down?20:8)));var r=new Rectangle(0,0,Width-1,Height-1);Skin.Fill(g,r,u(9),back);Skin.Outline(g,r,u(9),line);
 int x=u(7),right=Width-u(7);if(icon=="down"){Skin.Glyph(g,new Rectangle(Width-u(23),(Height-u(13))/2,u(13),u(13)),"down",ink);Skin.TXT(g,Text,Font,ink,new Rectangle(x,0,Width-u(30),Height));}else if(icon.Length>0){int tw=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;int iw=u(17),group=tw+iw+u(7);int start=Math.Max(u(7),(Width-group)/2);Skin.Glyph(g,new Rectangle(start,(Height-iw)/2,iw,iw),icon,ink);Skin.TXT(g,Text,Font,ink,new Rectangle(start+iw+u(7),0,Math.Max(0,right-start-iw-u(7)),Height));}else Skin.TXT(g,Text,Font,ink,new Rectangle(x,0,Width-u(14),Height),TextFormatFlags.HorizontalCenter);
 if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(r,-4,-4),ink,back);}
}
sealed class Choice:StyledButton {
 string[] values=new string[0];int index=-1;readonly ContextMenuStrip menu=new ContextMenuStrip();public event EventHandler SelectedIndexChanged;
 public Choice():base("",Skin.Card,Skin.Sub,Skin.Line,"down"){Font=Skin.F(9.5f);menu.Font=Skin.F(10);menu.ShowImageMargin=false;menu.ShowCheckMargin=true;Click+=(o,e)=>{foreach(ToolStripMenuItem a in menu.Items)a.Checked=(int)a.Tag==index;menu.Show(this,new Point(0,Height+3));};}
 public int SelectedIndex{get{return index;}set{if(value<0||value>=values.Length||value==index)return;index=value;Text=values[index];Invalidate();if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}}
 public void Set(string[] a){values=a;menu.Items.Clear();for(int i=0;i<a.Length;i++){var item=new ToolStripMenuItem(a[i]){Tag=i};item.Click+=(o,e)=>SelectedIndex=(int)((ToolStripMenuItem)o).Tag;menu.Items.Add(item);}SelectedIndex=0;}
 protected override void Dispose(bool d){if(d)menu.Dispose();base.Dispose(d);}
}
sealed class GridHeader:Control {
 readonly Font f=Skin.F(9,FontStyle.Regular);readonly TreeView tree;bool privateMetric;internal void SetPrivate(bool value){if(privateMetric!=value){privateMetric=value;Invalidate();}}
 public GridHeader(TreeView t){tree=t;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.Faint);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);int w=Math.Min(Width,tree.ClientSize.Width);
 Skin.TXT(g,"软件 / 进程",f,Skin.Sub,new Rectangle(u(20),0,w-u(350),Height));Skin.TXT(g,privateMetric?"专用提交":"驻留内存",f,Skin.Sub,new Rectangle(w-u(304),0,u(100),Height));Skin.TXT(g,"数量 / PID",f,Skin.Sub,new Rectangle(w-u(193),0,u(88),Height));Skin.TXT(g,"状态",f,Skin.Sub,new Rectangle(w-u(94),0,u(88),Height));}
 protected override void Dispose(bool d){if(d)f.Dispose();base.Dispose(d);}
}

internal static class DisplayOrder {
 // Exact recognized identity strings only. Never used by Engine, Guard, grouping or operation.
 static string Normal(string s){if(String.IsNullOrWhiteSpace(s))return "";return new string(s.Where(c=>Char.IsLetterOrDigit(c)).Select(c=>Char.ToLowerInvariant(c)).ToArray());}
 static readonly HashSet<string> Common=new HashSet<string>(new[]{"微信","WeChat","Weixin","WeChat for Windows","企业微信","WXWork","WeCom","QQ","腾讯QQ","Tencent QQ","QQNT","TIM","QQ浏览器","QQBrowser","Google Chrome","Chrome","GoogleChrome","Microsoft Edge","msedge","Edge","Mozilla Firefox","Firefox","MozillaFirefox","Brave","Brave Browser","Opera","Opera Browser","Vivaldi","Chromium","360安全浏览器","360SE","360极速浏览器","360Chrome","搜狗高速浏览器","SogouExplorer","千牛","千牛工作台","Qianniu","Aliworkbench","阿里旺旺","AliWangWang","AliWorkbench","京麦","京麦工作台","JingMai","拼多多商家版","拼多多商家工作台","拼多多商家","PDD商家工作台","抖店","抖店工作台","抖店商家版","DouDian","飞鸽","飞鸽客服工作台","FeiGe","快手小店","快手商家工作台","快手小店商家版","KwaiShop","京东商家工作台","JD Merchant Workbench","京麦客户端","淘宝千牛","淘宝卖家工作台","天猫千牛","PDDMerchant","PDDMerchantDesk","PDDWorkbench","Pinduoduo Merchant","Pinduoduo Merchant Workbench","PDD商家版","PDD商家工作台","抖店商家工作台","飞鸽工作台","快手小店商家工作台","小红书商家工作台","小红书千帆","小红书商家版","阿里卖家","速卖通商家工作台","AliExpress Seller Workbench","AliRender","PddWorkbench","PddWebWorkbench","PDDWBGd","PddService","拼多多商家服务程序","JMAccountCenter","JMWorkStation","JMCefSubProcess","JingMaiCoreService","JingMaiCore","京麦核心服务","京东京麦核心服务","微信输入法","微信输入法引擎","WeType","wetype_renderer","wetype_server","wetype_update","WeChatAppEx","WXWorkWeb","wecom-agent","WXDrive_x64","WXDrive","WeMail","WeMailNode_x64","企业微信微盘","企业微信邮箱","WPS","WPS Office","WPS Presentation","WPS 表格","WPS 演示","WPSCloudSvr","WPS云服务组件"}.Select(Normal),StringComparer.Ordinal);
 internal static string Label(App a){return DisplayNames.AppLabel(a);}
 static readonly HashSet<string> Primary=new HashSet<string>(new[]{"Weixin","WeChat","WXWork","WeCom","QQ","QQNT","TIM","AliWorkbench","Qianniu","AliWangWang","PddWorkbench","PDDMerchant","PDDWorkbench","JingMai","JMAccountCenter","DouDian","FeiGe","KwaiShop","chrome","msedge","firefox","QQBrowser","360SE","360Chrome","Brave","Opera","Vivaldi"}.Select(Normal),StringComparer.Ordinal);
 internal static bool IsPrimary(App a){return a!=null&&Primary.Contains(Normal(Path.GetFileNameWithoutExtension(a.File)));}
 internal static bool IsCommon(App a){
 if(a==null)return false;var vals=new List<string>{a.Name,Path.GetFileNameWithoutExtension(a.File)};foreach(var p in a.Items.Where(p=>p.Visible||Engine.CI.Equals(p.File,a.File)))vals.AddRange(new[]{p.Product,p.Description,Path.GetFileNameWithoutExtension(p.File)});return vals.Any(x=>Common.Contains(Normal(x)));}
 internal static IEnumerable<App> Sort(IEnumerable<App> apps,int i){
 if(i==1)return apps.OrderByDescending(a=>a.Bytes).ThenBy(a=>a.Name);
 if(i==2)return apps.OrderBy(a=>a.Name,Engine.CI).ThenByDescending(a=>a.Bytes);
 if(i==3)return apps.OrderByDescending(a=>a.Items.Count).ThenByDescending(a=>a.Bytes);
 if(i==4)return apps.OrderByDescending(a=>a.Items.Any(p=>p.Hung)).ThenByDescending(a=>a.Bytes);if(i==5)return apps.OrderByDescending(a=>a.PrivateBytes).ThenBy(a=>a.Name);
 return apps.OrderByDescending(a=>a.Items.Any(p=>p.Hung)).ThenByDescending(IsCommon).ThenByDescending(IsPrimary).ThenByDescending(a=>a.Bytes).ThenBy(a=>a.Name);
 }
}

sealed class ModalGlyph:Control {
 readonly bool warning;
 public ModalGlyph(bool warning){this.warning=warning;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);TabStop=false;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.Card);g.SmoothingMode=SmoothingMode.AntiAlias;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);int side=Math.Min(Math.Min(Width-u(2),Height-u(2)),u(50));if(side<=0)return;var r=new Rectangle((Width-side)/2,(Height-side)/2,side,side);
 Color tint=warning?Color.FromArgb(255,240,229):Skin.BlueBg;Color accent=warning?Color.FromArgb(207,111,41):Skin.Blue;Skin.Fill(g,r,u(14),tint);
 if(!warning){Skin.Glyph(g,Rectangle.Inflate(r,-u(12),-u(12)),"apps",accent);return;}
 var a=Rectangle.Inflate(r,-u(12),-u(10));float x=a.Left,y=a.Top,w=a.Width,h=a.Height;
 using(var p=new Pen(accent,u(2))){p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;g.DrawPolygon(p,new[]{new PointF(x+w*.5f,y+h*.04f),new PointF(x+w*.97f,y+h*.9f),new PointF(x+w*.03f,y+h*.9f)});g.DrawLine(p,x+w*.5f,y+h*.35f,x+w*.5f,y+h*.58f);}
 using(var b=new SolidBrush(accent))g.FillEllipse(b,x+w*.5f-u(2),y+h*.71f,u(4),u(4));}
}
sealed class ModalCard:Panel {
 readonly Color bg,line;
 public ModalCard(Color bg,Color line){this.bg=bg;this.line=line;BackColor=bg;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Padding=new Padding(12,9,12,9);}
 protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.Clear(Skin.Card);g.SmoothingMode=SmoothingMode.AntiAlias;int rad=(int)Math.Round(11*g.DpiX/96f);var r=new Rectangle(0,0,Width-1,Height-1);Skin.Fill(g,r,rad,bg);Skin.Outline(g,r,rad,line);}
}
internal sealed class RescueModal:Form {
 internal readonly StyledButton CancelAction,CloseAction,ConfirmAction;
 internal readonly RichTextBox Details=new RichTextBox();
 internal bool Confirmed{get;private set;}internal bool IsConfirmation{get;private set;}
 readonly Font sectionFont=Skin.F(10.5f,FontStyle.Bold),detailFont=Skin.F(9.5f),pathFont=Skin.F(9);
 readonly Label heading,caption;
 public RescueModal(List<Pick> picks):this(true,picks,null){} public RescueModal(List<Pick> picks,int retained):this(true,picks,null,null,null,retained){}
 public RescueModal(List<string> lines):this(false,null,lines){}
 public RescueModal(List<string> lines,string title):this(false,null,lines,null,title){}
 public RescueModal(DiskSelection selection):this(true,null,null,selection){}
 private RescueModal(bool confirmation,List<Pick> picks,List<string> lines,DiskSelection disk=null,string reportTitle=null,int retained=0){
 bool diskMode=disk!=null;IsConfirmation=confirmation;Text=confirmation?(diskMode?"确认清理缓存":"确认强制结束"):(reportTitle??"操作记录");AccessibleName=Text;
 // A true modal WinForms window, not an HTML view. Close paths always default to cancel.
 FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.CenterParent;MaximizeBox=false;MinimizeBox=false;ControlBox=false;
 AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(610,confirmation?491:425);
 BackColor=Skin.Card;ForeColor=Skin.Ink;Font=Skin.F(10);KeyPreview=true;
 var root=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(23,18,23,17),ColumnCount=1,RowCount=confirmation?5:3,BackColor=Skin.Card};
 root.RowStyles.Add(new RowStyle(SizeType.Absolute,77));if(confirmation){root.RowStyles.Add(new RowStyle(SizeType.Absolute,83));root.RowStyles.Add(new RowStyle(SizeType.Absolute,37));}root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,66));Controls.Add(root);
 var top=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=3,RowCount=2,BackColor=Skin.Card};top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,65));top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,36));top.RowStyles.Add(new RowStyle(SizeType.Absolute,37));top.RowStyles.Add(new RowStyle(SizeType.Percent,100));
 var glyph=new ModalGlyph(confirmation){Dock=DockStyle.Fill,Margin=new Padding(0,0,12,9)};top.Controls.Add(glyph,0,0);top.SetRowSpan(glyph,2);
 heading=new Label{Text=Text,Font=Skin.F(19,FontStyle.Bold),ForeColor=Skin.Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty,AutoEllipsis=true};top.Controls.Add(heading,1,0);
 int groups=confirmation?(diskMode?disk.Groups.Length:picks.Select(p=>p.DisplayKey??p.AppKey).Distinct(Engine.CI).Count()):0;int count=confirmation?(diskMode?disk.Files.Length:picks.Count):0;
 caption=new Label{Text=confirmation?(diskMode?"即将删除 "+count+" 个已选文件 · "+DiskCleaner.Fmt(disk.Bytes):"即将结束 "+count+" 个选中进程 · "+groups+" 个软件"+(retained>0?" · 保留 "+retained+" 个只读":"")):(reportTitle==null?"查看最近一次清理或结束的处理结果":"仅查看已识别候选及路径，不扩大清理权限"),Font=Skin.F(10),ForeColor=Skin.Sub,Dock=DockStyle.Fill,TextAlign=ContentAlignment.TopLeft,Margin=new Padding(0,2,0,0),AutoEllipsis=false};top.Controls.Add(caption,1,1);
 CloseAction=new StyledButton("×",Skin.Card,Skin.Sub,Skin.Card){Dock=DockStyle.Top,Height=31,Margin=Padding.Empty,Font=Skin.F(16),AccessibleName=confirmation?"关闭（取消）":"关闭窗口",TabIndex=2};CloseAction.Click+=(o,e)=>CancelNow();top.Controls.Add(CloseAction,2,0);root.Controls.Add(top,0,0);
 int detailRow=confirmation?3:1;
 if(confirmation){var warning=new ModalCard(Color.FromArgb(255,247,237),Color.FromArgb(245,225,197)){Dock=DockStyle.Fill,Margin=new Padding(0,0,0,4),Padding=new Padding(13,8,13,7)};
 var warnText=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,BackColor=warning.BackColor};warnText.RowStyles.Add(new RowStyle(SizeType.Absolute,24));warnText.RowStyles.Add(new RowStyle(SizeType.Percent,100));
 var warnTitle=new Label{Text=diskMode?"删除不可撤销，不进入回收站":"未保存的工作可能丢失",Font=Skin.F(10.5f,FontStyle.Bold),Dock=DockStyle.Fill,ForeColor=Color.FromArgb(173,93,28),Margin=Padding.Empty,TextAlign=ContentAlignment.MiddleLeft};warnText.Controls.Add(warnTitle,0,0);
 var warnDetail=new Label{Text=diskMode?"只处理选中扫描快照的白名单文件；跳过正在使用、权限不足、链接或身份变化的项目。":"请先保存工作。只结束本次明确选中、逐个复核的进程；未选和只读组件保留，新实例不会追杀。",Font=Skin.F(9.5f),ForeColor=Color.FromArgb(134,101,72),Dock=DockStyle.Fill,Margin=Padding.Empty,TextAlign=ContentAlignment.TopLeft,AutoEllipsis=false};warnText.Controls.Add(warnDetail,0,1);warning.Controls.Add(warnText);root.Controls.Add(warning,0,1);
 var sub=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1};sub.RowStyles.Add(new RowStyle(SizeType.Percent,100));sub.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));sub.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,170));
 sub.Controls.Add(new Label{Text=diskMode?"将清理的缓存类别及目录":"将结束的进程",Font=Skin.F(11,FontStyle.Bold),ForeColor=Skin.Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty},0,0);
 sub.Controls.Add(new Label{Text=count+(diskMode?" 个文件 · 可滚动查看":" 个进程 · 可滚动查看"),Font=Skin.F(9),ForeColor=Skin.Sub,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight,Margin=Padding.Empty},1,0);root.Controls.Add(sub,0,2);}
 var frame=new ModalCard(Skin.Faint,Skin.Line){Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(11,10,8,10)};
 Details.Dock=DockStyle.Fill;Details.ReadOnly=true;Details.Multiline=true;Details.BorderStyle=BorderStyle.None;Details.WordWrap=true;Details.ScrollBars=RichTextBoxScrollBars.Vertical;Details.BackColor=Skin.Faint;Details.ForeColor=Skin.Ink;Details.Font=detailFont;Details.DetectUrls=false;Details.TabStop=false;Details.HideSelection=false;Details.AccessibleName=confirmation?(diskMode?"完整待清理缓存类别及目录（可滚动）":"完整待结束进程明细（可滚动）"):"最近一次实际操作结果（可滚动）";
 frame.Controls.Add(Details);root.Controls.Add(frame,0,detailRow);
 if(diskMode){foreach(var c in disk.Groups){Append(c.Name+"  ·  "+c.Files.Count+" 个文件 / "+DiskCleaner.Fmt(c.Bytes)+"\r\n",sectionFont,Skin.Ink);foreach(var group in c.Files.GroupBy(f=>f.Root.Path,Engine.CI))Append("    "+group.Key+"\r\n    "+group.Count()+" 个 / "+DiskCleaner.Fmt(group.Sum(f=>f.Bytes))+"\r\n",pathFont,Skin.Sub);Append("\r\n",pathFont,Skin.Sub);}}else if(confirmation){foreach(var group in picks.GroupBy(x=>x.DisplayKey??x.AppKey,Engine.CI)){
  var first=group.First();Append((first.DisplayName??first.AppName)+"  ·  "+group.Count()+" 个进程\r\n",sectionFont,Skin.Ink);
  string rootPath=first.DisplayPath??first.AppPath??first.P.File;Append(rootPath+"\r\n",pathFont,Skin.Sub);
  foreach(var p in group){Append("    "+DisplayNames.ChildLabel(p.P)+"   •   PID "+p.P.Id+"\r\n",detailFont,Skin.Ink);if(!Engine.CI.Equals(p.P.File,rootPath))Append("      "+p.P.File+"\r\n",pathFont,Skin.Sub);}
  Append("\r\n",pathFont,Skin.Sub);}
 }else if(lines!=null&&lines.Count>0){foreach(var line in lines)Append(line+"\r\n\r\n",detailFont,Skin.Ink);}else Append("暂无操作记录。",sectionFont,Skin.Sub);
 Details.SelectionStart=0;Details.SelectionLength=0;Details.ScrollToCaret();
 var footer=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(0,15,0,3),ColumnCount=confirmation?3:2,RowCount=1,BackColor=Skin.Card};
 footer.RowStyles.Add(new RowStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,confirmation?100:122));
 if(confirmation)footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,158));
 var safety=new Label{Text=confirmation?(diskMode?"逐文件复核身份，跳过风险项。":"仅处理已勾选且复核通过的进程。"):(reportTitle==null?"记录仅显示最近一次操作。":"全盘发现结果仅保留本次扫描。"),Font=Skin.F(9),ForeColor=Skin.Sub,Dock=DockStyle.Fill,Margin=new Padding(0,0,8,0),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};footer.Controls.Add(safety,0,0);
 CancelAction=new StyledButton(confirmation?"取消":"关闭",confirmation?Skin.BlueBg:Skin.Blue,confirmation?Skin.Blue:Color.White,confirmation?Color.FromArgb(210,226,253):Skin.Blue){Dock=DockStyle.Fill,Margin=new Padding(0,0,confirmation?9:0,0),TabIndex=0,DialogResult=DialogResult.Cancel,AccessibleName=confirmation?(diskMode?"取消清理":"取消强制结束"):"关闭操作记录"};CancelAction.Click+=(o,e)=>CancelNow();footer.Controls.Add(CancelAction,1,0);
 if(confirmation){ConfirmAction=new StyledButton(diskMode?"确认删除缓存":"强制结束",Skin.Red,Color.White,Skin.Red,diskMode?"trash":"power"){Dock=DockStyle.Fill,Margin=Padding.Empty,TabIndex=1,DialogResult=DialogResult.None,AccessibleName=diskMode?"确认删除所选缓存":"确认强制结束所选进程"};ConfirmAction.Click+=(o,e)=>ConfirmNow();footer.Controls.Add(ConfirmAction,2,0);}
 root.Controls.Add(footer,0,detailRow+1);AcceptButton=CancelAction;CancelButton=CancelAction;
 }
 void Append(string line,Font font,Color color){Details.SelectionStart=Details.TextLength;Details.SelectionLength=0;Details.SelectionFont=font;Details.SelectionColor=color;Details.AppendText(line??"");}
 void ConfirmNow(){if(!IsConfirmation||ConfirmAction==null||!ConfirmAction.Enabled)return;Confirmed=true;DialogResult=DialogResult.Yes;Close();}
 void CancelNow(){Confirmed=false;DialogResult=DialogResult.Cancel;Close();}
 bool HandleModalKey(Keys key){if(key==Keys.Escape){CancelNow();return true;}if(key==Keys.Enter){if(IsConfirmation&&ConfirmAction!=null&&ConfirmAction.Enabled&&ConfirmAction.Focused)ConfirmAction.PerformClick();else CancelNow();return true;}return false;}
 protected override bool ProcessCmdKey(ref Message msg,Keys keyData){return HandleModalKey(keyData)||base.ProcessCmdKey(ref msg,keyData);}
 protected override bool ProcessDialogKey(Keys keyData){return HandleModalKey(keyData)||base.ProcessDialogKey(keyData);}
 protected override void OnShown(EventArgs e){base.OnShown(e);var work=Screen.FromControl(Owner??this).WorkingArea;int w=Math.Min(Width,work.Width-14),h=Math.Min(Height,work.Height-14);if(w<Width||h<Height){Size=new Size(w,h);CenterToParent();}ActiveControl=CancelAction;CancelAction.Select();CancelAction.Focus();}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ClassStyle|=0x00020000;return cp;}}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);RoundFrame();}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(IsHandleCreated)RoundFrame();}
 void RoundFrame(){if(Width<20||Height<20)return;using(var g=CreateGraphics())using(var path=Skin.Round(new Rectangle(0,0,Width,Height),(int)Math.Round(14*g.DpiX/96f))){var old=Region;Region=new Region(path);if(old!=null)old.Dispose();}}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Skin.Outline(e.Graphics,new Rectangle(0,0,Width-1,Height-1),(int)Math.Round(14*e.Graphics.DpiX/96f),Skin.Line);}
 protected override void OnFormClosing(FormClosingEventArgs e){if(!Confirmed)DialogResult=DialogResult.Cancel;base.OnFormClosing(e);}
 protected override void Dispose(bool d){if(d){sectionFont.Dispose();detailFont.Dispose();pathFont.Dispose();}base.Dispose(d);}
}


internal sealed class StableTree:TreeView {
 [DllImport("user32",CharSet=CharSet.Auto)]static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 public StableTree(){SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);DoubleBuffered=true;HotTracking=false;}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.Style|=0x8000;return cp;}} // TVS_NOHSCROLL, rows use ellipsis.
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SendMessage(Handle,0x112C,(IntPtr)4,(IntPtr)4);} // TVS_EX_DOUBLEBUFFER
 internal void InvalidateRow(TreeNode node){if(node==null||node.TreeView!=this||!node.IsVisible)return;var b=node.Bounds;var band=Rectangle.Intersect(ClientRectangle,new Rectangle(0,b.Top,ClientSize.Width,Math.Max(ItemHeight,b.Height)));if(!band.IsEmpty)Invalidate(band,false);}
 internal TreeNode NodeAtY(int y){if(y<0||y>=ClientSize.Height)return null;for(var n=TopNode;n!=null;n=n.NextVisibleNode){var b=n.Bounds;if(b.Top>y)break;if(y>=b.Top&&y<b.Top+ItemHeight)return n;}return null;}
}

internal sealed class SectionTag {internal readonly bool Foreground;internal readonly int Count;internal SectionTag(bool foreground,int count){Foreground=foreground;Count=count;}internal string Name{get{return Foreground?"应用程序":"后台进程";}}}
internal sealed class Desk:Form {
 internal StableTree tree=new StableTree();internal Button trim,end;internal HashSet<string> checks=new HashSet<string>();internal TextBox search=new TextBox();internal Choice sort=new Choice(),filter=new Choice();internal bool Ending{get;private set;}
 readonly Nav memNav=new Nav("内存清理","memory"),procNav=new Nav("进程管理","apps"),diskNav=new Nav("硬盘清理","disk");
 readonly Panel workspace=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Skin.Canvas};TableLayoutPanel processPage;internal DiskPage DiskView{get;private set;}internal bool DiskMode{get;private set;}
 readonly Overview overview=new Overview(); readonly ToolTip resultTip=new ToolTip();
 readonly Label title=new Label(),subtitle=new Label(),info=new Label(),selection=new Label(),result=new Label(),foot=new Label(),status=new Label(),empty=new Label(),emptyHelp=new Label();
 readonly Panel overlay=new Panel();internal readonly StyledButton AdminAction;internal Button quick;readonly Button refresh,details,clear,expand;readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer(),hoverTimer=new System.Windows.Forms.Timer(); GridHeader headers;int headerWidth=-1;
 readonly Font cell=Skin.F(10.5f),cellBold=Skin.F(10.5f,FontStyle.Bold),cellSmall=Skin.F(9.5f);
 bool draw,busy,pending,manualPending,modalOpen,overTree;System.Threading.CancellationTokenSource operationCancel;int generation;Snapshot current,deferred;List<string> report=new List<string>();string priorResult;bool priorEnding;TreeNode hovered,hoverRequest;DateTime hoverLeaveDue=DateTime.MinValue,interactionUntil=DateTime.MinValue,lastScanRequest=DateTime.MinValue,lastMetricUpdate=DateTime.MinValue;HashSet<string> duplicateNames=new HashSet<string>(Engine.CI);Dictionary<string,bool> commonCache=new Dictionary<string,bool>(Engine.CI);readonly HashSet<string> presentationPending=new HashSet<string>(Engine.CI);bool presentationSearchDirty;
 internal Desk(){
 Text="软件急救台 · 4.4";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);ClientSize=new Size(1180,794);MinimumSize=new Size(1000,700);AutoScaleDimensions=new SizeF(96F,96F);AutoScaleMode=AutoScaleMode.Dpi;Font=Skin.F(10);BackColor=Skin.Canvas;ForeColor=Skin.Ink;StartPosition=FormStartPosition.CenterScreen;
 var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=Skin.Canvas};root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,205));root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(root);
 var side=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Skin.NavBg};side.Paint+=(o,e)=>{using(var p=new Pen(Skin.Line))e.Graphics.DrawLine(p,side.Width-1,0,side.Width-1,side.Height);};root.Controls.Add(side,0,0);
 var navBox=new TableLayoutPanel{Dock=DockStyle.Top,Height=282,ColumnCount=1,RowCount=6,Padding=new Padding(16,17,16,0),Margin=Padding.Empty,BackColor=Skin.NavBg};
 foreach(int h in new[]{76,32,49,49,49,7})navBox.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
 var brand=new Brand{Dock=DockStyle.Fill,Margin=Padding.Empty};navBox.Controls.Add(brand,0,0);var section=LabelOf("工作台",9,Skin.Sub,true);section.Padding=new Padding(13,0,0,0);navBox.Controls.Add(section,0,1);memNav.Dock=procNav.Dock=diskNav.Dock=DockStyle.Fill;memNav.Margin=procNav.Margin=diskNav.Margin=new Padding(0,2,0,2);navBox.Controls.Add(memNav,0,2);navBox.Controls.Add(procNav,0,3);navBox.Controls.Add(diskNav,0,4);side.Controls.Add(navBox);
 var sideBottom=new TableLayoutPanel{Dock=DockStyle.Bottom,Height=137,ColumnCount=1,RowCount=2,Padding=new Padding(16,0,16,15),BackColor=Skin.NavBg};sideBottom.RowStyles.Add(new RowStyle(SizeType.Absolute,85));sideBottom.RowStyles.Add(new RowStyle(SizeType.Percent,100));var guard=new SafetyPanel{Dock=DockStyle.Fill,Margin=Padding.Empty};sideBottom.Controls.Add(guard,0,0);var version=LabelOf("V4.4 · 本地运行",8.5f,Skin.Sub);version.Padding=new Padding(6,0,0,0);sideBottom.Controls.Add(version,0,1);side.Controls.Add(sideBottom);
 var page=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(25,19,25,11),ColumnCount=1,RowCount=5,BackColor=Skin.Canvas};
 foreach(float h in new float[]{81,153,-1,108,28})page.RowStyles.Add(h<0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,h));processPage=page;root.Controls.Add(workspace,1,0);workspace.Controls.Add(page);
 var head=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=2};head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,223));head.RowStyles.Add(new RowStyle(SizeType.Absolute,45));head.RowStyles.Add(new RowStyle(SizeType.Percent,100));Configure(title,26,Skin.Ink,true);Configure(subtitle,10,Skin.Sub);head.Controls.Add(title,0,0);head.Controls.Add(subtitle,0,1);
 status.Text=PrivilegePolicy.Self.Admin?"● 管理员权限":"● 普通权限";Configure(status,9.5f,Skin.Green,true);status.TextAlign=ContentAlignment.MiddleRight;head.Controls.Add(status,1,0);AdminAction=new StyledButton(PrivilegePolicy.Self.Admin?"管理员模式已开启":"以管理员身份重新打开",Skin.Card,Skin.Blue,Skin.Line,"shield"){Dock=DockStyle.Fill,Margin=new Padding(2,2,0,3),Font=Skin.F(9.5f),AccessibleName="以管理员身份重新打开软件急救台"};AdminAction.Click+=(o,e)=>ReopenAdmin();head.Controls.Add(AdminAction,1,1);page.Controls.Add(head,0,0);
 var hero=new Surface{Dock=DockStyle.Fill,Margin=new Padding(0,0,0,10),Padding=new Padding(9,6,9,11)};overview.Dock=DockStyle.Fill;overview.Margin=Padding.Empty;hero.Controls.Add(overview);page.Controls.Add(hero,0,1);
 var listOuter=new Surface{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(10,8,10,10)};
 var list=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(7,5,7,3),BackColor=Skin.Card,ColumnCount=1,RowCount=4};list.RowStyles.Add(new RowStyle(SizeType.Absolute,35));list.RowStyles.Add(new RowStyle(SizeType.Absolute,49));list.RowStyles.Add(new RowStyle(SizeType.Absolute,32));list.RowStyles.Add(new RowStyle(SizeType.Percent,100));listOuter.Controls.Add(list);
 var listTop=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1,BackColor=Skin.Card};listTop.RowStyles.Add(new RowStyle(SizeType.Percent,100));listTop.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,116));listTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
 var listTitle=LabelOf("应用列表",14,Skin.Ink,true);listTitle.Padding=new Padding(5,0,0,0);listTop.Controls.Add(listTitle,0,0);Configure(info,9.5f,Skin.Sub);info.Text="正在读取…";info.TextAlign=ContentAlignment.MiddleRight;info.Padding=new Padding(0,0,5,0);listTop.Controls.Add(info,1,0);list.Controls.Add(listTop,0,0);
 var toolbar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=5,RowCount=1,Margin=Padding.Empty,Padding=new Padding(0,5,0,7),BackColor=Skin.Card};toolbar.RowStyles.Add(new RowStyle(SizeType.Percent,100));toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));foreach(int w in new[]{122,114,90,99})toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,w));
 var searchWrap=new SearchShell(search){Dock=DockStyle.Fill,Margin=new Padding(0,0,9,0)};toolbar.Controls.Add(searchWrap,0,0);
 SetupCombo(sort,new[]{"常用优先","驻留内存 ↓","名称 A–Z","进程数 ↓","未响应优先","专用提交 ↓"});SetupCombo(filter,new[]{"全部软件","常用软件","未响应软件","后台软件"});toolbar.Controls.Add(sort,1,0);toolbar.Controls.Add(filter,2,0);
 expand=Btn("展开全部",Skin.Card,Skin.Sub,Skin.Line);refresh=Btn("刷新",Skin.Card,Skin.Sub,Skin.Line,"refresh");toolbar.Controls.Add(expand,3,0);toolbar.Controls.Add(refresh,4,0);refresh.Margin=Padding.Empty;list.Controls.Add(toolbar,0,1);
 headers=new GridHeader(tree){Dock=DockStyle.Fill,Margin=Padding.Empty};list.Controls.Add(headers,0,2);var treeWrap=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Skin.Card};list.Controls.Add(treeWrap,0,3);tree.CheckBoxes=true;tree.Dock=DockStyle.Fill;tree.ShowNodeToolTips=true;tree.HideSelection=false;tree.FullRowSelect=true;tree.BorderStyle=BorderStyle.None;tree.ShowLines=false;tree.ShowPlusMinus=true;tree.ShowRootLines=true;tree.DrawMode=TreeViewDrawMode.OwnerDrawAll;tree.ItemHeight=43;tree.Indent=24;tree.Font=cell;tree.BackColor=Skin.Card;tree.ForeColor=Skin.Ink;tree.AccessibleName="软件分组及子进程列表";treeWrap.Controls.Add(tree);tree.DrawNode+=DrawNode;tree.SizeChanged+=(o,e)=>UpdateHeaderWidth();tree.AfterExpand+=(o,e)=>UpdateHeaderWidth();tree.AfterCollapse+=(o,e)=>UpdateHeaderWidth();tree.MouseEnter+=(o,e)=>{overTree=true;hoverLeaveDue=DateTime.MinValue;};tree.MouseMove+=(o,e)=>RequestHover(e.Y);tree.MouseLeave+=(o,e)=>RequestLeave();tree.MouseDown+=(o,e)=>PauseStructure();tree.MouseWheel+=(o,e)=>PauseStructure();tree.KeyDown+=(o,e)=>PauseStructure();
 overlay.Dock=DockStyle.Fill;overlay.BackColor=Skin.Card;var emptyBox=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=4,ColumnCount=1,Padding=new Padding(15)};emptyBox.RowStyles.Add(new RowStyle(SizeType.Percent,50));emptyBox.RowStyles.Add(new RowStyle(SizeType.Absolute,38));emptyBox.RowStyles.Add(new RowStyle(SizeType.Absolute,30));emptyBox.RowStyles.Add(new RowStyle(SizeType.Percent,50));Configure(empty,14,Skin.Ink,true);empty.Text="正在读取应用";empty.TextAlign=ContentAlignment.MiddleCenter;Configure(emptyHelp,9.5f,Skin.Sub);emptyHelp.Text="正在检查可操作的进程";emptyHelp.TextAlign=ContentAlignment.MiddleCenter;emptyBox.Controls.Add(empty,0,1);emptyBox.Controls.Add(emptyHelp,0,2);overlay.Controls.Add(emptyBox);treeWrap.Controls.Add(overlay);overlay.BringToFront();page.Controls.Add(listOuter,0,2);
 var actionOuter=new Surface{Dock=DockStyle.Fill,Margin=new Padding(0,10,0,0),Padding=new Padding(18,7,18,11)};
 var actionCard=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(0,1,0,0),ColumnCount=2,RowCount=2,BackColor=Skin.Card};actionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));actionCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,286));actionCard.RowStyles.Add(new RowStyle(SizeType.Percent,56));actionCard.RowStyles.Add(new RowStyle(SizeType.Percent,44));actionOuter.Controls.Add(actionCard);
 Configure(selection,12,Skin.Ink,true);selection.Text="未选择任何进程";actionCard.Controls.Add(selection,0,0);Configure(result,9.5f,Skin.Sub);result.Text=String.IsNullOrEmpty(LaunchPolicy.StartupNotice)?"选择要操作的软件或子进程。":LaunchPolicy.StartupNotice;actionCard.Controls.Add(result,0,1);
 var controls=new TableLayoutPanel{Dock=DockStyle.Fill,BackColor=Skin.Card,Margin=Padding.Empty,ColumnCount=2,RowCount=1};controls.RowStyles.Add(new RowStyle(SizeType.Percent,100));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,101));controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));clear=Btn("取消选择",Skin.Card,Skin.Sub,Skin.Line);controls.Controls.Add(clear,0,0);
 var primary=new Panel{Dock=DockStyle.Fill,BackColor=Skin.Card,Margin=new Padding(0,1,0,1)};trim=Btn("清理所选内存",Skin.Blue,Color.White,Skin.Blue,"memory");end=Btn("强制结束所选",Skin.Red,Color.White,Skin.Red,"power");trim.Margin=end.Margin=Padding.Empty;primary.Controls.Add(trim);primary.Controls.Add(end);controls.Controls.Add(primary,1,0);actionCard.Controls.Add(controls,1,0);
 details=Btn("操作记录",Skin.Card,Skin.Sub,Skin.Card);details.Dock=DockStyle.Right;details.Width=100;details.Margin=new Padding(0,2,0,2);var links=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=2,RowCount=1};
 links.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));links.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,100));
 quick=Btn("选大内存后台",Skin.Card,Skin.Blue,Skin.Card);quick.Margin=details.Margin;
 quick.Click+=(o,e)=>QuickPick();links.Controls.Add(quick,0,0);links.Controls.Add(details,1,0);actionCard.Controls.Add(links,1,1);page.Controls.Add(actionOuter,0,3);
 Configure(foot,9,Skin.Sub);foot.Padding=new Padding(4,0,0,0);foot.Text="已隐藏必要系统及安全进程";page.Controls.Add(foot,0,4);
 tree.BeforeSelect+=(o,e)=>{if(e.Node!=null&&e.Node.Tag is SectionTag)e.Cancel=true;};tree.BeforeCheck+=(o,e)=>{if(!draw&&(busy||e.Node==null||!CanSelectNode(e.Node)))e.Cancel=true;};tree.AfterCheck+=(o,e)=>OnCheck(e.Node);tree.AfterExpand+=(o,e)=>ToggleExpandLabel();tree.AfterCollapse+=(o,e)=>ToggleExpandLabel();search.TextChanged+=(o,e)=>{checks.Clear();Render(true);};sort.SelectedIndexChanged+=(o,e)=>{if(headers!=null)headers.SetPrivate(sort.SelectedIndex==5);Render(true);tree.Invalidate();};filter.SelectedIndexChanged+=(o,e)=>{checks.Clear();Render(true);};
 refresh.Click+=(o,e)=>Scan();expand.Click+=(o,e)=>{if(AppNodes().Any(n=>!n.IsExpanded))tree.ExpandAll();else tree.CollapseAll();ToggleExpandLabel();};clear.Click+=(o,e)=>{if(busy&&operationCancel!=null){operationCancel.Cancel();result.Text="正在停止后续操作，已经发出的操作不能撤销。";Buttons();return;}if(!busy){checks.Clear();Render();}};trim.Click+=(o,e)=>Action(false);end.Click+=(o,e)=>Action(true);details.Click+=(o,e)=>ShowDetails();memNav.Click+=(o,e)=>Navigate(false);procNav.Click+=(o,e)=>Navigate(true);diskNav.Click+=(o,e)=>NavigateDisk();
 page.SizeChanged+=(o,e)=>{if(page.Height<=0)return;using(var gg=page.CreateGraphics()){float scale=gg.DpiY/96f;float logical=page.ClientSize.Height/scale;float[] target=logical<690?new float[]{69,140,-1,100,24}:new float[]{81,153,-1,108,28};for(int i=0;i<target.Length;i++)if(target[i]>=0&&Math.Abs(page.RowStyles[i].Height-target[i]*scale)>1)page.RowStyles[i].Height=target[i]*scale;}};KeyPreview=true;KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Escape&&search.Focused&&search.TextLength>0){search.Clear();e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.F5){if(DiskMode)DiskView.StartScan(DiskView.LastDeep);else Scan();e.Handled=true;}else if(!DiskMode&&e.Control&&e.KeyCode==Keys.F){search.Focus();e.Handled=true;}};
 Shown+=(o,e)=>{FitScreen();Scan();timer.Start();};timer.Interval=1000;timer.Tick+=(o,e)=>TickRefresh();hoverTimer.Interval=50;hoverTimer.Tick+=(o,e)=>ApplyHover();FormClosing+=(o,e)=>{if(busy){if(operationCancel!=null)operationCancel.Cancel();result.Text="操作尚未结束，正在停止后续；请等待结果后关闭。";e.Cancel=true;Buttons();}else if(DiskView!=null&&DiskView.IsBusy){DiskView.CancelWork();e.Cancel=true;}};FormClosed+=(o,e)=>{timer.Stop();hoverTimer.Stop();PresentationStore.Updated-=PresentationChanged;};PresentationStore.Updated+=PresentationChanged;Navigate(false);Buttons();
 }
static void Configure(Label l,float size,Color color,bool bold=false){l.Dock=DockStyle.Fill;l.Margin=Padding.Empty;l.ForeColor=color;l.Font=Skin.F(size,bold?FontStyle.Bold:FontStyle.Regular);l.TextAlign=ContentAlignment.MiddleLeft;l.AutoEllipsis=true;}
 static Label LabelOf(string text,float size,Color color,bool bold=false){var l=new Label{Text=text};Configure(l,size,color,bold);return l;}
 Button Btn(string txt,Color back,Color fore,Color border,string glyph=""){return new StyledButton(txt,back,fore,border,glyph){Dock=DockStyle.Fill,Margin=new Padding(0,0,9,0)};}
 void SetupCombo(Choice cb,string[] values){cb.Dock=DockStyle.Fill;cb.Margin=new Padding(0,0,9,0);cb.Set(values);}
 internal void Navigate(bool ending){if(busy||(DiskView!=null&&DiskView.IsBusy))return;DiskMode=false;diskNav.Active=false;diskNav.Invalidate();if(DiskView!=null)DiskView.Hide();processPage.Show();processPage.BringToFront();bool changed=Ending!=ending;Ending=ending;memNav.Active=!ending;procNav.Active=ending;memNav.Invalidate();procNav.Invalidate();trim.Visible=!ending;end.Visible=ending;if(ending)end.BringToFront();else trim.BringToFront();title.Text=ending?"进程管理":"内存清理";subtitle.Text=ending?"点击“定位未响应”展开卡顿软件，可单独勾选子进程。":"快选按单个进程驻留内存筛选，跳过前台、卡顿和常用软件。";if(changed){checks.Clear();Render();}result.Text=priorResult!=null&&priorEnding==ending?priorResult:(ending?"强制结束前请保存工作，操作需要再次确认。":"驻留工作集可能重新增长；专用提交与物理占用不同。");Buttons();}
 internal void NavigateDisk(){if(busy||(DiskView!=null&&DiskView.IsBusy))return;checks.Clear();Render();DiskMode=true;memNav.Active=procNav.Active=false;diskNav.Active=true;memNav.Invalidate();procNav.Invalidate();diskNav.Invalidate();processPage.Hide();if(DiskView==null){DiskView=new DiskPage();DiskView.BusyChanged+=Buttons;workspace.Controls.Add(DiskView);}DiskView.Show();DiskView.BringToFront();DiskView.Open();Buttons();}
 void FitScreen(){var area=Screen.FromControl(this).WorkingArea;int w=Math.Min(Width,area.Width-16),h=Math.Min(Height,area.Height-16);MinimumSize=new Size(Math.Min(MinimumSize.Width,Math.Max(700,area.Width-16)),Math.Min(MinimumSize.Height,Math.Max(470,area.Height-16)));if(Width!=w||Height!=h)Size=new Size(Math.Max(MinimumSize.Width,w),Math.Max(MinimumSize.Height,h));}
 void Buttons(){quick.Text=Ending?(filter.SelectedIndex==2?"返回全部软件":"定位未响应"):"选后台 ≥ 200 MB";quick.Enabled=!busy&&!DiskMode&&current!=null&&(!pending||!manualPending);AdminAction.Enabled=LaunchPolicy.AutoEdition&&!PrivilegePolicy.Self.Admin&&PrivilegePolicy.Self.Allowed&&!DiskMode&&!busy&&!pending&&!modalOpen;bool actionable=!DiskMode&&!busy&&(!pending||!manualPending)&&checks.Count>0;trim.Enabled=actionable&&!Ending;end.Enabled=actionable&&Ending;refresh.Enabled=!busy&&!pending;details.Enabled=report.Count>0&&!busy;clear.Text=busy&&operationCancel!=null?"停止后续":"取消选择";clear.Enabled=busy?operationCancel!=null&&!operationCancel.IsCancellationRequested:checks.Count>0;expand.Enabled=AppNodes().Any()&&!busy;memNav.Enabled=procNav.Enabled=diskNav.Enabled=!busy&&(DiskView==null||!DiskView.IsBusy);sort.Enabled=filter.Enabled=!busy;var picks=Selected();selection.Text=picks.Count==0?(AppNodes().Any(n=>((App)n.Tag).Items.Any(p=>p.NeedsAdmin))?"未选择 · 部分软件需管理员权限":"未选择任何进程"):"已选 "+AppNodes().Count(n=>((App)n.Tag).Items.Any(p=>p.CanAct&&checks.Contains(p.Key)))+" 个软件 / "+picks.Count+" 个进程  ·  "+SelectedMetric(picks);}
 void ReopenAdmin(){
  if(!LaunchPolicy.AutoEdition||DiskMode||busy||pending||modalOpen||PrivilegePolicy.Self.Admin||!PrivilegePolicy.Self.Allowed)return;
  if(!LaunchPolicy.CanRequest(PrivilegePolicy.Self)){result.Text="无法确认本次交互登录账户，未请求管理员权限。";return;}
  try{
   var info=PrivilegePolicy.BuildAdminStartInfo(PrivilegePolicy.Self,Application.ExecutablePath);
   // This is solely a user-initiated standard Windows UAC prompt. No credential handling,
   // auto-elevation or privilege enabling; the new instance never inherits checked targets.
   using(var child=System.Diagnostics.Process.Start(info)){if(child==null){result.Text="未启动管理员版本，没有操作进程。";return;}}
   checks.Clear();Close();
  }catch(System.ComponentModel.Win32Exception e){
   result.Text=e.NativeErrorCode==1223?"已取消管理员授权，未操作进程。":"无法以管理员打开，可在同一账户的任务管理器中处理。";status.Text="● 普通权限";status.ForeColor=Skin.Sub;
  }catch(Exception){result.Text="未能启动管理员版本，未操作进程。";}
 }
 void Ui(Action fn){try{if(!IsDisposed&&!Disposing&&IsHandleCreated)BeginInvoke((MethodInvoker)delegate{if(!IsDisposed&&!Disposing)fn();});}catch(InvalidOperationException){}}
 
 void UpdateHeaderWidth(){if(headers==null)return;int w=tree.ClientSize.Width;if(w==headerWidth)return;headerWidth=w;headers.Invalidate();}
 void PauseStructure(){interactionUntil=DateTime.UtcNow.AddMilliseconds(650);}
 void RequestHover(int y){overTree=true;hoverLeaveDue=DateTime.MinValue;var node=tree.NodeAtY(y);if(node!=null&&node.Tag is SectionTag)node=null;if(hoverRequest!=node){hoverRequest=node;if(!hoverTimer.Enabled)hoverTimer.Start();}}
 void RequestLeave(){if(tree.RectangleToScreen(tree.ClientRectangle).Contains(Cursor.Position))return;hoverLeaveDue=DateTime.UtcNow.AddMilliseconds(220);if(!hoverTimer.Enabled)hoverTimer.Start();}
 void ApplyHover(){if(hoverLeaveDue!=DateTime.MinValue&&DateTime.UtcNow>=hoverLeaveDue){hoverLeaveDue=DateTime.MinValue;overTree=false;hoverRequest=null;PauseStructure();}
 if(hovered!=hoverRequest){var old=hovered;hovered=hoverRequest;if(hovered!=null&&hovered.TreeView!=tree)hovered=hoverRequest=null;tree.InvalidateRow(old);tree.InvalidateRow(hovered);}
 if(hoverLeaveDue==DateTime.MinValue&&hovered==hoverRequest)hoverTimer.Stop();}
 bool Interacting(){return overTree||checks.Count>0||busy||modalOpen||search.Focused||DateTime.UtcNow<interactionUntil;}
 void RefreshMetric(){var m=new API.SystemMem();m.Size=(uint)Marshal.SizeOf(typeof(API.SystemMem));if(API.GlobalMemoryStatusEx(ref m))overview.Set(new Snapshot{Total=(long)m.Total,Available=(long)m.Avail});}
 internal void TickRefresh(){if(WindowState==FormWindowState.Minimized||DiskMode||busy||modalOpen||IsDisposed)return;ApplyPresentationUpdates();var now=DateTime.UtcNow;if((now-lastMetricUpdate).TotalSeconds>=2){lastMetricUpdate=now;RefreshMetric();}
 if(deferred!=null&&!pending&&!Interacting()){var next=deferred;ApplySnapshot(next,false);}
 if(!pending&&(now-lastScanRequest).TotalSeconds>=(Interacting()?12:8)&&DateTime.UtcNow>=interactionUntil)Scan(false);if(pending&&(now-lastScanRequest).TotalSeconds>=15){status.Text="● 正在安全核验";status.ForeColor=Skin.Sub;}}
 internal void Scan(){Scan(true);}
 internal void Scan(bool manual){if(DiskMode||pending||busy||modalOpen||IsDisposed)return;pending=true;manualPending=manual||current==null;lastScanRequest=DateTime.UtcNow;int gen=++generation;if(manual){status.Text="● 正在扫描";status.ForeColor=Skin.Sub;}Buttons();
 Task.Run(()=>{var scan=Engine.Scan(Guard.Load());VisualGrouping.Prepare(scan);return scan;}).ContinueWith(t=>Ui(delegate{try{if(gen!=generation)return;if(t.IsFaulted){deferred=null;current=new Snapshot();Render(false);overview.Set(current);empty.Text="未能建立安全列表";emptyHelp.Text="保护信息无法确认，所有操作已禁用。请刷新重试。";result.Text="读取失败，未对任何进程执行操作。";status.Text="● 读取失败";status.ForeColor=Skin.Red;}else ApplySnapshot(t.Result,manual);}finally{pending=false;manualPending=false;Buttons();}}));}
 internal void Use(Snapshot snap){ApplySnapshot(snap,true);}
 List<App> ViewRows(Snapshot snap){IEnumerable<App> rows=VisualGrouping.For(snap);var q=search.Text.Trim();if(filter.SelectedIndex==1)rows=rows.Where(DisplayOrder.IsCommon);else if(filter.SelectedIndex==2)rows=rows.Where(a=>a.Items.Any(p=>p.Hung));else if(filter.SelectedIndex==3)rows=rows.Where(a=>!a.Items.Any(p=>p.Visible));if(q.Length>0)rows=rows.Where(a=>(DisplayOrder.Label(a)+" "+a.Name+" "+a.File+" "+String.Join(" ",a.Items.Select(p=>DisplayNames.ProcessLabel(p)+" "+p.Name+" "+p.Product+" "+p.Description+" "+p.Title+" "+p.Id))).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);var sorted=DisplayOrder.Sort(rows,sort.SelectedIndex).ToList();return sorted.Where(a=>a.Items.Any(p=>p.Visible)).Concat(sorted.Where(a=>!a.Items.Any(p=>p.Visible))).ToList();}
 internal IEnumerable<TreeNode> AppNodes(){return tree.Nodes.Cast<TreeNode>().Where(n=>n.Tag is App);}
 static string IdOf(TreeNode n){if(n==null||n.Tag==null)return null;var section=n.Tag as SectionTag;if(section!=null)return section.Foreground?"section:window":"section:background";var a=n.Tag as App;if(a!=null)return "a:"+a.Key;var p=n.Tag as Proc;return p==null?null:"p:"+p.Key;}
 TreeNode FindId(string id){if(id==null)return null;foreach(TreeNode n in tree.Nodes){if(Engine.CI.Equals(IdOf(n),id))return n;foreach(TreeNode c in n.Nodes)if(Engine.CI.Equals(IdOf(c),id))return c;}return null;}
 bool SameShape(List<App> rows){if(rows.Count!=AppNodes().Count())return false;var map=rows.ToDictionary(a=>a.Key,Engine.CI);foreach(TreeNode n in AppNodes()){var old=n.Tag as App;App a;if(old==null||!map.TryGetValue(old.Key,out a)||n.Nodes.Count!=a.Items.Count||old.Items.Any(p=>p.Visible)!=a.Items.Any(p=>p.Visible))return false;var ids=new HashSet<string>(a.Items.Select(x=>x.Key));foreach(TreeNode c in n.Nodes){var p=c.Tag as Proc;if(p==null||!ids.Contains(p.Key))return false;}}return true;}
 List<Pick> OriginalPicks(Snapshot snap){return snap==null?new List<Pick>():snap.Apps.SelectMany(a=>a.Items.Select(p=>new Pick{P=p,AppKey=a.Key,AppName=a.Name,AppPath=a.File})).ToList();}
 bool SameSelectionIdentity(Pick old,Pick fresh){return old!=null&&fresh!=null&&Engine.Match(old.P,fresh.P)&&Engine.CI.Equals(old.AppKey,fresh.AppKey);}
 // A PID/start pair is insufficient when executable identity or original group changed.
 // Never transfer an existing check to a replacement or a new grouping.
 void RetireStaleChecks(Snapshot snap){
  if(current==null||checks.Count==0)return;
  var old=OriginalPicks(current).ToDictionary(p=>p.P.Key);var fresh=OriginalPicks(snap).ToDictionary(p=>p.P.Key);
  foreach(var key in checks.ToArray()){Pick a,b;if(!old.TryGetValue(key,out a)||!fresh.TryGetValue(key,out b)||!b.P.CanAct||!SameSelectionIdentity(a,b))checks.Remove(key);}
 }
 bool SignificantOrder(List<App> rows){
  var prior=AppNodes().Select(n=>(App)n.Tag).ToList();if(prior.Count!=rows.Count)return true;
  var rank=rows.Select((a,i)=>new{a.Key,i}).ToDictionary(x=>x.Key,x=>x.i,Engine.CI);var latest=rows.ToDictionary(a=>a.Key,Engine.CI);
  int kind=sort.SelectedIndex;
  for(int i=1;i<prior.Count;i++){
   App a,b;if(!latest.TryGetValue(prior[i-1].Key,out a)||!latest.TryGetValue(prior[i].Key,out b))return true;
   if(rank[a.Key]<=rank[b.Key])continue;
   if(kind==2||kind==3)return true;
   if(kind==0||kind==4){if(a.Items.Any(p=>p.Hung)!=b.Items.Any(p=>p.Hung))return true;if(kind==0&&(DisplayOrder.IsCommon(a)!=DisplayOrder.IsCommon(b)||DisplayOrder.IsPrimary(a)!=DisplayOrder.IsPrimary(b)))return true;}
   long x=kind==5?a.PrivateBytes:a.Bytes,y=kind==5?b.PrivateBytes:b.Bytes;if(x<0||y<0){if(x!=y)return true;continue;}
   long diff=Math.Abs(x-y);long threshold=Math.Max(16L*1024*1024,(long)(Math.Max(x,y)*0.06));
   if(diff>=threshold)return true;
  }
  return false;
 }
 Proc[] ChildOrder(App a){return a.Items.OrderByDescending(x=>x.Visible).ThenByDescending(x=>sort.SelectedIndex==5?x.PrivateBytes:x.Bytes).ThenBy(x=>x.Birth).ThenBy(x=>x.Id).ToArray();}
 string SelectedMetric(List<Pick> picks){var vals=picks.Select(p=>sort.SelectedIndex==5?p.P.PrivateBytes:p.P.Bytes).ToList();string value=!vals.Any(x=>x>=0)?"—":(vals.Any(x=>x<0)?"≥ ":"")+Engine.Fmt(vals.Sum(x=>Math.Max(0,x)));return (sort.SelectedIndex==5?"专用提交 ":"驻留 ")+value;}

 internal void ApplySnapshot(Snapshot snap,bool manual){overview.Set(snap);PresentationStore.Warm(snap.Apps.SelectMany(a=>a.Items).Select(p=>p.File));var rows=ViewRows(snap);bool same=SameShape(rows);RetireStaleChecks(snap);if(current!=null&&(modalOpen||busy||(!same&&Interacting()))){RevokeUnavailable(snap);deferred=snap;status.Text="● 结构待更新";status.ForeColor=Skin.Sub;return;}
 bool reorder=(!same)||(!Interacting()&&(manual||SignificantOrder(rows)));current=snap;deferred=null;RefreshPresentationLabels();Reconcile(rows,reorder);
 status.Text=PrivilegePolicy.Self.Admin?"● 管理员 · 安全过滤":"● 普通权限 · 安全过滤";status.ForeColor=Skin.Green;foot.Text="已含后台/托盘应用 · 系统/服务/安全/远程保护已隐藏"+(snap.Time.Year>2000?"   ·   更新 "+snap.Time.ToString("HH:mm:ss"):"");}
 
 
 void RefreshPresentationLabels(){if(current==null)return;var apps=VisualGrouping.For(current);duplicateNames=new HashSet<string>(apps.GroupBy(DisplayOrder.Label,Engine.CI).Where(g=>g.Count()>1).Select(g=>g.Key),Engine.CI);commonCache=apps.ToDictionary(a=>a.Key,DisplayOrder.IsCommon,Engine.CI);}
 void PresentationChanged(string[] paths){Ui(delegate{foreach(var path in paths)presentationPending.Add(path);presentationSearchDirty=true;if(!busy&&!modalOpen)ApplyPresentationUpdates();});}
 void ApplyPresentationUpdates(){
  if(current==null||busy||modalOpen)return;
  if(presentationPending.Count>0){var changed=new HashSet<string>(presentationPending,Engine.CI);presentationPending.Clear();var prior=new HashSet<string>(duplicateNames,Engine.CI);
   RefreshPresentationLabels();draw=true;
   try{foreach(TreeNode n in AppNodes()){var a=(App)n.Tag;string label=DisplayOrder.Label(a),summary=Summary(a);bool redraw=changed.Contains(a.File)||prior.Contains(label)!=duplicateNames.Contains(label);if(n.Text!=summary){n.Text=summary;redraw=true;}var appTip=AppTip(a);if(n.ToolTipText!=appTip)n.ToolTipText=appTip;if(redraw)tree.InvalidateRow(n);
    foreach(TreeNode c in n.Nodes){var p=(Proc)c.Tag;string text=DisplayNames.ChildLabel(p);bool childChange=changed.Contains(p.File);if(c.Text!=text){c.Text=text;childChange=true;}var tip=Tip(p);if(c.ToolTipText!=tip)c.ToolTipText=tip;if(childChange)tree.InvalidateRow(c);}}
   }finally{draw=false;}
  }
  if(presentationSearchDirty&&search.Text.Trim().Length>0&&!overTree&&checks.Count==0&&!busy&&!modalOpen){var rows=ViewRows(current);if(!SameShape(rows))Reconcile(rows,true);presentationSearchDirty=false;}else if(search.TextLength==0)presentationSearchDirty=false;
 }

 static bool CanSelectNode(TreeNode n){var a=n.Tag as App;if(a!=null)return a.Actionable>0;var p=n.Tag as Proc;return p!=null&&p.CanAct;}
 static string AppTip(App a){return DisplayOrder.Label(a)+"\r\n"+a.File+DisplayNames.RegisteredInfo(a.File)+(VisualGrouping.IsComposite(a)?"\r\n同工作台可信组件显示归并，操作逐进程原身份核验":"")+"\r\n"+a.Items.Count+" 个进程 · "+a.Actionable+" 可操作"+"\r\n驻留工作集合计："+a.MemoryText+"\r\n专用提交量："+a.PrivateMemoryText+"（非物理驻留）"+(a.Items.Any(p=>p.Hung)?"\r\n存在未响应主窗口":"")+(a.Actionable<a.Items.Count?" · "+(a.Items.Count-a.Actionable)+" 只读":"")+(a.Items.Any(p=>p.NeedsAdmin)?" · "+a.Items.Count(p=>p.NeedsAdmin)+" 需管理员权限":"");}
 void RevokeUnavailable(Snapshot snap){
  if(current==null)return;var old=OriginalPicks(current).ToDictionary(p=>p.P.Key);var fresh=OriginalPicks(snap).ToDictionary(p=>p.P.Key);bool changed=false;draw=true;
  try{foreach(TreeNode n in AppNodes()){var a=(App)n.Tag;bool groupChanged=false;foreach(TreeNode c in n.Nodes){var p=(Proc)c.Tag;Pick previous,latest;
    bool same=old.TryGetValue(p.Key,out previous)&&fresh.TryGetValue(p.Key,out latest)&&SameSelectionIdentity(previous,latest);
    if(!same){if(p.CanAct||c.Checked||checks.Contains(p.Key)||p.Bytes>=0||p.PrivateBytes>=0){p.CanAct=false;p.Restriction="进程已退出、身份或分组已变化";checks.Remove(p.Key);if(c.Checked)c.Checked=false;p.Bytes=p.PrivateBytes=-1;groupChanged=changed=true;c.ToolTipText=Tip(p);tree.InvalidateRow(c);}continue;}
    var q=fresh[p.Key].P;bool childChanged=Engine.Fmt(p.Bytes)!=Engine.Fmt(q.Bytes)||Engine.Fmt(p.PrivateBytes)!=Engine.Fmt(q.PrivateBytes);
    p.Bytes=q.Bytes;p.PrivateBytes=q.PrivateBytes;
    if(p.Visible==q.Visible&&p.Hung!=q.Hung){p.Hung=q.Hung;childChanged=true;}
    if(p.CanAct&&!q.CanAct){p.CanAct=false;p.NeedsAdmin=q.NeedsAdmin;p.Restriction="权限已变化，仅显示";checks.Remove(p.Key);if(c.Checked)c.Checked=false;childChanged=true;}
    if(childChanged){groupChanged=changed=true;c.ToolTipText=Tip(p);tree.InvalidateRow(c);}
   }
   if(groupChanged){bool all=a.Actionable>0&&n.Nodes.Cast<TreeNode>().Where(c=>((Proc)c.Tag).CanAct).All(c=>c.Checked);if(n.Checked!=all)n.Checked=all;n.Text=Summary(a);n.ToolTipText=AppTip(a);tree.InvalidateRow(n);}
  }}finally{draw=false;}if(changed)Buttons();
 }

 string Summary(App a){int n=a.Items.Count(p=>p.CanAct&&checks.Contains(p.Key));return DisplayOrder.Label(a)+(n>0&&n<a.Actionable?"（部分 "+n+"/"+a.Actionable+"）":"");}

 void ToggleExpandLabel(){string value=AppNodes().Any(n=>!n.IsExpanded)?"展开全部":"收起全部";if(expand.Text!=value)expand.Text=value;}
 static string Tip(Proc p){return DisplayNames.ProcessLabel(p)+"\r\n"+p.File+DisplayNames.RegisteredInfo(p.File)+"\r\n文件描述："+p.Description+"\r\n产品："+p.Product+"\r\n"+p.Title+"\r\nPID "+p.Id+"\r\n驻留工作集："+Engine.Fmt(p.Bytes)+"\r\n专用提交量："+Engine.Fmt(p.PrivateBytes)+(p.Hung?"\r\n主窗口未响应":"")+(p.CanAct?"":"\r\n只读："+p.Restriction);}
 bool ProcChanged(Proc a,Proc b){return a==null||!Engine.CI.Equals(a.File,b.File)||!Engine.CI.Equals(a.Name,b.Name)||DisplayNames.ProcessLabel(a)!=DisplayNames.ProcessLabel(b)||Engine.Fmt(sort.SelectedIndex==5?a.PrivateBytes:a.Bytes)!=Engine.Fmt(sort.SelectedIndex==5?b.PrivateBytes:b.Bytes)||a.Visible!=b.Visible||a.Hung!=b.Hung||a.CanAct!=b.CanAct||a.Restriction!=b.Restriction;}
 bool AppChanged(App a,App b){return a==null||!Engine.CI.Equals(a.Name,b.Name)||DisplayOrder.Label(a)!=DisplayOrder.Label(b)||(sort.SelectedIndex==5?a.PrivateMemoryText!=b.PrivateMemoryText:a.MemoryText!=b.MemoryText)||a.Items.Count!=b.Items.Count||a.Actionable!=b.Actionable||a.Items.Any(p=>p.Visible)!=b.Items.Any(p=>p.Visible)||a.Items.Any(x=>x.Hung)!=b.Items.Any(x=>x.Hung)||DisplayOrder.IsCommon(a)!=DisplayOrder.IsCommon(b);}
 internal void Render(){Render(false);}
 internal void Render(bool reorder){if(current==null)return;Reconcile(ViewRows(current),reorder);}
 void Reconcile(List<App> rows,bool reorder){
 var wanted=rows.ToDictionary(a=>a.Key,Engine.CI);var allowed=new HashSet<string>(rows.SelectMany(a=>a.Items).Where(p=>p.CanAct).Select(p=>p.Key));checks.IntersectWith(allowed);
 bool shape=!SameShape(rows);bool order=false;var oldRows=AppNodes().ToList();if(reorder&&!shape){for(int i=0;i<rows.Count;i++){var n=oldRows[i];if(!Engine.CI.Equals(((App)n.Tag).Key,rows[i].Key)){order=true;break;}var wantChildren=ChildOrder(rows[i]);for(int k=0;k<wantChildren.Length;k++)if(((Proc)n.Nodes[k].Tag).Key!=wantChildren[k].Key){order=true;break;}if(order)break;}}
 bool structure=shape||order;string top=IdOf(tree.TopNode),selected=IdOf(tree.SelectedNode);var topAlternatives=new List<string>();if(structure&&tree.TopNode!=null){for(var q=tree.TopNode.NextVisibleNode;q!=null;q=q.NextVisibleNode)topAlternatives.Add(IdOf(q));for(var q=tree.TopNode.PrevVisibleNode;q!=null;q=q.PrevVisibleNode)topAlternatives.Add(IdOf(q));}var expanded=new HashSet<string>(AppNodes().Where(n=>n.IsExpanded).Select(n=>((App)n.Tag).Key),Engine.CI);
 TreeNode scrollAnchor=null;draw=true;if(structure)tree.BeginUpdate();
 try{
  if(structure)foreach(TreeNode heading in tree.Nodes.Cast<TreeNode>().Where(n=>n.Tag is SectionTag).ToArray())heading.Remove();
  if(shape)foreach(TreeNode n in AppNodes().ToArray())if(!wanted.ContainsKey(((App)n.Tag).Key))n.Remove();
  var existing=AppNodes().ToDictionary(n=>((App)n.Tag).Key,Engine.CI);
  for(int i=0;i<rows.Count;i++){var a=rows[i];TreeNode n;bool fresh=!existing.TryGetValue(a.Key,out n);if(fresh){n=new TreeNode(Summary(a)){Tag=a,ToolTipText=AppTip(a)};tree.Nodes.Add(n);}var old=n.Tag as App;bool changed=fresh||AppChanged(old,a);n.Tag=a;
   var byKey=a.Items.ToDictionary(p=>p.Key);if(shape)foreach(TreeNode c in n.Nodes.Cast<TreeNode>().ToArray())if(!byKey.ContainsKey(((Proc)c.Tag).Key))c.Remove();
   var childMap=n.Nodes.Cast<TreeNode>().ToDictionary(c=>((Proc)c.Tag).Key);
   var kids=ChildOrder(a);for(int j=0;j<kids.Length;j++){var p=kids[j];TreeNode c;bool childNew=!childMap.TryGetValue(p.Key,out c);if(childNew){c=new TreeNode(DisplayNames.ChildLabel(p)){Tag=p,ToolTipText=Tip(p)};n.Nodes.Add(c);}bool childChanged=childNew||ProcChanged(c.Tag as Proc,p);c.Tag=p;string childText=DisplayNames.ChildLabel(p);if(c.Text!=childText)c.Text=childText;string tip=Tip(p);if(c.ToolTipText!=tip)c.ToolTipText=tip;bool pick=p.CanAct&&checks.Contains(p.Key);if(c.Checked!=pick){c.Checked=pick;childChanged=true;}if(structure&&reorder&&c.Index!=j){c.Remove();n.Nodes.Insert(j,c);}if(childChanged&&!structure)tree.InvalidateRow(c);}
   string text=Summary(a);if(n.Text!=text){n.Text=text;changed=true;}var appTip=AppTip(a);if(n.ToolTipText!=appTip)n.ToolTipText=appTip;bool all=a.Actionable>0&&n.Nodes.Cast<TreeNode>().Where(c=>((Proc)c.Tag).CanAct).All(c=>c.Checked);if(n.Checked!=all){n.Checked=all;changed=true;}if(structure&&reorder&&n.Index!=i){n.Remove();tree.Nodes.Insert(i,n);}if(changed&&!structure)tree.InvalidateRow(n);
  }
  if(structure){int fg=rows.Count(a=>a.Items.Any(p=>p.Visible));if(fg>0)tree.Nodes.Insert(0,new TreeNode("应用程序"){Tag=new SectionTag(true,fg)});int bg=rows.Count-fg;if(bg>0)tree.Nodes.Insert(fg>0?fg+1:0,new TreeNode("后台进程"){Tag=new SectionTag(false,bg)});foreach(TreeNode n in AppNodes()){if(expanded.Contains(((App)n.Tag).Key)&&!n.IsExpanded)n.Expand();}var sel=FindId(selected);if(sel!=null&&!ReferenceEquals(tree.SelectedNode,sel))tree.SelectedNode=sel;scrollAnchor=FindId(top);if(scrollAnchor==null)scrollAnchor=topAlternatives.Select(FindId).FirstOrDefault(z=>z!=null);if(hovered!=null&&hovered.TreeView!=tree)hovered=hoverRequest=null;}
 }finally{if(structure)tree.EndUpdate();draw=false;}
 if(structure&&scrollAnchor!=null&&scrollAnchor.TreeView==tree&&!ReferenceEquals(tree.TopNode,scrollAnchor))tree.TopNode=scrollAnchor;
 ToggleExpandLabel();int totalRows=rows.Sum(a=>a.Items.Count),readOnly=totalRows-allowed.Count;int foregroundCount=rows.Count(a=>a.Items.Any(p=>p.Visible));string scope=filter.SelectedIndex==1?"常用":filter.SelectedIndex==2?"未响应":filter.SelectedIndex==3?"后台":"全部";string infoText=scope+" · 应用 "+foregroundCount+"  ·  后台 "+(rows.Count-foregroundCount)+"  ·  "+totalRows+" 个进程"+(readOnly>0?"  ·  "+readOnly+" 只读":"");if(info.Text!=infoText)info.Text=infoText;bool noRows=rows.Count==0;if(overlay.Visible!=noRows){overlay.Visible=noRows;if(noRows)overlay.BringToFront();}if(noRows){empty.Text="暂无符合条件的软件";emptyHelp.Text=filter.SelectedIndex==1?"当前没有符合条件的常用软件，可切换为全部软件。":"试试更换搜索词、筛选条件，或重新刷新。";}
 UpdateHeaderWidth();Buttons();
 }

 void DrawNode(object sender,DrawTreeNodeEventArgs e){var node=e.Node;var g=e.Graphics;Func<int,int> u=n=>(int)Math.Round(n*g.DpiX/96f);int width=tree.ClientSize.Width;int y=e.Bounds.Top,h=e.Bounds.Height;var section=node.Tag as SectionTag;if(section!=null){using(var b=new SolidBrush(Color.FromArgb(246,248,252)))g.FillRectangle(b,0,y,width,h);Skin.TXT(g,section.Name+"  ·  "+section.Count+" 个软件",cellBold,Skin.Sub,new Rectangle(u(18),y,width-u(36),h));using(var pen=new Pen(Skin.Line))g.DrawLine(pen,u(12),y+h-1,width-u(6),y+h-1);return;}var a=node.Tag as App;var p=node.Tag as Proc;if(a==null&&p==null){e.DrawDefault=true;return;}
 bool enabled=CanSelectNode(node),sel=(e.State&TreeNodeStates.Selected)!=0,check=enabled&&node.Checked;int selected=a==null?0:a.Items.Count(z=>z.CanAct&&checks.Contains(z.Key));bool partial=a!=null&&selected>0&&selected<a.Actionable;var bg=sel||check?Color.FromArgb(241,246,255):hovered==node?Skin.Faint:Skin.Card;using(var b=new SolidBrush(bg))g.FillRectangle(b,0,y,width,h);
 int textLeft=node.Bounds.Left;int cbSize=u(15),cbX=textLeft-u(18),cbY=y+(h-cbSize)/2;var box=new Rectangle(cbX,cbY,cbSize,cbSize);g.SmoothingMode=SmoothingMode.AntiAlias;
 if(!enabled){Skin.Fill(g,box,u(4),Color.FromArgb(232,235,241));Skin.Outline(g,box,u(4),Color.FromArgb(210,216,224));using(var pen=new Pen(Color.FromArgb(165,175,189),u(2)))g.DrawLine(pen,box.Left+u(4),box.Top+box.Height/2,box.Right-u(4),box.Top+box.Height/2);}else if(check||partial){Skin.Fill(g,box,u(4),Skin.Blue);if(check)Skin.Glyph(g,Rectangle.Inflate(box,-u(3),-u(3)),"leaf",Color.White);else using(var pen=new Pen(Color.White,u(2))){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,box.Left+u(4),box.Top+box.Height/2,box.Right-u(4),box.Top+box.Height/2);}}else {Skin.Fill(g,box,u(4),Color.White);Skin.Outline(g,box,u(4),Color.FromArgb(195,204,216));}
 if(a!=null&&node.Nodes.Count>0){var arr=new Rectangle(textLeft-u(34),y+(h-u(13))/2,u(13),u(13));Skin.Glyph(g,arr,node.IsExpanded?"down":"chevron",Skin.Sub);}
 int x=textLeft+u(8),nx=width-u(304);var name=a!=null?DisplayOrder.Label(a):DisplayNames.ChildLabel(p);if(a!=null&&duplicateNames.Contains(DisplayOrder.Label(a)))name+="  ·  "+Path.GetFileName(Path.GetDirectoryName(a.File));if(a!=null&&!VisualGrouping.IsComposite(a)&&!Engine.CI.Equals(a.Key,a.File))name+="  ·  PID "+a.Items.OrderBy(z=>z.Birth).First().Id;bool common=a!=null&&commonCache.ContainsKey(a.Key)&&commonCache[a.Key];string memoryText=sort.SelectedIndex==5?(a!=null?a.PrivateMemoryText:Engine.Fmt(p.PrivateBytes)):(a!=null?a.MemoryText:Engine.Fmt(p.Bytes));bool hung=a!=null?a.Items.Any(z=>z.Hung):p.Hung;
 if(a!=null){int icon=u(26);var rr=new Rectangle(x,y+(h-icon)/2,icon,icon);if(!PresentationStore.DrawIcon(g,a.File,Rectangle.Inflate(rr,-u(2),-u(2)))){Skin.Fill(g,rr,u(7),Skin.Faint);Skin.Glyph(g,Rectangle.Inflate(rr,-u(6),-u(6)),"apps",Skin.Sub);}x=rr.Right+u(9);}else{int icon=u(22);var rr=new Rectangle(x+u(3),y+(h-icon)/2,icon,icon);if(!PresentationStore.DrawIcon(g,p.File,Rectangle.Inflate(rr,-u(1),-u(1)))){Skin.Fill(g,rr,u(6),Skin.Faint);Skin.Glyph(g,Rectangle.Inflate(rr,-u(5),-u(5)),"apps",Skin.Sub);}x=rr.Right+u(7);}
 string nm=name+(partial?"  ·  部分 "+selected+"/"+a.Actionable:"");Skin.TXT(g,nm,a!=null?cellBold:cellSmall,a!=null?Skin.Ink:Skin.Sub,new Rectangle(x,y,Math.Max(1,nx-x-u(10)),h));
 Skin.TXT(g,memoryText,a!=null?cellBold:cellSmall,enabled?Skin.Ink:Skin.Sub,new Rectangle(nx,y,u(100),h));Skin.TXT(g,a!=null?a.Items.Count+" 个":p.Id.ToString(),cellSmall,Skin.Sub,new Rectangle(width-u(193),y,u(88),h));
 bool visible=a!=null&&a.Items.Any(z=>z.Visible),restricted=a!=null?a.Actionable<a.Items.Count:!p.CanAct;bool needsAdmin=a!=null?a.Items.Any(z=>z.NeedsAdmin):p.NeedsAdmin;string label=hung?(enabled?"未响应":"未响应·只读"):!enabled?(needsAdmin?"需管理员权限":"仅显示"):restricted?"部分只读":a!=null?(common?(visible?"常用软件":"常用后台"):(visible?"普通应用":"后台应用")):p.Visible?"主窗口":"后台进程";Color chip=hung?Skin.RedBg:(!enabled||restricted)?Skin.Faint:common?Skin.GreenBg:Skin.Faint;Color color=hung?Skin.Red:(!enabled||restricted)?Skin.Sub:common?Skin.Green:Skin.Sub;var pill=new Rectangle(width-u(100),y+(h-u(24))/2,u(84),u(24));Skin.Fill(g,pill,u(12),chip);Skin.TXT(g,label,cellSmall,color,pill,TextFormatFlags.HorizontalCenter);
 using(var pen=new Pen(Color.FromArgb(240,242,246)))g.DrawLine(pen,u(12),y+h-1,width-u(6),y+h-1);}
 void OnCheck(TreeNode n){if(draw||busy||n==null||n.Tag==null||n.Tag is SectionTag)return;draw=true;try{var parent=n.Parent??n;var a=(App)parent.Tag;if(n.Parent==null)foreach(TreeNode c in n.Nodes){var p=(Proc)c.Tag;bool value=n.Checked&&p.CanAct;if(c.Checked!=value)c.Checked=value;}foreach(TreeNode c in parent.Nodes){var p=(Proc)c.Tag;if(c.Checked&&p.CanAct)checks.Add(p.Key);else{checks.Remove(p.Key);if(c.Checked&&!p.CanAct)c.Checked=false;}}bool all=a.Actionable>0&&parent.Nodes.Cast<TreeNode>().Where(c=>((Proc)c.Tag).CanAct).All(c=>c.Checked);if(parent.Checked!=all)parent.Checked=all;string text=Summary(a);if(parent.Text!=text)parent.Text=text;}finally{draw=false;}PauseStructure();tree.InvalidateRow(n.Parent??n);if(n.Parent==null){foreach(TreeNode c in n.Nodes)tree.InvalidateRow(c);}else tree.InvalidateRow(n);Buttons();}
 internal List<Pick> Selected(){if(current==null)return new List<Pick>();var result=new List<Pick>();var displays=VisualGrouping.For(current).SelectMany(a=>a.Items.Select(p=>new{p.Key,Group=a})).ToDictionary(x=>x.Key,x=>x.Group);foreach(var a in current.Apps)foreach(var p in a.Items.Where(x=>x.CanAct&&checks.Contains(x.Key))){App display;displays.TryGetValue(p.Key,out display);result.Add(new Pick{P=p,AppKey=a.Key,AppName=DisplayOrder.Label(a),AppPath=a.File,DisplayKey=display==null?a.Key:display.Key,DisplayName=display==null?DisplayOrder.Label(a):DisplayOrder.Label(display),DisplayPath=display==null?a.File:display.File});}return result;}
 internal void QuickPick(){
  if(busy||DiskMode||current==null||modalOpen||(pending&&manualPending))return;
  if(Ending){
   bool reset=filter.SelectedIndex==2;
   search.Clear();filter.SelectedIndex=reset?0:2;
   if(!reset){foreach(var node in AppNodes())node.Expand();var top=AppNodes().FirstOrDefault();if(top!=null)tree.TopNode=top;}
   result.Text=reset?"已显示全部软件":"已展开卡顿软件，请核对状态和 PID 后勾选。";
   return;
  }
  var keys=AppNodes().Select(n=>(App)n.Tag)
   .Where(a=>!DisplayOrder.IsCommon(a)&&!a.Items.Any(p=>p.Visible||p.Hung))
   .SelectMany(a=>a.Items).Where(p=>p.CanAct&&p.Bytes>=200L*1024*1024)
   .Select(p=>p.Key).ToList();
  if(keys.Count>0){checks.Clear();checks.UnionWith(keys);Render();PauseStructure();
   var first=AppNodes().FirstOrDefault(n=>((App)n.Tag).Items.Any(p=>checks.Contains(p.Key)));
   if(first!=null){first.Expand();tree.TopNode=first;}}
  result.Text=keys.Count>0?"已选 "+keys.Count+" 个后台进程 · 单个驻留 ≥ 200 MB · 已跳过常用软件":"符合条件的后台进程为 0 个，保留原选择。";
 }
 void Action(bool ending){
  if(DiskMode||busy||(pending&&manualPending)||ending!=Ending)return;var picks=Selected();if(picks.Count==0)return;
  var selectedGroups=AppNodes().Select(n=>(App)n.Tag).Where(a=>a.Items.Any(p=>p.CanAct&&checks.Contains(p.Key))).ToList();
  int readonlyInGroups=ending?selectedGroups.Sum(a=>a.Items.Count(p=>!p.CanAct)):0;
  busy=true;generation++;tree.Enabled=search.Enabled=false;Buttons();
  if(ending){bool agreed=false;using(var modal=new RescueModal(picks,readonlyInGroups)){agreed=modal.ShowDialog(this)==DialogResult.Yes&&modal.Confirmed;}if(!agreed){busy=false;tree.Enabled=search.Enabled=true;Buttons();return;}}
  operationCancel=new System.Threading.CancellationTokenSource();var tokenSource=operationCancel;Buttons();
  status.Text="● 正在处理";result.Text=ending?"依次核验并结束所选进程…":"逐进程整理驻留工作集…";
  Task.Run(()=>Engine.Apply(picks,ending,tokenSource.Token)).ContinueWith(t=>Ui(delegate{
   try{
    if(t.Status!=TaskStatus.RanToCompletion){result.Text="操作未完整确认，请刷新核对；未核实结果不计成功。";report=new List<string>{result.Text};if(t.IsFaulted)report.Add(t.Exception.GetBaseException().Message);return;}
    var s=t.Result;report=s.Lines??new List<string>();
    if(ending&&readonlyInGroups>0)report.Add("所选软件组还含 "+readonlyInGroups+" 个只读进程，均未操作。");
    checks.Clear();string delta=s.Measured==0?"工作集变化未测得":s.Before==s.After?"工作集合计无变化":s.Before>s.After?"工作集合计减少 "+Engine.Fmt(s.Before-s.After):"工作集合计增加 "+Engine.Fmt(s.After-s.Before);
    string tail=(s.Unprocessed>0?" · 未处理 "+s.Unprocessed:"")+(s.Cancelled?" · 已停止":s.Limited?" · 达到时限":"");
    result.Text=ending?"已确认结束 "+s.Done+" 个 · 跳过 "+s.Skipped+" 个"+(s.Unknown>0?" · 未确认 "+s.Unknown:"")+tail+(s.StillPresent>0?" · 原进程仍在 "+s.StillPresent:"")+(s.NewInstances>0?" · 新实例 "+s.NewInstances:"")+(readonlyInGroups>0?" · 只读保留 "+readonlyInGroups:"")+(!s.PostcheckComplete?" · 状态待核":""):
       "已请求整理 "+s.Done+" 个 · 跳过 "+s.Skipped+" 个 · "+delta+(s.MetricsMissing>0?"（"+s.MetricsMissing+" 个缺读数）":"")+tail;
    report.Insert(0,result.Text);
    if(!ending){
     if(s.SystemBeforeAvailable>=0&&s.SystemAfterAvailable>=0)report.Add("系统实际可用内存："+Engine.Fmt(s.SystemBeforeAvailable)+" → "+Engine.Fmt(s.SystemAfterAvailable)+"（系统及其他软件均在变化，不是本工具的净释放量）。");
     report.Add("工作集合计可能包含共享页，变化不代表等量物理内存释放；工作集可能重新增长，不保证加速，也不会结束软件。专用提交量不是工作集。");
    }
    result.AccessibleDescription=result.Text;resultTip.SetToolTip(result,result.Text);priorEnding=ending;priorResult=result.Text;
   }finally{if(ReferenceEquals(operationCancel,tokenSource))operationCancel=null;tokenSource.Dispose();busy=false;tree.Enabled=search.Enabled=true;Render();Buttons();Scan(false);}
  }));
 }

 void ShowDetails(){modalOpen=true;try{using(var modal=new RescueModal(report))modal.ShowDialog(this);}finally{modalOpen=false;PauseStructure();}}
 protected override void Dispose(bool d){if(d){PresentationStore.Updated-=PresentationChanged;timer.Dispose();hoverTimer.Dispose();resultTip.Dispose();cell.Dispose();cellBold.Dispose();cellSmall.Dispose();}base.Dispose(d);}
}
static class Start{
 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var own=PrivilegePolicy.Self;var decision=LaunchPolicy.Decide(args,own,LaunchPolicy.ReadShell(),LaunchPolicy.AutoEdition);
  if(decision==LaunchDecision.Reject){string why="未能核验同一交互式 Windows 登录账户。若 UAC 要求另一账户的凭据，本软件不会跨账户运行。";using(var m=new RescueModal(new List<string>{why,"没有对任何进程或文件执行操作。","请从本人登录桌面双击本软件。"},"启动权限未通过"))m.ShowDialog();return;}
  if(decision==LaunchDecision.RequestAdministrator){
   // V3.4 main edition only: one normal Windows UAC request as soon as the user launches
   // the app. Never collect credentials, suppress the consent dialog or retry automatically.
   if(LaunchPolicy.CanRequest(own)&&LaunchPolicy.AttemptRequest(own,Application.ExecutablePath,info=>{using(var p=System.Diagnostics.Process.Start(info))return p!=null;}))return;
  }
  Application.Run(new Desk());
 }
}
}







