using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Path=System.IO.Path;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:System.Reflection.AssemblyVersion("2.0.0.0")]
internal sealed partial class App : Window {
    static SolidColorBrush ColorOf(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));
    readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"KaoyaRecorder","settings-v1.txt");
    readonly Grid root;
    T Get<T>(string name) where T:FrameworkElement=>(T)root.FindName(name);
    TextBlock Label(string name)=>Get<TextBlock>(name);
    Button Btn(string name)=>Get<Button>(name);
    CheckBox Check(string name)=>Get<CheckBox>(name);
    readonly Button[] modes;
    readonly ComboBox target,quality;
    readonly TextBox folder,fps,rate,minutes;
    readonly CheckBox cursor,mini,timed;
    readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
    int mode,checks;
    bool hot,closing,picking,ending;
    Target region;
    Recorder running;
    IntPtr hwnd;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
    [STAThread] static void Main(string[] args){
        Forms.Application.EnableVisualStyles();
#if TEST
        if(args.Contains("--self-test")){Forms.Application.Run(new SelfTest());return;}
        if(args.Contains("--preview")){Preview();return;}
        if(args.Contains("--ui-test")){TestRecording();return;}
#endif
        try{new Application().Run(new App());}
        catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"烤鸭录屏");}
    }
    public App(){
#if TEST
        config=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"test-settings.txt");
