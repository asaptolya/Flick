using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace ConverterTools;
internal sealed class SettingsWindow:Form {
 readonly Widget? owner;readonly WheelPrefs prefs; readonly PatternRail rail=new();readonly Panel head=new(),body=new();readonly FlowLayoutPanel nav=new();readonly ScrollHost scrolling=new();FlowLayoutPanel rows=>scrolling.Body;readonly Label caption=new(),footer=new();readonly System.Windows.Forms.Timer resizeTimer=new(){Interval=145};readonly System.Windows.Forms.Timer saveTimer=new(){Interval=90};bool savePending;string? chromeSignature;int chromeBuilds,contentBuilds;
 Color bg,side,card,edge,text,sub,accent;int page,mode,category;bool building;readonly bool testNoActivate;WheelView? preview;
 readonly string[] kinds=["image","video","audio","pdf","doc","presentation","table","subtitle","file"];
 readonly string[] samples=["sample.png","sample.mp4","sample.wav","sample.pdf","sample.txt","sample.pptx","sample.csv","sample.srt","sample.zip"];
 readonly string[] icons=["◈","⌘","◉","▥","▣","◌","▧","ⓘ"];
 static string T(string ru,string en)=>L.T(ru,en);
 string[] Pages()=>[T("Основные","General"),T("Жесты и клавиши","Gestures & shortcuts"),T("Круговые меню","Radial menus"),T("Шаблоны","Templates"),T("Отслеживаемые папки","Watched folders"),T("Качество","Quality"),T("Доп. программы","Dependencies"),T("О приложении","About")];
 string[] Categories()=>[T("Изображения","Images"),T("Видео","Video"),T("Аудио","Audio"),"PDF",T("Документы","Documents"),T("Презентации","Presentations"),T("Таблицы","Tables"),T("Субтитры","Subtitles"),T("Архивы","Archives")];
 public SettingsWindow(Widget? o,WheelPrefs p){owner=o;prefs=p;testNoActivate=o==null;Text="Flick — "+T("Настройки","Settings");FormBorderStyle=FormBorderStyle.None;Font=Skin.Font(10);AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(1080,730);MinimumSize=new Size(890,600);StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;try{Icon=Icon.ExtractAssociatedIcon(Desktop.Exe);}catch{}
 rail.Dock=DockStyle.Left;rail.Width=236;head.Dock=DockStyle.Top;head.Height=44;body.Dock=DockStyle.Fill;body.Padding=new Padding(30,15,24,18);scrolling.Dock=DockStyle.Fill;body.Controls.Add(scrolling);Controls.Add(body);Controls.Add(rail);Controls.Add(head);
 head.MouseDown+=Drag;caption.MouseDown+=Drag;head.DoubleClick+=(_,_)=>ToggleMax();caption.DoubleClick+=(_,_)=>ToggleMax();Load+=(_,_)=>Round();Resize+=(_,_)=>{Round();if(!building&&Visible){resizeTimer.Stop();resizeTimer.Start();}};resizeTimer.Tick+=(_,_)=>{resizeTimer.Stop();if(!IsDisposed)Rebuild();};saveTimer.Tick+=(_,_)=>FlushSave();FormClosing+=(_,_)=>FlushSave();Rebuild();
 }
 protected override bool ShowWithoutActivation=>testNoActivate;protected override CreateParams CreateParams{get{var cp=base.CreateParams;if(testNoActivate)cp.ExStyle|=0x08000000|0x80;return cp;}}
 void Drag(object? s,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;Desktop.ReleaseCapture();Desktop.SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}
 void ToggleMax()=>WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int len);
 void Round(){if(IsHandleCreated&&Environment.OSVersion.Version.Build>=22000){int r=2;DwmSetWindowAttribute(Handle,33,ref r,4);}}
 int W=>Math.Max(530,ClientSize.Width-rail.Width-96);
 void Colors(){accent=Color.FromArgb(prefs.Accent);if(prefs.Light){bg=Color.FromArgb(245,246,249);side=Color.FromArgb(237,239,244);card=Color.White;edge=Color.FromArgb(220,224,231);text=Color.FromArgb(28,31,40);sub=Color.FromArgb(95,103,120);}else{bg=Color.FromArgb(16,17,21);side=Color.FromArgb(22,23,28);card=Color.FromArgb(26,28,34);edge=Color.FromArgb(41,44,54);text=Color.FromArgb(242,244,247);sub=Color.FromArgb(155,164,181);}}
 Color Contrast(Color c)=>(c.R*.299+c.G*.587+c.B*.114)>145?Color.FromArgb(17,29,25):Color.White;
 Label Label(string txt,int size=10,Color? color=null,bool bold=false)=>new(){Text=txt,ForeColor=color??text,BackColor=bg,Font=Skin.Font(size,bold,size>=18),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
 Button Btn(string txt,int width=120,bool main=false){var b=new SoftButton{Text=txt,Width=width,Height=35,Radius=9,BackColor=main?accent:card,ForeColor=main?Contrast(accent):text,Font=Skin.Font(9.5f,true),Margin=new Padding(3),UseMnemonic=false};b.FlatAppearance.BorderColor=edge;b.FlatAppearance.BorderSize=main?0:1;return b;}
 FlickChoice Combo(string[] items,int selected)=>new(items,selected,card,edge,text,accent,Contrast(accent));
 void Clear(ContainerControl? unused=null){preview?.Dispose();preview=null;while(rows.Controls.Count>0)rows.Controls[0].Dispose();}
 [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr h,IntPtr rect,IntPtr region,uint flags);
 void Rebuild(){
  if(building||IsDisposed)return;building=true;Colors();contentBuilds++;
  var signature=(L.Ru?"ru":"en")+":"+prefs.Light+":"+accent.ToArgb();
  bool chromeChanged=chromeSignature!=signature;
  bool freeze=scrolling.IsHandleCreated&&scrolling.Visible;
  if(freeze)Desktop.SendMessage(scrolling.Handle,0x000B,IntPtr.Zero,IntPtr.Zero);
  SuspendLayout();scrolling.SuspendLayout();rows.SuspendLayout();
  try{
   BackColor=bg;ForeColor=text;body.BackColor=bg;scrolling.SetTheme(bg,edge,accent,text);
   if(chromeChanged){BuildChrome();chromeSignature=signature;chromeBuilds++;}
   foreach(var b in nav.Controls.OfType<NavButton>().Select((value,index)=>(value,index)))b.value.SetActive(b.index==page,side,sub);
   Clear();var h=Label(Pages()[page],25,text,true);h.Size=new Size(W,48);rows.Controls.Add(h);
   switch(page){case 0:General();break;case 1:Gestures();break;case 2:Radial();break;case 3:TemplatesPage();break;case 4:Watched();break;case 5:Quality();break;case 6:Dependencies();break;case 7:About();break;}
   Text="Flick — "+T("Настройки","Settings");
  }finally{
   rows.ResumeLayout(true);scrolling.ResumeLayout(true);ResumeLayout(true);scrolling.Reset();scrolling.Sync();building=false;
   if(freeze&&scrolling.IsHandleCreated){Desktop.SendMessage(scrolling.Handle,0x000B,(IntPtr)1,IntPtr.Zero);RedrawWindow(scrolling.Handle,IntPtr.Zero,IntPtr.Zero,0x0001|0x0004|0x0080|0x0200);}
  }
 }
 void BuildChrome(){
  rail.BackColor=side;rail.Accent=accent;rail.Invalidate();head.BackColor=bg;
  foreach(Control c in head.Controls.Cast<Control>().ToArray())if(c!=caption)c.Dispose();head.Controls.Clear();
  caption.Text="";caption.AccessibleName=T("Заголовок окна","Window title bar");caption.BackColor=bg;caption.ForeColor=text;caption.Font=Skin.Font(10);caption.Dock=DockStyle.Fill;caption.Padding=Padding.Empty;head.Controls.Add(caption);
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Right,Width=146,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,4,7,0),BackColor=bg};
  var close=Btn("×",38);close.Font=Skin.Font(12,true);close.Click+=(_,_)=>Close();var max=Btn("□",38);max.Click+=(_,_)=>ToggleMax();var min=Btn("—",38);min.Click+=(_,_)=>WindowState=FormWindowState.Minimized;buttons.Controls.AddRange([close,max,min]);head.Controls.Add(buttons);
  foreach(Control c in rail.Controls.Cast<Control>().ToArray())if(c!=nav&&c!=footer)c.Dispose();rail.Controls.Clear();while(nav.Controls.Count>0)nav.Controls[0].Dispose();
  nav.FlowDirection=FlowDirection.TopDown;nav.WrapContents=false;nav.Dock=DockStyle.Top;nav.Height=8*48+8;nav.Padding=new Padding(11,7,10,0);nav.BackColor=side;
  var brand=new FlickBrand(accent){BackColor=side};
  var titles=Pages();for(int i=0;i<titles.Length;i++){int p=i;var b=new NavButton(i,p==page,accent){Text=titles[i],Height=42,Width=207,Font=Skin.Font(10),ForeColor=p==page?accent:sub,BackColor=p==page?Skin.Mix(side,accent,.13f):side,Margin=new Padding(2,3,2,3)};b.FlatAppearance.BorderSize=0;b.Click+=(_,_)=>{if(page==p)return;page=p;Rebuild();};nav.Controls.Add(b);}
  footer.Text=T("    ●  Локально   ·   v1.2.2","    ●  Local   ·   v1.2.2");footer.ForeColor=Skin.Mix(sub,side,.13f);footer.Font=Skin.Font(9);footer.Height=38;footer.BackColor=side;footer.Dock=DockStyle.Bottom;
  rail.Controls.Add(nav);rail.Controls.Add(brand);rail.Controls.Add(footer);
 }
 void Note(string s,int height=44){var l=Label(s,10,sub);l.AutoEllipsis=false;l.Size=new Size(W,height);l.Padding=new Padding(3,0,6,0);rows.Controls.Add(l);}
 void Section(string s){var l=Label(s,11,sub,true);l.Size=new Size(W,32);l.Padding=new Padding(5,7,0,0);rows.Controls.Add(l);}
 Panel Card(string main,string desc,int height=69){var p=new SoftCard{Size=new Size(W,height+3),BackColor=card,Surface=card,Border=edge,Radius=15,Margin=new Padding(0,5,0,5)};var a=Label(main,11,text,true);a.BackColor=card;a.SetBounds(19,9,W-303,27);p.Controls.Add(a);var b=Label(desc,9,sub);b.BackColor=card;b.AutoEllipsis=false;b.SetBounds(19,36,W-303,height-40);p.Controls.Add(b);rows.Controls.Add(p);return p;}
 void ControlRight(Panel p,Control c,int width,int height=32){c.SetBounds(p.Width-width-19,(p.Height-height)/2,width,height);c.Anchor=AnchorStyles.Right|AnchorStyles.Top;p.Controls.Add(c);}
 void Toggle(string title,string desc,bool value,Action<bool> put,Func<bool>? get=null){var p=Card(title,desc);var sw=new SoftSwitch(value,false,card,edge,text,accent){AccessibleName=title};bool changing=false;sw.CheckedChanged+=(_,_)=>{if(changing)return;try{put(sw.Checked);value=get?.Invoke()??sw.Checked;}catch(Exception e){MessageBox.Show(this,e.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}finally{changing=true;sw.Checked=value;changing=false;}};ControlRight(p,sw,58,38);} void Choice(string title,string desc,string[] options,int selected,Action<int> change){var p=Card(title,desc);var c=Combo(options,selected);ControlRight(p,c,235);c.SelectedIndexChanged+=(_,_)=>{if(!building)change(c.SelectedIndex);};}
 void Slider(string title,string desc,int min,int max,int val,Action<int> changed,string suffix=""){var p=Card(title,desc);var badge=new SoftCard{Radius=9,BackColor=Skin.Mix(card,accent,.075f),Surface=Skin.Mix(card,accent,.075f),Border=Skin.Mix(edge,accent,.15f),Bounds=new Rectangle(p.Width-92,20,73,32),Anchor=AnchorStyles.Right|AnchorStyles.Top};var v=Label(val+suffix,10,accent,true);v.BackColor=badge.Surface;v.TextAlign=ContentAlignment.MiddleCenter;v.Dock=DockStyle.Fill;badge.Controls.Add(v);p.Controls.Add(badge);var slide=new FlickSlider(min,max,val,accent,edge,prefs.Light?text:Color.White){BackColor=card};slide.SetBounds(p.Width-318,20,213,32);slide.Anchor=AnchorStyles.Right|AnchorStyles.Top;p.Controls.Add(slide);slide.ValueChanged+=(_,_)=>{v.Text=slide.Value+suffix;changed(slide.Value);};}
 void Save(bool watchers=false){if(owner==null)return;if(watchers){FlushSave(true);return;}savePending=true;saveTimer.Stop();saveTimer.Start();}
 void FlushSave(bool watchers=false){saveTimer.Stop();if(owner==null||(!savePending&&!watchers))return;savePending=false;try{prefs.Save();owner.PreferencesChanged(watchers);}catch(Exception e){MessageBox.Show(this,e.Message,Text);}}
 protected override void Dispose(bool disposing){if(disposing){resizeTimer.Stop();saveTimer.Stop();resizeTimer.Dispose();saveTimer.Dispose();}base.Dispose(disposing);} void LaterRebuild()=>BeginInvoke((Action)(()=>{if(!IsDisposed)Rebuild();}));
 void General(){Note(T("Настрой язык, внешний вид и поведение приложения.","Set your language, appearance and app behaviour."));
 Section(T("Язык и оформление","Language & appearance"));
 Choice(T("Язык интерфейса","App language"),T("По умолчанию English; изменение применяется сразу.","English by default; changes take effect immediately."),["English","Русский",T("Как в системе","System default")],prefs.Language=="ru"?1:prefs.Language=="system"?2:0,i=>{prefs.Language=i==1?"ru":i==2?"system":"en";L.Language=prefs.Language;Save();LaterRebuild();});
 Choice(T("Цветовая тема","Theme"),T("Настройки и круговое меню.","Settings and radial menus."),[T("Тёмная","Dark"),T("Светлая","Light"),T("Как в системе","System")],prefs.Theme=="light"?1:prefs.Theme=="system"?2:0,i=>{prefs.ThemeMode=i==1?"light":i==2?"system":"dark";prefs.LightTheme=prefs.Light;Save();LaterRebuild();});
 var p=Card(T("Цвет акцента","Accent colour"),T("Активные элементы и сектор колеса.","Active controls and highlighted sectors."));var color=Btn(T("Выбрать цвет","Pick colour"),138,true);color.Click+=(_,_)=>{using var d=new ColorDialog{Color=accent,FullOpen=true};if(d.ShowDialog(this)==DialogResult.OK){prefs.Accent=d.Color.ToArgb();Save();Rebuild();}};ControlRight(p,color,138);
 Section(T("Результаты","Outputs"));var output=Card(T("Папка результатов","Output location"),prefs.OutputDirectory??T("Рядом с исходным файлом","Beside the original file"),78);var outButtons=new FlowLayoutPanel{WrapContents=false,BackColor=card};var folder=Btn(T("Папка…","Folder…"),100);var beside=Btn(T("Рядом","Beside"),90);folder.Click+=(_,_)=>{using var d=new FolderBrowserDialog{Description=T("Куда сохранять результаты","Choose output folder")};if(d.ShowDialog(this)==DialogResult.OK){prefs.OutputDirectory=d.SelectedPath;Save();Rebuild();}};beside.Click+=(_,_)=>{prefs.OutputDirectory=null;Save();Rebuild();};outButtons.Controls.AddRange([folder,beside]);ControlRight(output,outButtons,207,40);
 Toggle(T("Открывать папку по завершении","Reveal output when finished"),T("Открыть первое готовое преобразование в Проводнике.","Reveal the first completed output in Explorer."),prefs.OpenFolderAfter,v=>{prefs.OpenFolderAfter=v;Save();});
 Toggle(T("Показывать прогресс","Show progress widget"),T("Мини-окно во время фоновой конвертации.","Compact progress window during quick conversions."),prefs.ShowProgress,v=>{prefs.ShowProgress=v;Save();});
 Section(T("Система","System"));bool boot=false,menu=false;if(owner!=null){try{boot=Desktop.AtLogin;menu=Desktop.InMenu;}catch{}}
 Toggle(T("Запускать при входе в систему","Launch at login"),T("Запустить в трее без открытия окна.","Start silently in the system tray."),boot,v=>{if(owner!=null)Desktop.AtLogin=v;},()=>owner==null?false:Desktop.AtLogin);
 Toggle(T("Контекстное меню Проводника","Explorer context menu"),T("Windows 11: Показать дополнительные параметры.","Windows 11: Show more options."),menu,v=>{if(owner!=null)Desktop.InMenu=v;},()=>owner==null?false:Desktop.InMenu);
 }
 void Gestures(){Note(T("Удерживай левую кнопку мыши на файле, затем модификатор. Выбери сектор и отпусти мышь.","Drag a file, then hold the modifier. Point to a sector and release the mouse."),54);
 Toggle(T("Shift · Конвертация","Shift · Convert"),T("Прямой выбор выходного формата.","Choose an output format directly."),prefs.Enabled,v=>{prefs.Enabled=v;Save();});
 Toggle(T("Ctrl · Инструменты","Ctrl · Tools"),T("Сжать, изменить размер или применить шаблон.","Compress, resize or apply a template."),prefs.ToolsEnabled,v=>{prefs.ToolsEnabled=v;Save();});
 Toggle(T("Alt · Действия","Alt · Actions"),T("Копировать пути, открыть папку. Без удаления и перемещения.","Copy paths or reveal folder. No deletion or moving."),prefs.ActionsEnabled,v=>{prefs.ActionsEnabled=v;Save();});
 Toggle("Ctrl + Shift + F8",T("Открыть обычную очередь с выделением Проводника.","Open the secondary queue with the Explorer selection."),owner?.HotRegistered??false,v=>owner?.SetHot(v),()=>owner?.HotRegistered??false);
 Note(T("Отмена: центр, Esc или отпустить модификатор раньше мыши. Все жесты обрабатывают только файловый drag-and-drop Проводника.","Cancel: center, Esc, or release the modifier first. Gestures accept only Explorer file drops."),60);
 var queue=Btn(T("Открыть обычную очередь","Open manual queue"),230,true);queue.Click+=(_,_)=>owner?.Present();rows.Controls.Add(queue);
 }
 void Radial(){Note(T("Включай форматы для конкретного типа файла. Сектора подстраиваются под содержимое выделения.","Choose which formats appear for each file type. Sectors adapt to the selected files."));
 var tabs=new FlowLayoutPanel{Width=W,Height=41,WrapContents=false};string[] ts=[T("Конвертация · Shift","Convert · Shift"),T("Инструменты · Ctrl","Tools · Ctrl"),T("Действия · Alt","Actions · Alt")];for(int i=0;i<ts.Length;i++){int m=i;var b=Btn(ts[i],180,m==mode);b.Click+=(_,_)=>{mode=m;Rebuild();};tabs.Controls.Add(b);}rows.Controls.Add(tabs);
 Slider(T("Размер круга","Wheel size"),T("Диаметр меню на экране.","Diameter of menu on screen."),260,480,prefs.Size,v=>{prefs.Size=v;Save();}," px");
 var layout=new SoftCard{Width=W,Height=365,BackColor=card,Surface=card,Border=edge,Radius=17,Margin=new Padding(0,9,0,6)};rows.Controls.Add(layout);
 var categories=Combo(Categories(),category);categories.SetBounds(16,15,215,36);layout.Controls.Add(categories);categories.SelectedIndexChanged+=(_,_)=>{if(!building){category=categories.SelectedIndex;LaterRebuild();}};
 var sample=samples[category];List<string> options;if(mode==0){if(category is 3 or 5 or 7)options=[];else options=Gesture.ChoicesFor([sample],prefs,1);}else if(mode==1)options=Gesture.ChoicesFor([sample],prefs,2);else options=Gesture.ChoicesFor([sample],prefs,3);
 var csize=250;preview=new WheelView(prefs){TopLevel=false,TopMost=false,AllowDrop=false,Bounds=new Rectangle(18,82,csize,csize)};layout.Controls.Add(preview);var visual=options.Take(6).ToList();if(options.Count>6)visual.Add("more");preview.SetOptions(visual,1,Engine.Ext(sample),1,Math.Max(1,(options.Count+5)/6));preview.Show();preview.MouseMove+=(_,e)=>preview.SetSelection(preview.Pick(preview.PointToScreen(e.Location)));preview.MouseLeave+=(_,_)=>preview.SetSelection(-1);
 var listHost=new ScrollHost{Bounds=new Rectangle(293,13,Math.Max(220,layout.Width-309),338)};listHost.SetTheme(card,edge,accent,text);layout.Controls.Add(listHost);listHost.Sync();var list=listHost.Body;
 if(mode==0){var title=Label(T("СЕКТОРЫ","SECTORS"),10,sub,true);title.Size=new Size(list.Width-44,29);title.BackColor=card;list.Controls.Add(title);
  IEnumerable<string> choices=(category is 3 or 5 or 7)?[]:Engine.Targets(sample);foreach(var fmt in (category is 0 or 1?choices.Prepend("edit"):choices).Distinct()){var kind=kinds[category];var check=new SoftSwitch(prefs.EnabledFor(kind,fmt),true,card,edge,text,accent){Text=fmt=="edit"?T("Редактировать","Edit"):Engine.Label(fmt),Font=Skin.Font(10),Width=Math.Max(150,list.Width-12),Height=34,Margin=new Padding(0,2,0,2)};check.CheckedChanged+=(_,_)=>{prefs.SetFormat(kind,fmt,check.Checked);Save();var o=Gesture.ChoicesFor([sample],prefs,1);preview?.SetOptions(o.Take(6).Concat(o.Count>6?["more"]:Array.Empty<string>()).ToList(),1,Engine.Ext(sample),1,Math.Max(1,(o.Count+5)/6));};list.Controls.Add(check);}
  if(category is 3 or 5 or 7){var info=Label(T("Этот тип пока не имеет локального конвертера. В обычной очереди доступна упаковка ZIP/GZIP.","No local converter is available for this type yet. ZIP/GZIP packing is available in the manual queue."),10,sub);info.AutoEllipsis=false;info.Size=new Size(list.Width-22,116);info.BackColor=card;list.Controls.Add(info);}
 }else{var title=Label(mode==1?T("ШАБЛОНЫ И СЖАТИЕ","TEMPLATES & COMPRESSION"):T("БЕЗОПАСНЫЕ ДЕЙСТВИЯ","SAFE ACTIONS"),10,sub,true);title.Size=new Size(list.Width-44,30);title.BackColor=card;list.Controls.Add(title);foreach(var op in options){var t=prefs.Templates.FirstOrDefault(x=>"preset:"+x.Id==op);var l=Label(t?.Label??op switch{"edit"=>T("Редактировать","Edit"),"compress"=>T("Сжать","Compress"),"copy-path"=>T("Копировать путь","Copy path"),"show-folder"=>T("Открыть папку","Reveal folder"),_=>op},11,text,true);l.Size=new Size(list.Width-44,33);l.BackColor=card;list.Controls.Add(l);}var hint=Label(mode==1?T("Редактировать список во вкладке «Шаблоны».","Manage these items under Templates."):T("Исходники всегда сохраняются. Опасные действия не включены.","Originals always remain. Destructive actions are not enabled."),9,sub);hint.AutoEllipsis=false;hint.Size=new Size(list.Width-20,65);hint.BackColor=card;list.Controls.Add(hint);}
 listHost.Sync();var reset=Btn(T("Сбросить форматы","Reset format choices"),190);reset.Click+=(_,_)=>{prefs.DisabledFormats.Clear();Save();Rebuild();};rows.Controls.Add(reset);
 }
 void TemplatesPage(){Note(T("Шаблоны можно применить через Ctrl во время перетаскивания. Они задают формат, размер и качество.","Apply templates via Ctrl during a drag. Each defines output format, dimensions or quality."),52);var create=Btn(T("+ Новый шаблон","+ New template"),174,true);create.Click+=(_,_)=>AddTemplate();rows.Controls.Add(create);Section(T("Быстрый старт","Quick start"));
 foreach(var t in Template.Defaults()){var existing=prefs.Templates.FirstOrDefault(x=>x.Id==t.Id);var p=Card(t.Label,TemplateInfo(t));var b=Btn(existing==null?T("+ Добавить","+ Add"):T("Удалить","Remove"),110,existing==null);b.Click+=(_,_)=>{if(existing==null)prefs.Templates.Add(t);else prefs.Templates.RemoveAll(x=>x.Id==t.Id);Save(true);Rebuild();};ControlRight(p,b,110);}
 if(prefs.Templates.Any(t=>!t.BuiltIn))Section(T("Мои шаблоны","My templates"));foreach(var t in prefs.Templates.Where(x=>!x.BuiltIn).ToArray()){var p=Card(t.Label,TemplateInfo(t));var b=Btn(T("Удалить","Remove"),100);b.Click+=(_,_)=>{prefs.Templates.Remove(t);Save(true);Rebuild();};ControlRight(p,b,100);}
 }
 string TemplateInfo(Template t)=>t.Format.ToUpperInvariant()+(t.MaxEdge>0?"  ·  "+t.MaxEdge+" px":"")+(t.Percent>0?"  ·  "+t.Percent+"%":"")+(t.ImageQuality>0?"  ·  Q "+t.ImageQuality:"")+(t.VideoCrf>0?"  ·  CRF "+t.VideoCrf:"")+(t.AudioBitrate>0?"  ·  "+t.AudioBitrate+" kbps":"");
 void AddTemplate(){using var d=new Form{Text=T("Новый шаблон","New template"),BackColor=bg,ForeColor=text,Size=new Size(460,420),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(18)};
 var n=new TextBox{Width=390,BackColor=card,ForeColor=text,PlaceholderText=T("Название","Name")};flow.Controls.Add(n);var formats=Engine.Images.Concat(Engine.Video).Concat(Engine.Audio).Distinct().ToArray();var fmt=Combo(formats.Select(f=>f.ToUpperInvariant()).ToArray(),0);fmt.Width=390;flow.Controls.Add(fmt);
 NumericUpDown Num(string caption,int lo,int hi,int val){var lbl=Label(caption,10,sub);lbl.Width=390;lbl.Height=23;flow.Controls.Add(lbl);var num=new NumericUpDown{Minimum=lo,Maximum=hi,Value=val,Width=390,BackColor=card,ForeColor=text};flow.Controls.Add(num);return num;}
 var edge=Num(T("Максимальная сторона изображения (0 = без изменения)","Image max edge (0 = unchanged)"),0,8192,0);var quality=Num(T("Качество изображения, % (0 = общее)","Image quality, % (0 = global)"),0,100,0);var audio=Num(T("Аудио, kbit/s (0 = общее)","Audio, kbit/s (0 = global)"),0,320,0);var crf=Num("Video CRF (0 = global)",0,35,0);var ok=Btn(T("Сохранить","Save"),130,true);ok.Click+=(_,_)=>{if(n.Text.Trim().Length==0)return;prefs.Templates.Add(new Template(Guid.NewGuid().ToString("N")[..8],n.Text.Trim()[..Math.Min(30,n.Text.Trim().Length)],formats[fmt.SelectedIndex],(int)edge.Value,0,(int)quality.Value,(int)crf.Value,(int)audio.Value));Save(true);d.Close();};flow.Controls.Add(ok);d.Controls.Add(flow);d.ShowDialog(this);Rebuild();}
 void Watched(){Note(T("Добавляй только нужные папки. Обрабатываются новые файлы после включения, не уже существующие.","Opt in to specific folders only. Only new arrivals after enabling are processed, never existing files."),63);var add=Btn(T("+ Добавить папку","+ Add folder"),174,true);add.Click+=(_,_)=>AddWatch();rows.Controls.Add(add);
 foreach(var rule in prefs.WatchedFolders.ToArray()){var p=Card(Path.GetFileName(rule.Input),rule.Input+" → "+rule.Output+" · "+rule.Target,96);var del=Btn(T("Удалить","Remove"),104);del.Click+=(_,_)=>{prefs.WatchedFolders.Remove(rule);Save(true);Rebuild();};ControlRight(p,del,104);}
 Section(T("Как это работает","How it works"));Card(T("Только новые файлы","New files only"),T("Ждём окончания записи; вложенные папки не отслеживаются.","Waits for writes to finish; subfolders are not watched."),85);Card(T("Куда сохранять результаты","Output location"),T("Отдельная папка без циклов. Оригиналы не меняются и не удаляются.","Separate folder without feedback loops. Originals are never changed or deleted."),85);
 }
 void AddWatch(){using var i=new FolderBrowserDialog{Description=T("Выбери входную папку","Select input folder"),UseDescriptionForTitle=true};if(i.ShowDialog(this)!=DialogResult.OK)return;using var o=new FolderBrowserDialog{Description=T("Выбери отдельную папку результатов","Select a separate output folder"),UseDescriptionForTitle=true};if(o.ShowDialog(this)!=DialogResult.OK)return;
 using var d=new Form{Text=T("Формат новых файлов","Output for new files"),BackColor=bg,ForeColor=text,ClientSize=new Size(440,185),StartPosition=FormStartPosition.CenterParent};var targets=Engine.Images.Concat(Engine.Audio).Concat(Engine.Video).Concat(["txt","docx","csv","tsv","json","xlsx","zip","gz"]).Distinct().Concat(prefs.Templates.Select(x=>"preset:"+x.Id)).ToArray();var names=targets.Select(t=>t.StartsWith("preset:")?prefs.Templates.First(x=>"preset:"+x.Id==t).Label:t.ToUpperInvariant()).ToArray();var c=Combo(names,0);c.SetBounds(15,45,408,32);var label=Label(T("Выходной формат или шаблон","Output format or template"),11,sub);label.SetBounds(15,12,400,28);var save=Btn(T("Добавить","Add"),120,true);save.SetBounds(15,108,120,35);save.Click+=(_,_)=>{var r=new WatchRule(Guid.NewGuid().ToString("N"),i.SelectedPath,o.SelectedPath,targets[c.SelectedIndex]);var all=prefs.WatchedFolders.Append(r).ToList();if(all.Any(x=>!WatchHub.Valid(x,all))||all.GroupBy(x=>WatchHub.Clean(x.Input),StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1)){MessageBox.Show(d,T("Папки должны быть отдельными и не пересекаться с другими правилами.","Folders must be separate and cannot overlap other rules."));return;}prefs.WatchedFolders.Add(r);Save(true);d.Close();};d.Controls.AddRange([label,c,save]);d.ShowDialog(this);Rebuild();
 }
 void Quality(){Note(T("Баланс качества и размера. Изменения сразу используются круговым меню.","Choose a balance between quality and size. Changes apply to radial conversions."));Section(T("Изображения","Images"));Slider("JPG · WebP · AVIF",T("Качество при преобразовании с потерями.","Lossy image quality."),1,100,prefs.ImageQuality,v=>{prefs.ImageQuality=v;Save();},"%");
 Slider(T("Сжатие","Compress"),T("Качество инструмента сжатия в меню Ctrl.","Quality for the Compress tool on the Ctrl wheel."),1,100,prefs.CompressionQuality,v=>{prefs.CompressionQuality=v;Save();},"%");
 Section(T("Видео и аудио","Video & audio"));Slider("Video CRF",T("Меньше значение — выше качество и больше файл.","Lower is higher quality and a larger file."),12,35,prefs.VideoCrf,v=>{prefs.VideoCrf=v;Save();});
 Slider(T("Битрейт аудио","Audio bitrate"),T("MP3, AAC, Opus (в пределах кодека).","MP3, AAC and Opus (codec limits apply)."),64,320,prefs.AudioBitrate,v=>{prefs.AudioBitrate=v;Save();}," kbps");
 Section("PDF");Note(T("PDF → изображения и DPI пока недоступны: нет встроенного проверенного PDF-движка. Неработающий ползунок не показываем.","PDF → images and DPI are unavailable: no verified bundled PDF renderer. No inactive slider is shown."),58);
 }
 void Dependencies(){Note(T("Конвертация выполнена локальными инструментами. Никаких загрузок в облако.","All conversions run with local tools. No uploads to servers."));Section(T("Медиа","Media"));Card("FFmpeg",Engine.Ffmpeg==null?T("Не найден в PATH","Missing from PATH"):T("Найден · локальные кодеки работают","Found · local codecs available"),84);Card("FFprobe",Engine.Probe==null?T("Не найден в PATH","Missing from PATH"):T("Найден · анализ потоков","Found · stream inspection"),84);Section(T("Документы и архивы","Documents & archives"));Card(".NET",T("Встроены TXT/DOCX, CSV/TSV/JSON/XLSX, ZIP/GZIP.","Built-in TXT/DOCX, CSV/TSV/JSON/XLSX, ZIP/GZIP."),90);Note(T("PDF, старые бинарные офисные форматы, RAR и 7z требуют дополнительных проверенных движков; эти выходы не предлагаются.","PDF, legacy binary Office files, RAR and 7z need additional verified engines; these outputs are not offered."),60);}
 void About(){Note("FLICK  /  1.2",45);Card(T("Локальный конвертер Windows","Local Windows file converter"),T("Перетаскивай файлы, выбирай нужный сектор. Оригиналы остаются на месте.","Drag files and choose a sector. Originals remain intact."),88);var git=Btn("GitHub · asaptolya/ConverterTools",262,true);git.Click+=(_,_)=>Process.Start(new ProcessStartInfo("https://github.com/asaptolya/ConverterTools"){UseShellExecute=true});rows.Controls.Add(git);var queue=Btn(T("Открыть обычную очередь","Open manual queue"),218);queue.Click+=(_,_)=>owner?.Present();rows.Controls.Add(queue);}

 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flags);
 [DllImport("dwmapi.dll")]static extern int DwmFlush();
 static void Pump(int ms){var stop=Stopwatch.StartNew();do{Application.DoEvents();Thread.Sleep(8);}while(stop.ElapsedMilliseconds<ms);try{DwmFlush();}catch{}}
 static Bitmap LiveCapture(Form form){if(!form.Visible||form.WindowState==FormWindowState.Minimized)throw new InvalidOperationException("Test form is not visible.");var r=form.RectangleToScreen(form.ClientRectangle);r.Inflate(-12,-12);if(r.Width<=0||r.Height<=0)throw new InvalidOperationException("Invalid screenshot dimensions.");
  foreach(var pt in new[]{new Point(r.Left+2,r.Top+2),new Point(r.Right-3,r.Top+2),new Point(r.Left+2,r.Bottom-3),new Point(r.Right-3,r.Bottom-3),new Point(r.Left+r.Width/2,r.Top+r.Height/2)})
   if(GetAncestor(WindowFromPoint(pt),2)!=form.Handle)throw new InvalidOperationException("Screenshot would include another application.");
  var bmp=new Bitmap(r.Width,r.Height);using var g=Graphics.FromImage(bmp);g.CopyFromScreen(r.Location,Point.Empty,r.Size);return bmp;
 }
 static string RailHash(Bitmap bmp,int width=225){using var b=bmp.Clone(new Rectangle(0,0,Math.Min(width,bmp.Width),bmp.Height),System.Drawing.Imaging.PixelFormat.Format32bppArgb);using var ms=new MemoryStream();b.Save(ms,System.Drawing.Imaging.ImageFormat.Png);return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(ms.ToArray()));}
 internal static int NativeStress(string folder,string input){
  Directory.CreateDirectory(folder);var pref=new WheelPrefs{Language="ru",ThemeMode="system",Accent=Color.FromArgb(223,32,32).ToArgb(),AppearanceVersion=2};pref.Normalize();L.Language=pref.Language;
  var foreground=GetForegroundWindow();int native=0,events=0;var bounds=Screen.PrimaryScreen!.WorkingArea;bool focusPreserved=true;string before="",after="";
  void Place(Form f){f.ShowInTaskbar=false;f.TopMost=true;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(bounds.Left+Math.Max(3,(bounds.Width-f.Width)/2),bounds.Top+Math.Max(3,(bounds.Height-f.Height)/2));}
  void ClickNav(SettingsWindow window,int which){var btn=window.nav.Controls.OfType<NavButton>().ElementAt(which);var h=btn.Handle;Desktop.SendMessage(h,0x0200,IntPtr.Zero,(IntPtr)0x000A000A);
   int current=window.page;Desktop.SendMessage(h,0x00F5,IntPtr.Zero,IntPtr.Zero);if(window.page==which)native++;else{btn.PerformClick();events++;}
   Desktop.SendMessage(h,0x02A3,IntPtr.Zero,IntPtr.Zero);Pump(24);if(window.page!=which)throw new InvalidOperationException("Navigation click failed.");
  }
  using(var w=new SettingsWindow(null,pref)){
   Place(w);w.Show();Pump(180);if(GetForegroundWindow()!=foreground)focusPreserved=false;
   var handles=w.nav.Controls.OfType<NavButton>().Select(x=>x.Handle).ToArray();int initial=w.chromeBuilds;
   ClickNav(w,1);Pump(100);using(var b=LiveCapture(w)){before=RailHash(b);b.Save(Path.Combine(folder,"native-before.png"));}
   for(int i=0;i<32;i++){ClickNav(w,i%8);if(GetForegroundWindow()!=foreground)focusPreserved=false;}
   ClickNav(w,1);
   if(w.chromeBuilds!=initial||!handles.SequenceEqual(w.nav.Controls.OfType<NavButton>().Select(x=>x.Handle)))throw new InvalidOperationException("Sidebar was recreated on navigation.");
   // Trigger the problematic native partial invalidation bands deliberately. No global input.
   foreach(var btn in w.nav.Controls.OfType<NavButton>()){for(int y=3;y<btn.Height;y+=9){btn.Invalidate(new Rectangle(0,y,btn.Width,4));btn.Update();}Desktop.SendMessage(btn.Handle,0x02A3,IntPtr.Zero,IntPtr.Zero);}
   foreach(var brand in w.rail.Controls.OfType<FlickBrand>()){for(int y=4;y<brand.Height;y+=11){brand.Invalidate(new Rectangle(0,y,brand.Width,5));brand.Update();}}
   Pump(150);using(var b=LiveCapture(w)){after=RailHash(b);b.Save(Path.Combine(folder,"native-after.png"));}
   if(before!=after)throw new InvalidOperationException("Sidebar pixels changed after partial invalidation.");
   w.ClientSize=new Size(945,635);Pump(190);ClickNav(w,0);w.scrolling.TestWheel(-120);Pump(100);if(w.scrolling.TestOffset<=0)throw new InvalidOperationException("Scroll did not move.");w.scrolling.Reset();w.ClientSize=new Size(1080,730);Pump(180);
   ClickNav(w,2);Pump(160);using(var b=LiveCapture(w))b.Save(Path.Combine(folder,"native-radial.png"));if(w.chromeBuilds!=initial)throw new InvalidOperationException("Sidebar recreated during resize.");
   w.Close();Pump(60);
  }
  var checksum=System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(input));var resultDir=Path.Combine(folder,"output");Directory.CreateDirectory(resultDir);
  using(var q=new Widget(true)){
   Place(q);q.Show();Pump(120);q.TestQueueOutput(resultDir,input);Pump(70);using(var b=LiveCapture(q))b.Save(Path.Combine(folder,"native-queue-before.png"));
   if(!q.TestStartQueue())throw new InvalidOperationException("Queue could not start.");var watch=Stopwatch.StartNew();while(q.TestBusy&&watch.ElapsedMilliseconds<10000)Pump(35);
   if(q.TestBusy||!q.TestQueueSucceeded||!File.Exists(Path.Combine(resultDir,Path.GetFileNameWithoutExtension(input)+".jpg"))||!checksum.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(input))))throw new InvalidOperationException("Real queue conversion failed.");
   Pump(220);using(var b=LiveCapture(q))b.Save(Path.Combine(folder,"native-queue-done.png"));q.Hide();Pump(70);
  }
  using(var progress=new QuickProgress(()=>{},pref)){Place(progress);progress.Show();progress.Report("Конвертация · JPG","sample.png",68);Pump(100);using(var b=LiveCapture(progress))b.Save(Path.Combine(folder,"native-progress.png"));progress.Dispose();}
  if(GetForegroundWindow()!=foreground)focusPreserved=false;
  File.WriteAllText(Path.Combine(folder,"native-result.json"),System.Text.Json.JsonSerializer.Serialize(new {ok=true,nativeClicks=native,managedFallback=events,sidebarPixelsIdentical=before==after,focusPreserved,profile="ru/system/#DF2020",queueConversion=true}));
  return 0;
 }

 internal static bool SelfTest(string dir){Directory.CreateDirectory(dir);var p=new WheelPrefs();p.Normalize();if(p.Language!="en"||p.WatchedFolders.Count!=0)return false;p.SetFormat("image","webp",false);p.Language="ru";p.ThemeMode="light";p.ImageQuality=91;var file=Path.Combine(dir,"settings-roundtrip.json");p.Write(file);var r=WheelPrefs.Read(file);if(r.Language!="ru"||!r.Light||r.ImageQuality!=91||r.EnabledFor("image","webp")||r.Templates.Count<5)return false;L.Language="en";p.Language="en";p.ThemeMode="dark";using var en=new SettingsWindow(null,p);en.ShowInTaskbar=false;en.StartPosition=FormStartPosition.Manual;en.Location=new Point(SystemInformation.VirtualScreen.Right+200,SystemInformation.VirtualScreen.Bottom+200);en.Show();Application.DoEvents();en.PerformLayout();using var bmp=new Bitmap(en.Width,en.Height);en.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dir,"settings-en.png")); if(en.scrolling.TestMax<=0)return false;en.scrolling.TestWheel(-120);if(en.scrolling.TestOffset<=0||en.rows.Top>=0)return false;en.scrolling.Reset();
 static IEnumerable<Control> All(Control c){foreach(Control child in c.Controls){yield return child;foreach(var obj in All(child))yield return obj;}}
 var firstSwitch=All(en.rows).OfType<SoftSwitch>().First();firstSwitch.Checked=true;if(!p.OpenFolderAfter)return false;firstSwitch.Checked=false;if(p.OpenFolderAfter)return false;
 var language=All(en.rows).OfType<FlickChoice>().First();language.SelectedIndex=1;Application.DoEvents();if(!L.Ru||p.Language!="ru"||!en.Text.Contains("Настройки"))return false;
 language=All(en.rows).OfType<FlickChoice>().First();language.SelectedIndex=0;Application.DoEvents();if(L.Ru||p.Language!="en")return false;
 var navItem=en.nav.Controls.OfType<NavButton>().ElementAt(2);navItem.PerformClick();Application.DoEvents();if(en.page!=2)return false;
 var sizeControl=All(en.rows).OfType<FlickSlider>().First();sizeControl.Value=410;if(p.Size!=410)return false;sizeControl.Value=340;
 var itemSwitch=All(en.rows).OfType<SoftSwitch>().First();var initial=itemSwitch.Checked;itemSwitch.Checked=!initial;if(p.EnabledFor("image","edit")==initial)return false;itemSwitch.Checked=initial;
 Application.DoEvents();using var wheelImage=new Bitmap(en.Width,en.Height);en.DrawToBitmap(wheelImage,new Rectangle(0,0,wheelImage.Width,wheelImage.Height));wheelImage.Save(Path.Combine(dir,"settings-radial.png"));for(int i=0;i<8;i++){en.page=i;en.Rebuild();if(en.rows.Controls.Count<2)return false;}L.Language="ru";using var ru=new SettingsWindow(null,r);ru.ShowInTaskbar=false;ru.StartPosition=FormStartPosition.Manual;ru.Location=new Point(SystemInformation.VirtualScreen.Right+200,SystemInformation.VirtualScreen.Bottom+200);ru.Show();Application.DoEvents();ru.PerformLayout();using var rus=new Bitmap(ru.Width,ru.Height);ru.DrawToBitmap(rus,new Rectangle(0,0,rus.Width,rus.Height));rus.Save(Path.Combine(dir,"settings-ru.png"));return r.Templates[0].Profile(r).MaxEdge==1920;}
}









