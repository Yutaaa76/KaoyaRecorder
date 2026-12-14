#if TEST
using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Storage;

internal class SelfTest : Form {
    string root=AppDomain.CurrentDomain.BaseDirectory;
    Timer t=new Timer{Interval=16};
    Stopwatch sw=Stopwatch.StartNew();
    void Print(string msg)=>File.AppendAllText(Path.Combine(root,"test.log"),msg+"\r\n");
    internal SelfTest(){
        Text="录屏自检 · 仅录此测试图";ClientSize=new Size(560,340);DoubleBuffered=true;
        t.Tick+=(s,e)=>Invalidate();t.Start();
        Shown+=async (s,e)=>{
            try{
                if(!Target.IsWindowVisible(Handle)){Hide();Show();}
                await Task.Delay(500);
                Print("visible="+Target.IsWindowVisible(Handle)+" pid="+Process.GetCurrentProcess().Id);
                bool timed=Array.IndexOf(Environment.GetCommandLineArgs(),"--timer-test")>=0;
                if(!timed){TopMost=true;await Task.Delay(250);}
                foreach(int fps in timed ? new[]{24} : new[]{60,30}){
                var target=new Target{Window=Handle,Pid=(uint)Process.GetCurrentProcess().Id};
                if(fps==30){
                   var box=RectangleToScreen(new Rectangle(46,30,420,250));
                   var screen=Screen.FromControl(this).Bounds;
                   if(!screen.Contains(box))throw new Exception("Test box outside window");
                   target=new Target{Region=box,Monitor=screen};
                }
                var r=new Recorder(target,Path.Combine(root,"test-"+DateTime.Now.ToString("HHmmssfff")+".mp4"),fps,fps==60?8:4,false,timed?1:0);
                var work=Task.Run(()=>r.Run());
                await Task.WhenAny(work,Task.Delay(timed?75000:6000));r.Stop();
                await work;
                Print("Done "+r.FileName+" "+r.Clock.Elapsed+" "+r.Frames+" frames "+r.Updates+" updates");
                var file=await StorageFile.GetFileFromPathAsync(r.FileName);
                var clip=await MediaClip.CreateFromFileAsync(file);
                var vid=clip.GetVideoEncodingProperties();
                Print("Readback "+clip.OriginalDuration+" "+vid.Width+"x"+vid.Height+" "+vid.Subtype);
                if(timed && (!r.TimedOut || Math.Abs(clip.OriginalDuration.TotalSeconds-60)>0.2))throw new Exception("duration mismatch");
                if(clip.OriginalDuration.TotalSeconds<1.8||r.Updates<10)throw new Exception("Too few frames");
                var comp=new MediaComposition();comp.Clips.Add(clip);
                using(var data=await comp.GetThumbnailAsync(TimeSpan.FromSeconds(1),320,200,VideoFramePrecision.NearestFrame))
                using(var reader=new Windows.Storage.Streams.DataReader(data.GetInputStreamAt(0))){
                    var bytes=new byte[await reader.LoadAsync((uint)data.Size)];reader.ReadBytes(bytes);
                    File.WriteAllBytes(Path.Combine(root,"thumb.jpg"),bytes);
                }
                if(fps==30 && (vid.Width!=420||vid.Height!=250))throw new Exception("bad crop");
                Print("PASS "+fps);
                }
            }catch(Exception x){Print(x.GetType()+" "+x.Message+" "+x.HResult.ToString("X")+" "+x.StackTrace);}
            finally{Close();}
        };
    }
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.Clear(Color.MidnightBlue);e.Graphics.FillEllipse(Brushes.MediumTurquoise,(int)(sw.ElapsedMilliseconds/6%400),110,110,110);
        using(var f=new Font("Consolas",26))e.Graphics.DrawString(sw.Elapsed.ToString(@"mm\:ss\.fff"),f,Brushes.White,50,38);
    }
}
#endif
