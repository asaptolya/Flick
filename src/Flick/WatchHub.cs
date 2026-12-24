using System.Collections.Concurrent;
namespace ConverterTools;
internal sealed class WatchHub:IDisposable {
 readonly Widget? owner;
 readonly WheelPrefs prefs;
 readonly List<FileSystemWatcher> watchers=[];
 readonly ConcurrentDictionary<string,WaitFile> pending=new(StringComparer.OrdinalIgnoreCase);
 readonly System.Windows.Forms.Timer timer=new(){Interval=1000};
 sealed class WaitFile(WatchRule rule,string file){public WatchRule Rule=rule;public string File=file;public long Added=Environment.TickCount64;public long LastSize=-1;public DateTime LastWrite;public int Stable;}
 internal int TestPending=>pending.Count;
 internal static bool PathSafe(string p){try{return Path.IsPathFullyQualified(p)&&Directory.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)==0;}catch{return false;}}
 internal static string Clean(string p)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
 internal static bool Valid(WatchRule rule,IEnumerable<WatchRule> all){
  try{if(!PathSafe(rule.Input)||!PathSafe(rule.Output))return false;string a=Clean(rule.Input),b=Clean(rule.Output);
   // Output cannot be any watched input, nor inside/above an input, to prevent feedback loops.
   return !all.Any(w=>{if(!PathSafe(w.Input))return false;string q=Clean(w.Input);return b.Equals(q,StringComparison.OrdinalIgnoreCase)||b.StartsWith(q+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||q.StartsWith(b+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);})
   &&!a.Equals(b,StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 public WatchHub(Widget? w,WheelPrefs p){owner=w;prefs=p;timer.Tick+=(_,_)=>TryNext();if(owner!=null){Reload();timer.Start();}}
 public void Reload(){foreach(var w in watchers)w.Dispose();watchers.Clear();pending.Clear();foreach(var rule in prefs.WatchedFolders.Take(30)){
   if(!Valid(rule,prefs.WatchedFolders))continue;try{var w=new FileSystemWatcher(rule.Input){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.LastWrite,EnableRaisingEvents=false};
    w.Created+=(_,e)=>OnNew(rule,e.FullPath);w.Renamed+=(_,e)=>OnNew(rule,e.FullPath);w.EnableRaisingEvents=true;watchers.Add(w);
   }catch{}
  }}
 void OnNew(WatchRule r,string f){try{if(pending.Count>=256||Path.GetFileName(f).StartsWith(".ct-",StringComparison.Ordinal))return;if(Directory.Exists(f))return;if(Path.GetDirectoryName(Clean(f))!=Clean(r.Input))return;
  if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)return;pending.TryAdd(f,new WaitFile(r,f));}catch{}}
 void TryNext(){foreach(var (key,job) in pending.ToArray()){
   if(Environment.TickCount64-job.Added>600000||!Valid(job.Rule,prefs.WatchedFolders)){pending.TryRemove(key,out _);continue;}
   try{var info=new FileInfo(job.File);if(!info.Exists){pending.TryRemove(key,out _);continue;}
    if((info.Attributes&FileAttributes.ReparsePoint)!=0){pending.TryRemove(key,out _);continue;}
    if(info.Length!=job.LastSize||info.LastWriteTimeUtc!=job.LastWrite){job.Stable=0;job.LastSize=info.Length;job.LastWrite=info.LastWriteTimeUtc;continue;}
    if(++job.Stable<2)continue;
    using(var check=new FileStream(job.File,FileMode.Open,FileAccess.Read,FileShare.None)){}
    if(owner==null||!owner.IsIdleForGesture)continue;
    string fmt=job.Rule.Target;Template? t=fmt.StartsWith("preset:")?prefs.Templates.FirstOrDefault(x=>"preset:"+x.Id==fmt):null;
    if(t!=null?!t.Fits([job.File]):!Engine.Targets(job.File).Contains(fmt)){pending.TryRemove(key,out _);continue;}
    pending.TryRemove(key,out _);owner.BeginQuickConversion([job.File],fmt,prefs,job.Rule.Output,true);break;
   }catch(IOException){}catch{pending.TryRemove(key,out _);}
  }}
 public void Dispose(){timer.Stop();timer.Dispose();foreach(var w in watchers)w.Dispose();watchers.Clear();pending.Clear();}
}

