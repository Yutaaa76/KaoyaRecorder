#if TEST
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Diagnostics;
using System.Threading.Tasks;
using Path=System.IO.Path;

internal sealed partial class App {
    static void TestRecording(){
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string log=Path.Combine(dir,"smoke.log");
        void Print(string s)=>File.AppendAllText(log,DateTime.Now.ToString("HH:mm:ss.fff")+" "+s+Environment.NewLine);
        void Assert(bool ok,string detail){if(!ok)throw new Exception(detail); Print("OK "+detail);}
        try{
            var a=new Application();
            File.WriteAllLines(Path.Combine(dir,"test-settings.txt"),new[]{dir,"30","3","32","True","False","1"});
            var w=new App{ShowActivated=false};
            var text=new TextBlock{FontSize=26,Foreground=Brushes.White,Margin=new Thickness(20)};
            var source=new Window{ShowActivated=false,Content=text,Title="录屏自检",Background=Brushes.MidnightBlue,Width=400,Height=250,ShowInTaskbar=false};
            var t=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(24)};
            t.Tick+=(s,e)=>text.Text=DateTime.Now.ToString("HH:mm:ss.fff");
            w.ContentRendered+=async (s,e)=>{
                if(t.IsEnabled)return;
                try{
                    t.Start();source.Show();
                    var handle=new WindowInteropHelper(source).Handle;
                    await Task.Delay(300);
                    Print("dpi "+VisualTreeHelper.GetDpi(w).PixelsPerInchX+" width "+w.ActualWidth+" height "+w.ActualHeight+" root "+w.root.ActualWidth+" x "+w.root.ActualHeight);
                    Assert(Math.Abs(w.ActualWidth-w.root.ActualWidth)<3&&Math.Abs(w.ActualHeight-w.root.ActualHeight)<3,"root fits");
                    Assert(w.timed.IsChecked==false&&w.mode==1&&w.rate.Text=="32"&&w.fps.Text=="30"&&w.folder.Text==dir,"old config");
                    w.quality.IsDropDownOpen=true;
                    await Task.Delay(300);
                    var popup=(Popup)w.quality.Template.FindName("PART_Popup",w.quality);
                    Assert(popup.IsOpen && popup.Child.RenderSize.Width>100,"quality dropdown");
                    w.quality.IsDropDownOpen=false;
                    w.Btn("Win").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    w.target.Items.Add(new Target{Name="录屏自检",Window=handle,Pid=(uint)Process.GetCurrentProcess().Id});
                    w.target.SelectedIndex=w.target.Items.Count-1;
                    w.Btn("Ten").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(w.timed.IsChecked==true&&w.minutes.Text=="10","timing preset");
                    w.minutes.Text="1";w.fps.Text="20";w.quality.SelectedIndex=0;w.mini.IsChecked=true;w.cursor.IsChecked=false;
                    w.Toggle();
                    var r=w.running;
                    Assert(r!=null&&r.Limit.TotalMinutes==1,"timer start");
                    for(int i=0;i<155&&w.running!=null;i++){
                        await Task.Delay(500);
                        if(i==6)Print("state="+w.WindowState+" "+w.Label("Clock").Text+" "+w.Label("Info").Text);
                    }
                    Assert(w.running==null&&w.Label("State").Text=="已保存"&&File.Exists(r.FileName),"timer saved "+r.FileName);
                    Print("elapsed "+r.Clock.Elapsed+" frames "+r.Frames+" time "+w.Label("Clock").Text);
                    w.timed.IsChecked=false;w.mini.IsChecked=false;
                    w.Toggle();var second=w.running;
                    await Task.Delay(2800);
                    Assert(second!=null&&second.Limit==TimeSpan.Zero&&second.Frames>0,"unlimited restart");
                    w.Toggle();
                    for(int i=0;i<50&&w.running!=null;i++)await Task.Delay(200);
                    Assert(w.running==null&&w.Label("State").Text=="已保存","manual stop");
                    Print("PASS");
                }catch(Exception x){Print(x.ToString());Environment.ExitCode=1;}
                finally{t.Stop();source.Close();w.Close();}
            };
            a.Run(w);
        }catch(Exception x){Print(x.ToString());Environment.ExitCode=1;}
    }
}
#endif
