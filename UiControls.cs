using System.Drawing.Drawing2D;
namespace ConverterTools;
internal sealed class FlickSlider:Control {
 readonly int min,max;int value;readonly Color accent,track,thumb;bool drag,hover;
 public event EventHandler? ValueChanged;
 public int Value{get=>value;set{int v=Math.Clamp(value,min,max);if(this.value==v)return;this.value=v;Invalidate();ValueChanged?.Invoke(this,EventArgs.Empty);}}
 public FlickSlider(int low,int high,int init,Color a,Color t,Color th){min=low;max=high;value=Math.Clamp(init,low,high);accent=a;track=t;thumb=th;Height=32;DoubleBuffered=true;TabStop=true;AccessibleRole=AccessibleRole.Slider;Cursor=Cursors.Hand;}
 protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,BackColor),g=>{float y=Height/2f;float x=11+(Width-22)*(value-min)/(float)(max-min);
  Skin.Fill(g,new RectangleF(11,y-3.2f,Width-22,6.4f),3.2f,track);
  if(x>11)Skin.Fill(g,new RectangleF(11,y-3.2f,x-11,6.4f),3.2f,accent);
  if(hover||drag)using(var halo=new SolidBrush(Color.FromArgb(drag?68:36,accent)))g.FillEllipse(halo,x-12,y-12,24,24);
  using(var shadow=new SolidBrush(Color.FromArgb(65,Color.Black)))g.FillEllipse(shadow,x-8.4f,y-6.8f,16.8f,16.8f);
  using(var b=new SolidBrush(thumb))g.FillEllipse(b,x-7.5f,y-7.5f,15,15);using(var p=new Pen(accent,1.8f))g.DrawEllipse(p,x-7.5f,y-7.5f,15,15);
  if(Focused&&ShowFocusCues)Skin.Line(g,new RectangleF(.8f,.8f,Width-1.6f,Height-1.6f),8,Skin.Mix(track,accent,.32f));
 });
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
 protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);} void MoveTo(int x)=>Value=min+(int)Math.Round((max-min)*Math.Clamp((x-11)/(double)Math.Max(1,Width-22),0,1));
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;Focus();Capture=true;drag=true;MoveTo(e.X);Invalidate();}
 protected override void OnMouseMove(MouseEventArgs e){if(drag)MoveTo(e.X);}
 protected override void OnMouseUp(MouseEventArgs e){drag=false;Capture=false;Invalidate();}
 protected override void OnMouseCaptureChanged(EventArgs e){drag=false;Invalidate();base.OnMouseCaptureChanged(e);}
 protected override bool IsInputKey(Keys keyData)=>(keyData&Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down||base.IsInputKey(keyData);
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode is Keys.Left or Keys.Down){Value--;e.Handled=true;}else if(e.KeyCode is Keys.Right or Keys.Up){Value++;e.Handled=true;}else base.OnKeyDown(e);}
}
internal sealed class FlickChoice:Control {
 string[] items;Color bg,edge,ink,accent,contrast;int index;ToolStripDropDown? popup;bool suppressed,hover;
 public event EventHandler? SelectedIndexChanged;
 public int Count=>items.Length; public void ReplaceItems(string[] values,int selected){items=values;index=items.Length==0?-1:Math.Clamp(selected,0,items.Length-1);Invalidate();}
 public void Palette(Color b,Color e,Color i,Color a,Color c){bg=b;edge=e;ink=i;accent=a;contrast=c;BackColor=b;Invalidate();}
 public int SelectedIndex{get=>index;set{int v=items.Length==0?-1:Math.Clamp(value,0,items.Length-1);if(index==v)return;index=v;Invalidate();SelectedIndexChanged?.Invoke(this,EventArgs.Empty);}}
 public FlickChoice(string[] items,int index,Color bg,Color edge,Color ink,Color accent,Color contrast){this.items=items;this.index=items.Length==0?-1:Math.Clamp(index,0,items.Length-1);this.bg=bg;this.edge=edge;this.ink=ink;this.accent=accent;this.contrast=contrast;DoubleBuffered=true;TabStop=true;AccessibleRole=AccessibleRole.ComboBox;Cursor=Cursors.Hand;BackColor=bg;}
 protected override void OnPaintBackground(PaintEventArgs e){} protected override void OnPaint(PaintEventArgs e)=>Skin.Frame(this,e,Skin.ParentSurface(this,bg),g=>{var face=Skin.Mix(bg,ink,hover?.05f:.025f);var box=new RectangleF(.6f,.6f,Width-1.2f,Height-1.2f);Skin.Fill(g,box,9,face);Skin.Line(g,box,9,Focused?Skin.Mix(edge,accent,.7f):edge);
  Skin.Text(g,index>=0&&index<items.Length?items[index]:"",Font,new RectangleF(12,0,Math.Max(1,Width-40),Height),ink);using var pen=new Pen(Skin.Mix(ink,edge,.3f),1.9f);pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;float x=Width-19,y=Height/2f;g.DrawLines(pen,[new PointF(x-4,y-2),new PointF(x,y+2),new PointF(x+4,y-2)]);
 });
 protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);} protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;Focus();if(suppressed){suppressed=false;return;}if(popup?.Visible==true){popup.Close();return;}Open();}
 protected override void OnMouseLeave(EventArgs e){hover=false;suppressed=false;Invalidate();base.OnMouseLeave(e);}
 protected override bool IsInputKey(Keys k)=>(k&Keys.KeyCode) is Keys.Up or Keys.Down||base.IsInputKey(k);
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){Open();e.Handled=true;}else if(e.KeyCode is Keys.Up or Keys.Down){SelectedIndex+=e.KeyCode==Keys.Up?-1:1;e.Handled=true;}else base.OnKeyDown(e);}
 void Open(){if(items.Length==0||!Enabled||popup?.Visible==true)return;popup?.Dispose();popup=new ToolStripDropDown{Padding=new Padding(6),BackColor=bg,ForeColor=ink,AutoSize=true,Renderer=new ThemeRenderer(bg,edge,accent,contrast,ink)};for(int i=0;i<items.Length;i++){int selected=i;var row=new ToolStripMenuItem(items[i]){AutoSize=false,Size=new Size(Math.Max(Width-12,175),34),BackColor=bg,ForeColor=ink,ShowShortcutKeys=false};row.Click+=(_,_)=>SelectedIndex=selected;popup.Items.Add(row);}
  popup.Closed+=(_,e)=>{if(e.CloseReason==ToolStripDropDownCloseReason.AppClicked&&RectangleToScreen(ClientRectangle).Contains(Cursor.Position))suppressed=true;};
  popup.Show(this,new Point(0,Height+5));using var shape=Skin.Shape(new RectangleF(0,0,popup.Width,popup.Height),12);popup.Region=new Region(shape);
 }
 sealed class ThemeRenderer(Color bg,Color edge,Color accent,Color contrast,Color ink):ToolStripProfessionalRenderer{
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Skin.Fill(e.Graphics,new RectangleF(0,0,e.ToolStrip.Width,e.ToolStrip.Height),12,bg);}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Skin.Line(e.Graphics,new RectangleF(.5f,.5f,e.ToolStrip.Width-1,e.ToolStrip.Height-1),11,edge);}
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;Skin.Fill(e.Graphics,new RectangleF(1,1,e.Item.Width-2,e.Item.Height-2),8,e.Item.Selected?accent:bg);}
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


