using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;

namespace ConverterTools;

internal sealed record EditInfo(string Source, int Width, int Height, double DisplayAspect, double Duration, bool Timed, double FramePeriod, bool HasAudio=false, bool AudioOnly=false);

internal static class EditIO
{
    static readonly Dictionary<string,string> Stills = new(StringComparer.OrdinalIgnoreCase) {["png"]="png_pipe",["jpg"]="jpeg_pipe",["jpeg"]="jpeg_pipe",["jpe"]="jpeg_pipe",["bmp"]="bmp_pipe",["webp"]="webp_pipe",["tif"]="tiff_pipe",["tiff"]="tiff_pipe"};
    const string Formats="mov,matroska,webm,avi,asf,flv,mpeg,mpegts,mpegvideo,m4v,ogg,mxf,mp3,wav,flac,aac,aiff,ac3,eac3,caf,ape,wv,au,amr,gif,apng,png_pipe,jpeg_pipe,bmp_pipe,webp_pipe,tiff_pipe";
    internal static bool Eligible(string file) => !string.IsNullOrWhiteSpace(file) && (Stills.ContainsKey(Engine.Ext(file)) || Engine.Ext(file) is "gif" or "apng" || Engine.Kind(file) is "video" or "audio") && Engine.Ffmpeg!=null && Engine.Probe!=null;
    static string F(double v)=>v.ToString("0.######",CultureInfo.InvariantCulture);
    internal static IEnumerable<string> Source(string file)
    {
        yield return "-protocol_whitelist"; yield return "file,pipe"; yield return "-format_whitelist"; yield return Formats;
        if(Stills.TryGetValue(Engine.Ext(file),out var fmt)) {yield return "-f"; yield return fmt;}
        yield return "-i";yield return file;
    }
    static async Task<byte[]> Run(string? tool,IEnumerable<string> args,CancellationToken ct)
    {
        if(tool==null)throw new FileNotFoundException(L.T("Не найден FFmpeg или ffprobe.","FFmpeg or ffprobe is missing."));
        var start=new ProcessStartInfo(tool){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8};
        foreach(var a in args)start.ArgumentList.Add(a);
        ct.ThrowIfCancellationRequested();
        using var p=new Process{StartInfo=start};
        p.Start();
        using var kill=ct.Register(()=>{try { if(!p.HasExited)p.Kill(true); }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        using var output=new MemoryStream();
        var error=p.StandardError.ReadToEndAsync();
        await Task.WhenAll(p.StandardOutput.BaseStream.CopyToAsync(output),error,p.WaitForExitAsync()).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if(p.ExitCode!=0){string s=(await error).Trim();throw new InvalidDataException(s.Length==0?L.T("Не удалось прочитать файл.","The file could not be read."):s[..Math.Min(s.Length,430)]);}
        return output.ToArray();
    }
    static double Num(JsonElement o,string k,double fallback=0) => o.ValueKind==JsonValueKind.Object && o.TryGetProperty(k,out var x) && double.TryParse(x.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:fallback;
    static double Ratio(string? v,char sep,double fallback){var bits=v?.Split(sep);return bits?.Length==2 && double.TryParse(bits[0],NumberStyles.Float,CultureInfo.InvariantCulture,out double a)&&double.TryParse(bits[1],NumberStyles.Float,CultureInfo.InvariantCulture,out double b)&&a>0&&b>0?a/b:fallback;}
    internal static async Task<EditInfo> Inspect(string file,CancellationToken ct)
    {
        file=Path.GetFullPath(file);
        if(!Eligible(file)||!File.Exists(file))throw new InvalidDataException(L.T("Файл не поддерживается или недоступен.","This file is unavailable or unsupported."));
        if(Engine.Kind(file)=="audio"){
            var audioArgs=new List<string>{"-v","error","-select_streams","a:0","-show_streams","-show_format","-show_entries","stream=duration:format=duration","-of","json"};audioArgs.AddRange(Source(file));
            using var audioTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);audioTimeout.CancelAfter(TimeSpan.FromSeconds(30));
            using var audioJson=JsonDocument.Parse(await Run(Engine.Probe,audioArgs,audioTimeout.Token).ConfigureAwait(false));
            var ar=audioJson.RootElement;
            if(!ar.TryGetProperty("streams",out var audioStreams)||audioStreams.GetArrayLength()==0)throw new InvalidDataException(L.T("В файле нет звуковой дорожки.","This file contains no audio stream."));
            double durationAudio=Num(audioStreams[0],"duration",ar.TryGetProperty("format",out var af)?Num(af,"duration"):0);
            if(durationAudio<=0)throw new InvalidDataException(L.T("Не удалось определить длительность.","The duration could not be determined."));
            return new(file,1,1,1,durationAudio,true,Math.Min(.02,durationAudio),true,true);
        }
        var args=new List<string>{"-v","error","-select_streams","v:0","-read_intervals","%+#1","-show_frames","-show_streams","-show_format","-show_entries","stream=width,height,duration,avg_frame_rate,sample_aspect_ratio:stream_side_data=rotation:frame=width,height,sample_aspect_ratio:frame_side_data=rotation:format=duration","-of","json"};
        args.AddRange(Source(file));
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var json=JsonDocument.Parse(await Run(Engine.Probe,args,timeout.Token).ConfigureAwait(false));
        var root=json.RootElement;
        if(!root.TryGetProperty("streams",out var streams)||streams.GetArrayLength()==0)throw new InvalidDataException(L.T("В файле нет видеоряда.","This file contains no visual stream."));
        var s=streams[0];int w=(int)Num(s,"width"),h=(int)Num(s,"height");double rot=0;bool found=false;
        void Rotation(JsonElement from){if(from.TryGetProperty("side_data_list",out var sd))foreach(var d in sd.EnumerateArray())if(d.TryGetProperty("rotation",out _)){rot=Num(d,"rotation");found=true;break;}}
        Rotation(s);if(!found&&root.TryGetProperty("frames",out var frames)&&frames.GetArrayLength()>0)Rotation(frames[0]);
        double sar=s.TryGetProperty("sample_aspect_ratio",out var a)?Ratio(a.GetString(),':',1):1;
        if(w<1||h<1)throw new InvalidDataException(L.T("Размеры кадра недоступны.","Frame dimensions are unavailable."));
        if(((int)Math.Round(Math.Abs(rot)/90))%2==1){(w,h)=(h,w);sar=1/sar;}
        double duration=Num(s,"duration",root.TryGetProperty("format",out var f)?Num(f,"duration"):0);
        bool timed=Engine.Kind(file)=="video"||Engine.Ext(file) is "gif" or "apng";
        if(timed&&duration<=0)throw new InvalidDataException(L.T("Не удалось определить длительность.","The duration could not be determined."));
        double fps=s.TryGetProperty("avg_frame_rate",out var r)?Ratio(r.GetString(),'/',25):25;
        bool hasAudio=false;
        if(Engine.Kind(file)=="video"){
            var audioArgs=new List<string>{"-v","error","-select_streams","a:0","-show_entries","stream=index","-of","csv=p=0"};audioArgs.AddRange(Source(file));
            hasAudio=(await Run(Engine.Probe,audioArgs,timeout.Token).ConfigureAwait(false)).Length>0;
        }
        return new(file,w,h,(double)w/h*sar,duration,timed,Math.Clamp(1/fps,0.001,1),hasAudio);
    }
    internal static async Task<Bitmap> Preview(EditInfo m,double pos,CancellationToken token)
    {
        var args=new List<string>{"-hide_banner","-v","error","-nostdin"};
        if(m.Timed && pos>0){args.Add("-ss");args.Add(F(Math.Min(pos,Math.Max(0,m.Duration-Math.Max(m.FramePeriod,0.06)))));}
        args.AddRange(Source(m.Source));
        args.AddRange(["-map","0:v:0","-frames:v","1","-an","-vf","scale=w='min(950,iw)':h='min(720,ih)':force_original_aspect_ratio=decrease","-f","image2pipe","-c:v","png","pipe:1"]);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var bytes=await Run(Engine.Ffmpeg,args,timeout.Token).ConfigureAwait(false);
        if(bytes.Length==0)throw new InvalidDataException(L.T("На этой позиции нет кадра.","No frame at this position."));
        using var stream=new MemoryStream(bytes);using var image=Image.FromStream(stream);return new Bitmap(image);
    }
    internal static Rectangle PixelCrop(EditInfo m,RectangleF norm)
    {
        int x=Math.Clamp((int)Math.Round(norm.Left*m.Width),0,m.Width-1),y=Math.Clamp((int)Math.Round(norm.Top*m.Height),0,m.Height-1);
        int right=Math.Clamp((int)Math.Round(norm.Right*m.Width),x+1,m.Width),bottom=Math.Clamp((int)Math.Round(norm.Bottom*m.Height),y+1,m.Height);
        return Rectangle.FromLTRB(x,y,right,bottom);
    }
    internal static (string Extension,string Encoder,bool Lossy) AudioTarget(string source)=>Engine.Ext(source) switch{
        "mp3"=>(".mp3","libmp3lame",true),"m4a" or "m4b"=>(".m4a","aac",true),"aac"=>(".aac","aac",true),
        "flac"=>(".flac","flac",false),"ogg" or "oga"=>(".ogg","libvorbis",true),"opus"=>(".opus","libopus",true),
        "aif" or "aiff" or "aifc"=>(".aiff","pcm_s16be",false),_=>(".wav","pcm_s16le",false)
    };
    internal static async Task<string> Save(EditInfo m,RectangleF selection,double from,double to,string? outputFolder,int crf,int bitrate,CancellationToken ct,int gainPercent=100)
    {
        var r=PixelCrop(m,selection);
        if(m.Timed && (!double.IsFinite(from)||!double.IsFinite(to)||from<0||to>m.Duration+0.001||from>=to))throw new InvalidDataException(L.T("Проверь границы фрагмента.","Check the selected time range."));
        string folder=string.IsNullOrWhiteSpace(outputFolder)?Path.GetDirectoryName(m.Source)!:Path.GetFullPath(outputFolder);
        if(!Directory.Exists(folder))throw new DirectoryNotFoundException(L.T("Папка сохранения не найдена.","Output folder not found."));
        var audioFormat=AudioTarget(m.Source);string ext=m.AudioOnly?audioFormat.Extension:m.Timed?".mp4":".png", basename=Path.GetFileNameWithoutExtension(m.Source)+"_edited", tmp=Path.Combine(folder,".ct-"+Guid.NewGuid().ToString("N")+ext);
        var args=new List<string>{"-hide_banner","-v","error","-nostdin","-n"};
        if(m.Timed&&from>0)args.AddRange(["-ss",F(from)]);
        args.AddRange(Source(m.Source));args.AddRange(["-map",m.AudioOnly?"0:a:0":"0:v:0"]);
        string crop=$"crop={r.Width}:{r.Height}:{r.X}:{r.Y}:exact=1";
        if(m.AudioOnly){
            args.AddRange(["-t",F(to-from),"-vn","-sn","-dn","-c:a",audioFormat.Encoder]);
            if(audioFormat.Lossy&&audioFormat.Encoder!="libvorbis")args.AddRange(["-b:a",Math.Clamp(bitrate<=0?192:bitrate,48,320)+"k"]);
            if(audioFormat.Encoder=="libvorbis")args.AddRange(["-q:a","5"]);
            if(audioFormat.Extension==".m4a")args.AddRange(["-movflags","+faststart"]);
        }
        else if(m.Timed)args.AddRange(["-t",F(to-from),"-map","0:a?","-vf",crop+",pad=ceil(iw/2)*2:ceil(ih/2)*2","-c:v","libx264","-preset","fast","-crf",Math.Clamp(crf<=0?22:crf,0,51).ToString(),"-pix_fmt","yuv420p","-c:a","aac","-b:a",Math.Clamp(bitrate<=0?192:bitrate,48,512)+"k","-movflags","+faststart","-map_chapters","-1"]);
        else args.AddRange(["-vf",crop,"-frames:v","1","-an","-c:v","png","-update","1"]);
        if(m.HasAudio&&gainPercent!=100)args.AddRange(["-filter:a","volume="+F(Math.Clamp(gainPercent,0,400)/100d)+":precision=fixed"]);
        if(!m.AudioOnly)args.AddRange(["-metadata:s:v:0","rotate=0"]);
        args.Add(tmp);
        try
        {
            await Run(Engine.Ffmpeg,args,ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
            if(!File.Exists(tmp)||new FileInfo(tmp).Length==0)throw new IOException(L.T("Результат пуст.","The output was empty."));
            for(int i=0;;i++)
            {
                ct.ThrowIfCancellationRequested();string dest=Path.Combine(folder,basename+(i==0?"":" ("+(i+1)+")")+ext);
                try{File.Move(tmp,dest,false);return dest;}catch(IOException)when(File.Exists(dest)){}
            }
        }
        finally{try {if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}}
    }
}

internal sealed class CropSurface : Control
{
    internal RectangleF Selection{get;private set;}=new(0,0,1,1);
    internal event Action? Edited;
    internal Color Accent=Color.FromArgb(241,70,85);
    EditInfo? info;Bitmap? frame;
    enum Grip{None,Draw,Move,NW,NE,SW,SE}
    Grip drag;PointF anchor;RectangleF initial;
    internal CropSurface(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(22,24,29);Cursor=Cursors.Cross;}
    internal void Bind(EditInfo m){info=m;ResetCrop();}
    internal void Frame(Bitmap b){var last=frame;frame=b;last?.Dispose();Invalidate();}
    internal void ResetCrop(){Selection=new(0,0,1,1);Invalidate();Edited?.Invoke();}
    protected override void Dispose(bool disposing){if(disposing)frame?.Dispose();base.Dispose(disposing);}
    RectangleF Fit
    {
        get{float maxW=Math.Max(1,Width-24),maxH=Math.Max(1,Height-24);var ratio=(float)(info?.DisplayAspect??1.0);
            float w=Math.Min(maxW,maxH*ratio),h=w/ratio;return new((Width-w)/2,(Height-h)/2,w,h);}
    }
    RectangleF Box{get{var f=Fit;return new(f.X+Selection.X*f.Width,f.Y+Selection.Y*f.Height,f.Width*Selection.Width,f.Height*Selection.Height);}}
    PointF Unit(Point p){var f=Fit;return new(Math.Clamp((p.X-f.Left)/f.Width,0,1),Math.Clamp((p.Y-f.Top)/f.Height,0,1));}
    Grip Hit(Point p){var r=Box;foreach(var (g,x,y) in new[]{(Grip.NW,r.Left,r.Top),(Grip.NE,r.Right,r.Top),(Grip.SW,r.Left,r.Bottom),(Grip.SE,r.Right,r.Bottom)})if(Math.Abs(p.X-x)<=9 && Math.Abs(p.Y-y)<=9)return g;return r.Contains(p)&&Selection.Width*Selection.Height<0.99999f?Grip.Move:Grip.Draw;}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);if(frame==null)return;
        var g=e.Graphics;var f=Fit;g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(frame,f);
        var r=Box;using var shade=new SolidBrush(Color.FromArgb(152,0,0,0));using var region=new Region(f);region.Exclude(r);g.FillRegion(shade,region);
        using var pen=new Pen(Accent,2);g.DrawRectangle(pen,r.X,r.Y,r.Width,r.Height);
        using var grid=new Pen(Color.FromArgb(115,255,255,255),1);
        if(drag!=Grip.None)for(int i=1;i<=2;i++){g.DrawLine(grid,r.Left+r.Width*i/3,r.Top,r.Left+r.Width*i/3,r.Bottom);g.DrawLine(grid,r.Left,r.Top+r.Height*i/3,r.Right,r.Top+r.Height*i/3);}
        using var grip=new SolidBrush(Color.White);
        foreach(float x in new[]{r.Left,r.Right})foreach(float y in new[]{r.Top,r.Bottom}){g.FillRectangle(grip,x-3,y-3,6,6);g.DrawRectangle(pen,x-3,y-3,6,6);}
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||info==null||frame==null||!RectangleF.Inflate(Fit,6,6).Contains(e.Location))return;
        Focus();drag=(ModifierKeys&Keys.Shift)!=0?Grip.Draw:Hit(e.Location);anchor=Unit(e.Location);initial=Selection;Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);if(info==null)return;
        if(drag==Grip.None){Cursor=Hit(e.Location) switch{Grip.NW or Grip.SE=>Cursors.SizeNWSE,Grip.NE or Grip.SW=>Cursors.SizeNESW,Grip.Move=>Cursors.SizeAll,_=>Cursors.Cross};return;}
        var p=Unit(e.Location);float l,t,r,b;var f=Fit;
        if(drag==Grip.Move)Selection=new(Math.Clamp(initial.X+p.X-anchor.X,0,1-initial.Width),Math.Clamp(initial.Y+p.Y-anchor.Y,0,1-initial.Height),initial.Width,initial.Height);
        else
        {
            float ax=drag switch{Grip.NW or Grip.SW=>initial.Right,Grip.NE or Grip.SE=>initial.Left,_=>anchor.X};
            float ay=drag switch{Grip.NW or Grip.NE=>initial.Bottom,Grip.SW or Grip.SE=>initial.Top,_=>anchor.Y};
            l=Math.Min(ax,p.X);r=Math.Max(ax,p.X);t=Math.Min(ay,p.Y);b=Math.Max(ay,p.Y);
            if((r-l)*f.Width<3||(b-t)*f.Height<3)return;
            Selection=RectangleF.FromLTRB(l,t,r,b);
        }
        Invalidate();Edited?.Invoke();
    }
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left){drag=Grip.None;Capture=false;Invalidate();}}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)drag=Grip.None;}
}

