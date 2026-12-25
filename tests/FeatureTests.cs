using System.Security.Cryptography;
namespace ConverterTools;
internal static class FeatureTests {
 internal static async Task<double> Rms(string source,double from,double duration){
  using var p=System.Diagnostics.Process.Start(PreviewAudio.Decoder(source,from,duration))!;
  using var bytes=new MemoryStream();var err=p.StandardError.ReadToEndAsync();await p.StandardOutput.BaseStream.CopyToAsync(bytes);await p.WaitForExitAsync();await err;
  var b=bytes.ToArray();if(p.ExitCode!=0||b.Length<4)throw new IOException("Cannot decode RMS");
  double sum=0;for(int i=0;i+1<b.Length;i+=2){double s=BitConverter.ToInt16(b,i);sum+=s*s;}
  return Math.Sqrt(sum/(b.Length/2d));
 }
 internal static async Task<bool> AudioPreview(string source,string silent,string report){
  var m=await EditIO.Inspect(source,CancellationToken.None);var n=await EditIO.Inspect(silent,CancellationToken.None);
  if(!m.HasAudio||n.HasAudio)throw new InvalidDataException("Audio stream detection");
  using var p=System.Diagnostics.Process.Start(PreviewAudio.Decoder(source,0.2,0.5))!;
  using var bytes=new MemoryStream();var err=p.StandardError.ReadToEndAsync();await p.StandardOutput.BaseStream.CopyToAsync(bytes);await p.WaitForExitAsync();await err;
  if(p.ExitCode!=0||bytes.Length<90000||!bytes.ToArray().Any(b=>b!=0))throw new InvalidDataException("PCM decoder did not return audio");
  using var audio=new PreviewAudio();await audio.Run(source,0.2,0.5,CancellationToken.None);
  using var second=new PreviewAudio();using var cancel=new CancellationTokenSource();var task=second.Run(source,0,1.2,cancel.Token);await second.Ready.WaitAsync(TimeSpan.FromSeconds(5));cancel.Cancel();await task.WaitAsync(TimeSpan.FromSeconds(3));
  bool ok=audio.Error==null&&audio.BytesQueued>=90000&&audio.BytesPlayed>=80000&&second.Error==null&&second.BytesQueued>0;
  File.WriteAllText(report,System.Text.Json.JsonSerializer.Serialize(new{ok,hasAudio=m.HasAudio,silentHasAudio=n.HasAudio,decoded=bytes.Length,queued=audio.BytesQueued,played=audio.BytesPlayed,audio.Error,cancelled=cancel.IsCancellationRequested,cancelQueued=second.BytesQueued,cancelError=second.Error}));
  return ok;
 }
 internal static async Task<bool> Run(string source,string dir){
  Directory.CreateDirectory(dir);var p=new WheelPrefs();p.Normalize();p.Language="en";L.Language="en";
  if(!Gesture.ChoicesFor([source],p,1).Contains("edit")||!Gesture.ChoicesFor([source],p,1).Contains("webp"))return false;
  p.SetFormat("image","webp",false);if(Gesture.ChoicesFor([source],p,1).Contains("webp"))return false;
  if(!Gesture.ChoicesFor([source],p,2).Contains("preset:half")||!Gesture.ChoicesFor([source],p,2).Contains("compress")||!Gesture.ChoicesFor([source],p,3).Contains("copy-path"))return false;
  // A physical image fixture is required: use 64x48 synthetic PNG from verify.ps1.
  var hash=SHA256.HashData(File.ReadAllBytes(source));var jpg=await Engine.ConvertFile(source,"jpg",dir,1,CancellationToken.None,null,new ConversionOptions(90,22,192,32));
  using(var image=Image.FromFile(jpg))if(image.Width!=32||image.Height!=24)return false;
  var half=await Engine.ConvertFile(source,"png",dir,1,CancellationToken.None,null,new ConversionOptions(84,22,192,null,50));
  using(var image=Image.FromFile(half))if(image.Width!=32||image.Height!=24)return false;
  if(!SHA256.HashData(File.ReadAllBytes(source)).SequenceEqual(hash))return false;
  string a=Path.Combine(dir,"watch-input"), b=Path.Combine(dir,"watch-output");Directory.CreateDirectory(a);Directory.CreateDirectory(b);
  File.WriteAllText(Path.Combine(a,"existing.txt"),"Existing");var rule=new WatchRule("qa",a,b,"docx");
  p.WatchedFolders=[rule];if(!WatchHub.Valid(rule,p.WatchedFolders)||WatchHub.Valid(rule with{Output=a},p.WatchedFolders))return false;
  using(var hub=new WatchHub(null,p)){hub.Reload();await Task.Delay(200);if(hub.TestPending!=0)return false;File.WriteAllText(Path.Combine(a,"new.txt"),"New synthetic document");for(int i=0;i<20&&hub.TestPending==0;i++)await Task.Delay(100);if(hub.TestPending!=1)return false;}
  p.WatchedFolders.Clear();return true;
 }
}

