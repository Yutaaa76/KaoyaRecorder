using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
static class Targets {
    delegate bool EnumProc(IntPtr h,IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr param);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int len);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int len);
    public static List<Target> Windows(){
        var list=new List<Target>();
        int own=Process.GetCurrentProcess().Id;
        EnumWindows((h,p)=>{
            Target.GetWindowThreadProcessId(h,out var pid);
            if(pid==0 || pid==own || !Target.IsWindowVisible(h))return true;
            if(DwmGetWindowAttribute(h,14,out int cloaked,4)==0 && cloaked!=0)return true;
            var sb=new StringBuilder(400);
            if(GetWindowText(h,sb,sb.Capacity)>0 && sb.ToString()!="Program Manager"){
                list.Add(new Target{Window=h,Pid=pid,Name=sb.ToString()+"   ·   "+pid});
            }
            return true;
        },IntPtr.Zero);
        return list;
    }
}
sealed class Picker:Form {
    Point anchor;
    Rectangle selection;
    bool dragging;
    public Target Result;
    public Picker(){
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        Bounds=SystemInformation.VirtualScreen;
        BackColor=Color.FromArgb(18,30,52);Opacity=.52;
        TopMost=true;ShowInTaskbar=false;DoubleBuffered=true;
        KeyPreview=true;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Close();};
        MouseDown+=(s,e)=>{
            if(e.Button==MouseButtons.Right){Close();return;}
            if(e.Button!=MouseButtons.Left)return;
            anchor=e.Location;dragging=true;Capture=true;
        };
        MouseMove+=(s,e)=>{if(dragging)UpdateSelection(e.Location);};
        MouseUp+=(s,e)=>{
            if(!dragging || e.Button!=MouseButtons.Left)return;
            UpdateSelection(e.Location);Capture=false;dragging=false;
            if(selection.Width<16||selection.Height<16){Invalidate();return;}
            var box=selection;box.Offset(Left,Top);
            Result=new Target{Region=box,Monitor=Screen.FromPoint(box.Location).Bounds,
                Name=box.Width+" × "+box.Height+" px      起点  ("+box.Left+", "+box.Top+")"};
            DialogResult=DialogResult.OK;Close();
        };
        Shown+=(s,e)=>Bounds=SystemInformation.VirtualScreen;
    }
    void UpdateSelection(Point p){
        var r=Screen.FromPoint(new Point(anchor.X+Left,anchor.Y+Top)).Bounds;r.Offset(-Left,-Top);
        int x=Math.Max(r.Left,Math.Min(r.Right,p.X)),y=Math.Max(r.Top,Math.Min(r.Bottom,p.Y));
        selection=new Rectangle(Math.Min(anchor.X,x),Math.Min(anchor.Y,y),Math.Abs(x-anchor.X)&~1,Math.Abs(y-anchor.Y)&~1);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        using(var font=new Font("Microsoft YaHei UI",14,FontStyle.Bold)){
            if(!dragging)foreach(var display in Screen.AllScreens){
                var b=display.Bounds;b.Offset(-Left,-Top);b.Height=120;
                TextRenderer.DrawText(e.Graphics,"拖动框选录制区域    ·    Esc 或右键取消",font,b,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }
            else{
                using(var pen=new Pen(Color.Aquamarine,4))e.Graphics.DrawRectangle(pen,selection);
                using(var fill=new SolidBrush(Color.FromArgb(65,193,208)))e.Graphics.FillRectangle(fill,selection);
                TextRenderer.DrawText(e.Graphics,selection.Width+" × "+selection.Height,font,
                    new Point(selection.Left+6,Math.Max(2,selection.Top-38)),Color.White,Color.FromArgb(12,18,30));
            }
        }
    }
}
