using System.Drawing.Drawing2D;
namespace ConverterTools;
internal sealed class SoftProgress:Control {
 int value;Color track=Color.FromArgb(45,48,58),accent=Color.FromArgb(224,64,90);
 public int Value{get=>value;set{int v=Math.Clamp(value,0,100);if(this.value==v)return;this.value=v;Invalidate();}}
 public SoftProgress(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Height=10;AccessibleRole=AccessibleRole.ProgressBar;}
 public void Palette(Color tr,Color a){track=tr;accent=a;Invalidate();}
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,BackColor),g=>{var r=new RectangleF(0,Math.Max(0,(Height-7)/2f),Width,Math.Min(Height,7));Skin.Fill(g,r,4,track);if(value>0)Skin.Fill(g,new RectangleF(r.X,r.Y,Math.Max(1,r.Width*value/100f),r.Height),4,accent);});
}
internal sealed class QueueList:ListView {
 Color surface,ink,muted,edge,accent;bool dark;
 public QueueList(){OwnerDraw=true;DoubleBuffered=true;SetStyle(ControlStyles.OptimizedDoubleBuffer,true);DrawColumnHeader+=(_,e)=>e.DrawDefault=true;DrawItem+=(_,e)=>{if(View!=View.Details)e.DrawDefault=true;};DrawSubItem+=DrawCell;}
 public void Palette(Color bg,Color fg,Color sub,Color e,Color a,bool isDark){surface=BackColor=bg;ink=ForeColor=fg;muted=sub;edge=e;accent=a;dark=isDark;Theme();Invalidate();}
 [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]static extern int SetWindowTheme(IntPtr h,string? app,string? id);
 void Theme(){if(IsHandleCreated)try{SetWindowTheme(Handle,dark?"DarkMode_Explorer":"Explorer",null);}catch{}}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Theme();}
 void DrawCell(object? s,DrawListViewSubItemEventArgs e){var fill=e.Item.Selected?Skin.Mix(surface,accent,.14f):surface;using var b=new SolidBrush(fill);e.Graphics.FillRectangle(b,e.Bounds);using var pen=new Pen(edge);e.Graphics.DrawLine(pen,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
   var r=Rectangle.Inflate(e.Bounds,-9,-1);if(r.Width<1)return;var c=e.ColumnIndex==0?ink:e.Item.Selected?ink:muted;TextRenderer.DrawText(e.Graphics,e.SubItem?.Text??"",Font,r,c,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);}
}
