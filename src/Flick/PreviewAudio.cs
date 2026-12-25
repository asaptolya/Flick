using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace ConverterTools;

// Streams decoded PCM to the Windows default playback device without an extra player or temporary media files.
internal sealed class PreviewAudio : IDisposable
{
    const int Rate=48000, Channels=2, Block=7680;
    const uint Done=1, Mapper=0xffffffff;
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format { public ushort tag,channels; public uint samples,bytes; public ushort align,bits,extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct Header { public IntPtr data; public uint length,recorded; public IntPtr user; public uint flags,loops; public IntPtr next,reserved; }
    [DllImport("winmm.dll")] static extern uint waveOutOpen(out IntPtr handle,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
    [DllImport("winmm.dll")] static extern uint waveOutPrepareHeader(IntPtr handle,IntPtr header,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutUnprepareHeader(IntPtr handle,IntPtr header,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutWrite(IntPtr handle,IntPtr header,uint size);
    [DllImport("winmm.dll")] static extern uint waveOutReset(IntPtr handle);
    [DllImport("winmm.dll")] static extern uint waveOutClose(IntPtr handle);
    [StructLayout(LayoutKind.Sequential)] struct Time { public uint type,value,extra; }
    [DllImport("winmm.dll")] static extern uint waveOutGetPosition(IntPtr handle,ref Time time,uint size);
    static readonly uint HeaderSize=(uint)Marshal.SizeOf<Header>();
    sealed class Buffer : IDisposable
    {
        public readonly IntPtr Data=Marshal.AllocHGlobal(Block), Ptr=Marshal.AllocHGlobal((int)HeaderSize);
        public bool Prepared,Queued;
        public Buffer(){Marshal.StructureToPtr(new Header{data=Data,length=Block},Ptr,false);}
        public bool Finished=>!Queued||(Marshal.PtrToStructure<Header>(Ptr).flags&Done)!=0;
        public void Dispose(){Marshal.FreeHGlobal(Ptr);Marshal.FreeHGlobal(Data);}
    }
    IntPtr device;
    readonly Buffer[] buffers=[new(),new(),new(),new()];
    readonly TaskCompletionSource<bool> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task<bool> Ready=>ready.Task;
    internal long BytesQueued{get;private set;}
    internal long BytesPlayed{get;private set;}
    internal string? Error{get;private set;}
    internal Func<int>? GainProvider{get;init;}
    int peak;
    internal int Peak=>Volatile.Read(ref peak);
    internal static int ApplyGain(byte[] pcm,int length,int percent){
        int factor=Math.Clamp(percent,0,400),maximum=0;
        for(int i=0;i+1<length;i+=2){
            int input=(short)(pcm[i]|(pcm[i+1]<<8));int amplified=Math.Clamp(input*factor/100,short.MinValue,short.MaxValue);
            pcm[i]=(byte)(amplified&255);pcm[i+1]=(byte)((amplified>>8)&255);
            maximum=Math.Max(maximum,Math.Abs(amplified));
        }
        return maximum*100/32768;
    }
    static void Check(uint code){if(code!=0)throw new IOException("Audio output error "+code);}
    internal static ProcessStartInfo Decoder(string path,double from,double length)
    {
        var start=new ProcessStartInfo(Engine.Ffmpeg!){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        string F(double n)=>n.ToString("0.######",CultureInfo.InvariantCulture);
        foreach(var arg in new[]{"-hide_banner","-v","error","-nostdin","-ss",F(from)}.Concat(EditIO.Source(path)).Concat(new[]{"-t",F(length),"-map","0:a:0","-vn","-sn","-dn","-af","aresample=async=1:first_pts=0","-ac",Channels.ToString(),"-ar",Rate.ToString(),"-c:a","pcm_s16le","-f","s16le","pipe:1"}))start.ArgumentList.Add(arg);
        return start;
    }
    internal async Task Run(string path,double from,double length,CancellationToken ct)
    {
        try
        {
            ct.ThrowIfCancellationRequested();
            var format=new Format{tag=1,channels=Channels,samples=Rate,bytes=Rate*Channels*2,align=Channels*2,bits=16};
            Check(waveOutOpen(out device,Mapper,ref format,IntPtr.Zero,IntPtr.Zero,0));
            using var proc=Process.Start(Decoder(path,from,length))!;
            using var stop=ct.Register(()=>{try{if(!proc.HasExited)proc.Kill(true);}catch{}});
            var err=proc.StandardError.ReadToEndAsync();
            var stream=proc.StandardOutput.BaseStream;
            byte[] pcm=new byte[Block];int i=0;
            try
            {
                while(!ct.IsCancellationRequested)
                {
                    int n=await stream.ReadAtLeastAsync(pcm,Block,false,ct).ConfigureAwait(false);
                    n-=n%(Channels*2);if(n==0)break;
                    var b=buffers[i++%buffers.Length];
                    while(!b.Finished)await Task.Delay(4,ct).ConfigureAwait(false);
                    if(b.Prepared){Check(waveOutUnprepareHeader(device,b.Ptr,HeaderSize));b.Prepared=false;}
                    Volatile.Write(ref peak,ApplyGain(pcm,n,GainProvider?.Invoke()??100));Marshal.Copy(pcm,0,b.Data,n);
                    Marshal.StructureToPtr(new Header{data=b.Data,length=(uint)n},b.Ptr,false);
                    Check(waveOutPrepareHeader(device,b.Ptr,HeaderSize));b.Prepared=true;
                    Check(waveOutWrite(device,b.Ptr,HeaderSize));b.Queued=true;BytesQueued+=n;
                    ready.TrySetResult(true);
                }
                await proc.WaitForExitAsync(ct).ConfigureAwait(false);
                if(proc.ExitCode!=0)throw new InvalidDataException((await err.ConfigureAwait(false)).Trim());
                while(buffers.Any(b=>!b.Finished))await Task.Delay(4,ct).ConfigureAwait(false);
                var time=new Time{type=4}; // TIME_BYTES
                if(waveOutGetPosition(device,ref time,(uint)Marshal.SizeOf<Time>())==0)
                    BytesPlayed=time.type==4?time.value:time.type==2?(long)time.value*Channels*2:time.type==1?(long)time.value*Rate*Channels*2/1000:0;
            }
            finally {try{if(!proc.HasExited)proc.Kill(true);}catch{}await proc.WaitForExitAsync().ConfigureAwait(false);await err.ConfigureAwait(false);}
        }
        catch(OperationCanceledException) when(ct.IsCancellationRequested){}
        catch(Exception ex){Error=ex.Message;}
        finally{ready.TrySetResult(false);Close();}
    }
    void Close()
    {
        if(device==IntPtr.Zero)return;
        waveOutReset(device);
        foreach(var b in buffers)if(b.Prepared){waveOutUnprepareHeader(device,b.Ptr,HeaderSize);b.Prepared=false;}
        waveOutClose(device);device=IntPtr.Zero;
    }
    public void Dispose(){Close();foreach(var b in buffers)b.Dispose();}
}
