using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

internal sealed class Target {
    public IntPtr Window;
    public uint Pid;
    public Rectangle Monitor, Region;
    public string Name;
    public override string ToString()=>Name;
    public bool IsWindow=>Window!=IntPtr.Zero;
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p,uint flags);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("combase.dll",CharSet=CharSet.Unicode)] static extern int WindowsCreateString(string s,int n,out IntPtr h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr h,ref Guid iid,out IFactory f);
    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFactory {
        void CreateForWindow(IntPtr hwnd,ref Guid iid,out IntPtr item);
        void CreateForMonitor(IntPtr monitor,ref Guid iid,out IntPtr item);
    }
    public GraphicsCaptureItem Open() {
        if (!GraphicsCaptureSession.IsSupported()) throw new Exception("当前 Windows 不支持图形捕获。");
        if(IsWindow) {
            GetWindowThreadProcessId(Window,out uint cur);
            if(cur==0 || cur!=Pid || !IsWindowVisible(Window))throw new Exception("所选窗口已关闭或已变化，请重新选择。");
            if(IsIconic(Window))throw new Exception("请先还原要录制的窗口。");
        } else if(!Monitor.Contains(Region) || Region.Width<16 || Region.Height<16 ||
                   System.Windows.Forms.Screen.FromPoint(Monitor.Location).Bounds!=Monitor)throw new Exception("显示器布局已改变，请重新选择范围。");
        const string type="Windows.Graphics.Capture.GraphicsCaptureItem";
        var factoryId=typeof(IFactory).GUID;
        var itemId=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        Marshal.ThrowExceptionForHR(WindowsCreateString(type,type.Length,out var key));
        IntPtr ptr=IntPtr.Zero;
        try {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(key,ref factoryId,out var f));
            if(IsWindow)f.CreateForWindow(Window,ref itemId,out ptr);
            else f.CreateForMonitor(MonitorFromPoint(Monitor.Location,0),ref itemId,out ptr);
            return (GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr);
        } finally { if(ptr!=IntPtr.Zero)Marshal.Release(ptr);WindowsDeleteString(key); }
    }
}

// Own the D3D device and copy only the requested rectangle into an encoder-owned surface.
internal sealed unsafe class GraphicsDevice : IDisposable {
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr a,int type,IntPtr soft,uint flags,IntPtr levels,uint count,uint sdk,out IntPtr dev,out int level,out IntPtr ctx);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr dev);
    [ComImport,Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAccess { void GetInterface(ref Guid iid,out IntPtr p); }
    [StructLayout(LayoutKind.Sequential)] struct Desc {public int w,h,mips,array,format,samples,quality,usage,bind,cpu,misc;}
    [StructLayout(LayoutKind.Sequential)] struct Box {public int x,y,z,right,bottom,back;}
    [StructLayout(LayoutKind.Sequential)] struct Mapped {public IntPtr Data;public int Pitch,Depth;}
    [ComImport,Guid("905A0FEF-BC53-11DF-8C49-001E4FC686DA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBytes { IntPtr GetBuffer(); }
    IntPtr dev,ctx,staging;
    public IDirect3DDevice Device;
    static IntPtr Fn(IntPtr p,int slot)=>Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),slot*IntPtr.Size);
    static void Free(ref IntPtr p){if(p!=IntPtr.Zero){Marshal.Release(p);p=IntPtr.Zero;}}
    public GraphicsDevice(){
        if(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out dev,out _,out ctx)<0)
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,5,IntPtr.Zero,32,IntPtr.Zero,0,7,out dev,out _,out ctx));
        var id=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
        IntPtr dx=IntPtr.Zero,p=IntPtr.Zero;
        try{
            var mt=new Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(ctx,ref mt,out var guard));
            try{ ((delegate* unmanaged[Stdcall]<IntPtr,int,int>)Fn(guard,5))(guard,1); }
            finally{Free(ref guard);}
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(dev,ref id,out dx));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dx,out p));
            Device=(IDirect3DDevice)Marshal.GetObjectForIUnknown(p);
        }catch{Dispose();throw;}finally{Free(ref dx);Free(ref p);}
    }
    public IBuffer Copy(IDirect3DSurface source,Rectangle r, IBuffer buffer) {
        var texId=new Guid("6F15AAF2-D208-4E89-9AB4-489535D34F9C");
        IntPtr src=IntPtr.Zero;
        try {
            ((IAccess)source).GetInterface(ref texId,out src);
            if(staging==IntPtr.Zero){
                var desc=new Desc{w=r.Width,h=r.Height,mips=1,array=1,format=87,samples=1,usage=3,cpu=0x20000};
                var create=(delegate* unmanaged[Stdcall]<IntPtr,Desc*,IntPtr,IntPtr*,int>)Fn(dev,5);
                IntPtr tex=IntPtr.Zero;
                Marshal.ThrowExceptionForHR(create(dev,&desc,IntPtr.Zero,&tex));
                staging=tex;
            }
            var box=new Box{x=r.Left,y=r.Top,right=r.Right,bottom=r.Bottom,back=1};
            var copy=(delegate* unmanaged[Stdcall]<IntPtr,IntPtr,int,int,int,int,IntPtr,int,Box*,void>)Fn(ctx,46);
            copy(ctx,staging,0,0,0,0,src,0,&box);
            int step=r.Width*4;
            uint size=checked((uint)(step*r.Height));
            if(buffer==null)buffer=new Windows.Storage.Streams.Buffer(size);
            buffer.Length=size;
            var ptr=(byte*)((IBytes)buffer).GetBuffer();
            Mapped map=default;
            var read=(delegate* unmanaged[Stdcall]<IntPtr,IntPtr,int,int,int,Mapped*,int>)Fn(ctx,14);
            Marshal.ThrowExceptionForHR(read(ctx,staging,0,1,0,&map));
            try{
                if(map.Pitch<step)throw new Exception("捕获行宽不匹配");
                // The Media Foundation BGRA byte-buffer input uses bottom-up DIB rows.
                for(int y=0;y<r.Height;y++)System.Buffer.MemoryCopy((byte*)map.Data+y*map.Pitch,ptr+(r.Height-1-y)*step,step,step);
            }finally{((delegate* unmanaged[Stdcall]<IntPtr,IntPtr,int,void>)Fn(ctx,15))(ctx,staging,0);}
            return buffer;
        } finally {Free(ref src);}
    }
    public void Dispose(){Free(ref staging);Device?.Dispose();Device=null;Free(ref ctx);Free(ref dev);}
}

