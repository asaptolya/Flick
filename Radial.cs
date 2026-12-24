using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
namespace ConverterTools;
internal sealed partial class WheelPrefs {
 public bool Enabled{get;set;}=true;
 public bool LightTheme{get;set;}=false;
 public int Size{get;set;}=340;
 public int Accent{get;set;}=Color.FromArgb(224,64,90).ToArgb();
 public int Quality{get;set;}=1;
 public string? OutputDirectory{get;set;}
 public bool ShowProgress{get;set;}=true;
 public static readonly string DefaultFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AsapConverterTools","wheel.json");
 public static WheelPrefs Load()=>Read(DefaultFile);
 public void Save()=>Write(DefaultFile);
}
internal sealed class Gesture : IDisposable {
 readonly Widget owner;readonly WheelPrefs prefs;readonly System.Windows.Forms.Timer timer;int mode;
 DropShield? shield;WheelView? wheel;
 Point start;bool held,eligible,accepted,finished;long activated,released,hoverSince;int lastHover=-1,epoch;string[] payload=[]; List<string> all=[];
 int page;Point? pageGate;
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int n);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder c,int l);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);
 static bool Down(Keys k)=>(GetAsyncKeyState((int)k)&0x8000)!=0;
 internal Gesture(Widget owner, WheelPrefs prefs){this.owner=owner;this.prefs=prefs;timer=new(){Interval=16};timer.Tick+=Tick;timer.Start();_ = Task.Run(()=>Engine.Targets("warmup.png").ToArray());}
 bool ExplorerOrigin(Point pt){
  try{
   IntPtr h=GetForegroundWindow();if(h==IntPtr.Zero)return false;
   var cls=new System.Text.StringBuilder(128);GetClassName(h,cls,cls.Capacity);if(cls.ToString() is not ("CabinetWClass" or "ExploreWClass" or "Progman" or "WorkerW"))return false;
   var child=WindowFromPoint(pt);GetWindowThreadProcessId(h,out uint a);GetWindowThreadProcessId(child,out uint b);if(a==0||a!=b)return false;
   using var p=Process.GetProcessById((int)a);return p.ProcessName.Equals("explorer",StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 void Tick(object? s,EventArgs e){
  try{
   bool left=Down(Keys.LButton),shift=Down(Keys.ShiftKey),ctrl=Down(Keys.ControlKey),alt=Down(Keys.Menu);int requested=shift&&prefs.Enabled?1:ctrl&&prefs.ToolsEnabled?2:alt&&prefs.ActionsEnabled?3:0;bool modifier=mode==1?shift:mode==2?ctrl:alt;var cursor=Cursor.Position;long now=Environment.TickCount64;
   if(!held&&left){held=true;start=cursor;eligible=(prefs.Enabled||prefs.ToolsEnabled||prefs.ActionsEnabled)&&owner.IsIdleForGesture&&ExplorerOrigin(cursor);}
   if(shield!=null){
    if(Down(Keys.Escape)){finished=true;wheel?.SetSelection(-1);wheel?.SetCancelled(true);}
    if(!modifier&&accepted){finished=true;wheel?.SetSelection(-1);wheel?.SetCancelled(true);}
    if(!left){if(released==0)released=now; if(now-released>160)CloseSurfaces();}
    else if(!accepted&&now-activated>1250){CloseSurfaces();eligible=false;}
    else if(wheel!=null&&accepted&&!finished){UpdateHover(cursor,now); }
   }else if(left&&eligible&&requested>0&&owner.IsIdleForGesture&&(Math.Abs(cursor.X-start.X)>SystemInformation.DragSize.Width||Math.Abs(cursor.Y-start.Y)>SystemInformation.DragSize.Height)){
     mode=requested;OpenShield();
    }
   if(!left){held=false;eligible=false;}
  }catch{CloseSurfaces();eligible=false;}
 }
 void UpdateHover(Point cursor,long now){if(wheel==null)return;int idx=Pick(cursor);wheel.SetSelection(idx);if(idx!=lastHover){hoverSince=now;lastHover=idx;}else if(idx>=0&&wheel.Options[idx]=="more"&&now-hoverSince>=750){page=(page+1)%PageCount;pageGate=cursor;ShowPage();lastHover=-1;hoverSince=now;}}
 void OpenShield(){
  accepted=finished=false;released=0;activated=Environment.TickCount64;payload=[];pageGate=null;epoch++;
  shield=new DropShield{Bounds=SystemInformation.VirtualScreen};Hook(shield);shield.Show();
  var current=Cursor.Position;var region=Screen.FromPoint(current).WorkingArea;var size=Math.Min(prefs.Size,Math.Min(region.Width,region.Height)-16);size=Math.Max(200,size);
  var center=new Point(Math.Clamp(current.X,region.Left+size/2,region.Right-(size+1)/2),Math.Clamp(current.Y,region.Top+size/2,region.Bottom-(size+1)/2));
  wheel=new WheelView(prefs){Bounds=new Rectangle(center.X-size/2,center.Y-size/2,size,size)};Hook(wheel);wheel.Show();
 }
 static string[] GetFiles(IDataObject? d){
  if(d?.GetDataPresent(DataFormats.FileDrop,false)!=true)return [];
  if(d.GetData(DataFormats.FileDrop,false) is not string[] raw||raw.Length==0||raw.Length>512)return [];
  try{var paths=raw.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();return paths.All(File.Exists)?paths:[];}catch{return [];}
 }
 internal static List<string> Choices(IEnumerable<string> paths){var files=paths.ToArray();if(files.Length==0)return [];
  var opts=Engine.Targets(files[0]).ToList();foreach(var f in files.Skip(1))opts.RemoveAll(c=>!Engine.Targets(f).Contains(c));opts.RemoveAll(x=>files.All(f=>Engine.Ext(f)==x));
  string kind=Engine.Kind(files[0]);var pref=(kind switch{"video"=>"mov mkv webm gif mp3 mp4 webp wav flac m4a aac ogg opus aiff","audio"=>"mp3 wav flac ogg m4a aac opus aiff","image"=>"jpg png webp bmp gif avif tiff","table"=>"xlsx csv json tsv",_=>""}).Split(' ');
  return opts.OrderBy(x=>Array.IndexOf(pref,x)<0?100:Array.IndexOf(pref,x)).ToList();}
 internal static List<string> ChoicesFor(string[] paths,WheelPrefs p,int mode){bool edit=paths.Length==1&&MediaEditor.CanEdit(paths[0]);if(mode==2){var r=p.Templates.Where(x=>x.Fits(paths)).Select(x=>"preset:"+x.Id).ToList();if(paths.All(x=>Engine.Kind(x)=="image"&&Engine.Targets(x).Contains(Engine.Ext(x))))r.Insert(0,"compress");if(edit)r.Insert(0,"edit");return r;}if(mode==3)return ["copy-path","show-folder"];if(paths.Length==0)return [];var allowed=Choices(paths).Where(fmt=>paths.All(f=>p.EnabledFor(Engine.Kind(f),fmt))).ToList();if(edit&&p.EnabledFor(Engine.Kind(paths[0]),"edit"))allowed.Insert(0,"edit");return allowed;}
 int PageCount=>Math.Max(1,(all.Count+5)/6);
 void ShowPage(){if(wheel==null)return;var options=all.Skip(page*6).Take(6).ToList();if(PageCount>1)options.Add("more");wheel.SetOptions(options,payload.Length,Engine.Ext(payload[0]),page+1,PageCount);wheel.Text="Converter Tools - wheel";}
 void Hook(Form surface){surface.DragEnter+=Enter;surface.DragOver+=Over;surface.DragDrop+=Drop;}
 void Enter(object? s,DragEventArgs e){e.Effect=DragDropEffects.None;if(shield==null||finished)return;
  // OLE's actual CF_HDROP is the only source of file paths. No clipboard or key capture.
  var got=GetFiles(e.Data);if(got.Length==0){finished=true;return;}
  if(!accepted){payload=got;all=ChoicesFor(payload,prefs,mode);if(all.Count==0){finished=true;return;}accepted=true;page=0;lastHover=-1;
   ShowPage();
  }else if(!got.SequenceEqual(payload,StringComparer.OrdinalIgnoreCase)){finished=true;wheel?.SetCancelled(true);return;}
  Over(s,e);
 }
 void Over(object? s,DragEventArgs e){
  // Advertise only copy while hovering. Drop itself always returns NONE so Explorer performs no action.
  e.Effect=accepted&&!finished&&(e.AllowedEffect&DragDropEffects.Copy)!=0?DragDropEffects.Copy:DragDropEffects.None;
  if(wheel!=null&&!finished)wheel.SetSelection(Pick(new Point(e.X,e.Y)));
 }

 int Pick(Point pt){if(pageGate is Point gate){if(Math.Abs(gate.X-pt.X)+Math.Abs(gate.Y-pt.Y)<24)return -1;pageGate=null;}return wheel?.Pick(pt)??-1;}
 internal static bool DropAllowed(string[] start,string[] actual,string? fmt,bool cancelled)=>!cancelled&&fmt!=null&&start.Length>0&&start.SequenceEqual(actual,StringComparer.OrdinalIgnoreCase);
 void Drop(object? s,DragEventArgs e){
  e.Effect=DragDropEffects.None;if(shield==null||finished||!accepted||wheel==null)return;
  var target=Pick(new Point(e.X,e.Y));string? fmt=target>=0&&target<wheel.Options.Count?wheel.Options[target]:null;var actual=GetFiles(e.Data);
  bool ok=DropAllowed(payload,actual,fmt,finished);finished=true;eligible=false;var chosen=payload.ToArray();int token=epoch;
  // Defer disposing registered OLE drop targets until return from the Drop call.
  owner.BeginInvoke((Action)(()=>{if(epoch!=token)return;CloseSurfaces();if(ok&&fmt!=null){if(fmt=="more"){owner.Present();owner.AddFiles(chosen);}else owner.DispatchWheel(chosen,fmt,prefs);}}));
 }
 void CloseSurfaces(){var w=wheel;wheel=null;var s=shield;shield=null;w?.Dispose();s?.Dispose();payload=[];all.Clear();accepted=false;eligible=false;released=0;}
 public void Dispose(){timer.Stop();timer.Dispose();CloseSurfaces();}
 internal static bool HeadlessTest(string sample,string preview){
  var prefs=new WheelPrefs();using var w=new WheelView(prefs){Bounds=new Rectangle(0,0,340,340)};string[] paths=[sample];var opts=Choices(paths);if(!opts.Contains("mp3")||opts.Count<4)return false;
  w.SetOptions(opts.Take(6).Append("more").ToList(),1,Engine.Ext(sample),1,3);w.CreateControl();
  if(w.Pick(new Point(170,170))!=-1||w.Pick(new Point(170,40))!=0||w.Pick(new Point(0,0))!=-1)return false;
  w.SetSelection(0,true);using var bmp=new Bitmap(340,340);w.DrawToBitmap(bmp,new Rectangle(0,0,340,340));bmp.Save(preview,System.Drawing.Imaging.ImageFormat.Png);
  return DropAllowed(paths,paths,"mp3",false)&&!DropAllowed(paths,paths,"mp3",true)&&!DropAllowed(paths,["other"],"mp3",false)&&!DropAllowed(paths,paths,null,false);
 }
}
internal class PassiveForm:Form {
 public PassiveForm(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;}
 protected override bool ShowWithoutActivation=>true;
 protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
}
internal sealed class DropShield:PassiveForm {
 public DropShield(){Text="Converter Tools - drop shield";BackColor=Color.Black;Opacity=.035;AllowDrop=true;}
}
internal sealed class WheelView:PassiveForm {
 readonly WheelPrefs prefs;readonly System.Windows.Forms.Timer anim;float[] state=[];int selected=-1;bool cancelled;int amount,pg,pages;string ext="";
 public IReadOnlyList<string> Options{get;private set;}=[];
 public WheelView(WheelPrefs p){Text="Converter Tools - wheel seed";prefs=p;AllowDrop=true;BackColor=Color.FromArgb(24,27,32);SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);anim=new(){Interval=16};anim.Tick+=(_,_)=>{bool dirty=false;for(int i=0;i<state.Length;i++){var goal=i==selected&&!cancelled?1f:0f;var newVal=state[i]+(goal-state[i])*.28f;if(Math.Abs(newVal-goal)<.015f)newVal=goal;if(Math.Abs(newVal-state[i])>.0001){state[i]=newVal;dirty=true;}}if(dirty)Invalidate();else anim.Stop();};}
 protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(Width>0&&Height>0){using var path=new GraphicsPath();path.AddEllipse(0,0,Width,Height);Region=new Region(path);}}
 public void SetOptions(IReadOnlyList<string> options,int files,string input,int page,int total){Options=options;state=new float[options.Count];selected=-1;amount=files;ext=input.ToUpperInvariant();pg=page;pages=total;Invalidate();}
 public int Pick(Point screen){if(Options.Count==0)return -1;var p=PointToClient(screen);float dx=p.X-Width/2f,dy=p.Y-Height/2f;float r=MathF.Sqrt(dx*dx+dy*dy);if(r<Width*.227||r>Width*.50)return -1;double a=Math.Atan2(dy,dx)*180/Math.PI+90+180.0/Options.Count;return ((int)Math.Floor((a+360)%360/(360.0/Options.Count)))%Options.Count;}
 public void SetSelection(int idx,bool instant=false){if(idx==selected&&!instant)return;selected=idx;if(instant){for(int i=0;i<state.Length;i++)state[i]=i==idx?1:0;Invalidate();}else{anim.Start();Invalidate();}}
 public void SetCancelled(bool b){cancelled=b;selected=-1;anim.Start();Invalidate();}
 static Color Mix(Color a,Color b,float t)=>Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
 string FormatName(string id)=>id.StartsWith("preset:")?prefs.Templates.FirstOrDefault(t=>"preset:"+t.Id==id)?.Label??id[7..]:id switch{"more"=>L.T("ЕЩЁ","MORE"),"ungzip"=>L.T("РАСПАК.","EXTRACT"),"edit"=>L.T("ПРАВКА","EDIT"),"compress"=>L.T("СЖАТЬ","COMPRESS"),"copy-path"=>L.T("ПУТЬ","COPY PATH"),"show-folder"=>L.T("ПАПКА","FOLDER"),"zip"=>"ZIP","gz"=>"GZIP",_=>id.ToUpperInvariant()};
 static string Sub(string id)=>id.StartsWith("preset:")?L.T("шаблон","template"):id switch{"more"=>L.T("след. круг","next page"),"zip" or "gz"=>L.T("архив","archive"),"ungzip"=>"GZIP","compress"=>L.T("ориг. формат","same format"),"edit" or "copy-path" or "show-folder"=>L.T("действие","action"),"mp3" or "wav" or "flac" or "aac" or "ogg" or "m4a" or "opus" or "aiff"=>L.T("аудио","audio"),"mov" or "mkv" or "mp4" or "webm"=>L.T("видео","video"),"xlsx" or "csv" or "json" or "tsv"=>L.T("таблица","table"),"txt" or "docx"=>L.T("текст","text"),_=>L.T("изображение","image")};
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
  float cx=Width/2f,cy=Height/2f,r=Width/2f;var accent=Color.FromArgb(prefs.Accent);var baseCol=prefs.Light?Color.FromArgb(238,240,245):Color.FromArgb(27,31,39);var center=prefs.Light?Color.White:Color.FromArgb(15,18,23);var fg=prefs.Light?Color.FromArgb(30,35,42):Color.FromArgb(237,242,248);var gray=prefs.Light?Color.FromArgb(90,101,112):Color.FromArgb(150,170,191);var contrast=(accent.R*.299+accent.G*.587+accent.B*.114)>145?Color.FromArgb(12,28,24):Color.White;
  using(var b=new SolidBrush(center))g.FillEllipse(b,0,0,Width-1,Height-1);using(var pen=new Pen(Mix(baseCol,accent,.22f),2))g.DrawEllipse(pen,1,1,Width-3,Height-3);
  if(Options.Count==0){using var b=new SolidBrush(fg);using var fnt=new Font("Segoe UI Semibold",14);using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};g.DrawString(L.T("ФАЙЛЫ…","FILES…"),fnt,b,new RectangleF(0,0,Width,Height),fmt);return;}float sweep=360f/Options.Count;var order=Enumerable.Range(0,Options.Count).OrderBy(i=>state[i]).ToArray();
  using var sf=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};using var big=new Font("Segoe UI Semibold",Math.Max(9,Width*.041f),FontStyle.Bold,GraphicsUnit.Pixel);using var small=new Font("Segoe UI",Math.Max(8,Width*.028f),FontStyle.Regular,GraphicsUnit.Pixel);
  foreach(int i in order){float t=state[i],outer=r*(.944f+.043f*t),inner=r*.44f,ang=-90-sweep*.5f+i*sweep+1.1f,len=sweep-2.2f;var outerRect=new RectangleF(cx-outer,cy-outer,outer*2,outer*2);var innerRect=new RectangleF(cx-inner,cy-inner,inner*2,inner*2);
   using var shape=new GraphicsPath();shape.AddArc(outerRect,ang,len);shape.AddArc(innerRect,ang+len,-len);shape.CloseFigure();using var fill=new SolidBrush(Mix(baseCol,accent,t));g.FillPath(fill,shape);using var pen=new Pen(Mix(baseCol,accent,.14f+.86f*t),1);g.DrawPath(pen,shape);
   double rad=(-90+i*sweep)*Math.PI/180;float rr=r*(.685f+.03f*t);float x=cx+(float)Math.Cos(rad)*rr,y=cy+(float)Math.Sin(rad)*rr;
   using var main=new SolidBrush(Mix(fg,contrast,t));using var detail=new SolidBrush(Mix(gray,contrast,t*.85f));g.DrawString(FormatName(Options[i]),big,main,new RectangleF(x-53,y-13,106,18),sf);g.DrawString(Sub(Options[i]),small,detail,new RectangleF(x-53,y+6,106,14),sf);
  }
  using(var p=new Pen(Mix(center,accent,.18f),1.4f))g.DrawEllipse(p,cx-r*.415f,cy-r*.415f,r*.83f,r*.83f);
  using var title=new Font("Segoe UI Semibold",Math.Max(11,Width*.052f),FontStyle.Bold,GraphicsUnit.Pixel);using var fc=new SolidBrush(cancelled?Color.IndianRed:accent);using var tb=new SolidBrush(fg);using var gb=new SolidBrush(gray);
  g.DrawString(cancelled?L.T("ОТМЕНА","CANCEL"):selected>=0?FormatName(Options[selected]):"CONVERT",title,fc,new RectangleF(cx-r*.43f,cy-r*.24f,r*.86f,r*.16f),sf);
  g.DrawString(amount>1?amount+L.T(" файлов"," files"):ext,small,tb,new RectangleF(cx-r*.4f,cy-r*.055f,r*.8f,r*.12f),sf);
  g.DrawString(pages>1?$"{pg} / {pages}  ·  Esc":L.T("центр · Esc","center · Esc"),small,gb,new RectangleF(cx-r*.4f,cy+r*.09f,r*.8f,r*.12f),sf);
 }
 protected override void Dispose(bool disposing){if(disposing)anim.Dispose();base.Dispose(disposing);}
}
internal sealed class QuickProgress:Form {
 readonly Label title=new(),detail=new(),amount=new();readonly SoftProgress bar=new();readonly SoftButton cancel=new();readonly SoftCard shell=new();bool completed;
 public QuickProgress(Action stop,WheelPrefs pref){
  var light=pref.Light;var bg=light?Color.FromArgb(245,246,249):Color.FromArgb(16,17,21);var face=light?Color.White:Color.FromArgb(26,28,34);var edge=light?Color.FromArgb(220,224,231):Color.FromArgb(41,44,54);var ink=light?Color.FromArgb(28,31,40):Color.FromArgb(242,244,247);var sub=light?Color.FromArgb(95,103,120):Color.FromArgb(155,164,181);var accent=Color.FromArgb(pref.Accent);
  Text=L.T("Flick · конвертация","Flick · conversion");BackColor=bg;ForeColor=ink;Font=Skin.Font(10);FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;ClientSize=new Size(390,143);DoubleBuffered=true;
  var r=Screen.FromPoint(Cursor.Position).WorkingArea;Location=new Point(r.Right-Width-14,r.Bottom-Height-14);
  shell.Dock=DockStyle.Fill;shell.Surface=shell.BackColor=face;shell.Border=edge;shell.Radius=16;Controls.Add(shell);
  title.Font=Skin.Font(12,true);title.ForeColor=accent;title.BackColor=face;title.SetBounds(16,12,275,26);title.AutoEllipsis=true;
  amount.Font=Skin.Font(10,true);amount.ForeColor=ink;amount.BackColor=face;amount.TextAlign=ContentAlignment.MiddleRight;amount.SetBounds(307,12,65,26);amount.Text="0%";
  detail.Font=Skin.Font(9);detail.ForeColor=sub;detail.BackColor=face;detail.AutoEllipsis=true;detail.SetBounds(16,42,356,29);
  bar.BackColor=face;bar.Palette(edge,accent);bar.SetBounds(16,76,356,12);
  cancel.Text=L.S("Отменить");cancel.Font=Skin.Font(9,true);cancel.BackColor=Skin.Mix(face,accent,.11f);cancel.ForeColor=ink;cancel.FlatAppearance.BorderColor=edge;cancel.FlatAppearance.BorderSize=1;cancel.SetBounds(259,98,113,32);
  shell.Controls.AddRange([title,detail,amount,bar,cancel]);cancel.Click+=(_,_)=>{if(completed)Close();else stop();};FormClosing+=(_,_)=>{if(!completed)stop();};
  Shown+=(_,_)=>{if(Environment.OSVersion.Version.Build>=22000){int v=2;DwmSetWindowAttribute(Handle,33,ref v,4);}};
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
 protected override bool ShowWithoutActivation=>true;protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80;return cp;}}
 public void Report(string caption,string desc,int percent){if(IsDisposed)return;title.Text=caption;detail.Text=desc;bar.Value=Math.Clamp(percent,0,100);amount.Text=bar.Value+"%";}
 public void Finish(string desc){completed=true;Report(L.S("Готово"),desc,100);cancel.Text=L.S("Закрыть");}
}