internal sealed class CutTimeline : Control
{
    internal double Start{get;private set;}=0;
    internal double End{get;private set;}=1;
    internal double Position{get;private set;}
    double length=1,step=.04;int grip;internal Color Accent=Color.FromArgb(241,70,85);
    internal event Action? Changed;
    internal CutTimeline(){DoubleBuffered=true;ResizeRedraw=true;TabStop=true;AccessibleName=L.T("Шкала времени","Timeline");}
    internal void Bind(EditInfo m){length=End=m.Duration;step=Math.Min(length,Math.Max(.001,m.FramePeriod));Start=Position=0;Invalidate();}
    internal void Mark(bool cutIn){if(cutIn)Start=Math.Min(Position,End-step);else End=Math.Max(Position,Start+step);Invalidate();Changed?.Invoke();}
    internal void Seek(double value,bool notify=true){Position=Math.Clamp(value,0,length);Invalidate();if(notify)Changed?.Invoke();}
    int Px(double t)=>12+(int)Math.Round(Math.Max(1,Width-24)*t/length);
    double At(int x)=>Math.Clamp((x-12.0)/Math.Max(1,Width-24),0,1)*length;
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;int y=Height/2+3;
        using var rail=new SolidBrush(Color.FromArgb(100,128,130,143));using var active=new SolidBrush(Accent);using var p=new Pen(ForeColor,2);
        g.FillRectangle(rail,12,y-3,Math.Max(1,Width-24),6);g.FillRectangle(active,Px(Start),y-3,Math.Max(1,Px(End)-Px(Start)),6);
        foreach(int x in new[]{Px(Start),Px(End)}){g.FillRectangle(active,x-4,y-6,8,14);g.DrawLine(p,x,y-2,x,y+3);}
        int now=Px(Position);g.DrawLine(p,now,2,now,y+9);using var marker=new SolidBrush(ForeColor);g.FillPolygon(marker,new Point[]{new Point(now-4,2),new Point(now+4,2),new Point(now,8)});
        if(Focused)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ForeColor,BackColor);
    }
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();Capture=true;grip=e.Y>Height/2-5&&Math.Abs(e.X-Px(Start))<=8?1:e.Y>Height/2-5&&Math.Abs(e.X-Px(End))<=8?2:3;Adjust(At(e.X));}
    void Adjust(double t){if(grip==1)Position=Start=Math.Clamp(t,0,Math.Max(0,End-step));else if(grip==2)Position=End=Math.Clamp(t,Math.Min(length,Start+step),length);else Position=t;Invalidate();Changed?.Invoke();}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture&&grip!=0)Adjust(At(e.X));}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button==MouseButtons.Left){grip=0;Capture=false;}}
    protected override bool IsInputKey(Keys keyData)=>(keyData&Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Home or Keys.End || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);switch(e.KeyCode){case Keys.Left:Seek(Position-step);break;case Keys.Right:Seek(Position+step);break;case Keys.Home:Seek(Start);break;case Keys.End:Seek(End);break;case Keys.I:Mark(true);break;case Keys.O:Mark(false);break;default:return;}e.Handled=true;}
}
internal sealed class AudioSurface : Control
{
    internal Color Accent=Color.IndianRed, Surface=Color.FromArgb(38,41,49), Ink=Color.White, Sub=Color.Gray;
    int peak;
    internal int Peak{get=>peak;set{value=Math.Clamp(value,0,100);if(peak!=value){peak=value;Invalidate();}}}
    internal AudioSurface(){DoubleBuffered=true;ResizeRedraw=true;}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        var box=new RectangleF(12,12,Math.Max(1,Width-24),Math.Max(1,Height-24));Skin.Fill(g,box,15,Surface);
        using var title=new Font("Segoe UI",18,FontStyle.Bold);using var small=new Font("Segoe UI",10);
        float y=Height/2f;
        Skin.Text(g,L.T("АУДИОРЕДАКТОР","AUDIO EDITOR"),title,new RectangleF(0,y-80,Width,34),Ink,true);
        Skin.Text(g,L.T("Обрезка и громкость","Trim and volume"),small,new RectangleF(0,y-42,Width,25),Sub,true);
        float track=Math.Min(Width-50,340),x=(Width-track)/2;int bars=25;
        for(int i=0;i<bars;i++){float bw=track/bars-3;float h=24;var color=i<Math.Ceiling(Peak*bars/100d)?(i>21?Color.Orange:Accent):Skin.Mix(Surface,Sub,.24f);Skin.Fill(g,new RectangleF(x+i*track/bars,y+2,bw,h),3,color);}
        Skin.Text(g,L.T("Уровень воспроизведения","Playback level"),small,new RectangleF(0,y+36,Width,25),Sub,true);
    }
}
internal sealed class MediaEditor : Form
{
    readonly WheelPrefs prefs;
    readonly string source;
    readonly CropSurface canvas=new();
    readonly CutTimeline timeline=new();readonly AudioSurface audioSurface=new();readonly FlickSlider gain;readonly Label gainValue=new();readonly TableLayoutPanel gainRow=new(){Dock=DockStyle.Fill,Margin=Padding.Empty};int gainPercent=100;
    readonly Label title=new(),meta=new(),hint=new(),status=new();
    readonly System.Windows.Forms.Timer debounce=new(){Interval=95};
    readonly CancellationTokenSource lifetime=new();CancellationTokenSource? still,export,playback;
    readonly FlowLayoutPanel actions=new(){Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
    readonly Panel timing=new(){Dock=DockStyle.Fill};
    readonly Button save,reset,play,markIn,markOut;
    readonly Color fg,sub,bg,card,accent;
    readonly ToolTip tips=new();
    EditInfo? media;bool ready,working;long lastPreviewAudioBytes;
    public static bool CanEdit(string input)=>EditIO.Eligible(input);
    public static void Open(string input,WheelPrefs prefs){var form=new MediaEditor(input,prefs);form.Show();form.Activate();}
    public MediaEditor(string input,WheelPrefs p)
    {
        prefs=p;source=input;
        bg=p.Light?Color.FromArgb(241,243,246):Color.FromArgb(23,25,31);
        card=p.Light?Color.White:Color.FromArgb(38,41,49);
        fg=p.Light?Color.FromArgb(23,27,36):Color.FromArgb(237,240,245);
        sub=p.Light?Color.FromArgb(72,78,90):Color.FromArgb(176,183,195);
        accent=Color.FromArgb(255,Color.FromArgb(p.Accent));
        Text=L.T("Редактор","Media editor")+" · Flick"; BackColor=bg;ForeColor=fg;Font=new Font("Segoe UI",9);
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        FormBorderStyle=FormBorderStyle.None;Padding=new Padding(7);StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(490,390);ClientSize=new Size(675,527);MaximizedBounds=Screen.FromPoint(Cursor.Position).WorkingArea;KeyPreview=true;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7,Margin=new Padding(0),Padding=new Padding(3),BackColor=bg};
        layout.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(var (type,val) in new[]{(SizeType.Absolute,40),(SizeType.Absolute,27),(SizeType.Percent,100),(SizeType.Absolute,55),(SizeType.Absolute,0),(SizeType.Absolute,26),(SizeType.Absolute,45)})layout.RowStyles.Add(new(type,val));
        Controls.Add(layout);
        var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
        head.ColumnStyles.Add(new(SizeType.Percent,100));head.ColumnStyles.Add(new(SizeType.Absolute,40));head.ColumnStyles.Add(new(SizeType.Absolute,40));
        title.Text=Text;title.Dock=DockStyle.Fill;title.Font=new Font(Font,FontStyle.Bold);title.TextAlign=ContentAlignment.MiddleLeft;title.AutoEllipsis=true;title.Margin=new Padding(7,0,0,0);
        title.MouseDown+=(_,e)=>{if(e.Button==MouseButtons.Left&&e.Clicks==1){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};title.DoubleClick+=(_,_)=>MaximizeToggle();
        var maximize=Btn("□",(_,_)=>MaximizeToggle());maximize.AccessibleName=L.T("Развернуть или восстановить","Maximize or restore");
        var close=Btn("×",(_,_)=>Close());close.AccessibleName=L.T("Закрыть","Close");head.Controls.Add(title,0,0);head.Controls.Add(maximize,1,0);head.Controls.Add(close,2,0);
        meta.Text=Path.GetFileName(source);meta.AutoEllipsis=true;meta.Dock=DockStyle.Fill;meta.TextAlign=ContentAlignment.MiddleLeft;meta.ForeColor=sub;meta.Margin=new Padding(7,0,3,0);
        canvas.Dock=DockStyle.Fill;canvas.Accent=accent;canvas.Edited+=UpdateDetails;canvas.AccessibleName=L.T("Рамка кадрирования","Crop preview");
        audioSurface.Dock=DockStyle.Fill;audioSurface.BackColor=bg;audioSurface.Visible=false;audioSurface.Accent=accent;audioSurface.Surface=card;audioSurface.Ink=fg;audioSurface.Sub=sub;
        var previewHost=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};previewHost.Controls.Add(canvas);previewHost.Controls.Add(audioSurface);
        gainRow.ColumnCount=4;gainRow.RowCount=1;gainRow.BackColor=card;gainRow.Padding=new Padding(8,2,7,2);
        foreach(var (type,val) in new[]{(SizeType.Absolute,110),(SizeType.Percent,100),(SizeType.Absolute,55),(SizeType.Absolute,60)})gainRow.ColumnStyles.Add(new(type,val));
        var gainLabel=new Label{Text=L.T("Громкость","Volume"),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=fg,Margin=Padding.Empty};
        gain=new FlickSlider(0,400,100,accent,Skin.Mix(card,sub,.32f),p.Light?fg:Color.White){Dock=DockStyle.Fill,BackColor=card,Margin=Padding.Empty,AccessibleName=L.T("Громкость","Volume")};
        gainValue.Text="100%";gainValue.Dock=DockStyle.Fill;gainValue.ForeColor=accent;gainValue.TextAlign=ContentAlignment.MiddleCenter;gainValue.Margin=Padding.Empty;
        var resetGain=Btn("100%",(_,_)=>gain.Value=100);resetGain.Dock=DockStyle.Fill;resetGain.AccessibleName=L.T("Сбросить громкость","Reset volume");
        gain.ValueChanged+=(_,_)=>{Volatile.Write(ref gainPercent,gain.Value);gainValue.Text=gain.Value+"%";};
        gainRow.Controls.Add(gainLabel,0,0);gainRow.Controls.Add(gain,1,0);gainRow.Controls.Add(gainValue,2,0);gainRow.Controls.Add(resetGain,3,0);gainRow.Visible=false;
        tips.SetToolTip(gain,L.T("0–400%. Высокое усиление может исказить громкий звук. Применяется и к предпросмотру, и к сохранённой копии.","0–400%. High gain can distort loud audio. Applies to preview and export."));
        timeline.Dock=DockStyle.Bottom;timeline.Height=30;timeline.Accent=accent;timeline.ForeColor=fg;timeline.Changed+=()=>{if(!ready||working)return;StopPlayback();still?.Cancel();debounce.Stop();if(media?.AudioOnly!=true)debounce.Start();UpdateDetails();};
        var marks=new FlowLayoutPanel{Dock=DockStyle.Top,Height=26,FlowDirection=FlowDirection.LeftToRight,WrapContents=false};
        play=Btn("▶",async (_,_)=>await PlayOrPause());play.AccessibleName=L.T("Воспроизвести предпросмотр","Play preview");play.Size=new(40,24);
        markIn=Btn(L.T("Начало  [I]","Set in  [I]"),(_,_)=>timeline.Mark(true));markOut=Btn(L.T("Конец  [O]","Set out  [O]"),(_,_)=>timeline.Mark(false));
        markIn.Size=markOut.Size=new(90,24);foreach(var b in new[]{play,markIn,markOut}){b.Margin=new Padding(0,0,4,0);marks.Controls.Add(b);}
        hint.ForeColor=sub;hint.TextAlign=ContentAlignment.MiddleLeft;hint.AutoSize=true;hint.Margin=new Padding(4,3,0,0);marks.Controls.Add(hint);
        timing.Controls.Add(timeline);timing.Controls.Add(marks);timing.Visible=false;
        status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;status.ForeColor=sub;
        status.Text=L.T("Открываю файл…","Opening file…");status.Margin=new Padding(5,0,4,0);
        save=Btn(L.T("Сохранить копию","Save a copy"),async (_,_)=>{if(working){export?.Cancel();return;}await SaveCopy();});save.Size=new(156,34);save.BackColor=accent;save.ForeColor=accent.GetBrightness()>.53?Color.FromArgb(15,20,25):Color.White;save.Enabled=false;
        reset=Btn(L.T("Сбросить рамку","Reset crop"),(_,_)=>canvas.ResetCrop());reset.Size=new(122,34);reset.Enabled=false;
        actions.Controls.Add(save);actions.Controls.Add(reset);
        layout.Controls.Add(head,0,0);layout.Controls.Add(meta,0,1);layout.Controls.Add(previewHost,0,2);layout.Controls.Add(timing,0,3);layout.Controls.Add(gainRow,0,4);layout.Controls.Add(status,0,5);layout.Controls.Add(actions,0,6);
        if(Engine.Kind(source) is not ("video" or "audio")&&Engine.Ext(source) is not ("gif" or "apng"))layout.RowStyles[3].Height=0;
        tips.SetToolTip(canvas,L.T("Тяни углы рамки или саму рамку. Shift + перетаскивание: новая рамка.","Drag corners or move the selection. Shift + drag draws a new crop."));
        tips.SetToolTip(timeline,L.T("Нижние ручки: начало и конец. Верхняя шкала: просмотр. Стрелки: один кадр.","Drag the lower handles to trim. Click above to scrub. Arrow keys step one frame."));
        tips.SetToolTip(play,play.AccessibleName);
        debounce.Tick+=async (_,_)=>{debounce.Stop();await RefreshFrame();};
        Shown+=async (_,_)=>await InitializeFile();
    }
    Button Btn(string text,EventHandler click){var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=card,ForeColor=fg,UseVisualStyleBackColor=false,Cursor=Cursors.Hand,Margin=new Padding(3),Padding=Padding.Empty,AutoSize=false};b.FlatAppearance.BorderSize=0;b.Click+=click;return b;}
    void MaximizeToggle(){if(WindowState==FormWindowState.Normal){MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=FormWindowState.Maximized;}else WindowState=FormWindowState.Normal;}
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x84&&WindowState==FormWindowState.Normal){var v=m.LParam.ToInt64();var p=PointToClient(new Point((short)(v&65535),(short)((v>>16)&65535)));
            bool l=p.X<8,r=p.X>=Width-8,t=p.Y<8,b=p.Y>=Height-8;
            int h=t&&l?13:t&&r?14:b&&l?16:b&&r?17:l?10:r?11:t?12:b?15:0;if(h!=0){m.Result=(IntPtr)h;return;}}
        base.WndProc(ref m);
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);using var edge=new Pen(card);e.Graphics.DrawRectangle(edge,0,0,Width-1,Height-1);}
    static string Clock(double t)=>TimeSpan.FromSeconds(Math.Max(0,t)).ToString(t>=3600?@"h\:mm\:ss\.ff":@"mm\:ss\.ff",CultureInfo.InvariantCulture);
    void UpdateDetails(){if(media==null)return;
        if(media.AudioOnly)meta.Text=Path.GetFileName(source)+"   ·   "+Clock(media.Duration)+"   →   "+EditIO.AudioTarget(source).Extension.TrimStart('.').ToUpperInvariant();
        else {var r=EditIO.PixelCrop(media,canvas.Selection);meta.Text=Path.GetFileName(source)+"   ·   "+media.Width+" × "+media.Height+"   →   "+r.Width+" × "+r.Height+(media.Timed?"   MP4":"   PNG");}
        hint.Text=media.Timed?Clock(timeline.Position)+"    ["+Clock(timeline.Start)+" – "+Clock(timeline.End)+"]":"";
        if(ready&&!working)status.Text=media.AudioOnly?L.T("Выбери фрагмент и отрегулируй громкость.","Choose a range and adjust volume."):media.Timed?L.T("Тяни углы кадра и границы фрагмента.","Drag crop corners and trim handles."):L.T("Обведи нужную область или потяни за угол рамки.","Draw a crop or drag a corner of the frame.");}
    async Task InitializeFile()
    {
        try{media=await EditIO.Inspect(source,lifetime.Token);if(IsDisposed)return;
            if(media.HasAudio){gainRow.Visible=true;((TableLayoutPanel)gainRow.Parent!).RowStyles[4].Height=44;}
            if(media.AudioOnly){canvas.Visible=false;audioSurface.Visible=true;audioSurface.BringToFront();reset.Visible=false;ready=true;save.Enabled=true;}
            else canvas.Bind(media);
            if(media.Timed){timing.Visible=true;timeline.Bind(media);}
            if(!media.AudioOnly)await RefreshFrame();if(IsDisposed||!ready)return;UpdateDetails();
        }catch(OperationCanceledException){if(!lifetime.IsCancellationRequested)status.Text=L.T("Чтение заняло слишком много времени.","Reading the file timed out.");}catch(Exception ex){Report(ex);}
    }
    void Report(Exception ex){if(IsDisposed||Disposing)return;status.Text=L.T("Ошибка: ","Error: ")+ex.Message;tips.SetToolTip(status,status.Text);}
    async Task RefreshFrame()
    {
        if(media==null||IsDisposed||media.AudioOnly)return;
        still?.Cancel();using var job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);still=job;
        try{var b=await EditIO.Preview(media,media.Timed?timeline.Position:0,job.Token);
            if(IsDisposed||job.IsCancellationRequested){b.Dispose();return;}canvas.Frame(b);ready=true;save.Enabled=reset.Enabled=true;
        }catch(OperationCanceledException){if(!job.IsCancellationRequested&&!IsDisposed)status.Text=L.T("Кадр не успел загрузиться.","Preview timed out.");}catch(Exception ex){if(!job.IsCancellationRequested)Report(ex);}
        finally{if(still==job)still=null;}
    }
    void StopPlayback(){playback?.Cancel();if(!IsDisposed)play.Text="▶";}
    async Task PlayOrPause()
    {
        if(media==null||!media.Timed||!ready||working)return;
        if(playback!=null){StopPlayback();return;}
        double t=timeline.Position;if(t<timeline.Start||t>=timeline.End-media.FramePeriod)t=timeline.Start;
        double clipEnd=timeline.End;lastPreviewAudioBytes=0;still?.Cancel();debounce.Stop();using var job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);playback=job;play.Text="■";
        try{
            if(media.AudioOnly){await PlayAudioOnly(media,t,clipEnd,job.Token);return;}
            int w=(int)Math.Clamp(Math.Round(Math.Min(640,360*media.DisplayAspect)),2,640),h=(int)Math.Clamp(Math.Round(w/media.DisplayAspect),2,360);
            var start=new ProcessStartInfo(Engine.Ffmpeg!){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var a in new[]{"-hide_banner","-v","error","-nostdin","-ss",t.ToString("0.######",CultureInfo.InvariantCulture)}.Concat(EditIO.Source(media.Source)).Concat(new[]{"-t",(timeline.End-t).ToString("0.######",CultureInfo.InvariantCulture),"-map","0:v:0","-an","-vf",$"fps=12,scale={w}:{h}","-c:v","rawvideo","-pix_fmt","bgra","-f","rawvideo","pipe:1"}))start.ArgumentList.Add(a);
            using var proc=Process.Start(start)!;using var reg=job.Token.Register(()=>{try{if(!proc.HasExited)proc.Kill(true);}catch{}});
            var err=proc.StandardError.ReadToEndAsync();byte[] buf=new byte[w*h*4];var elapsed=new Stopwatch();int index=0;
            using var sound=media.HasAudio?new PreviewAudio{GainProvider=()=>Volatile.Read(ref gainPercent)}:null;
            using var audioStop=CancellationTokenSource.CreateLinkedTokenSource(job.Token);Task? soundTask=null;
            try{while(!job.IsCancellationRequested){int n=0;while(n<buf.Length){int got=await proc.StandardOutput.BaseStream.ReadAsync(buf.AsMemory(n),job.Token);if(got==0)break;n+=got;}if(n!=buf.Length)break;
                if(!elapsed.IsRunning){
                    if(sound!=null){soundTask=Task.Run(()=>sound.Run(media.Source,t,clipEnd-t,audioStop.Token));try{await sound.Ready.WaitAsync(TimeSpan.FromSeconds(4),job.Token);}catch(TimeoutException){audioStop.Cancel();}}
                    elapsed.Start();
                }
                var wait=index/12d-elapsed.Elapsed.TotalSeconds;if(wait>0)await Task.Delay(TimeSpan.FromSeconds(wait),job.Token);
                if(job.IsCancellationRequested||IsDisposed)break;
                var frame=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var bits=frame.LockBits(new(0,0,w,h),System.Drawing.Imaging.ImageLockMode.WriteOnly,frame.PixelFormat);
                try{Marshal.Copy(buf,0,bits.Scan0,buf.Length);}finally{frame.UnlockBits(bits);}
                canvas.Frame(frame);timeline.Seek(Math.Min(timeline.End,t+index++/12d),false);UpdateDetails();
                            }
                if(!job.IsCancellationRequested && elapsed.IsRunning){
                    var remaining=timeline.End-t-elapsed.Elapsed.TotalSeconds;
                    if(remaining>0 && remaining<0.3)await Task.Delay(TimeSpan.FromSeconds(remaining),job.Token);
                    timeline.Seek(clipEnd,false);UpdateDetails();
                    if(soundTask!=null)try{await soundTask.WaitAsync(TimeSpan.FromMilliseconds(250),job.Token);}catch(TimeoutException){}
                }
            }finally{audioStop.Cancel();if(soundTask!=null)await soundTask;lastPreviewAudioBytes=sound?.BytesQueued??0;try{if(!proc.HasExited)proc.Kill(true);}catch{}await proc.WaitForExitAsync();await err;}
            if(!job.IsCancellationRequested && sound?.Error is string audioError)Report(new IOException(L.T("Не удалось воспроизвести звук: ","Could not play audio: ")+audioError));
        }catch(OperationCanceledException){}catch(Exception ex){if(!job.IsCancellationRequested)Report(ex);}
        finally{if(playback==job)playback=null;if(!IsDisposed)play.Text="▶";}
    }
    async Task PlayAudioOnly(EditInfo info,double start,double end,CancellationToken token)
    {
        using var sound=new PreviewAudio{GainProvider=()=>Volatile.Read(ref gainPercent)};
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(token);
        var task=Task.Run(()=>sound.Run(info.Source,start,end-start,stop.Token));
        try{
            bool active=await sound.Ready.WaitAsync(TimeSpan.FromSeconds(4),token);
            if(active){
                var timer=Stopwatch.StartNew();
                while(!task.IsCompleted){await Task.Delay(30,token);if(IsDisposed)break;audioSurface.Peak=sound.Peak;timeline.Seek(Math.Min(end,start+timer.Elapsed.TotalSeconds),false);UpdateDetails();}
            }
            await task;if(!token.IsCancellationRequested&&!IsDisposed){timeline.Seek(end,false);UpdateDetails();if(sound.Error is string message)Report(new IOException(message));}
        }finally{stop.Cancel();await task;lastPreviewAudioBytes=sound.BytesQueued;if(!IsDisposed)audioSurface.Peak=0;}
    }
    internal static bool AudioUiSelfTest(string source,string silent,string output)
    {
        bool passed=false;
        var playbackChecks=new List<object>();
        var log=new List<string>();
        foreach(var input in new[]{source,silent})
        {
            using var form=new MediaEditor(input,new WheelPrefs()){ShowInTaskbar=false,Opacity=0};
            form.Shown+=async (_,_)=>{
                try{
                    var deadline=DateTime.UtcNow.AddSeconds(15);
                    while(!form.ready&&DateTime.UtcNow<deadline)await Task.Delay(50);
                    if(!form.ready)throw new IOException("Preview did not initialize: "+form.status.Text);
                    form.timeline.Seek(.2,false);
                    var job=form.PlayOrPause();
                    await Task.Delay(450);
                    if(form.timeline.Position<=.2)throw new IOException("Timeline did not advance");
                    form.StopPlayback();await job.WaitAsync(TimeSpan.FromSeconds(4));
                    long paused=form.lastPreviewAudioBytes;
                    form.timeline.Seek(.5,false);
                    await form.PlayOrPause().WaitAsync(TimeSpan.FromSeconds(8));
                    long full=form.lastPreviewAudioBytes;
                    bool audioExpected=input==source;
                    bool ok=(audioExpected?paused>0&&full>0:paused==0&&full==0)&&Math.Abs(form.timeline.Position-form.timeline.End)<.1&&form.playback==null;
                    playbackChecks.Add(new{audioExpected,paused,full,position=form.timeline.Position,end=form.timeline.End,ok});
                    if(!ok)throw new IOException("Preview playback validation failed");
                }catch(Exception ex){log.Add(ex.ToString());}
                finally{form.Close();}
            };
            Application.Run(form);
        }
        passed=log.Count==0&&playbackChecks.Count==2;
        File.WriteAllText(output,JsonSerializer.Serialize(new{passed,playbackChecks,log}));
        return passed;
    }
    internal static bool GainUiSelfTest(string video,string audio,string output)
    {
        Directory.CreateDirectory(output);
        var checks=new List<object>();var errors=new List<string>();
        foreach(var input in new[]{video,audio})
        {
            var dest=Path.Combine(output,Engine.Kind(input));Directory.CreateDirectory(dest);
            var prefs=new WheelPrefs{OutputDirectory=dest};prefs.Normalize();
            using var form=new MediaEditor(input,prefs){ShowInTaskbar=false,Opacity=0};
            form.Shown+=async (_,_)=>{
                try{
                    var deadline=DateTime.UtcNow.AddSeconds(15);
                    while(!form.ready&&DateTime.UtcNow<deadline)await Task.Delay(50);
                    if(!form.ready||!form.gainRow.Visible||form.gain.Value!=100)throw new IOException("Gain controls unavailable: "+form.status.Text);
                    if(!Gesture.ChoicesFor([input],prefs,1).Contains("edit")||!Gesture.ChoicesFor([input],prefs,2).Contains("edit"))throw new IOException("Edit radial action missing");
                    var before=System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(input));
                    form.timeline.Seek(.25,false);form.timeline.Mark(true);form.timeline.Seek(1.25,false);form.timeline.Mark(false);form.timeline.Seek(.25,false);
                    form.gain.Value=200;
                    if(form.gainValue.Text!="200%"||form.gainPercent!=200)throw new IOException("Gain slider did not apply");
                    form.PerformLayout();using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dest,"editor.png"));}
                    var playTask=form.PlayOrPause();
                    for(int i=0;i<30&&form.timeline.Position<.45&&!playTask.IsCompleted;i++)await Task.Delay(50);
                    if(form.timeline.Position<.45)throw new IOException("Playback did not advance");
                    form.gain.Value=0;await Task.Delay(180);form.gain.Value=200;
                    form.StopPlayback();await playTask.WaitAsync(TimeSpan.FromSeconds(4));
                    if(form.lastPreviewAudioBytes==0)throw new IOException("Preview returned no audio");
                    await form.SaveCopy();
                    string ext=form.media!.AudioOnly?EditIO.AudioTarget(input).Extension:".mp4";
                    var saved=Directory.GetFiles(dest,"*_edited"+ext).Single();
                    var result=await EditIO.Inspect(saved,CancellationToken.None);
                    double rmsSource=await FeatureTests.Rms(input,.3,.5),rmsOutput=await FeatureTests.Rms(saved,.05,.5),ratio=rmsOutput/rmsSource;
                    var zero=await EditIO.Save(form.media,new RectangleF(0,0,1,1),.25,1.25,dest,22,192,CancellationToken.None,0);
                    double mute=await FeatureTests.Rms(zero,.05,.5);
                    bool unchanged=before.SequenceEqual(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(input)));
                    bool ok=result.AudioOnly==form.media.AudioOnly&&result.HasAudio&&Math.Abs(result.Duration-1)<.12&&ratio>1.8&&ratio<2.2&&mute<1&&unchanged;
                    checks.Add(new{kind=Engine.Kind(input),ratio,mute,result.Duration,unchanged,preview=form.lastPreviewAudioBytes,saved,ok});
                    if(!ok)throw new IOException("Gain export validation failed");
                }catch(Exception ex){errors.Add(ex.ToString());}
                finally{form.Close();}
            };
            Application.Run(form);
        }
        byte[] clip=[0x10,0x27,0x00,0x80];PreviewAudio.ApplyGain(clip,4,400);
        bool clipOk=BitConverter.ToInt16(clip,0)==short.MaxValue&&BitConverter.ToInt16(clip,2)==short.MinValue;
        bool passed=clipOk&&errors.Count==0&&checks.Count==2;
        File.WriteAllText(Path.Combine(output,"gain-check.json"),JsonSerializer.Serialize(new{passed,clipOk,checks,errors}));
        return passed;
    }
    async Task SaveCopy()
    {
        if(media==null||!ready||working)return;StopPlayback();debounce.Stop();still?.Cancel();working=true;reset.Enabled=canvas.Enabled=timing.Enabled=gainRow.Enabled=false;save.Text=L.T("Отмена","Cancel");
        status.Text=L.T("Сохраняю новую копию…","Saving a new copy…");using var job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);export=job;
        try{var path=await EditIO.Save(media,canvas.Selection,timeline.Start,timeline.End,prefs.OutputDirectory,prefs.VideoCrf,prefs.AudioBitrate,job.Token,Volatile.Read(ref gainPercent));
            if(!IsDisposed){status.Text=L.T("Сохранено: ","Saved: ")+path;tips.SetToolTip(status,path);}
        }catch(OperationCanceledException){if(!IsDisposed)status.Text=L.T("Отменено. Оригинал не изменён.","Cancelled. Original unchanged.");}catch(Exception ex){Report(ex);}
        finally{export=null;working=false;if(!IsDisposed){save.Text=L.T("Сохранить копию","Save a copy");reset.Enabled=canvas.Enabled=timing.Enabled=gainRow.Enabled=true;}}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){if(working&&e.CloseReason==CloseReason.UserClosing&&MessageBox.Show(this,L.T("Отменить сохранение и закрыть редактор?","Cancel the export and close the editor?"),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes){e.Cancel=true;return;}debounce.Stop();lifetime.Cancel();base.OnFormClosing(e);}
    protected override void Dispose(bool disposing){if(disposing){lifetime.Cancel();debounce.Dispose();tips.Dispose();}base.Dispose(disposing);}
}
