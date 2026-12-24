using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
namespace ConverterTools;
internal sealed class Widget:Form {
 Color bg,panel,card,ink,muted,mint,deep,edge;
 readonly QueueList list=new();readonly FlickChoice format,quality;readonly List<string> formatOptions=[];readonly Label status=new(),pathLabel=new(),count=new();readonly SoftProgress progress=new();readonly Button go,clear,add,choose,reset;
 

 internal bool IsIdleForGesture=>!dry&&!exiting&&running==null&&!quickActive;
 readonly WheelPrefs wheelPrefs=WheelPrefs.Load();Gesture? gesture;WatchHub? watchers;SettingsWindow? settingsWindow;CancellationTokenSource? quickCts;bool quickActive;QuickProgress? quickProgress;
 internal bool HotRegistered=>hot;
 internal void SetHot(bool enabled){if(hot==enabled)return;if(enabled){if(!Desktop.Key(Handle,true))throw new InvalidOperationException(L.T("Сочетание уже занято другой программой.","Shortcut is already in use."));hot=true;}else{Desktop.Key(Handle,false);hot=false;}HotPref(hot);}
 internal void OpenSettings(){if(settingsWindow==null||settingsWindow.IsDisposed){settingsWindow=new SettingsWindow(this,wheelPrefs);settingsWindow.FormClosed+=(_,_)=>settingsWindow=null;settingsWindow.Show();}else settingsWindow.Show();settingsWindow.WindowState=settingsWindow.WindowState==FormWindowState.Minimized?FormWindowState.Normal:settingsWindow.WindowState;settingsWindow.Activate();}
 internal void PreferencesChanged(bool restartWatchers=false){L.Language=wheelPrefs.Language;L.TranslateTree(this);if(tray?.ContextMenuStrip is ContextMenuStrip menu){menu.Items[0].Text=L.S("Настройки");menu.Items[1].Text=L.S("Очередь");menu.Items[2].Text=L.T("Отменить конвертацию","Cancel conversion");menu.Items[4].Text=L.S("Выход");}Desktop.RefreshMenuLanguage();int selected=quality.SelectedIndex;quality.ReplaceItems([L.S("Компактное"),L.S("Сбалансированное"),L.S("Высокое")],Math.Max(0,selected));ApplyQueuePalette();for(int i=0;i<list.Items.Count;i++)list.Items[i].SubItems[1].Text=L.S(list.Items[i].SubItems[1].Text);if(running==null&&!quickActive)RefreshFormats();if(restartWatchers)watchers?.Reload();}
 internal void DispatchWheel(string[] files,string action,WheelPrefs pref){
   if(action=="edit"){if(files.Length==1&&MediaEditor.CanEdit(files[0]))MediaEditor.Open(files[0],pref);return;}
   if(action=="copy-path"){try{Clipboard.SetText(string.Join(Environment.NewLine,files));Notify(L.T("Пути скопированы.","Paths copied."));}catch(Exception e){Notify(e.Message,true);}return;}
   if(action=="show-folder"){if(files.Length>0)Reveal(files[0]);return;}
   BeginQuickConversion(files,action,pref);
 }
 void Notify(string message,bool fail=false){if(tray!=null){tray.BalloonTipTitle="Flick";tray.BalloonTipText=message;tray.BalloonTipIcon=fail?ToolTipIcon.Warning:ToolTipIcon.Info;tray.ShowBalloonTip(2500);}}
 static void Reveal(string path){try{var p=new ProcessStartInfo("explorer.exe"){UseShellExecute=false};p.Arguments="/select,\""+path+"\"";Process.Start(p);}catch{}}
 internal async void BeginQuickConversion(string[] batch,string fmt,WheelPrefs pref,string? folderOverride=null,bool watched=false){
  if(!IsIdleForGesture||batch.Length==0)return;var template=fmt.StartsWith("preset:")?pref.Templates.FirstOrDefault(x=>"preset:"+x.Id==fmt):null;bool compress=fmt=="compress";
  string Target(string f)=>template?.Target(f)??(compress?Engine.Ext(f):fmt);
  if(!batch.All(f=>Engine.Targets(f).Contains(Target(f))))return;
  var profile=template?.Profile(pref)??(compress?pref.Profile with {ImageQuality=pref.CompressionQuality}:pref.Profile);
  quickActive=true;quickCts=new CancellationTokenSource();var ct=quickCts.Token;int ok=0,fail=0;bool cancelled=false;string? error=null,firstResult=null;QuickProgress? p=null;
  if(pref.ShowProgress&&!watched){var job=quickCts;p=new QuickProgress(()=>{if(ReferenceEquals(quickCts,job))job.Cancel();},pref);quickProgress=p;p.Show();}
  try{for(int i=0;i<batch.Length;i++){ct.ThrowIfCancellationRequested();int pos=i;string name=Path.GetFileName(batch[i]);string target=Target(batch[i]);string title=L.S("Конвертация")+" · "+target.ToUpperInvariant();p?.Report(title,name,(i*100)/batch.Length);var progress=new Progress<double>(v=>p?.Report(title,name,Math.Clamp((int)((pos+v)*100/batch.Length),0,100)));
   try{var result=await Task.Run(()=>Engine.ConvertFile(batch[pos],target,folderOverride??pref.OutputDirectory,pref.Quality,ct,v=>((IProgress<double>)progress).Report(v),profile),ct);firstResult??=result;ok++;}
   catch(OperationCanceledException){throw;}catch(Exception ex){fail++;error??=ex.Message;}
  }}catch(OperationCanceledException){cancelled=true;}finally{
   quickCts.Dispose();quickCts=null;quickActive=false;var summary=(cancelled?L.T("Отменено; ","Cancelled; "):"")+L.T("Готово ","Done ")+ok+(fail>0?L.T(", ошибок ",", errors ")+fail:"")+". "+L.S("Оригиналы сохранены.");
   if(p!=null&&!p.IsDisposed){p.Finish(summary);if(p==quickProgress)quickProgress=null;var stay=new System.Windows.Forms.Timer{Interval=fail>0?9000:2300};stay.Tick+=(_,_)=>{stay.Stop();stay.Dispose();p.Dispose();};stay.Start();}
   Notify(summary+(error!=null?" "+error[..Math.Min(error.Length,120)]:""),fail>0);
   if(firstResult!=null&&pref.OpenFolderAfter&&!watched&&!cancelled)Reveal(firstResult);
   if(exiting){Close();Application.ExitThread();}
  }
 }
 readonly List<string> files=[];readonly NotifyIcon? tray;readonly bool dry;readonly TableLayoutPanel frame=new();string? outFolder;CancellationTokenSource? running;bool exiting,hot;
 static readonly string Pref=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AsapConverterTools","settings.txt");
 public Widget(bool test){
    dry=test;L.Language=wheelPrefs.Language;ReadPalette();Text="Flick";BackColor=bg;ForeColor=ink;Font=Skin.Font(10);format=new FlickChoice([], -1,card,edge,ink,mint,deep){Dock=DockStyle.Fill,Font=Font};quality=new FlickChoice([L.S("Компактное"),L.S("Сбалансированное"),L.S("Высокое")],1,card,edge,ink,mint,deep){Dock=DockStyle.Fill,Font=Font};FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(750,625);MinimumSize=new Size(610,535);StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;
    try{Icon=Icon.ExtractAssociatedIcon(Desktop.Exe);}catch{}
    frame.Dock=DockStyle.Fill;frame.Padding=new Padding(24,9,24,18);frame.ColumnCount=1;frame.RowCount=10;frame.ColumnStyles.Add(new(SizeType.Percent,100));foreach(var height in new[]{67,58,42,0,64,64,46,38,15,28})frame.RowStyles.Add(height==0?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.Absolute,height));Controls.Add(frame);
    var chrome=new Panel{Dock=DockStyle.Fill,BackColor=bg};var brand=new FlickBrand(mint){Dock=DockStyle.Left,Width=203,BackColor=bg};chrome.Controls.Add(brand);
    void drag(object? o,MouseEventArgs e){if(e.Button==MouseButtons.Left){Desktop.ReleaseCapture();Desktop.SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}}
    brand.MouseDown+=drag;chrome.MouseDown+=drag;
    var sys=new FlowLayoutPanel{Dock=DockStyle.Right,Width=185,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(0,16,0,0),BackColor=bg};var hide=Btn("×",40);hide.AccessibleName=L.S("Скрыть в трей");hide.Click+=(_,_)=>Hide();var prefs=Btn(L.S("Настройки"),130);prefs.Click+=(_,_)=>Settings();sys.Controls.Add(hide);sys.Controls.Add(prefs);chrome.Controls.Add(sys);frame.Controls.Add(chrome,0,0);
    var intro=new Panel{Dock=DockStyle.Fill,BackColor=bg};var head=Lab(L.S("Конвертировать файлы"),21,ink,true);head.Dock=DockStyle.None;head.SetBounds(0,0,620,35);var hint=Lab(L.S("Перетащи файлы сюда или выбери их в Проводнике."),9,muted);hint.Dock=DockStyle.None;hint.SetBounds(1,35,670,20);intro.Controls.AddRange([head,hint]);frame.Controls.Add(intro,0,1);
    var bar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};bar.ColumnStyles.Add(new(SizeType.Percent,100));bar.ColumnStyles.Add(new(SizeType.Absolute,120));bar.ColumnStyles.Add(new(SizeType.Absolute,92));SetLab(count,9,muted,true);count.Dock=DockStyle.Fill;count.Text=L.S("ОЧЕРЕДЬ  /  0");add=Btn(L.S("+ Файлы"),104);clear=Btn(L.S("Очистить"),85);add.Dock=clear.Dock=DockStyle.Fill;add.Click+=(_,_)=>Pick();clear.Click+=(_,_)=>{files.Clear();list.Items.Clear();RefreshFormats();};bar.Controls.Add(count,0,0);bar.Controls.Add(add,1,0);bar.Controls.Add(clear,2,0);frame.Controls.Add(bar,0,2);
    list.View=View.Details;list.HeaderStyle=ColumnHeaderStyle.None;list.BackColor=panel;list.ForeColor=ink;list.BorderStyle=BorderStyle.None;list.Dock=DockStyle.Fill;list.FullRowSelect=true;list.MultiSelect=true;list.HideSelection=false;list.Columns.Add(L.S("Файл"),350);list.Columns.Add(L.S("Статус"),190);list.Margin=new Padding(0,4,0,4);list.Resize+=(_,_)=>{int ww=Math.Max(list.ClientSize.Width-20,200);list.Columns[0].Width=(int)(ww*.65);list.Columns[1].Width=ww-list.Columns[0].Width;};list.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Delete&&running==null){foreach(int i in list.SelectedIndices.Cast<int>().OrderByDescending(i=>i)){files.RemoveAt(i);list.Items.RemoveAt(i);}RefreshFormats();}};var listBox=new SoftCard{Dock=DockStyle.Fill,Surface=card,BackColor=card,Border=edge,Radius=15,Padding=new Padding(10),Margin=new Padding(0,5,0,7)};listBox.Controls.Add(list);frame.Controls.Add(listBox,0,3);list.Palette(card,ink,muted,edge,mint,!wheelPrefs.Light);
    var selectors=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2,Margin=Padding.Empty};selectors.ColumnStyles.Add(new(SizeType.Percent,58));selectors.ColumnStyles.Add(new(SizeType.Percent,42));selectors.RowStyles.Add(new(SizeType.Absolute,22));selectors.RowStyles.Add(new(SizeType.Percent,100));selectors.Controls.Add(Lab(L.S("ФОРМАТ РЕЗУЛЬТАТА"),8,muted,true),0,0);selectors.Controls.Add(Lab(L.S("КАЧЕСТВО С ПОТЕРЯМИ"),8,muted,true),1,0);selectors.Controls.Add(format,0,1);selectors.Controls.Add(quality,1,1);frame.Controls.Add(selectors,0,4);
    var folder=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,Margin=Padding.Empty};folder.ColumnStyles.Add(new(SizeType.Percent,100));folder.ColumnStyles.Add(new(SizeType.Absolute,104));folder.ColumnStyles.Add(new(SizeType.Absolute,72));folder.RowStyles.Add(new(SizeType.Absolute,22));folder.RowStyles.Add(new(SizeType.Percent,100));folder.Controls.Add(Lab(L.S("СОХРАНИТЬ В"),8,muted,true),0,0);SetLab(pathLabel,10,ink,false);pathLabel.Dock=DockStyle.Fill;pathLabel.AutoEllipsis=true;pathLabel.Text=L.S("Рядом с каждым оригиналом");folder.Controls.Add(pathLabel,0,1);choose=Btn(L.S("Выбрать…"),98);reset=Btn(L.S("Сброс"),65);choose.Dock=reset.Dock=DockStyle.Fill;choose.Click+=(_,_)=>{using var d=new FolderBrowserDialog{Description=L.S("Куда сохранить результаты"),UseDescriptionForTitle=true};if(d.ShowDialog(this)==DialogResult.OK){outFolder=d.SelectedPath;pathLabel.Text=outFolder;}};reset.Click+=(_,_)=>{outFolder=null;pathLabel.Text=L.S("Рядом с каждым оригиналом");};folder.Controls.Add(choose,1,1);folder.Controls.Add(reset,2,1);frame.Controls.Add(folder,0,5);
    go=Btn(L.S("Конвертировать"),160,true);go.Dock=DockStyle.Fill;go.Click+=async(_,_)=>{if(running!=null)running.Cancel();else await StartBatch();};frame.Controls.Add(go,0,6);
    SetLab(status,9,muted,false);status.Text=L.S("Перетаскивание + Shift — круглое меню. Оригиналы сохраняются.");status.Dock=DockStyle.Fill;status.AutoEllipsis=true;frame.Controls.Add(status,0,7);progress.Dock=DockStyle.Fill;progress.Palette(edge,mint);progress.Margin=new Padding(0,1,0,3);frame.Controls.Add(progress,0,8);frame.Controls.Add(Lab(L.S("ЛОКАЛЬНО  /  БЕЗ ЗАГРУЗКИ В ОБЛАКО"),8,muted,true),0,9);
    AllowDrop=true;DragEnter+=(_,e)=>{if(running==null&&e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;};DragDrop+=(_,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] paths)AddFiles(paths);};
    if(!test){var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=card,ForeColor=ink};menu.Items.Add(L.S("Настройки"),null,(_,_)=>OpenSettings());menu.Items.Add(L.S("Очередь"),null,(_,_)=>Present());var cancelQuick=new ToolStripMenuItem(L.T("Отменить конвертацию","Cancel conversion")){Available=false};cancelQuick.Click+=(_,_)=>quickCts?.Cancel();menu.Items.Add(cancelQuick);menu.Opening+=(_,_)=>{cancelQuick.Available=quickActive;cancelQuick.Enabled=quickCts!=null&&!quickCts.IsCancellationRequested;};menu.Items.Add(new ToolStripSeparator());menu.Items.Add(L.S("Выход"),null,(_,_)=>ExitApp());tray=new NotifyIcon{Icon=Icon??SystemIcons.Application,Text="Flick",Visible=true,ContextMenuStrip=menu};tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)OpenSettings();};gesture=new Gesture(this,wheelPrefs);watchers=new WatchHub(this,wheelPrefs);}
    ApplyQueuePalette();go.Enabled=false;Shown+=(_,_)=>Round();Resize+=(_,_)=>Round();FormClosing+=(_,e)=>{if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
 }
 protected override bool ShowWithoutActivation=>dry;protected override CreateParams CreateParams{get{var cp=base.CreateParams;if(dry)cp.ExStyle|=0x08000000|0x80;return cp;}}
 void Round(){if(!IsHandleCreated||WindowState!=FormWindowState.Normal)return;if(Environment.OSVersion.Version.Build>=22000){int round=2;DwmSetWindowAttribute(Handle,33,ref round,4);}}
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int val,int len);
 void SetLab(Label x,int size,Color color,bool bold){x.Font=Skin.Font(size,bold,size>=18);x.BackColor=bg;x.Tag=color==ink?"ink":"muted";x.ForeColor=color;x.TextAlign=ContentAlignment.MiddleLeft;x.Margin=Padding.Empty;}
 Label Lab(string s,int size,Color c,bool bold=false){var x=new Label{Text=s,Dock=DockStyle.Fill};SetLab(x,size,c,bold);return x;}
 Button Btn(string txt,int w,bool main=false){var b=new SoftButton{Text=txt,Width=w,Height=36,Radius=10,Tag=main?"primary":"secondary",BackColor=main?mint:card,ForeColor=main?deep:ink,Font=Skin.Font(main?11:9.5f,true),Margin=new Padding(3)};b.FlatAppearance.BorderSize=main?0:1;b.FlatAppearance.BorderColor=edge;return b;}
 void ReadPalette(){bool light=wheelPrefs.Light;bg=light?Color.FromArgb(245,246,249):Color.FromArgb(16,17,21);panel=light?Color.FromArgb(237,239,244):Color.FromArgb(22,23,28);card=light?Color.White:Color.FromArgb(26,28,34);edge=light?Color.FromArgb(220,224,231):Color.FromArgb(41,44,54);ink=light?Color.FromArgb(28,31,40):Color.FromArgb(242,244,247);muted=light?Color.FromArgb(95,103,120):Color.FromArgb(155,164,181);mint=Color.FromArgb(wheelPrefs.Accent);deep=(mint.R*.299+mint.G*.587+mint.B*.114)>145?Color.FromArgb(20,24,27):Color.White;}
 void ApplyQueuePalette(){ReadPalette();BackColor=bg;ForeColor=ink;
  void Walk(Control c,Color parentBg){
   switch(c){
    case SoftCard a:a.Surface=card;a.BackColor=card;a.Border=edge;parentBg=card;break;
    case SoftButton b:bool primary=Equals(b.Tag,"primary");b.BackColor=primary?mint:card;b.ForeColor=primary?deep:ink;b.FlatAppearance.BorderColor=edge;break;
    case FlickChoice d:d.Palette(card,edge,ink,mint,deep);break;
    case FlickBrand brand:brand.BackColor=bg;brand.SetAccent(mint);break;
    case QueueList q:q.Palette(card,ink,muted,edge,mint,!wheelPrefs.Light);break;
    case SoftProgress x:x.BackColor=bg;x.Palette(edge,mint);break;
    case Label l:l.BackColor=parentBg;l.ForeColor=Equals(l.Tag,"ink")?ink:muted;break;
    case Panel n:n.BackColor=parentBg;break;
   }
   foreach(Control child in c.Controls)Walk(child,parentBg);c.Invalidate();
  }
  Walk(frame,bg);
 }
 public void Present(){if(IsDisposed)return;Show();WindowState=FormWindowState.Normal;Activate();}
 public void AddFiles(IEnumerable<string> incoming){if(running!=null||quickActive){status.Text=L.S("Очередь занята. Дождись завершения или отмени конвертацию.");return;}foreach(var raw in incoming){if(files.Count>=512)break;try{if(!File.Exists(raw))continue;var f=Path.GetFullPath(raw);if(files.Contains(f,StringComparer.OrdinalIgnoreCase))continue;files.Add(f);var row=new ListViewItem(Path.GetFileName(f));row.SubItems.Add(L.S("В очереди"));row.ToolTipText=f;list.Items.Add(row);}catch{}}
    list.ShowItemToolTips=true;RefreshFormats();}
 void RefreshFormats(){string? last=format.SelectedIndex>=0&&format.SelectedIndex<formatOptions.Count?formatOptions[format.SelectedIndex]:null;formatOptions.Clear();if(files.Count>0){var options=Engine.Targets(files[0]).ToList();foreach(var file in files.Skip(1))options.RemoveAll(t=>!Engine.Targets(file).Contains(t));formatOptions.AddRange(options);}int selected=-1;if(formatOptions.Count>0){selected=formatOptions.IndexOf(last??"");if(selected<0){string pick=Engine.Kind(files[0]) switch{"audio"=>"mp3","video"=>"mp4","image"=>Engine.Ext(files[0])=="png"?"webp":"png",_=>formatOptions[0]};selected=Math.Max(0,formatOptions.IndexOf(pick));}}format.ReplaceItems(formatOptions.Select(Engine.Label).ToArray(),selected);
  count.Text=L.T("ОЧЕРЕДЬ  /  ","QUEUE  /  ")+files.Count;go.Enabled=files.Count>0&&format.SelectedIndex>=0;status.Text=files.Count==0?L.S("Перетаскивание + Shift — круглое меню. Оригиналы сохраняются."):L.S("Доступны форматы, общие для всех файлов в очереди.");
 }
 internal void TestQueueOutput(string folder,string input){outFolder=folder;pathLabel.Text=folder;AddFiles([input]);if(formatOptions.Contains("jpg"))format.SelectedIndex=formatOptions.IndexOf("jpg");}
 internal bool TestStartQueue(){if(!go.Enabled)return false;go.PerformClick();return true;}
 internal bool TestBusy=>running!=null;
 internal bool TestQueueSucceeded=>list.Items.Count>0&&list.Items[0].SubItems[1].Text.StartsWith("✓");
 void Pick(){using var d=new OpenFileDialog{Multiselect=true,Title=L.S("Добавить файлы"),Filter=L.S("Все файлы|*.*")};if(d.ShowDialog(this)==DialogResult.OK)AddFiles(d.FileNames);}
 async Task StartBatch(){if(quickActive){status.Text=L.S("Идёт быстрая конвертация.");return;}if(format.SelectedIndex<0||format.SelectedIndex>=formatOptions.Count)return;var target=formatOptions[format.SelectedIndex];running=new();int qi=quality.SelectedIndex;foreach(Control c in new Control[]{add,clear,format,quality,choose,reset})c.Enabled=false;go.Text=L.S("Отменить");int ok=0,fail=0;var wasCanceled=false;string? first=null;var batch=files.ToArray();var ct=running.Token;progress.Value=0;
    try{for(int i=0;i<batch.Length;i++){int pos=i;ct.ThrowIfCancellationRequested();var row=list.Items[i];row.SubItems[1].Text=L.S("Обработка…");row.EnsureVisible();status.Text=(i+1)+L.T(" из "," of ")+batch.Length+" · "+Path.GetFileName(batch[i]);int last=-1;
      var feedback=new Progress<double>(p=>{if(!IsDisposed&&running!=null){int v=Math.Clamp((int)((pos+p)*100/batch.Length),0,100);if(v>progress.Value)progress.Value=v;}});
      try{var output=await Task.Run(()=>Engine.ConvertFile(batch[pos],target,outFolder,qi,ct,p=>{int v=(int)(p*100);if(v!=last){last=v;((IProgress<double>)feedback).Report(p);}}),ct);row.SubItems[1].Text="✓  "+Path.GetFileName(output);row.ToolTipText=output;ok++;}
      catch(OperationCanceledException){row.SubItems[1].Text=L.S("Отменено");throw;}
      catch(Exception e){row.SubItems[1].Text=L.S("Ошибка");row.ToolTipText=e.Message;first??=e.Message;fail++;}progress.Value=Math.Max(progress.Value,(i+1)*100/batch.Length);}
    }catch(OperationCanceledException){wasCanceled=true;}finally{running.Dispose();running=null;go.Text=L.S("Конвертировать");foreach(Control c in new Control[]{add,clear,format,quality,choose,reset})c.Enabled=true;status.Text=(wasCanceled?L.T("Отменено. ","Cancelled. "):"")+L.T("Готово: ","Done: ")+ok+(fail>0?L.T("  /  Ошибок: ","  /  Errors: ")+fail+". "+first:L.T("  ·  Оригиналы сохранены.","  ·  Originals preserved."));if(exiting){Close();Application.ExitThread();}}}
 bool HotEnabled(){try{return !File.Exists(Pref)||File.ReadAllText(Pref).Trim()!="hotkey=off";}catch{return true;}}
 void HotPref(bool b){Directory.CreateDirectory(Path.GetDirectoryName(Pref)!);File.WriteAllText(Pref,b?"hotkey=on":"hotkey=off");}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);if(!dry&&HotEnabled())hot=Desktop.Key(Handle,true);}
 protected override void OnHandleDestroyed(EventArgs e){if(hot)Desktop.Key(Handle,false);hot=false;base.OnHandleDestroyed(e);}
 protected override void WndProc(ref Message m){if(m.Msg==0x0312&&(int)m.WParam==Desktop.HotId){var selected=Desktop.SelectedExplorer();Present();if(selected.Count>0)AddFiles(selected);else status.Text=L.S("Выдели файл в Проводнике. Если открыто несколько вкладок, используй ПКМ или перетаскивание.");return;}base.WndProc(ref m);}

 void Settings()=>OpenSettings();
 internal bool UiCheck()=>formReady()&&list.Columns.Count==2&&quality.Count==3&&!go.Enabled&&AllowDrop;
 bool formReady()=>ClientSize.Width>=480&&Text=="Flick";
 void ExitApp(){if((running!=null||quickActive)&&MessageBox.Show(this,L.S("Отменить текущую конвертацию и выйти?"),"Flick",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;exiting=true;if(quickActive){quickCts?.Cancel();return;}if(running!=null){running.Cancel();return;}Close();Application.ExitThread();}
 protected override void Dispose(bool disposing){if(disposing){gesture?.Dispose();watchers?.Dispose();settingsWindow?.Dispose();quickCts?.Cancel();if(tray!=null){tray.Visible=false;tray.Dispose();}running?.Cancel();}base.Dispose(disposing);}
}
