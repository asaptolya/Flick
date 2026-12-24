using System.Text.Json;
using Microsoft.Win32;
namespace ConverterTools;
internal static class L {
 public static string Language="en";
 public static bool Ru=>Language=="ru"||(Language=="system"&&System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru");
 public static string T(string ru,string en)=>Ru?ru:en;
 // Queue strings are already either English or Russian. This reversible mapping updates an open secondary window.
 static readonly Dictionary<string,string> words=new(){
  ["Настройки"]="Settings",["Скрыть в трей"]="Hide to tray",["Конвертировать файлы"]="Convert files",["Перетащи файлы сюда или выбери их в Проводнике."]="Drop files here or select them in Explorer.",["ОЧЕРЕДЬ  /  0"]="QUEUE  /  0",["+ Файлы"]="+ Files",["Очистить"]="Clear",["Файл"]="File",["Статус"]="Status",["ФОРМАТ РЕЗУЛЬТАТА"]="OUTPUT FORMAT",["КАЧЕСТВО С ПОТЕРЯМИ"]="LOSSY QUALITY",["Компактное"]="Compact",["Сбалансированное"]="Balanced",["Высокое"]="High",["СОХРАНИТЬ В"]="SAVE TO",["Рядом с каждым оригиналом"]="Beside each original",["Выбрать…"]="Choose…",["Сброс"]="Reset",["Конвертировать"]="Convert",["Перетаскивание + Shift — круглое меню. Оригиналы сохраняются."]="Drag + Shift opens the wheel. Originals stay intact.",["ЛОКАЛЬНО  /  БЕЗ ЗАГРУЗКИ В ОБЛАКО"]="LOCAL  /  NO CLOUD UPLOAD",["Отменить"]="Cancel",["Закрыть"]="Close",["В очереди"]="Queued",["Обработка…"]="Processing…",["Отменено"]="Cancelled",["Ошибка"]="Error",
  ["Очередь занята. Дождись завершения или отмени конвертацию."]="Queue is busy. Wait or cancel the current conversion.",["Доступны форматы, общие для всех файлов в очереди."]="Only formats common to all queued files are shown.",["Идёт быстрая конвертация."]="A quick conversion is running.",["Выдели файл в Проводнике. Если открыто несколько вкладок, используй ПКМ или перетаскивание."]="Select a file in Explorer. If multiple tabs are open, use right-click or drag-and-drop.",["Куда сохранить результаты"]="Save output to",["Добавить файлы"]="Add files",["Все файлы|*.*"]="All files|*.*",["Отменить текущую конвертацию и выйти?"]="Cancel the current conversion and quit?",["Открыть"]="Open",["Выход"]="Quit",["Очередь"]="Queue",["Готово"]="Done",["Конвертация"]="Converting",["Оригиналы сохранены."]="Originals preserved.",["Распаковать GZIP"]="Extract GZIP",["ZIP · упаковать файл"]="ZIP · pack file",["GZIP · сжать файл"]="GZIP · compress file"
 };
 public static string S(string s){if(words.TryGetValue(s,out var en))return Ru?s:en;var pair=words.FirstOrDefault(k=>k.Value==s);return pair.Key!=null&&Ru?pair.Key:s;}
 public static void TranslateTree(Control root){root.Text=S(root.Text);if(root.AccessibleName!=null)root.AccessibleName=S(root.AccessibleName);foreach(Control child in root.Controls)TranslateTree(child);}
}
internal sealed record ConversionOptions(int ImageQuality=84,int VideoCrf=22,int AudioBitrate=192,int? MaxEdge=null,int? ResizePercent=null);
internal sealed record Template(string Id,string Name,string Format,int MaxEdge=0,int Percent=0,int ImageQuality=0,int VideoCrf=0,int AudioBitrate=0,bool BuiltIn=false){
 public string Label=>BuiltIn?Id switch{"web1920"=>L.T("Для интернета 1920","Web-ready 1920"),"webp1280"=>"WebP 1280","half"=>L.T("Половина размера","Half size"),"mp4small"=>L.T("MP4 компактный","Compact MP4"),"mp3128"=>"MP3 128",_=>Name}:Name;
 public string Target(string src)=>Format=="original-image"?Engine.Ext(src) switch{"jpeg" or "jpe"=>"jpg","tif"=>"tiff",var ext=>ext}:Format;
 public ConversionOptions Profile(WheelPrefs p)=>new(ImageQuality>0?ImageQuality:p.ImageQuality,VideoCrf>0?VideoCrf:p.VideoCrf,AudioBitrate>0?AudioBitrate:p.AudioBitrate,MaxEdge>0?MaxEdge:null,Percent>0?Percent:null);
 public bool Fits(string[] files)=>files.Length>0&&files.All(f=>Engine.Targets(f).Contains(Target(f))&&(Format!="original-image"||Engine.Kind(f)=="image"));
 public static List<Template> Defaults()=>[new("web1920","Web-ready 1920","jpg",1920,0,80,0,0,true),new("webp1280","WebP 1280","webp",1280,0,80,0,0,true),new("half","Half size","original-image",0,50,0,0,0,true),new("mp4small","Compact MP4","mp4",0,0,0,28,128,true),new("mp3128","MP3 128","mp3",0,0,0,0,128,true)];
}
internal sealed record WatchRule(string Id,string Input,string Output,string Target);
internal sealed partial class WheelPrefs {
 public string Language{get;set;}="en"; public int AppearanceVersion{get;set;}=0;
 public string? ThemeMode{get;set;}
 public bool OpenFolderAfter{get;set;}
 public bool ToolsEnabled{get;set;}=true;
 public bool ActionsEnabled{get;set;}=true;
 public int ImageQuality{get;set;}=0;
 public int CompressionQuality{get;set;}=70;
 public int VideoCrf{get;set;}=0;
 public int AudioBitrate{get;set;}=0;
 public Dictionary<string,List<string>> DisabledFormats{get;set;}=new();
 public List<Template> Templates{get;set;}=Template.Defaults();
 public List<WatchRule> WatchedFolders{get;set;}=[];
 public bool Light {
  get{if(ThemeMode=="light")return true;if(ThemeMode=="dark")return false;if(ThemeMode=="system")try{using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");return (key?.GetValue("AppsUseLightTheme") as int? ?? 1)==1;}catch{return LightTheme;}return LightTheme;}
 }
 public string Theme=>ThemeMode??(LightTheme?"light":"dark");
 public ConversionOptions Profile=>new(ImageQuality,VideoCrf,AudioBitrate);
 public void Normalize(){Language=Language is "ru" or "system"?Language:"en";if(AppearanceVersion<2){if(Accent==Color.FromArgb(115,231,191).ToArgb())Accent=Color.FromArgb(224,64,90).ToArgb();AppearanceVersion=2;}if(ImageQuality==0)ImageQuality=Quality==0?65:Quality==2?94:84;if(VideoCrf==0)VideoCrf=Quality==0?28:Quality==2?17:22;if(AudioBitrate==0)AudioBitrate=Quality==0?128:Quality==2?320:192;ImageQuality=Math.Clamp(ImageQuality,1,100);VideoCrf=Math.Clamp(VideoCrf,12,35);AudioBitrate=Math.Clamp(AudioBitrate,64,320);CompressionQuality=Math.Clamp(CompressionQuality,1,100);DisabledFormats??=new();Templates??=Template.Defaults();WatchedFolders??=[];WatchedFolders=WatchedFolders.Where(x=>x!=null).Take(30).ToList();}
 public bool EnabledFor(string kind,string format)=>!DisabledFormats.TryGetValue(kind,out var vals)||vals==null||!vals.Contains(format);
 public void SetFormat(string kind,string format,bool enable){if(!DisabledFormats.TryGetValue(kind,out var list)||list==null)DisabledFormats[kind]=list=[];if(enable)list.RemoveAll(x=>x==format);else if(!list.Contains(format))list.Add(format);}
 public static WheelPrefs Read(string path){try{var o=JsonSerializer.Deserialize<WheelPrefs>(File.ReadAllText(path))??new();o.Size=Math.Clamp(o.Size,260,480);o.Quality=Math.Clamp(o.Quality,0,2);o.Normalize();return o;}catch{var o=new WheelPrefs();o.Normalize();return o;}}
 public void Write(string path){Directory.CreateDirectory(Path.GetDirectoryName(path)!);string temporary=path+"."+Guid.NewGuid().ToString("N");try{File.WriteAllText(temporary,JsonSerializer.Serialize(this));File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}}
}


