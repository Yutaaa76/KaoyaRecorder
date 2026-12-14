#if TEST
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;

internal sealed partial class App {
    static void Preview(){
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string log=Path.Combine(dir,"preview.log");
        try{
            var application=new Application();
            var w=new App();
            w.hot=true;w.SetShortcut();
            w.folder.Text=@"E:\Media\录屏";w.fps.Text="30";w.quality.SelectedIndex=3;
            w.mini.IsChecked=false;
            void Render(string name,double scale){
                w.root.Measure(new Size(w.Width,double.PositiveInfinity));
                w.root.Arrange(new Rect(0,0,w.Width,w.root.DesiredSize.Height));
                w.root.UpdateLayout();
                w.Dispatcher.Invoke(()=>{},DispatcherPriority.Background);
                var b=new RenderTargetBitmap((int)Math.Ceiling(w.root.ActualWidth*scale),(int)Math.Ceiling(w.root.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                b.Render(w.root);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));
                using(var file=File.Create(Path.Combine(dir,name+".png")))enc.Save(file);
                File.AppendAllText(log,name+" "+b.PixelWidth+" x "+b.PixelHeight+Environment.NewLine);
            }
            File.WriteAllText(log,"initialized\r\n");
            w.region=new Target{Name="2530 × 1330 px      起点  (3, 82)"};
            w.SetMode(1);w.timed.IsChecked=false;Render("area",1);
            w.minutes.Text="30";w.timed.IsChecked=true;Render("timed",1.25);
            w.SetMode(0);w.target.Items.Add(new Target{Name="测试窗口  ·  18579"});w.target.SelectedIndex=w.target.Items.Count-1;
            w.quality.SelectedIndex=4;w.fps.Text="120";w.rate.Text="100";w.minutes.Text="1440";
            Render("window",1.5);
            w.SetMode(2);w.Busy(true);w.State("录制中",true);w.Label("Clock").Text="00:16:45";w.Label("Info").Text="剩余 23:43:15   ·   59.9 FPS";
            Render("recording",1);
            w.Busy(false);w.State("已保存",false);w.Label("Info").Text="录屏_20261214_214405_541.mp4";
            Render("saved",1);
        }catch(Exception e){File.WriteAllText(log,e.ToString());Environment.ExitCode=1;}
    }
}
#endif
