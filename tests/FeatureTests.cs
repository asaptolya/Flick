using System.Security.Cryptography;
namespace ConverterTools;
internal static class FeatureTests {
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

