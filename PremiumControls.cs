using System.Drawing.Drawing2D;
using System.Drawing.Text;
namespace ConverterTools;
internal static class Skin {
 public static Font Font(float size,bool bold=false,bool display=false){
  string family=display?"Segoe UI Variable Display":"Segoe UI Variable Text";using(var f=new Font(family,size)){if(!f.Name.StartsWith("Segoe UI Variable",StringComparison.Ordinal))family="Segoe UI";}
  return new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Point);
 }
 public static Color Opaque(Control control,Color fallback){for(Control? c=control;c!=null;c=c.Parent)if(c.BackColor.A==255)return c.BackColor;return Color.FromArgb(fallback.R,fallback.G,fallback.B);}
 public static Color ParentSurface(Control c,Color fallback)=>c.Parent==null?Color.FromArgb(fallback.R,fallback.G,fallback.B):Opaque(c.Parent,fallback);
 public static void Frame(Control c,PaintEventArgs e,Color clear,Action<Graphics> draw){
  if(c.Width<=0||c.Height<=0)return;using var frame=new Bitmap(c.Width,c.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(frame)){g.Clear(Color.FromArgb(clear.R,clear.G,clear.B));g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;draw(g);}e.Graphics.DrawImageUnscaled(frame,0,0);
 }
 public static void Text(Graphics g,string value,Font font,RectangleF box,Color c,bool center=false){using var b=new SolidBrush(c);using var fmt=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap};g.DrawString(value,font,b,box,fmt);}
 public static Color Mix(Color a,Color b,float t)=>Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
 public static GraphicsPath Shape(RectangleF r,float radius){var path=new GraphicsPath();float d=Math.Min(Math.Min(radius*2,r.Width),r.Height);if(d<=1){path.AddRectangle(r);return path;}path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;}
 public static void Fill(Graphics g,RectangleF r,float radius,Color c){if(r.Width<=0||r.Height<=0)return;using var path=Shape(r,radius);using var b=new SolidBrush(c);g.FillPath(b,path);}
 public static void Line(Graphics g,RectangleF r,float radius,Color c,float width=1){if(r.Width<=0||r.Height<=0)return;using var path=Shape(r,radius);using var p=new Pen(c,width);g.DrawPath(p,path);}
 internal static void ArrowLogo(Graphics g,RectangleF r,Color accent){Fill(g,r,Math.Min(8,r.Width*.23f),accent);float w=r.Width,h=r.Height,x=r.X,y=r.Y;using var p=new Pen(Color.White,Math.Max(1.8f,w*.102f));p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
   g.DrawLines(p,[new PointF(x+w*.30f,y+h*.74f),new PointF(x+w*.30f,y+h*.30f),new PointF(x+w*.71f,y+h*.30f)]);
   g.DrawLine(p,x+w*.30f,y+h*.51f,x+w*.56f,y+h*.51f);
   g.DrawLines(p,[new PointF(x+w*.57f,y+h*.18f),new PointF(x+w*.72f,y+h*.30f),new PointF(x+w*.57f,y+h*.42f)]);
 }
}
internal class SoftCard:Panel {
 public Color Surface{get;set;}=Color.FromArgb(25,28,33);
 public Color Border{get;set;}=Color.FromArgb(41,45,54);
 public int Radius{get;set;}=14;
 public SoftCard(){DoubleBuffered=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Opaque,true);}
 protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,Surface),g=>{Skin.Fill(g,new RectangleF(.5f,.5f,Width-1,Height-1),Radius,Surface);Skin.Line(g,new RectangleF(.5f,.5f,Width-1,Height-1),Radius,Border);});
}
internal class SoftButton:Button {
 public int Radius{get;set;}=9;
 public bool Quiet{get;set;}
 protected bool hover,down;
 public SoftButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Opaque,true);DoubleBuffered=true;FlatStyle=FlatStyle.Flat;UseVisualStyleBackColor=false;UseMnemonic=false;Cursor=Cursors.Hand;}
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,BackColor),g=>{var surface=BackColor;Color fore=Enabled?ForeColor:Skin.Mix(ForeColor,surface,.5f);
   if(hover&&Enabled)surface=Skin.Mix(surface,ForeColor,down?.17f:.08f);Skin.Fill(g,new RectangleF(.5f,.5f,Width-1,Height-1),Radius,surface);
   if(FlatAppearance.BorderSize>0&&!Quiet)Skin.Line(g,new RectangleF(.6f,.6f,Width-1.2f,Height-1.2f),Radius,FlatAppearance.BorderColor);
   if(Focused&&ShowFocusCues)Skin.Line(g,new RectangleF(2.5f,2.5f,Width-5,Height-5),Math.Max(3,Radius-2),Skin.Mix(surface,fore,.45f));
   PaintContent(g,fore);
 });
 protected virtual void PaintContent(Graphics g,Color fore){var flags=TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|((TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft)?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter);Skin.Text(g,Text,Font,new RectangleF(Padding.Left+7,1,Math.Max(1,Width-Padding.Horizontal-14),Height-2),fore,(flags&TextFormatFlags.HorizontalCenter)!=0);}
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hover=false;down=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
 protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
 protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
 protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
}
internal sealed class NavButton:SoftButton {
 readonly int glyph;bool active;readonly Color accent;
 public NavButton(int i,bool active,Color a){glyph=i;this.active=active;accent=a;Radius=10;Quiet=true;Padding=new Padding(0);TextAlign=ContentAlignment.MiddleLeft;}
 public void SetActive(bool selected,Color side,Color sub){active=selected;BackColor=selected?Skin.Mix(side,accent,.13f):side;ForeColor=selected?accent:sub;Invalidate();}
 protected override void PaintContent(Graphics g,Color fore){if(active)Skin.Fill(g,new RectangleF(2,11,3,Height-22),1.5f,accent);var c=active?accent:fore;using var p=new Pen(c,1.5f);p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;float x=16,y=(Height-17)/2f;var rect=new RectangleF(x,y,17,17);switch(glyph){
 case 0:g.DrawEllipse(p,x+5,y+5,7,7);for(int i=0;i<8;i++){double a=i*Math.PI/4;float dx=(float)Math.Cos(a),dy=(float)Math.Sin(a);g.DrawLine(p,x+8.5f+dx*6,y+8.5f+dy*6,x+8.5f+dx*8,y+8.5f+dy*8);}break;
 case 1:Skin.Line(g,rect,3,c,1.5f);g.DrawLine(p,x+4,y+6,x+13,y+6);g.DrawLine(p,x+4,y+11,x+11,y+11);break;
 case 2:g.DrawEllipse(p,rect);g.DrawEllipse(p,x+5,y+5,7,7);g.DrawLine(p,x+8.5f,y,x+8.5f,y+5);g.DrawLine(p,x+12,y+10,x+16,y+13);break;
 case 3:Skin.Line(g,new RectangleF(x,y,17,7),2,c,1.4f);Skin.Line(g,new RectangleF(x,y+10,17,7),2,c,1.4f);g.DrawLine(p,x+4,y+3.5f,x+13,y+3.5f);g.DrawLine(p,x+4,y+13.5f,x+10,y+13.5f);break;
 case 4:g.DrawLines(p,[new PointF(x,y+14),new PointF(x,y+3),new PointF(x+6,y+3),new PointF(x+8,y+6),new PointF(x+17,y+6),new PointF(x+17,y+14),new PointF(x,y+14)]);break;
 case 5:for(int i=0;i<3;i++){float yy=y+3+i*5;g.DrawLine(p,x,yy,x+17,yy);using var b=new SolidBrush(c);g.FillEllipse(b,x+3+i*3,yy-2.5f,5,5);}break;
 case 6:Skin.Line(g,new RectangleF(x+2,y+2,13,13),3,c,1.4f);g.DrawLine(p,x,y+6,x+2,y+6);g.DrawLine(p,x+15,y+10,x+17,y+10);g.DrawLine(p,x+6,y,x+6,y+2);g.DrawLine(p,x+10,y+15,x+10,y+17);break;
 default:g.DrawEllipse(p,rect);g.DrawLine(p,x+8.5f,y+7,x+8.5f,y+13);g.DrawLine(p,x+8.5f,y+4,x+8.5f,y+4.6f);break;
 }
 using var selected=active?Skin.Font(10,true):null;Skin.Text(g,Text,selected??Font,new RectangleF(42,0,Width-50,Height),fore);
 }
}
internal sealed class FlickBrand:Control {
 Color accent;
 public void SetAccent(Color a){accent=a;Invalidate();}
 public FlickBrand(Color a){accent=a;DoubleBuffered=true;Height=78;Dock=DockStyle.Top;AccessibleName="Flick";SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.OptimizedDoubleBuffer,true);}
 protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,BackColor),g=>{Skin.ArrowLogo(g,new RectangleF(19,19,40,40),accent);using var family=new Font("Bahnschrift SemiBold",29,FontStyle.Bold,GraphicsUnit.Pixel);using var brush=new SolidBrush(accent);
  g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;float at=70;foreach(char ch in "FLICK"){var s=ch.ToString();g.DrawString(s,family,brush,new PointF(at,20),StringFormat.GenericTypographic);at+=g.MeasureString(s,family,new SizeF(100,100),StringFormat.GenericTypographic).Width+1.6f;}
 });
}
internal sealed class PatternRail:Panel {
 public Color Accent{get;set;}
 public string FooterText{get;set;}="";
 public Color FooterColor{get;set;}=Color.Gray;
 public PatternRail(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.OptimizedDoubleBuffer,true);}
 public void DrawPattern(Graphics g,Rectangle bounds){
  var baseC=BackColor;var a=Accent;int width=bounds.Width,height=bounds.Height;
  // Paint the artwork and footer into one opaque frame; navigation retains its own opaque surface.
  int top=Math.Max(Math.Max(0,height-285),Controls.Cast<Control>().Where(c=>c.Dock==DockStyle.Top).Select(c=>c.Bottom).DefaultIfEmpty(0).Max());
  int span=height-top;
  if(width>1&&span>2){
   var rect=new Rectangle(0,top,width,span);var state=g.Save();g.SetClip(rect);
   using(var brush=new LinearGradientBrush(rect,baseC,Skin.Mix(baseC,a,.075f),LinearGradientMode.Vertical)){
    brush.InterpolationColors=new ColorBlend{Positions=[0f,.19f,.46f,.75f,1f],Colors=[baseC,Skin.Mix(baseC,a,.008f),Skin.Mix(baseC,a,.035f),Skin.Mix(baseC,a,.068f),Skin.Mix(baseC,a,.075f)]};
    g.FillRectangle(brush,rect);
   }
   // The brush's opacity fades smoothly upward and eases just beneath the footer text.
   LinearGradientBrush Fade(int strength){
    var b=new LinearGradientBrush(rect,Color.FromArgb(0,a),Color.FromArgb(strength/3,a),LinearGradientMode.Vertical);
    b.InterpolationColors=new ColorBlend{Positions=[0f,.16f,.40f,.70f,.91f,1f],Colors=[Color.FromArgb(0,a),Color.FromArgb(strength/9,a),Color.FromArgb(strength*2/3,a),Color.FromArgb(strength,a),Color.FromArgb(strength*2/3,a),Color.FromArgb(strength/3,a)]};
    return b;
   }
   using var low=Fade(38);using var high=Fade(55);using var nodes=Fade(65);using var points=Fade(18);
   using var subtle=new Pen(low,1.1f);using var line=new Pen(high,1.2f);line.StartCap=line.EndCap=LineCap.Round;
   float s=Math.Min(1,span/216f),anchorY=height-80*s;
   for(int i=0;i<5;i++){float step=i*21*s;using var path=new GraphicsPath();path.AddBezier(-30,anchorY+step,40,anchorY-145*s+step,120,anchorY+55*s+step,width+25,anchorY-90*s+step);g.DrawPath(i==1||i==3?line:subtle,path);}
   if(span>=100){
    for(int i=0;i<4;i++){float x=23+i*(width-53)/3f,y=anchorY-80*s+(i%2)*32*s;g.FillEllipse(nodes,x-2,y-2,4,4);g.DrawEllipse(subtle,x-7,y-7,14,14);g.DrawLines(line,[new PointF(x+12,y-4),new PointF(x+16,y),new PointF(x+12,y+4)]);}
    for(int y=top+8;y<height-24;y+=17)for(int x=10;x<width;x+=17)g.FillEllipse(points,x,y,1.7f,1.7f);
   }
   g.Restore(state);
  }
  using var font=Skin.Font(9);Skin.Text(g,FooterText,font,new RectangleF(15,Math.Max(0,height-38),Math.Max(1,width-30),38),FooterColor);
 }
 protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);Invalidate();}
 protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,BackColor,g=>DrawPattern(g,ClientRectangle));
}
internal sealed class SoftSwitch:Control {
 bool state,hover;readonly Color surface,edge,ink,accent;readonly bool label;
 public event EventHandler? CheckedChanged;
 public bool Checked{get=>state;set{if(state==value)return;state=value;Invalidate();CheckedChanged?.Invoke(this,EventArgs.Empty);}}
 public SoftSwitch(bool value,bool label,Color surface,Color edge,Color ink,Color accent){state=value;this.label=label;this.surface=surface;this.edge=edge;this.ink=ink;this.accent=accent;BackColor=surface;ForeColor=ink;Cursor=Cursors.Hand;TabStop=true;AccessibleRole=AccessibleRole.CheckButton;DoubleBuffered=true;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.OptimizedDoubleBuffer,true);Height=34;}
 protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,surface),g=>{var tr=label?new RectangleF(Width-52,(Height-21)/2f,39,21):new RectangleF((Width-41)/2f,(Height-23)/2f,41,23);
  if(label){var r=new RectangleF(.5f,.5f,Width-1,Height-1);if(hover||state)Skin.Fill(g,r,8,Skin.Mix(surface,accent,state?.09f:.045f));Skin.Text(g,Text,Font,new RectangleF(11,0,Math.Max(1,Width-69),Height),ink);}
  Skin.Fill(g,tr,tr.Height/2,state?(hover?Skin.Mix(accent,Color.White,.10f):accent):edge);if(!state)Skin.Line(g,tr,tr.Height/2,Skin.Mix(edge,ink,.16f));using var dot=new SolidBrush(state?Color.White:Skin.Mix(ink,surface,.15f));float sz=tr.Height-8;float knob=state?tr.Right-sz-4:tr.Left+4;g.FillEllipse(dot,knob,tr.Top+4,sz,sz);
  if(Focused&&ShowFocusCues)Skin.Line(g,new RectangleF(1.5f,1.5f,Width-3,Height-3),8,Skin.Mix(accent,ink,.2f));
 });
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left&&ClientRectangle.Contains(e.Location))Checked=!Checked;}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){Checked=!Checked;e.Handled=true;e.SuppressKeyPress=true;}else base.OnKeyDown(e);}
}
internal sealed class ScrollHost:Panel {
 public readonly FlowLayoutPanel Body=new(){WrapContents=false,FlowDirection=FlowDirection.TopDown,AutoSize=false,AutoScroll=false,Margin=Padding.Empty,Padding=new Padding(0,0,0,10)};
 readonly ScrollThumb bar;int scroll,max;bool busy;Color edge,accent,ink;
 public ScrollHost(){DoubleBuffered=true;AutoScroll=false;bar=new ScrollThumb(this){Width=14,TabStop=false};Controls.Add(Body);Controls.Add(bar);Body.ControlRemoved+=(_,_)=>Sync();Body.Layout+=(_,_)=>Sync();Wire(Body);}
 void Wire(Control c){c.MouseWheel+=OnChildWheel;c.ControlAdded+=(_,e)=>Wire(e.Control!);foreach(Control child in c.Controls)Wire(child);}
 void OnChildWheel(object? sender,MouseEventArgs e){if(e is HandledMouseEventArgs h){if(h.Handled)return;h.Handled=true;}SetOffset(scroll-(e.Delta/120)*67);}
 protected override void OnMouseWheel(MouseEventArgs e){OnChildWheel(this,e);base.OnMouseWheel(e);}
 public void SetTheme(Color bg,Color track,Color ac,Color fg){BackColor=Body.BackColor=bg;edge=track;accent=ac;ink=fg;bar.BackColor=bg;bar.Invalidate();}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Sync();}
 internal int TestOffset=>scroll;internal int TestMax=>max;internal void TestWheel(int delta)=>OnChildWheel(this,new HandledMouseEventArgs(MouseButtons.None,0,0,0,delta)); public void Reset(){scroll=0;Sync();}
 public void Sync(){
  if(busy||IsDisposed||Width<=16||Height<=0)return;busy=true;try{
   int vw=Math.Max(1,Width-17);int ph=Body.GetPreferredSize(new Size(vw,0)).Height;
   int contentHeight=Math.Max(Height,ph);max=Math.Max(0,contentHeight-Height);scroll=Math.Clamp(scroll,0,max);Body.Bounds=new Rectangle(0,-scroll,vw,contentHeight);
   bar.Bounds=new Rectangle(Width-14,2,14,Math.Max(1,Height-4));bar.Visible=max>0;bar.BringToFront();bar.Invalidate();
  }finally{busy=false;}
 }
 void SetOffset(int y){scroll=Math.Clamp(y,0,max);if(Body.Top!=-scroll)Body.Top=-scroll;bar.Invalidate();}
 sealed class ScrollThumb(ScrollHost owner):Control {
  bool hover,drag;int pressY,pressOffset;
  RectangleF Thumb {get{float height=Math.Max(24,(Height-4)*owner.Height/(float)Math.Max(1,owner.Height+owner.max));height=Math.Min(Height-4,height);float y=2+(Height-4-height)*owner.scroll/Math.Max(1f,owner.max);return new RectangleF(4,y,6,height);}}
  protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,owner.BackColor,g=>{Skin.Fill(g,new RectangleF(5,2,4,Math.Max(0,Height-4)),2,Skin.Mix(owner.BackColor,owner.edge,.45f));Skin.Fill(g,Thumb,3,hover||drag?Skin.Mix(owner.accent,owner.ink,.2f):Skin.Mix(owner.edge,owner.ink,.18f));});
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();}
  protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();}
  protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;var th=Thumb;if(!th.Contains(e.Location)){owner.SetOffset(owner.scroll+(e.Y<th.Top?-owner.Height:owner.Height));}drag=true;Capture=true;pressY=e.Y;pressOffset=owner.scroll;}
  protected override void OnMouseMove(MouseEventArgs e){if(drag)owner.SetOffset(pressOffset+(int)((e.Y-pressY)*owner.max/Math.Max(1,Height-4-Thumb.Height)));}
  protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;Invalidate();}
  protected override void OnMouseCaptureChanged(EventArgs e){drag=false;Invalidate();}
 }
}
