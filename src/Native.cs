using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows;
using H=System.IntPtr;
using Forms=System.Windows.Forms;
static class Native {
    [StructLayout(LayoutKind.Sequential)]public struct Box { public int X,Y,R,B; public int W{get{return R-X;}} public int Height{get{return B-Y;}} }
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(H v);
    [DllImport("user32.dll")] public static extern H GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(H h);
    [DllImport("user32.dll")] public static extern bool IsWindow(H h);
    [DllImport("user32.dll")] public static extern bool IsIconic(H h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(H h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(H h);
    [DllImport("user32.dll")] public static extern int GetWindowLong(H h,int index);
    [DllImport("user32.dll")] public static extern int SetWindowLong(H h,int index,int value);
    [DllImport("user32.dll")] public static extern H GetWindow(H h,int cmd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern H FindWindow(string c,string title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern H FindWindowEx(H parent,H after,string cls,string title);
    [DllImport("user32.dll")] static extern H MonitorFromWindow(H h,uint flags);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int CloakState(H h,int attribute,out int value,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(H h,StringBuilder s,int n);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(H h,out int pid);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(H h,H after,int x,int y,int w,int b,int flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(H h,out Box b);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(H h,int n,out Box b,int len);
    [DllImport("user32.dll")] public static extern bool ShowWindow(H h,int cmd);
    [DllImport("kernel32.dll")] public static extern bool AllocConsole();
    [DllImport("kernel32.dll")] public static extern bool FreeConsole();
    [DllImport("kernel32.dll")] public static extern H GetStdHandle(int n);
    [DllImport("kernel32.dll")] public static extern H GetConsoleWindow();
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern bool ReadConsoleOutputCharacter(H h,[Out]char[] data,uint size,int pos,out uint read);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern bool FillConsoleOutputCharacter(H h,char c,uint size,int pos,out uint n);
    [DllImport("kernel32.dll")] public static extern bool SetConsoleCursorPosition(H h,int pos);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(H icon);
    public static int Pid(H h){int id;GetWindowThreadProcessId(h,out id);return id;}
    public static string PathOf(H h){try{using(var p=Process.GetProcessById(Pid(h)))return p.MainModule.FileName;}catch{return "";}}
    public static bool OnDesktop(H h){
        if(h==H.Zero||!IsWindowVisible(h)||IsIconic(h)||MonitorFromWindow(h,0)==H.Zero)return false;
        int flags;
        return CloakState(h,14,out flags,4)!=0||flags==0;
    }
    public static bool IsCodex(H h){
        if(!OnDesktop(h)||GetWindow(h,4)!=H.Zero||(GetWindowLong(h,-16)&0x60000)==0||
            (GetWindowLong(h,-20)&0x80)!=0)return false;
        var s=new StringBuilder(100);GetClassName(h,s,100);
        if(s.ToString()!="Chrome_WidgetWin_1")return false;
        string p=PathOf(h).ToLowerInvariant();
        return p.Contains(@"\windowsapps\openai.codex_")&&(p.EndsWith(@"__2p2nqsd0c76g0\app\chatgpt.exe")||p.EndsWith(@"__2p2nqsd0c76g0\app\codex.exe"));
    }
    public static H Target(){
        H h=GetForegroundWindow();if(IsCodex(h))return h;
        h=H.Zero;
        for(int i=0;i<256;i++){
            h=FindWindowEx(H.Zero,h,"Chrome_WidgetWin_1",null);
            if(h==H.Zero)break;
            if(IsCodex(h))return h;
        }
        return H.Zero;
    }
    public static Box Bounds(H h){
        Box b;if(DwmGetWindowAttribute(h,9,out b,16)!=0)GetWindowRect(h,out b);
        if(!IsZoomed(h)){b.X+=2;b.Y+=2;b.R-=2;b.B-=2;}return b;
    }
}
sealed class Engine:IDisposable {
    public const string Name="CodexMist.Desktop.PrivateScene";
    string root;
    H console;string exe;int pid;
    public Engine(){if(Native.AllocConsole()){Native.ShowWindow(Native.GetConsoleWindow(),0);console=Native.GetStdHandle(-11);}if(Connect())CloseScene();}
    public bool Connect(){
        H tray=Native.FindWindow("WPETrayWindow",null);
        if(tray==H.Zero)return false;
        string file=Native.PathOf(tray);
        if(!SteamPaths.IsRunningEngine(file))return false;
        root=Path.GetDirectoryName(file);
        exe=file;pid=Native.Pid(tray);return true;
    }
    bool Send(string args){
        if(pid==0||Native.Pid(Native.FindWindow("WPETrayWindow",null))!=pid)return false;
        var pi=new ProcessStartInfo(exe,"-control "+args){UseShellExecute=false,WorkingDirectory=root};
        using(var p=Process.Start(pi))return p.WaitForExit(1800)&&p.ExitCode==0;
    }
    public string Current(){
        if(!Connect()||console==H.Zero)return "";
        // Wallpaper Engine on this PC returns the current path through CONOUT$.
        uint n;char[] b=new char[1024];
        if(!Native.FillConsoleOutputCharacter(console,' ',1024,0,out n)||!Native.SetConsoleCursorPosition(console,0))return "";
        if(!Send("getWallpaper")||!Native.ReadConsoleOutputCharacter(console,b,1024,0,out n))return "";
        string f=new string(b,0,(int)n).Trim(' ','\0','\r','\n','"').Replace('/','\\');
        return MediaFile.Local(f)?Path.GetFullPath(f):"";
    }
    public H Popup(){
        H w=Native.FindWindow("WPEOverlappedWallpaper",Name);
        return w!=H.Zero && Native.Pid(w)==pid?w:H.Zero;
    }
    static int Far{get{return Math.Max(3200,Forms.SystemInformation.VirtualScreen.Right+400);}}
    public bool OpenScene(string file){
        if(!MediaFile.Local(file)||!MediaFile.Scene(file)||!Connect())return false;
        CloseScene();
        return Send("openWallpaper -file \""+file+"\" -playInWindow \""+Name+"\" -width 944 -height 501 -x "+Far+" -y 0 -borderless 1 -activate 0");
    }
    public void Locate(H w){
        if(w==H.Zero||w!=Popup())return;
        int ex=Native.GetWindowLong(w,-20);
        Native.SetWindowLong(w,-20,(ex|0x08000080)&~0x40000);
        Native.SetWindowPos(w,new H(1),Far,0,960,540,0x10|0x20|0x4000);
    }
    public void CloseScene(){if(Popup()!=H.Zero)Send("closeWallpaper -location \""+Name+"\"");}
    public void Dispose(){CloseScene();if(console!=H.Zero)Native.FreeConsole();}
}
