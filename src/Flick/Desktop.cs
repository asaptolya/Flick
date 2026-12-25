using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
namespace ConverterTools;

internal static class Desktop {
 const string ShellKey=@"Software\Classes\*\shell\AsapConverterTools", RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run", ValueName="AsapConverterTools";
 internal const int HotId=0x52A1;
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr wnd,int id,uint mod,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr wnd,int id);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll")]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string? title);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("shell32.dll")] static extern void SHChangeNotify(uint evt,uint flags,IntPtr a,IntPtr b);
 [DllImport("user32.dll")]internal static extern bool ReleaseCapture();
 [DllImport("user32.dll")]internal static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 public static bool Key(IntPtr h,bool b)=>b?RegisterHotKey(h,HotId,0x4000|2|4,(uint)Keys.F8):UnregisterHotKey(h,HotId);
 public static string Exe=>Environment.ProcessPath!;
 public static bool AtLogin {get{using var k=Registry.CurrentUser.OpenSubKey(RunKey);return k?.GetValue(ValueName) as string=="\""+Exe+"\" --tray";}set{using var k=Registry.CurrentUser.CreateSubKey(RunKey);if(value)k.SetValue(ValueName,"\""+Exe+"\" --tray");else k.DeleteValue(ValueName,false);}}
 public static void RefreshMenuLanguage(){try{if(InMenu){using var k=Registry.CurrentUser.OpenSubKey(ShellKey,true);k?.SetValue("",L.T("Конвертировать с Flick…","Convert with Flick…"));SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);}}catch{}}
 public static bool InMenu {get{using var k=Registry.CurrentUser.OpenSubKey(ShellKey+@"\command");return k?.GetValue("") as string=="\""+Exe+"\" --open \"%1\"";}set{
    if(value){using var k=Registry.CurrentUser.CreateSubKey(ShellKey);k.SetValue("",L.T("Конвертировать с Flick…","Convert with Flick…"));k.SetValue("Icon","\""+Exe+"\",0");k.SetValue("MultiSelectModel","Document");using var cmd=k.CreateSubKey("command");cmd.SetValue("","\""+Exe+"\" --open \"%1\"");}
    else Registry.CurrentUser.DeleteSubKeyTree(ShellKey,false);
    SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
 }}
 public static List<string> SelectedExplorer(){
    var result=new List<string>();var h=GetForegroundWindow();GetWindowThreadProcessId(h,out var pid);if(pid==0||!Process.GetProcessById((int)pid).ProcessName.Equals("explorer",StringComparison.OrdinalIgnoreCase))return result;
    dynamic? sh=null,ws=null;try{
       sh=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!);ws=sh!.Windows();
       // Win11 tabs expose separate browser objects with the same top-level HWND. Choose visible active tab when identifiable; never use a different tab as fallback.
       var views=new List<object>();for(int i=0;i<(int)ws!.Count;i++){dynamic? w=null;try{w=ws.Item(i);if(w!=null&&(long)w.HWND==h.ToInt64()){views.Add(w);w=null;}}catch{}finally{Release(w);}}
       try{if(views.Count>1){var active=views.Where(v=>ViewVisible(v)).ToList();if(active.Count!=1)return result;return FromView(active[0]);}return views.Count==1?FromView(views[0]):result;}finally{foreach(var o in views)Release(o);}
    }catch{return result;}finally{Release(ws);Release(sh);}
 }
 [ComImport,Guid("6d5140c1-7436-11ce-8034-00aa006009fa"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IProvider{[PreserveSig]int QueryService(ref Guid service,ref Guid iid,out IntPtr result);}
 [ComImport,Guid("00000114-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IOleWindow{[PreserveSig]int GetWindow(out IntPtr hwnd);[PreserveSig]int ContextSensitiveHelp(bool enter);}
 static bool ViewVisible(object view){IntPtr p=IntPtr.Zero;object? svc=null;try{var sid=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");var iid=typeof(IOleWindow).GUID;if(((IProvider)view).QueryService(ref sid,ref iid,out p)!=0||p==IntPtr.Zero)return false;svc=Marshal.GetObjectForIUnknown(p);return ((IOleWindow)svc).GetWindow(out var vh)==0&&vh!=IntPtr.Zero&&IsWindowVisible(vh);}catch{return false;}finally{Release(svc);if(p!=IntPtr.Zero)Marshal.Release(p);}}
 static List<string> FromView(object view){var list=new List<string>();dynamic? doc=null,items=null;try{doc=((dynamic)view).Document;items=doc!.SelectedItems();for(int j=0;j<(int)items!.Count&&j<512;j++){dynamic? it=null;try{it=items!.Item(j);if(it!=null&&it.IsFileSystem&&!it.IsFolder){string raw=it.Path;if(File.Exists(raw))list.Add(raw);}}finally{Release(it);}}return list;}finally{Release(items);Release(doc);}}
 static void Release(object? v){if(v!=null&&Marshal.IsComObject(v))try{Marshal.ReleaseComObject(v);}catch{}}
}
internal static class Program {
 static string ID=>"asaptolya.ConverterTools.1."+WindowsIdentity.GetCurrent().User!.Value+"."+Process.GetCurrentProcess().SessionId;
 [STAThread] static int Main(string[] a){L.Language=WheelPrefs.Load().Language;
    if(a.Length>0&&a[0]=="--convert")return Cli(a).GetAwaiter().GetResult();
    if(a.Length==1&&a[0] is "--install-menu" or "--remove-menu"){try{Desktop.InMenu=a[0]=="--install-menu";return Desktop.InMenu==(a[0]=="--install-menu")?0:2;}catch{return 3;}}
    if(a.Length==3&&a[0]=="--cancel-test"){using var cancel=new CancellationTokenSource();cancel.CancelAfter(15);try{Engine.ConvertFile(a[1],"mp4",a[2],1,cancel.Token).GetAwaiter().GetResult();return 2;}catch(OperationCanceledException){return 0;}catch{return 3;}}
    ApplicationConfiguration.Initialize();
    if(a.Length==4&&a[0]=="--gain-ui-test"){try{return MediaEditor.GainUiSelfTest(a[1],a[2],a[3])?0:2;}catch(Exception e){File.WriteAllText(Path.Combine(a[3],"failure.txt"),e.ToString());return 4;}}
    if(a.Length==4&&a[0]=="--audio-preview-ui-test"){try{return MediaEditor.AudioUiSelfTest(a[1],a[2],a[3])?0:2;}catch(Exception e){File.WriteAllText(a[3],e.ToString());return 4;}}
    if(a.Length==4&&a[0]=="--audio-preview-test"){try{return FeatureTests.AudioPreview(a[1],a[2],a[3]).GetAwaiter().GetResult()?0:2;}catch(Exception e){File.WriteAllText(a[3],e.ToString());return 4;}}
    if(a.Length==3&&a[0]=="--feature-test"){try{return FeatureTests.Run(a[1],a[2]).GetAwaiter().GetResult()?0:2;}catch(Exception e){File.WriteAllText(Path.Combine(a[2],"failure.txt"),e.ToString());return 4;}}
    if(a.Length==3&&a[0]=="--native-stress"){try{return SettingsWindow.NativeStress(a[1],a[2]);}catch(Exception e){File.WriteAllText(Path.Combine(a[1],"native-failure.txt"),e.ToString());return 5;}}
    if(a.Length==2&&a[0]=="--settings-test"){try{return SettingsWindow.SelfTest(a[1])?0:2;}catch(Exception e){File.WriteAllText(Path.Combine(a[1],"failure.txt"),e.ToString());return 4;}}
    if(a.Length==3&&a[0]=="--wheel-test"){try{return Gesture.HeadlessTest(a[1],a[2])?0:2;}catch{return 4;}}
    if(a.Length>0&&a[0]=="--ui-test"){try{using var f=new Widget(true);f.CreateControl();f.PerformLayout();return f.UiCheck()?0:2;}catch{return 4;}}
    using var gate=new Mutex(true,@"Local\"+ID,out bool own);
    var files=a.Where(x=>!x.StartsWith("--")&&File.Exists(x)).Select(Path.GetFullPath).Take(512).ToArray();
    if(a.Contains("--tray")&&!own&&files.Length==0)return 0;
    if(!own){try{using var client=new NamedPipeClientStream(".",ID,PipeDirection.Out,PipeOptions.CurrentUserOnly);client.Connect(4500);using var wr=new StreamWriter(client,new UTF8Encoding(false));wr.WriteLine(JsonSerializer.Serialize(files));return 0;}catch{MessageBox.Show(L.T("Другое окно уже запущено, но не ответило. Открой его из трея.","Another instance is running, but did not respond. Open its tray icon."),"Flick");return 3;}}
    using var w=new Widget(false);using var cts=new CancellationTokenSource(); _=w.Handle;
    var listen=Task.Run(async()=>{while(!cts.IsCancellationRequested){try{using var server=new NamedPipeServerStream(ID,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);await server.WaitForConnectionAsync(cts.Token);using var limit=CancellationTokenSource.CreateLinkedTokenSource(cts.Token);limit.CancelAfter(3000);using var sr=new StreamReader(server,Encoding.UTF8);var data=new char[131072];int len=0,n;while(len<data.Length&&(n=await sr.ReadAsync(data.AsMemory(len),limit.Token))>0){len+=n;if(data[len-1]=='\n')break;}if(len==0||len>=data.Length)continue;var incoming=JsonSerializer.Deserialize<string[]>(new string(data,0,len));if(incoming==null||incoming.Length>512)continue;w.BeginInvoke((Action)(()=>{if(incoming.Length==0)w.OpenSettings();else{w.Present();w.AddFiles(incoming);}}));}catch(OperationCanceledException){}catch{if(!cts.IsCancellationRequested)await Task.Delay(80);}}});
    w.AddFiles(files);if(files.Length>0)w.Present();else if(!a.Contains("--tray"))w.OpenSettings();Application.Run();cts.Cancel();try{listen.Wait(500);}catch{}return 0;
 }
 static async Task<int> Cli(string[] a){if(a.Length!=5)return 64;var fmt=a[1];var input=a[2];var dir=a[3];var report=a[4];
  // The CLI never overwrites a report or a source. Used by smoke tests and automation.
  try{using var r=new FileStream(report,FileMode.CreateNew,FileAccess.Write,FileShare.Read);using var w=new StreamWriter(r,new UTF8Encoding(false));try{var output=await Engine.ConvertFile(input,fmt,dir,1,CancellationToken.None);await w.WriteAsync(JsonSerializer.Serialize(new{ok=true,output}));return 0;}catch(Exception e){await w.WriteAsync(JsonSerializer.Serialize(new{ok=false,error=e.Message}));return 2;}}catch{return 3;}
 }
}