internal sealed class Recorder {
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(uint period);
    [DllImport("winmm.dll")] static extern int timeEndPeriod(uint period);
    readonly System.Collections.Concurrent.ConcurrentQueue<IBuffer> recycled=new System.Collections.Concurrent.ConcurrentQueue<IBuffer>();
    public readonly Target Source;
    public readonly int Fps;
    public readonly string FileName;
    public readonly Stopwatch Clock=new Stopwatch();
    readonly int bitrate;
    readonly bool cursor;
    readonly ManualResetEventSlim stopping=new ManualResetEventSlim(false);
    readonly object gate=new object();
    GraphicsDevice gpu;
    Direct3D11CaptureFramePool pool;
    Direct3D11CaptureFrame frame;
    Rectangle crop;
    string failure;
    int width,height;
    long last=-1;
    public int Frames,Updates;
    public string Status="";
    public readonly TimeSpan Limit;
    public volatile bool TimedOut;
    public Recorder(Target source,string file,int fps,int mbps,bool showCursor,int minutes=0){
        if(minutes<0 || minutes>1440)throw new ArgumentOutOfRangeException(nameof(minutes));
        Limit=TimeSpan.FromMinutes(minutes);
        Source=source;FileName=file;Fps=fps;bitrate=mbps*1000000;cursor=showCursor;
    }
    public void Stop(){stopping.Set();}
    void Fail(string msg){failure=msg;Stop();}
    void NextFrame(){
        for(int i=0;i<3;i++){
            var next=pool.TryGetNextFrame();
            if(next==null) break;
            if(next.ContentSize.Width!=width || next.ContentSize.Height!=height){
                next.Dispose();Status="画面尺寸改变，已自动停止";Stop();return;
            }
            frame?.Dispose();frame=next;Updates++;
        }
    }
    void Requested(MediaStreamSource sender,MediaStreamSourceSampleRequestedEventArgs args){
        lock(gate) {
            if(stopping.IsSet)return;
            try{
                if(last>=0){
                    long until=(last+1)*TimeSpan.TicksPerSecond/Fps;
                    long left=until-Clock.Elapsed.Ticks;
                    if(left>0 && stopping.Wait((int)((left+9999)/10000)))return;
                }
                // Enforce the deadline on the sample path even if the UI is minimized or busy.
                if(stopping.IsSet)return;
                long n=Math.Max(last+1,Clock.Elapsed.Ticks*Fps/TimeSpan.TicksPerSecond);
                if(Limit>TimeSpan.Zero && n*TimeSpan.TicksPerSecond/Fps>=Limit.Ticks){
                    TimedOut=true;
                    Stop();
                    return;
                }
                NextFrame();
                if(stopping.IsSet)return;
                recycled.TryDequeue(out var vacant);
                var surface=gpu.Copy(frame.Surface,crop,vacant);
                var sample=MediaStreamSample.CreateFromBuffer(surface,TimeSpan.FromTicks(n*TimeSpan.TicksPerSecond/Fps));
                sample.Duration=TimeSpan.FromTicks(TimeSpan.TicksPerSecond/Fps);
                sample.Processed+=(s,e)=>{if(!stopping.IsSet&&recycled.Count<5)recycled.Enqueue(surface);};
                args.Request.Sample=sample;
                Frames++;last=n;
            }catch(Exception e){Fail("取帧失败 "+e.Message+" ("+e.HResult.ToString("X")+")");}
        }
    }
    public async Task Run(){
        if(stopping.IsSet)return;
        var item=Source.Open();
        width=item.Size.Width;height=item.Size.Height;
        var rect=Source.IsWindow?new Rectangle(0,0,width,height):new Rectangle(Source.Region.X-Source.Monitor.X,Source.Region.Y-Source.Monitor.Y,Source.Region.Width,Source.Region.Height);
        crop=new Rectangle(rect.X,rect.Y,rect.Width&~1,rect.Height&~1);
        if(crop.Width<16||crop.Height<16||crop.Right>width||crop.Bottom>height)throw new Exception("录制范围无效，请重新选择。");
        var dir=await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(FileName));
        gpu=new GraphicsDevice();
        try{
            pool=Direct3D11CaptureFramePool.CreateFreeThreaded(gpu.Device,DirectXPixelFormat.B8G8R8A8UIntNormalized,3,item.Size);
            using(var session=pool.CreateCaptureSession(item)){
                item.Closed+=(s,e)=>{Status="录制目标已关闭";Stop();};
                if(Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession","IsCursorCaptureEnabled"))session.IsCursorCaptureEnabled=cursor;
                session.StartCapture();
                var begin=Stopwatch.StartNew();
                while(frame==null && !stopping.IsSet){
                    NextFrame();
                    if(begin.ElapsedMilliseconds>6000)throw new Exception("没有收到画面，请还原窗口或改用区域录制。");
                    if(frame==null)await Task.Delay(10);
                }
                if(stopping.IsSet)return;
                var props=VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8,(uint)crop.Width,(uint)crop.Height);
                props.FrameRate.Numerator=(uint)Fps;props.FrameRate.Denominator=1;
                var input=new MediaStreamSource(new VideoStreamDescriptor(props)){BufferTime=TimeSpan.Zero,IsLive=true};
                input.Starting+=(s,e)=>e.Request.SetActualStartPosition(TimeSpan.Zero);
                input.SampleRequested+=Requested;
                var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
                profile.Audio=null;
                var v=profile.Video;
                v.Width=(uint)crop.Width;v.Height=(uint)crop.Height;v.Bitrate=(uint)bitrate;
                v.FrameRate.Numerator=(uint)Fps;v.FrameRate.Denominator=1;
                v.PixelAspectRatio.Numerator=1;v.PixelAspectRatio.Denominator=1;
                var file=await dir.CreateFileAsync(Path.GetFileName(FileName),CreationCollisionOption.FailIfExists);
                using(var stream=await file.OpenAsync(FileAccessMode.ReadWrite)){
                    var encoder=new MediaTranscoder{HardwareAccelerationEnabled=true};
                    var prep=await encoder.PrepareMediaStreamSourceTranscodeAsync(input,stream,profile);
                    if(!prep.CanTranscode)throw new Exception("系统无法编码 "+crop.Width+" × "+crop.Height+"，请降低帧率或缩小区域。"+prep.FailureReason);
                    bool timer=timeBeginPeriod(1)==0;
                    Clock.Start();
                    try{await prep.TranscodeAsync();}
                    finally{Clock.Stop();if(timer)timeEndPeriod(1);input.SampleRequested-=Requested;}
                    await stream.FlushAsync();
                }
                if(failure!=null)throw new Exception(failure);
                if(Frames==0)throw new Exception("没有生成有效视频帧。");
            }
        }finally{
            Stop();
            lock(gate){frame?.Dispose();pool?.Dispose();gpu.Dispose();}
            GC.KeepAlive(item);
        }
    }
}
