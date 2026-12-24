using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Globalization;
using System.IO.Compression;
using Microsoft.VisualBasic.FileIO;

namespace ConverterTools;
internal static class Engine {
    static readonly HashSet<string> images=new("png jpg jpeg jpe webp gif bmp tif tiff avif heic heif ico ppm pgm pbm tga dds exr hdr jxl apng qoi".Split());
    static readonly HashSet<string> audio=new("mp3 mp2 wav wave flac aac m4a m4b oga ogg opus wma aif aiff ac3 eac3 alac amr caf ape wv au mka".Split());
    static readonly HashSet<string> video=new("mp4 m4v mkv mov webm avi mpg mpeg mts m2ts ts vob wmv flv 3gp 3g2 mxf ogv asf".Split());
    public static readonly string[] Images="png jpg webp bmp tiff gif avif".Split(),Audio="mp3 wav flac m4a aac ogg opus aiff".Split(),Video="mp4 mkv webm mov".Split();
    public static string Ext(string f)=>Path.GetExtension(f).TrimStart('.').ToLowerInvariant();
    static string? Locate(string exe) {
        var dirs=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Microsoft","WinGet","Links")}.Concat((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
        return dirs.Where(x=>Path.IsPathFullyQualified(x.Trim().Trim('"'))).Select(x=>Path.Combine(x.Trim().Trim('"'),exe)).FirstOrDefault(File.Exists);
    }
    public static readonly string? Ffmpeg=Locate("ffmpeg.exe"), Probe=Locate("ffprobe.exe");
    static readonly Dictionary<string,string[]> required=new(){
        ["png"]=["png"],["jpg"]=["mjpeg"],["webp"]=["libwebp","libwebp_anim"],["bmp"]=["bmp"],["tiff"]=["tiff"],["gif"]=["gif"],["avif"]=["libaom-av1"],
        ["mp3"]=["libmp3lame"],["wav"]=["pcm_s16le"],["flac"]=["flac"],["m4a"]=["aac"],["aac"]=["aac"],["ogg"]=["libvorbis"],["opus"]=["libopus"],["aiff"]=["pcm_s16be"],
        ["mp4"]=["libx264","aac"],["mkv"]=["libx264","aac"],["mov"]=["libx264","aac"],["webm"]=["libvpx-vp9","libopus"]};
    static readonly Lazy<HashSet<string>> active=new(()=>{
        var enc=new HashSet<string>(); var mux=new HashSet<string>();
        if(Ffmpeg==null||Probe==null)return enc;
        try{foreach(var spec in new[]{("-encoders",enc),("-muxers",mux)}){
            var info=Info(Ffmpeg,["-hide_banner",spec.Item1]); using var p=Process.Start(info)!; var lines=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();p.WaitForExit();Task.WaitAll(lines,err);
            foreach(var l in lines.Result.Split('\n')) {var m=Regex.Match(l,@"^\s*[VASFE\.][A-Z\.]{0,7}\s+([\w,-]+)\s");if(m.Success)foreach(var s in m.Groups[1].Value.Split(','))spec.Item2.Add(s);}
        }}catch{return [];} return required.Where(x=>x.Value.All(enc.Contains)&& (x.Key!="avif"||mux.Contains("avif"))).Select(x=>x.Key).ToHashSet();
    });
    public static string Kind(string p) {var e=Ext(p);return images.Contains(e)?"image":audio.Contains(e)?"audio":video.Contains(e)?"video":e is "csv" or "tsv" or "json" or "xlsx"?"table":e is "docx" or "txt"?"doc":"file";}
    public static IEnumerable<string> Targets(string path){
        var ext=Ext(path);var kind=Kind(path);
        var choices=kind switch{"image"=>Images,"audio"=>Audio,"video"=>Video.Concat(Audio).Concat(["gif","webp"]).ToArray(),"table"=>new[]{"csv","tsv","json","xlsx"},"doc"=>new[]{ext=="txt"?"docx":"txt"},_=>Array.Empty<string>()};
        foreach(var c in choices.Where(x=>(kind is "table" or "doc"||active.Value.Contains(x)) && (x!=ext||kind is "image" or "audio" or "video")))yield return c;
        if(ext=="gz")yield return "ungzip";yield return "zip";yield return "gz";
    }
    public static string Label(string x)=>x switch{"zip"=>L.S("ZIP · упаковать файл"),"gz"=>L.S("GZIP · сжать файл"),"ungzip"=>L.S("Распаковать GZIP"),"jpg"=>"JPG","ogg"=>"OGG · Vorbis","m4a"=>"M4A · AAC",_=>x.ToUpperInvariant()};
    static ProcessStartInfo Info(string exe,IEnumerable<string> args){var pi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var a in args)pi.ArgumentList.Add(a);return pi;}
    static async Task<string> Run(string exe,IEnumerable<string> args,CancellationToken token,Action<string>? onLine=null){
        token.ThrowIfCancellationRequested();using var p=new Process{StartInfo=Info(exe,args)};p.Start();using var reg=token.Register(()=>{try{p.Kill(true);}catch{}});
        var stdout=new StringBuilder();var stderr=new StringBuilder();
        async Task Drain(StreamReader reader,StringBuilder buf,Action<string>? cb){string? line;while((line=await reader.ReadLineAsync())!=null){if(buf.Length<65536)buf.AppendLine(line);cb?.Invoke(line);}}
        await Task.WhenAll(Drain(p.StandardOutput,stdout,onLine),Drain(p.StandardError,stderr,null),p.WaitForExitAsync());
        token.ThrowIfCancellationRequested();if(p.ExitCode!=0)throw new InvalidDataException(string.IsNullOrWhiteSpace(stderr.ToString())?L.T("FFmpeg завершился с ошибкой.","FFmpeg exited with an error."):stderr.ToString().Trim()[..Math.Min(stderr.ToString().Trim().Length,900)]);
        return stdout.ToString();
    }
    static async Task Media(string f,string dest,string fmt,int q,CancellationToken ct, Action<double> pct,ConversionOptions? optsQuality){
        if(Ffmpeg==null||Probe==null)throw new IOException(L.T("Нужны локальные ffmpeg.exe и ffprobe.exe в PATH.","Local ffmpeg.exe and ffprobe.exe are required in PATH."));
        var opts=new[]{"-protocol_whitelist","file,pipe","-format_whitelist","mov,matroska,webm,avi,asf,flv,mpeg,mpegts,mpegvideo,m4v,mpegps,ogg,mp3,wav,flac,aac,aiff,ac3,eac3,caf,ape,wv,au,amr,mxf,image2,png_pipe,jpeg_pipe,webp_pipe,bmp_pipe,tiff_pipe,gif,apng,dds_pipe,exr_pipe,hdr_pipe,jpegxl_pipe,qoi_pipe,pbm_pipe,pgm_pipe,ppm_pipe,ico,image2pipe"};
        var json=await Run(Probe,new[]{"-v","error"}.Concat(opts).Concat(["-show_entries","stream=codec_type:stream_disposition=attached_pic:format=duration","-of","json","-i",f]),ct);
        using var j=JsonDocument.Parse(json);var stream=j.RootElement.GetProperty("streams").EnumerateArray().ToArray();
        bool hasVideo=stream.Any(s=>s.GetProperty("codec_type").GetString()=="video"&&(!s.TryGetProperty("disposition",out var d)||!d.TryGetProperty("attached_pic",out var v)||v.GetInt32()==0));
        bool hasAudio=stream.Any(s=>s.GetProperty("codec_type").GetString()=="audio");
        double dur=0;if(j.RootElement.TryGetProperty("format",out var fo)&&fo.TryGetProperty("duration",out var de))double.TryParse(de.GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out dur);
        var a=new List<string>{"-hide_banner","-nostdin","-loglevel","error","-n","-progress","pipe:1","-nostats"};a.AddRange(opts);a.AddRange(["-i",f,"-map_metadata","-1","-map_chapters","-1","-sn","-dn"]);
        int bitrate=optsQuality?.AudioBitrate??(q==0?128:q==2?320:192);int h264=optsQuality?.VideoCrf??(q==0?28:q==2?17:22);int image=optsQuality?.ImageQuality??(q==0?65:q==2?94:84);string kb=bitrate+"k";string crf=h264.ToString(CultureInfo.InvariantCulture);
        if(Audio.Contains(fmt)){if(!hasAudio)throw new InvalidDataException(L.T("В файле нет звуковой дорожки.","The file has no audio stream."));a.AddRange(["-map","0:a:0","-vn","-c:a",required[fmt][0]]);if(fmt is "mp3" or "aac" or "m4a" or "opus")a.AddRange(["-b:a",kb]);if(fmt=="ogg")a.AddRange(["-q:a",q==0?"3":q==2?"8":"5"]);if(fmt=="opus")a.AddRange(["-ar","48000"]);}
        else if(Video.Contains(fmt)){if(!hasVideo)throw new InvalidDataException(L.T("В файле нет видеодорожки.","The file has no video stream."));a.AddRange(["-map","0:V:0","-map","0:a:0?","-vf","pad=ceil(iw/2)*2:ceil(ih/2)*2","-pix_fmt","yuv420p","-c:v",required[fmt][0],"-crf",fmt=="webm"?Math.Clamp(h264+8,0,63).ToString():crf,"-c:a",required[fmt][1],"-b:a",kb]);if(fmt=="webm")a.AddRange(["-b:v","0","-deadline","good","-cpu-used","4"]);else a.AddRange(["-preset","fast"]);if(fmt is "mp4" or "mov")a.AddRange(["-movflags","+faststart"]);}
        else {if(!hasVideo)throw new InvalidDataException(L.T("В файле нет изображения.","The file has no image."));a.AddRange(["-map","0:V:0","-an"]);
            bool anim=(fmt is "webp" or "gif")&&(Kind(f)=="video"||Ext(f) is "gif" or "apng" or "webp");
            a.AddRange(["-c:v",fmt=="webp"&&anim?"libwebp_anim":required[fmt][0]]);
            if(!anim)a.AddRange(["-frames:v","1"]);if(optsQuality?.MaxEdge is int max&&max>0)a.AddRange(["-vf",$"scale=w=\'min(iw,{max})\':h=\'min(ih,{max})\':force_original_aspect_ratio=decrease"]);else if(optsQuality?.ResizePercent is int pctResize&&pctResize>0)a.AddRange(["-vf",$"scale=w=\'max(1,trunc(iw*{pctResize}/100))\':h=\'max(1,trunc(ih*{pctResize}/100))\'"]);
            if(fmt=="jpg")a.AddRange(["-q:v",Math.Clamp((int)Math.Round(2+(100-image)*.25),2,31).ToString()]);
            if(fmt=="webp")a.AddRange(["-quality",image.ToString(CultureInfo.InvariantCulture),"-loop","0"]);
            if(fmt=="gif")a.AddRange(["-loop","0"]);
            if(fmt=="avif")a.AddRange(["-still-picture","1","-cpu-used","6","-crf",Math.Clamp((int)Math.Round(14+(100-image)*.65),0,63).ToString()]);}
        a.Add(dest);await Run(Ffmpeg,a,ct,line=>{if(dur>0&&line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out var us))pct(Math.Clamp(us/(dur*1000000),0,.99));});
    }
    const long TableCap=32*1024*1024;
    static async Task Table(string f,string temp,string fmt,CancellationToken ct){
        if(new FileInfo(f).Length>TableCap)throw new InvalidDataException(L.T("Лимит для таблиц: 32 МБ.","Table size limit: 32 MB."));var rows=new List<string[]>();int count=0;
        if(Ext(f)=="xlsx"){ rows=Office.ReadSheet(f,ct); } else if(Ext(f)=="json"){using var fs=File.OpenRead(f);using var doc=await JsonDocument.ParseAsync(fs,cancellationToken:ct);if(doc.RootElement.ValueKind!=JsonValueKind.Array)throw new InvalidDataException(L.T("Для таблицы нужен JSON-массив строк: [[\"имя\",\"значение\"]].","A JSON array of string rows is required: [[\"name\",\"value\"]]."));
            foreach(var row in doc.RootElement.EnumerateArray()){ct.ThrowIfCancellationRequested();if(row.ValueKind!=JsonValueKind.Array||row.EnumerateArray().Any(v=>v.ValueKind!=JsonValueKind.String))throw new InvalidDataException(L.T("Для таблицы нужен массив массивов строк.","Expected an array of string arrays."));rows.Add(row.EnumerateArray().Select(v=>v.GetString()!).ToArray());if((count+=rows[^1].Length)>1000000||rows.Count>200000)throw new InvalidDataException(L.T("Слишком большая таблица.","The table is too large."));}}
        else {using var parser=new TextFieldParser(f,new UTF8Encoding(false,true),true);parser.SetDelimiters(Ext(f)=="csv"?",":"\t");parser.HasFieldsEnclosedInQuotes=true;parser.TrimWhiteSpace=false;
            while(!parser.EndOfData){ct.ThrowIfCancellationRequested();var row=parser.ReadFields()!;rows.Add(row);if((count+=row.Length)>1000000||rows.Count>200000)throw new InvalidDataException(L.T("Слишком большая таблица.","The table is too large."));}}
        if(fmt=="xlsx"){Office.SaveSheet(temp,rows,ct);return;} await using var outp=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        if(fmt=="json")await JsonSerializer.SerializeAsync(outp,rows,new JsonSerializerOptions{WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping},ct);
        else {char sep=fmt=="csv"?',':'\t';using var w=new StreamWriter(outp,new UTF8Encoding(true));foreach(var row in rows){ct.ThrowIfCancellationRequested();await w.WriteLineAsync(string.Join(sep,row.Select(v=>v.Length==0||v.IndexOfAny([sep,'"', '\r','\n'])>=0?"\""+v.Replace("\"","\"\"")+"\"":v)));}}
    }
    static async Task Copy(Stream input,Stream output,long len,CancellationToken ct,Action<double> pct,bool cap=false){byte[] b=new byte[81920];long total=0;int n;while((n=await input.ReadAsync(b,ct))>0){total+=n;if(cap&&total>2L*1024*1024*1024)throw new IOException(L.T("Лимит распаковки GZIP: 2 ГБ.","GZIP extraction limit: 2 GB."));await output.WriteAsync(b.AsMemory(0,n),ct);if(len>0)pct(Math.Min(.99,(double)total/len));}}
    public static async Task<string> ConvertFile(string input,string fmt,string? folder,int quality,CancellationToken ct,Action<double>? tick=null,ConversionOptions? options=null){
        var pct=tick??(_=>{});var f=Path.GetFullPath(input);if(!File.Exists(f))throw new FileNotFoundException(L.T("Файл не найден.","File not found."),f);
        fmt=fmt.ToLowerInvariant();if(!Targets(f).Contains(fmt))throw new InvalidDataException(L.T("Эта пара форматов не поддерживается.","This format pair is not supported."));
        var dir=string.IsNullOrEmpty(folder)?Path.GetDirectoryName(f)!:Path.GetFullPath(folder);
        if(!Directory.Exists(dir))throw new DirectoryNotFoundException(L.T("Выбранная папка не найдена.","The selected folder does not exist."));
        string name=fmt is "gz" or "zip"?Path.GetFileName(f)+"."+fmt:fmt=="ungzip"?Path.GetFileNameWithoutExtension(f):Path.GetFileNameWithoutExtension(f)+"."+fmt;
        if(string.IsNullOrWhiteSpace(name)||name.EndsWith('.'))name="Output.bin";
        string ext=Path.GetExtension(name);string temp=Path.Combine(dir,".ct-"+Guid.NewGuid().ToString("N")+(fmt=="ungzip"?".tmp":"."+fmt));
        try {
            if(fmt is "gz" or "zip" or "ungzip"){await using var inputStream=File.OpenRead(f);await using var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                if(fmt=="zip"){using var z=new ZipArchive(output,ZipArchiveMode.Create,true);var e=z.CreateEntry(Path.GetFileName(f),CompressionLevel.Optimal);using var data=e.Open();await Copy(inputStream,data,inputStream.Length,ct,pct);}
                else if(fmt=="gz"){using var z=new GZipStream(output,CompressionLevel.Optimal,true);await Copy(inputStream,z,inputStream.Length,ct,pct);}
                else {using var z=new GZipStream(inputStream,CompressionMode.Decompress);await Copy(z,output,0,ct,pct,true);}}
            else if(Kind(f)=="doc")await Office.Doc(f,temp,ct);else if(Kind(f)=="table")await Table(f,temp,fmt,ct);else await Media(f,temp,fmt,quality,ct,pct,options);
            ct.ThrowIfCancellationRequested();if(!File.Exists(temp)||(new FileInfo(temp).Length==0&&fmt!="ungzip"&&Kind(f)!="table"&&Kind(f)!="doc"))throw new IOException(L.T("Пустой результат.","Empty output."));
            for(int i=0;i<10000;i++){var to=Path.Combine(dir,i==0?name:Path.GetFileNameWithoutExtension(name)+" ("+(i+1)+")"+ext);try{File.Move(temp,to,false);pct(1);return to;}catch(IOException)when(File.Exists(to)||Directory.Exists(to)){}}
            throw new IOException(L.T("Не удаётся выбрать свободное имя.","Could not find an unused filename."));
        }finally{if(File.Exists(temp))try{File.Delete(temp);}catch{}}
    }
}