#endif
        Title="烤鸭录屏";Width=530;SizeToContent=SizeToContent.Height;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;ResizeMode=ResizeMode.CanMinimize;
        WindowStyle=WindowStyle.None;Background=ColorOf("14161E");
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,CornerRadius=new CornerRadius(0),
            ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
        using(var stream=typeof(App).Assembly.GetManifestResourceStream("Panel.xaml"))
            Content=root=(Grid)XamlReader.Load(stream);
        Get<Grid>("Header").MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)DragMove();};
        Btn("Minimize").Click+=(s,e)=>WindowState=WindowState.Minimized;
        Btn("Exit").Click+=(s,e)=>Close();
        Btn("Action").Click+=(s,e)=>Toggle();
        Btn("Choose").Click+=(s,e)=>SelectTarget();
        Btn("Open").Click+=(s,e)=>OpenFolder();
        Btn("Browse").Click+=(s,e)=>Browse();
        modes=new[]{Btn("Win"),Btn("Area"),Btn("Full")};
        for(int i=0;i<modes.Length;i++){int j=i;modes[j].Click+=(s,e)=>SetMode(j);}
        target=Get<ComboBox>("TargetList");quality=Get<ComboBox>("Quality");
        target.SelectionChanged+=(s,e)=>target.ToolTip=target.SelectedItem?.ToString();
        folder=Get<TextBox>("Folder");
        cursor=Check("CursorOn");mini=Check("Mini");timed=Check("Timed");
        fps=Number("FpsBox","FPS",60,120);rate=Number("RateBox","Mbps",16,100);
        minutes=Number("MinutesBox","分钟",30,1440);
        quality.ItemsSource=new[]{"节省空间","标准","高清","超清","自定义"};
        quality.SelectionChanged+=(s,e)=>{
            int index=quality.SelectedIndex;
            if(index>=0 && index<4)rate.Text=new[]{"4","8","16","32"}[index];
            EnableField("RateBox",index==4);
            UpdateSpace();
        };
        quality.SelectedIndex=2;
        folder.Text=Directory.Exists(@"E:\Media\录屏")?@"E:\Media\录屏":Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        int initial=LoadSettings();
        timed.Checked+=(s,e)=>SetTiming();timed.Unchecked+=(s,e)=>SetTiming();
        minutes.TextChanged+=(s,e)=>SetTiming();
        foreach(var pair in durations){
            Btn(pair.Item1).Click+=(s,e)=>{minutes.Text=pair.Item2.ToString();timed.IsChecked=true;};
        }
        rate.TextChanged+=(s,e)=>UpdateSpace();folder.TextChanged+=(s,e)=>UpdateSpace();
        SetMode(initial);SetTiming();
        timer.Tick+=(s,e)=>Tick();
        Get<ScrollViewer>("Scroll").MaxHeight=Math.Max(128,SystemParameters.WorkArea.Height-164);
        SourceInitialized+=(s,e)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            int dark=1;DwmSetWindowAttribute(hwnd,20,ref dark,4);
            hot=RegisterHotKey(hwnd,888,0x4003,(uint)Forms.Keys.F9);
            SetShortcut();FitScreen();
        };
        DpiChanged+=(s,e)=>Dispatcher.BeginInvoke((Action)FitScreen);
        Closing+=(s,e)=>{
            if(running!=null){e.Cancel=true;closing=true;End();return;}
            if(picking){e.Cancel=true;return;}
            Save();if(hot)UnregisterHotKey(hwnd,888);
        };
    }
    void FitScreen(){
        var screen=Forms.Screen.FromHandle(hwnd).WorkingArea;
        var dpi=VisualTreeHelper.GetDpi(this);
        Get<ScrollViewer>("Scroll").MaxHeight=Math.Max(128,screen.Height/dpi.DpiScaleY-164);
    }
    IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x312 && w.ToInt32()==888){handled=true;Toggle();}
        return IntPtr.Zero;
    }
    void SetShortcut(){
        Label("Info").Text=hot?"Ctrl + Alt + F9   开始 / 停止":"快捷键被占用，请使用录制按钮";
        Btn("Action").ToolTip=Label("Info").Text;
    }
    TextBox Number(string name,string unit,int initial,int max){
        var border=Get<Border>(name);
        var panel=new DockPanel{Margin=new Thickness(4,0,4,0)};
        border.Child=panel;
        var edit=new TextBox{Text=initial.ToString(),TextAlignment=TextAlignment.Center,MaxLength=max.ToString().Length,VerticalAlignment=VerticalAlignment.Center};
        edit.PreviewTextInput+=(s,e)=>e.Handled=e.Text.Any(c=>c<'0'||c>'9');
        DataObject.AddPastingHandler(edit,(s,e)=>{
            if(!(e.DataObject.GetData(DataFormats.UnicodeText) is string t)||!int.TryParse(t,out int n)||n<1||n>max)e.CancelCommand();
        });
        void Change(int step){
            int value=int.TryParse(edit.Text,out int n)?n:initial;
            edit.Text=Math.Max(1,Math.Min(max,value+step)).ToString();
        }
        edit.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Up||e.Key==Key.Down){Change(e.Key==Key.Up?1:-1);e.Handled=true;}
            if(e.Key==Key.Enter){Change(0);Keyboard.ClearFocus();e.Handled=true;}
        };
        foreach(int step in new[]{-1,1}){
            var b=new Button{Width=24,Height=26,Padding=new Thickness(0),Background=Brushes.Transparent,Foreground=ColorOf("BFC6DC"),
                Content=step<0?"−":"+",FontSize=16,FontFamily=new FontFamily("Segoe UI"),ToolTip=step<0?"减少":"增加"};
            b.Click+=(s,e)=>Change(step);
            DockPanel.SetDock(b,step<0?Dock.Left:Dock.Right);panel.Children.Add(b);
        }
        var suffix=new TextBlock{Text=unit,FontSize=11,Foreground=ColorOf("A7AFC4"),Margin=new Thickness(0,0,4,0)};
        DockPanel.SetDock(suffix,Dock.Right);panel.Children.Add(suffix);panel.Children.Add(edit);
        return edit;
    }
    void EnableField(string name,bool enabled){
        var field=Get<Border>(name);
        field.IsEnabled=enabled;field.Opacity=enabled?1:.64;
    }
    readonly (string,int)[] durations={("Ten",10),("Thirty",30),("Sixty",60)};
    void SetTiming(){
        bool on=timed.IsChecked==true;
        EnableField("MinutesBox",on);
        foreach(var pair in durations){
            bool selected=on&&minutes.Text==pair.Item2.ToString();
            Btn(pair.Item1).Foreground=ColorOf(selected?"D1C2FF":"BDC5DA");
            Btn(pair.Item1).Background=ColorOf(selected?"433963":"2D3140");
        }
        UpdateSpace();
    }
    static int ReadNumber(string text,int max,int fallback)=>int.TryParse(text,out var n)&&n>0&&n<=max?n:fallback;
    int LoadSettings(){
        try{
            var data=File.ReadAllLines(config);
            if(data.Length<7)return 0;
            folder.Text=data[0];fps.Text=ReadNumber(data[1],120,60).ToString();
            quality.SelectedIndex=int.TryParse(data[2],out int index)&&index>=0&&index<=4?index:2;
            if(quality.SelectedIndex==4)rate.Text=ReadNumber(data[3],100,16).ToString();
            cursor.IsChecked=data[4]=="True";mini.IsChecked=data[5]=="True";
            if(data.Length>=9 && ReadNumber(data[8],1440,0)>0){
                timed.IsChecked=data[7]=="True";minutes.Text=data[8];
            }
            return ReadNumber(data[6],2,0);
        }catch{return 0;}
    }
    void Save(){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllLines(config,new[]{folder.Text,fps.Text,quality.SelectedIndex.ToString(),rate.Text,
                cursor.IsChecked.ToString(),mini.IsChecked.ToString(),mode.ToString(),timed.IsChecked.ToString(),minutes.Text});
        }catch{}
    }
    void SetMode(int i){
        var prior=target.SelectedItem as Target;
        mode=i;
        for(int j=0;j<modes.Length;j++){
            modes[j].Background=i==j?ColorOf("3D355D"):Brushes.Transparent;
            modes[j].Foreground=ColorOf(i==j?"D3C6FF":"ADB5CA");
            modes[j].FontWeight=i==j?FontWeights.Bold:FontWeights.Normal;
        }
        target.Items.Clear();
        Label("ChooseLabel").Text=i==1?"框选":"刷新";
        Get<System.Windows.Shapes.Path>("ChooseIcon").Data=Geometry.Parse(i==1
           ?"M0,4 V0 H4 M10,0 H14 V4 M14,10 V14 H10 M4,14 H0 V10 M4,4 H10 V10 H4 Z"
           :"M14,5 A6.5,6.5 0 1 0 14,10 M14,1 V5 H10");
        target.Visibility=i==1?Visibility.Collapsed:Visibility.Visible;
        Get<Border>("RegionBox").Visibility=i==1?Visibility.Visible:Visibility.Collapsed;
        if(i==0){
            target.Items.Add("请选择要录制的窗口");
            foreach(var w in Targets.Windows())target.Items.Add(w);
            Label("Hint").Text="窗口可以被遮挡，录制时请保持窗口大小，避免最小化。";
        }else if(i==1){
            Label("RegionText").Text=region?.Name??"尚未选择录制区域";
            Label("Hint").Text="在同一显示器内拖动框选，范围内的其他窗口也会录入。";
        }else{
            foreach(var s in Forms.Screen.AllScreens.OrderByDescending(x=>x.Primary)){
                var b=s.Bounds;
                target.Items.Add(new Target{Monitor=b,Region=b,Name=(s.Primary?"主显示器":"显示器 "+(target.Items.Count+1))+"    "+b.Width+" × "+b.Height+"    "+s.DeviceName});
            }
            Label("Hint").Text="录制所选显示器的全部画面，包括通知和其他窗口。";
        }
        if(target.Items.Count>0)target.SelectedIndex=0;
        if(prior!=null)foreach(var x in target.Items.OfType<Target>()){
            if(x.IsWindow!=prior.IsWindow)continue;
            if(x.IsWindow?x.Window==prior.Window&&x.Pid==prior.Pid:x.Monitor==prior.Monitor)target.SelectedItem=x;
        }
    }
    async void SelectTarget(){
        if(picking||running!=null)return;
        if(mode!=1){SetMode(mode);return;}
        picking=true;
        try{
            Hide();await Task.Delay(180);
            using(var picker=new Picker()){
                if(picker.ShowDialog()==Forms.DialogResult.OK)region=picker.Result;
            }
        }finally{Show();SetMode(1);picking=false;}
    }
    sealed class DialogOwner:Forms.IWin32Window {public IntPtr Handle{get;set;}}
    void Browse(){
        picking=true;
        try{
            using(var dialog=new Forms.FolderBrowserDialog{Description="录制文件保存位置",SelectedPath=folder.Text,ShowNewFolderButton=true})
                if(dialog.ShowDialog(new DialogOwner{Handle=hwnd})==Forms.DialogResult.OK)folder.Text=dialog.SelectedPath;
        }finally{picking=false;}
    }
    string Output(){
        var p=Environment.ExpandEnvironmentVariables(folder.Text.Trim().Trim('"'));
        if(!Path.IsPathRooted(p))throw new Exception("请先选择完整保存路径。");
        p=Path.GetFullPath(p);Directory.CreateDirectory(p);return p;
    }
    void OpenFolder(){
        try{Process.Start(new ProcessStartInfo(Output()){UseShellExecute=true});}catch(Exception e){Error(e.Message);}
    }
    static long Free(string p){
        try{var root=Path.GetPathRoot(p);if(root.Length==3)return new DriveInfo(root).AvailableFreeSpace;}catch{}
        return -1;
    }
    void UpdateSpace(){
        long n=Free(folder.Text);
        int duration=timed.IsChecked==true?ReadNumber(minutes.Text,1440,0):0;
        var size=ReadNumber(rate.Text,100,0)*.45*(duration>0?duration/60.0:1);
        Label("Usage").Text="预计 "+(size<1?(size*1000).ToString("0")+" MB":size.ToString("0.#")+" GB")+
             (duration==0?" / 小时":"")+(n>=0?"    ·    可用 "+(n/1e9).ToString("0.#")+" GB":"");
    }
    static string TimeText(TimeSpan t)=>string.Format("{0:00}:{1:00}:{2:00}",(int)t.TotalHours,t.Minutes,t.Seconds);
    void State(string text,bool active){
        Label("State").Text=text;
        Label("State").Foreground=ColorOf(active?"FF969D":"7DE4BF");
        Get<Border>("Badge").Background=ColorOf(active?"442631":"203B37");
    }
    void DisplayTime(Recorder r){
        var elapsed=r.Clock.Elapsed;
        if(r.Limit>TimeSpan.Zero && elapsed>=r.Limit)elapsed=r.Limit;
        Label("Clock").Text=TimeText(elapsed);
    }
    void Tick(){
        var r=running;if(r==null||ending)return;
        var elapsed=r.Clock.Elapsed;
        DisplayTime(r);Title="● "+Label("Clock").Text+"  烤鸭录屏";
        if(r.Limit>TimeSpan.Zero && (r.TimedOut || elapsed>=r.Limit)){
            End();return;
        }
        if(r.Frames>0 && elapsed.TotalSeconds>0){
            var warn=r.Source.IsWindow&&Target.IsIconic(r.Source.Window);
            Label("Info").Text=(r.Limit>TimeSpan.Zero?"剩余 "+TimeText(TimeSpan.FromSeconds(Math.Ceiling((r.Limit-elapsed).TotalSeconds)))+"   ·   ":"")+
                (warn?"窗口最小化，画面可能暂停":(r.Frames/elapsed.TotalSeconds).ToString("0.0")+" FPS"+(r.Limit==TimeSpan.Zero&&hot?"    ·    Ctrl + Alt + F9 停止":""));
            Label("State").Text="录制中";
        }
        if(++checks%10==0){
            var n=Free(r.FileName);
            if(n>=0&&n<1000000000){r.Status="剩余空间不足 1 GB，已停止";End();}
        }
    }
    void Error(string s){
        picking=true;
        try{MessageBox.Show(this,s,"烤鸭录屏",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{picking=false;}
    }
    void End(){
        if(ending||running==null)return;
        ending=true;State("保存中",true);Label("Info").Text="正在保存视频…";
        Btn("Action").IsEnabled=false;running.Stop();
    }
    void Busy(bool busy){
        var inputs=Get<StackPanel>("Inputs");
        inputs.IsEnabled=!busy;inputs.Opacity=busy ? .78 : 1;
        Label("ActionLabel").Text=busy?"停止录制":"开始录制";
        Get<Border>("ActionIcon").CornerRadius=new CornerRadius(busy?3:7);
        Btn("Action").IsEnabled=true;
    }
    async void Toggle(){
        if(picking||ending||closing||!IsEnabled)return;
        if(running!=null){End();return;}
        var src=mode==1?region:target.SelectedItem as Target;
        if(src==null){if(mode==1)SelectTarget();else Error("请先选择录制目标。");return;}
        int frames=ReadNumber(fps.Text,120,0),mbps=ReadNumber(rate.Text,100,0);
        int duration=timed.IsChecked==true?ReadNumber(minutes.Text,1440,0):0;
        if(frames==0){Error("帧率请输入 1 到 120 的整数。");return;}
        if(mbps==0){Error("码率请输入 1 到 100 的整数。");return;}
        if(timed.IsChecked==true&&duration==0){Error("定时停止请输入 1 到 1440 分钟。");return;}
        string problem=null,note=null;
        try{
            string dir=Output();
            long avail=Free(dir);
            if(avail>=0&&avail<1100000000)throw new Exception("磁盘空间不足，请更换目录。");
            string output=Path.Combine(dir,"录屏_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".mp4");
            Save();
            var r=new Recorder(src,output,frames,mbps,cursor.IsChecked==true,duration);
            running=r;Busy(true);checks=0;
            State("准备中",true);Label("Info").Text="正在准备录制…";
            Label("Info").ToolTip=null;Label("Clock").Text="00:00:00";timer.Start();
            if(mini.IsChecked==true&&hot){WindowState=WindowState.Minimized;await Task.Delay(300);}
            await Task.Run(()=>r.Run());
            note=r.Status;
            DisplayTime(r);
            State(r.Frames>0?"已保存":"已取消",false);
            Label("Info").Text=r.Frames>0?Path.GetFileName(output):"录制已取消";
            if(r.Frames>0)Label("Info").ToolTip=output;
        }catch(Exception e){problem=e.Message;State("未完成",true);Label("Info").Text="录制未完成";}
        finally{
            timer.Stop();running=null;ending=false;Busy(false);
            Title="烤鸭录屏";UpdateSpace();
            if(!closing&&WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        }
        if(problem!=null)Error(problem);else if(!string.IsNullOrEmpty(note))Error(note);
        if(closing)Close();
    }
}
