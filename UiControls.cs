using System.Drawing.Drawing2D;
namespace ConverterTools;
internal sealed class FlickSlider:Control {
 readonly int min,max;int value;readonly Color accent,track,thumb;bool drag;
 public event EventHandler? ValueChanged;
 public int Value{get=>value;set{int v=Math.Clamp(value,min,max);if(this.value==v)return;this.value=v;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}}
 public FlickSlider(int low,int high,int init,Color a,Color t,Color th){min=low;max=high;value=Math.Clamp(init,low,high);accent=a;track=t;thumb=th;Height=32;DoubleBuffered=true;TabStop=true;AccessibleRole=AccessibleRole.Slider;Cursor=Cursors.Hand;}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;int y=Height/2;float x=8+(Width-16)*(value-min)/(float)(max-min);using var bg=new Pen(track,4);using var fill=new Pen(accent,4);using var b=new SolidBrush(thumb);bg.StartCap=bg.EndCap=fill.StartCap=fill.EndCap=LineCap.Round;e.Graphics.DrawLine(bg,8,y,Width-8,y);e.Graphics.DrawLine(fill,8,y,x,y);e.Graphics.FillEllipse(b,x-6,y-6,12,12);if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);}
 void MoveTo(int x)=>Value=min+(int)Math.Round((max-min)*Math.Clamp((x-8)/(double)Math.Max(1,Width-16),0,1));
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;Focus();Capture=true;drag=true;MoveTo(e.X);}
 protected override void OnMouseMove(MouseEventArgs e){if(drag)MoveTo(e.X);}
 protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;}
 protected override void OnMouseCaptureChanged(EventArgs e){drag=false;base.OnMouseCaptureChanged(e);}
 protected override bool IsInputKey(Keys keyData)=>(keyData&Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down||base.IsInputKey(keyData);
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode is Keys.Left or Keys.Down){Value--;e.Handled=true;}else if(e.KeyCode is Keys.Right or Keys.Up){Value++;e.Handled=true;}else base.OnKeyDown(e);}
}
internal sealed class FlickChoice:Control {
 readonly string[] items;readonly Color bg,edge,ink,accent,contrast;int index;ToolStripDropDown? popup;bool suppressed;
 public event EventHandler? SelectedIndexChanged;
 public int SelectedIndex{get=>index;set{int v=Math.Clamp(value,0,items.Length-1);if(index==v)return;index=v;Invalidate();SelectedIndexChanged?.Invoke(this,EventArgs.Empty);}}
 public FlickChoice(string[] items,int index,Color bg,Color edge,Color ink,Color accent,Color contrast){this.items=items;this.index=Math.Clamp(index,0,items.Length-1);this.bg=bg;this.edge=edge;this.ink=ink;this.accent=accent;this.contrast=contrast;DoubleBuffered=true;TabStop=true;AccessibleRole=AccessibleRole.ComboBox;Cursor=Cursors.Hand;BackColor=bg;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;using var p=new Pen(Focused?accent:edge);using var b=new SolidBrush(bg);var r=new Rectangle(0,0,Width-1,Height-1);g.FillRectangle(b,r);g.DrawRectangle(p,r);TextRenderer.DrawText(g,items[index],Font,new Rectangle(9,0,Width-37,Height),ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);using var pen=new Pen(ink,1.8f);float x=Width-16,y=Height/2f;g.DrawLines(pen,[new PointF(x-4,y-2),new PointF(x,y+2),new PointF(x+4,y-2)]);}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;Focus();if(suppressed){suppressed=false;return;}if(popup?.Visible==true){popup.Close();return;}Open();}
 protected override void OnMouseLeave(EventArgs e){suppressed=false;base.OnMouseLeave(e);}
 protected override bool IsInputKey(Keys k)=>(k&Keys.KeyCode) is Keys.Up or Keys.Down||base.IsInputKey(k);
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){Open();e.Handled=true;}else if(e.KeyCode is Keys.Up or Keys.Down){SelectedIndex+=e.KeyCode==Keys.Up?-1:1;e.Handled=true;}else base.OnKeyDown(e);}
 void Open(){if(popup?.Visible==true)return;popup?.Dispose();popup=new ToolStripDropDown{Padding=new Padding(3),BackColor=bg,ForeColor=ink,AutoSize=true,Renderer=new ThemeRenderer(bg,edge,accent,contrast,ink)};for(int i=0;i<items.Length;i++){int selected=i;var row=new ToolStripMenuItem(items[i]){AutoSize=false,Size=new Size(Math.Max(Width-8,175),31),BackColor=bg,ForeColor=ink,ShowShortcutKeys=false};row.Click+=(_,_)=>SelectedIndex=selected;popup.Items.Add(row);}
  popup.Closed+=(_,e)=>{if(e.CloseReason==ToolStripDropDownCloseReason.AppClicked&&RectangleToScreen(ClientRectangle).Contains(Cursor.Position))suppressed=true;};
  popup.Show(this,new Point(0,Height+2));
 }
 sealed class ThemeRenderer(Color bg,Color edge,Color accent,Color contrast,Color ink):ToolStripProfessionalRenderer{
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){using var b=new SolidBrush(bg);e.Graphics.FillRectangle(b,e.AffectedBounds);}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){using var p=new Pen(edge);e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){using var b=new SolidBrush(e.Item.Selected?accent:bg);e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));}
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Selected?contrast:ink;base.OnRenderItemText(e);}
 }
 protected override void Dispose(bool disposing){if(disposing)popup?.Dispose();base.Dispose(disposing);}
}
internal sealed class FlickScroll:FlowLayoutPanel {
 [System.Runtime.InteropServices.DllImport("uxtheme.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]static extern int SetWindowTheme(IntPtr h,string? app,string? id);
 public bool Dark{get;set;}=true;
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);ApplyTheme();}
 public void ApplyTheme(){if(IsHandleCreated)try{SetWindowTheme(Handle,Dark?"DarkMode_Explorer":"Explorer",null);}catch{}}
}
