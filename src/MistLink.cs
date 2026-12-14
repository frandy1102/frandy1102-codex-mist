using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using H=System.IntPtr;
[assembly:System.Reflection.AssemblyTitle("雾面 · Codex 窗口联动")]
[assembly:System.Reflection.AssemblyVersion("2.4.0.0")]

static class MistLink {
    static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Self=System.Reflection.Assembly.GetExecutingAssembly().Location;
    static readonly string Studio=Path.Combine(Home,"MistStudio.exe");
    const string Key=@"Local\CodexMist.Windows.";
    static readonly string Link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Codex Mist - MistLink.lnk");
    static readonly string Journal=Path.Combine(Home,"logs","mist-link.log");
    static H cached;
    static int owner;
    static readonly Stopwatch clock=Stopwatch.StartNew();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern H FindWindowEx(H parent,H after,string cls,string caption);
    [DllImport("user32.dll")] static extern H GetWindow(H h,int cmd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(H h);
    [DllImport("user32.dll")] static extern int GetWindowLong(H h,int index);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(H h,out int pid);
    [DllImport("kernel32.dll")] static extern H OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(H proc,uint flags,StringBuilder file,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(H handle);
    static void Log(string text){
        try{
            if(!Directory.Exists(Path.GetDirectoryName(Journal)))return;
            if(File.Exists(Journal)&&new FileInfo(Journal).Length>100000)File.WriteAllText(Journal,"");
            File.AppendAllText(Journal,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" "+text+Environment.NewLine);
        }catch{}
    }
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static bool Matches(int id){
        H p=OpenProcess(0x1000,false,id);
        if(p==H.Zero)return false;
        try{
            int n=1024;var buf=new StringBuilder(n);
            if(!QueryFullProcessImageName(p,0,buf,ref n))return false;
            string path=buf.ToString();
            return path.IndexOf(@"\WindowsApps\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)>=0&&
                (path.EndsWith(@"__2p2nqsd0c76g0\app\ChatGPT.exe",StringComparison.OrdinalIgnoreCase)||
                 path.EndsWith(@"__2p2nqsd0c76g0\app\Codex.exe",StringComparison.OrdinalIgnoreCase));
        }finally{CloseHandle(p);}
    }
    // Minimized windows are still visible to Win32. Ignore owned popups and tray-only hosts.
    static bool Candidate(H h,out int id){
        id=0;
        return h!=H.Zero&&IsWindowVisible(h)&&GetWindow(h,4)==H.Zero&&
            (GetWindowLong(h,-16)&0x60000)!=0&&(GetWindowLong(h,-20)&0x80)==0&&
            GetWindowThreadProcessId(h,out id)!=0;
    }
    static bool Present(){
        int id;
        if(Candidate(cached,out id)&&id==owner)return true;
        cached=H.Zero;owner=0;
        H h=H.Zero;
        for(int n=0;n<256;n++){
            h=FindWindowEx(H.Zero,h,"Chrome_WidgetWin_1",null);
            if(h==H.Zero)break;
            if(Candidate(h,out id)&&Matches(id)){cached=h;owner=id;return true;}
        }
        return false;
    }
    static bool Notify(string name,bool signal){
        EventWaitHandle e;
        if(!EventWaitHandle.TryOpenExisting(Key+name,out e))return false;
        using(e){if(signal)e.Set();return true;}
    }
    static bool Spawn(string file,string arg){
        using(var p=Process.Start(new ProcessStartInfo(file,arg){
            UseShellExecute=true,WorkingDirectory=Home,WindowStyle=ProcessWindowStyle.Hidden
        }))return p!=null;
    }
    static bool Activate(){
        if(Notify("resume",true)){Log("Studio attached to existing session");return true;}
        if(Notify("stop",false))return true;
        if(!File.Exists(Studio))return false;
        return Spawn(Studio,"--active");
    }
    static void CloseStudio(){
        if(Notify("stop",true)){
            for(int i=0;i<100&&Notify("stop",false);i++)Thread.Sleep(50);
            Log(Notify("stop",false)?"Studio close pending":"Studio released");
        }
    }
    static int Watch(){
        bool first;
        using(var exclusive=new Mutex(true,Key+"link.one",out first)){
            if(!first)return 0;
            using(var quit=new EventWaitHandle(false,EventResetMode.ManualReset,Key+"link.quit")){
                bool active=false;
                long missing=-1,retry=0;int attempts=0;
                Log("Watcher ready");
                do{
                    try{
                        bool found=Present();long ms=clock.ElapsedMilliseconds;
                        if(found){
                            missing=-1;
                            if(!active&&ms>=retry){
                                retry=ms+3000;
                                if(Activate()){active=true;attempts=0;Log("Window present; restore requested");}
                                else if(++attempts>=3){active=true;Log("Tool not found; suspended until next opening");}
                            }
                            // A manual tool exit lasts until the last Codex window closes.
                        }else if(active){
                            if(missing<0)missing=ms;
                            if(ms-missing>=1250){
                                if(Present()){missing=-1;continue;}
                                Log("Last main window closed");
                                CloseStudio();active=false;missing=-1;retry=0;attempts=0;
                            }
                        }
                    }catch(Exception ex){Log("Watcher error "+ex.GetType().Name);retry=clock.ElapsedMilliseconds+5000;}
                }while(!quit.WaitOne(missing>=0?275:650));
            }
            Log("Watcher stopped");return 0;
        }
    }
    static bool Login(bool add){
        if(!add&&!File.Exists(Link))return true;
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut=shell.CreateShortcut(Link);
        if(File.Exists(Link)){
            if(!Same(shortcut.TargetPath,Self)||shortcut.Arguments!="--watch"){
                Log("Refusing to replace an unrelated startup shortcut.");return false;
            }
            if(!add)File.Delete(Link);
            return true;
        }
        shortcut.TargetPath=Self;shortcut.Arguments="--watch";shortcut.WorkingDirectory=Home;
        shortcut.Description="雾面：仅在官方 Codex 主窗口打开时运行玻璃工具";
        shortcut.IconLocation=Self+",0";shortcut.Save();
        return File.Exists(Link);
    }
    [STAThread] public static int Main(string[] args){
        try{
            if(args.Length==0){
                System.Windows.Forms.MessageBox.Show("请打开 MistStudio.exe。需要联动时，右键托盘图标，勾选“随 Codex 启停”。","Codex Mist");
                return 0;
            }
            string arg=args[0];
            if(arg=="--probe")return Present()?0:3;
            if(arg=="--watch")return Watch();
            if(arg=="--enable"){
                if(!File.Exists(Studio)||!Login(true))return 2;
                if(!Notify("link.quit",false)&&!Spawn(Self,"--watch"))return 4;
                for(int i=0;i<50&&!Notify("link.quit",false);i++)Thread.Sleep(60);
                return Notify("link.quit",false)?0:5;
            }
            if(arg=="--disable"||arg=="--remove"){
                if(!Login(false))return 2;
                Notify("link.quit",true);
                for(int i=0;i<120&&Notify("link.quit",false);i++)Thread.Sleep(50);
                if(arg=="--remove")CloseStudio();
                return Notify("link.quit",false)?6:0;
            }
            return 1;
        }catch(Exception e){Log("Error "+e.GetType().Name+" "+e.Message);return 1;}
    }
}
