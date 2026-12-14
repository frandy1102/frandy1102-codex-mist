using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using H=System.IntPtr;
[assembly:AssemblyTitle("雾面 · Codex 玻璃工坊")]
[assembly:AssemblyVersion("2.4.0.0")]
partial class Tool : IDisposable {
    static string Id=@"Local\CodexMist.Windows.";
    static string Home=AppDomain.CurrentDomain.BaseDirectory;
    static string Work=Path.Combine(Home,"logs");
    static void Log(string s){
        try{if(!Directory.Exists(Work))return;string path=Path.Combine(Work,"mist.log");
            if(File.Exists(path)&&new FileInfo(path).Length>120000)File.WriteAllText(path,"");
            File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff ")+s+Environment.NewLine);}
        catch{}
    }
    static bool Signal(string what){
        try{using(var e=EventWaitHandle.OpenExisting(Id+what)){e.Set();return true;}}catch(WaitHandleCannotBeOpenedException){return false;}
    }
    [STAThread] public static int Main(string[] args){
        try{
            Native.SetProcessDpiAwarenessContext(new H(-4));
            string arg=args.Length>0?args[0]:"";
            if(arg=="--stop"){Signal("stop");return 0;}
            if(arg!="--ui"&&arg!="--active"){
                if(Signal(arg=="--apply"?"resume":"show"))return 0;
                using(var proc=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                    arg=="--apply"?"--active":"--ui"){WorkingDirectory=Home,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden})){}
                return 0;
            }
            bool first;
            using(var m=new Mutex(true,Id+"one",out first)){
                if(!first){Signal(arg=="--active"?"resume":"show");return 0;}
                var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                a.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs e){
                    Log("UI exception "+e.Exception.GetType()+" "+e.Exception.Message+" "+e.Exception.StackTrace);
                    e.Handled=true;a.Shutdown(1);
                };
                using(var tool=new Tool()){tool.Init(arg=="--active");return a.Run();}
            }
        }catch(Exception e){Log("Start error "+e.GetType()+" "+e.Message+" "+e.StackTrace);return 1;}
    }
    readonly DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Background);
    readonly int selfPid=Process.GetCurrentProcess().Id;
    readonly EventWaitHandle show=new EventWaitHandle(false,EventResetMode.AutoReset,Id+"show"),
        resume=new EventWaitHandle(false,EventResetMode.AutoReset,Id+"resume"),
        stop=new EventWaitHandle(false,EventResetMode.AutoReset,Id+"stop");
    readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
    readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
    Window panel;
    private GlassWindow glass;
    readonly Frost preview=new Frost(true);
    readonly Image original=new Image{Stretch=Stretch.UniformToFill,Visibility=Visibility.Collapsed};
    readonly Dictionary<string,ImageSource> cache=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,Button> items=new Dictionary<string,Button>(StringComparer.OrdinalIgnoreCase);
    readonly List<KeyValuePair<Image,string>> tiles=new List<KeyValuePair<Image,string>>();
    bool decoding;
    readonly Dictionary<string,Button> swatches=new Dictionary<string,Button>();
    readonly Dictionary<string,string> tones=new Dictionary<string,string>{{"neutral","原色"},{"mint","薄荷"},{"blue","冰蓝"},{"violet","藤紫"},{"amber","琥珀"}};
    List<MediaFile> library;
    Feed feed;
    Preferences applied,draft;
    H host,foreground;
    int hostPid;
    bool enabled,editing,busy,disposed,previewPaused;
    bool bindPending;
    long bindAt,bindRetry,orderReport;
    int repairsReported;
    long lastUse,recheck;
    int shownFrames;
    long Now{get{return DateTime.UtcNow.Ticks/10000;}}
    T Get<T>(string n)where T:class{return (T)panel.FindName(n);}
    Button Btn(string n){return Get<Button>(n);}
    TextBlock Txt(string n){return Get<TextBlock>(n);}
    CheckBox Check(string n){return Get<CheckBox>(n);}
    TextBox Edit(string n){return Get<TextBox>(n);}
    Slider Bar(string n){return Get<Slider>(n);}
    void Click(string n,Action a){Btn(n).Click+=delegate{a();};}
    static Brush B(string v){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(v));b.Freeze();return b;}
    void Theme(Button b,bool yes){
        b.Background=B(yes?"#203E40":"#1D2633");b.Foreground=B(yes?"#96EBD9":"#CDDAE8");
        b.BorderBrush=B(yes?"#4C918B":"#303B4C");
    }
    void Init(bool startActive){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))panel=(Window)XamlReader.Load(s);
        var area=SystemParameters.WorkArea;double scale=Math.Min(1,Math.Min((area.Width-30)/1036,(area.Height-24)/724));
        panel.Width=1036*scale;panel.Height=724*scale;
        glass=new GlassWindow();
        feed=new Feed(panel.Dispatcher);feed.Updated=UpdatePicture;
        applied=Preferences.Load();draft=applied.Copy();
        var pg=Get<Grid>("Preview");pg.Children.Add(preview);pg.Children.Add(original);
        Get<Grid>("Header").MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
            if(e.ButtonState==MouseButtonState.Pressed)panel.DragMove();
        };
        panel.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs e){if(!disposed){e.Cancel=true;Dismiss();}};
        panel.Activated+=delegate{ReturnToPreview();};
        panel.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape)Dismiss();};
        panel.PreviewDragOver+=delegate(object o,DragEventArgs e){e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        panel.Drop+=delegate(object o,DragEventArgs e){
            if(e.Data.GetDataPresent(DataFormats.FileDrop)){var a=(string[])e.Data.GetData(DataFormats.FileDrop);if(a.Length>0)LoadPath(a[0]);}
        };
        Click("Min",()=>panel.WindowState=WindowState.Minimized);
        Click("Hide",Dismiss);Click("Exit",Quit);
        Click("Apply",Apply);Click("Disable",Disable);
        Click("Browse",Browse);Click("Load",()=>LoadPath(Edit("PathInput").Text));
        Edit("PathInput").KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Return){LoadPath(Edit("PathInput").Text);e.Handled=true;}};
        Click("Library",()=>Mode("library"));Click("Local",()=>Mode("local"));Click("Follow",()=>Mode("follow"));
        Click("Reload",delegate{library=null;cache.Clear();if(draft.Mode=="library")DrawList();Select(true);});
        Click("Soft",()=>Preset(28,16,-8,"neutral"));Click("Deep",()=>Preset(34,23,-37,"violet"));
        Click("Clear",()=>Preset(32,3,-4,"neutral"));Click("Paper",()=>Preset(16,38,-20,"mint"));
        Click("Reset",delegate{Check("Protect").IsChecked=true;Preset(28,16,-8,"neutral");});
        Check("Protect").Click+=delegate{Tune();};Check("Original").Click+=delegate{Compare();};
        foreach(var k in new string[]{"Strength","Light","Blur"})Bar(k).ValueChanged+=delegate{Tune();};
        string[] colors={"#B4BFCE","#78D7C3","#7EA2F2","#B394E3","#E4B67C"};int i=0;
        foreach(string name in tones.Keys){
            string key=name;var dot=new Border{CornerRadius=new CornerRadius(10),Background=B(colors[i++]),Height=20,Width=20};
            var btn=new Button{Height=31,Width=31,Margin=new Thickness(0,0,9,0),Padding=new Thickness(2),Content=dot,
                Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,ToolTip=tones[key]};
            btn.Click+=delegate{draft.Tint=key;Tune();};Get<StackPanel>("Colors").Children.Add(btn);swatches[key]=btn;
        }
        Edit("Search").TextChanged+=delegate{if(!busy)DrawList();};
        Edit("PathInput").TextChanged+=delegate{
            if(!busy&&editing&&draft.Mode=="local"&&Edit("PathInput").Text!=draft.File){
                Btn("Apply").IsEnabled=false;
                Txt("Info").Text="按 Enter 或点击“载入路径”预览新文件。";
            }
        };
        Check("Family").Click+=delegate{DrawList();};
        Get<ScrollViewer>("Scroll").ScrollChanged+=delegate{LoadTiles();};
        tray.Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
        tray.Text="雾面 · Codex 玻璃工坊";
        menu.Items.Add("打开玻璃工坊",null,delegate{Open();});
        string controller=Path.Combine(Home,"MistLink.exe");
        var linked=new Forms.ToolStripMenuItem("随 Codex 启停");
        menu.Opening+=delegate{
            linked.Enabled=File.Exists(controller);
            EventWaitHandle ev;
            linked.Checked=EventWaitHandle.TryOpenExisting(Id+"link.quit",out ev);
            if(ev!=null)ev.Dispose();
        };
        linked.Click+=delegate{
            try{
                using(var p=Process.Start(new ProcessStartInfo(controller,linked.Checked?"--disable":"--enable"){
                    UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Home})){
                    if(!p.WaitForExit(4000)||p.ExitCode!=0)throw new Exception();
                }
            }catch{tray.ShowBalloonTip(3200,"雾面","联动设置未确认，请检查启动文件夹和工具位置。",Forms.ToolTipIcon.Warning);}
        };
        menu.Items.Add(linked);
        menu.Items.Add("关闭效果",null,delegate{Disable();});
        menu.Items.Add("退出并还原",null,delegate{Quit();});
        tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{Open();};tray.Visible=true;
        tick.Interval=TimeSpan.FromMilliseconds(95);tick.Tick+=Pulse;
        host=Native.Target();lastUse=Now;
        if(startActive)Restore();
        else Open();
        tick.Start();Log("Ready. Active="+enabled);
    }
    void Restore(){
        applied=Preferences.Load();
        enabled=true;
        lastUse=Now;recheck=0;foreground=H.Zero;
        // Let WPF enter the dispatcher and wait for a real foreground host before
        // starting the saved media. No settings window or simulated clicks.
        if(!editing)bindPending=true;
        else Txt("State").Text="当前效果已开启";
        Log("Restored "+applied.Mode+" mix="+applied.Strength+" blur="+applied.Blur+
            " light="+applied.Light+" tint="+applied.Tint+" protect="+applied.Protect);
    }
    void QueueBinding(){
        bindPending=true;bindAt=Now;bindRetry=0;
    }
    void BindToHost(){
        if(!enabled||!feed.Valid||feed.Picture==null)return;
        glass.Frost.Apply(applied);
        glass.Frost.SetImage(feed.Picture);
        glass.Frost.InvalidateVisual();
        bindRetry=Now+550;
    }
    void ReturnToPreview(){
        if(!editing||!previewPaused||disposed)return;
        previewPaused=false;glass.Conceal();
        feed.Select(draft,false);UpdatePicture();
    }
    void Open(){
        if(!editing){
            editing=true;previewPaused=false;draft=applied.Copy();glass.Conceal();
            busy=true;Check("Original").IsChecked=false;Check("Protect").IsChecked=draft.Protect;
            Bar("Strength").Value=draft.Strength;Bar("Light").Value=draft.Light;Bar("Blur").Value=draft.Blur;
            if(draft.Mode=="local")Edit("PathInput").Text=draft.File;
            busy=false;Tune();Tabs();Select(false);
        }
        panel.WindowState=WindowState.Normal;panel.Show();panel.Activate();
        Native.SetForegroundWindow(new WindowInteropHelper(panel).Handle);
        Txt("State").Text=enabled?"当前效果已开启":"仅预览 · 未应用";
    }
    void Dismiss(){
        if(!editing)return;
        editing=false;previewPaused=false;panel.Hide();
        if(enabled){feed.Select(applied,false);QueueBinding();}else feed.Stop();
    }
    void Apply(){
        if(!feed.Valid)return;
        try{draft.Save();}
        catch(Exception ex){
            if(!(ex is IOException)&&!(ex is UnauthorizedAccessException))throw;
            Txt("Info").Text="无法保存偏好，请解压到当前用户可写的目录。";
            return;
        }
        applied=draft.Copy();editing=false;previewPaused=false;enabled=true;
        panel.Hide();QueueBinding();BindToHost();
        lastUse=Now;host=Native.Target();recheck=0;foreground=H.Zero;
        if(host!=H.Zero)Native.SetForegroundWindow(host);
        Log("Apply "+applied.Mode+" mix="+applied.Strength+" blur="+applied.Blur+" light="+applied.Light+" protection="+applied.Protect);
    }
    void Disable(){
        enabled=false;previewPaused=false;glass.Conceal();glass.Frost.SetImage(null);feed.Stop();
        if(editing){editing=false;panel.Hide();}
        Log("Disabled, background released.");
    }
    void Mode(string mode){
        if(mode==draft.Mode)return;
        string previous=feed.PathNow;
        draft.Mode=mode;
        if(mode=="library"){
            EnsureLibrary();var chosen=library.FirstOrDefault(m=>m.General&&m.FileName.Equals(previous,StringComparison.OrdinalIgnoreCase));
            if(chosen==null&&applied.Mode=="library")chosen=library.FirstOrDefault(m=>m.FileName==applied.File);
            draft.File=chosen!=null?chosen.FileName:"";
        }
        if(mode=="local")draft.File=Edit("PathInput").Text.Trim().Trim('"');
        if(mode=="follow")draft.File="";
        Tabs();Select(false);
    }
    void Tabs(){
        Theme(Btn("Library"),draft.Mode=="library");Theme(Btn("Local"),draft.Mode=="local");Theme(Btn("Follow"),draft.Mode=="follow");
        Get<Grid>("ListArea").Visibility=draft.Mode=="library"?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("LocalArea").Visibility=draft.Mode=="local"?Visibility.Visible:Visibility.Collapsed;
        Get<StackPanel>("FollowArea").Visibility=draft.Mode=="follow"?Visibility.Visible:Visibility.Collapsed;
        if(draft.Mode=="library")DrawList();
    }
    void EnsureLibrary(){if(library==null){library=MediaFile.Index();Log("Local catalog: "+library.Count);}}
    void DrawList(){
        if(draft.Mode!="library")return;
        EnsureLibrary();var wrap=Get<WrapPanel>("Cards");wrap.Children.Clear();items.Clear();tiles.Clear();
        var search=Edit("Search").Text.Trim();Txt("SearchHint").Visibility=search==""?Visibility.Visible:Visibility.Collapsed;
        var filtered=library.Where(z=>(z.General||Check("Family").IsChecked!=true)&&(search==""||z.Title.IndexOf(search,StringComparison.CurrentCultureIgnoreCase)>=0||z.Id.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
        Txt("Count").Text="已显示 "+filtered.Count+" / "+library.Count+" 项";
        foreach(var media in filtered){
            var f=media;var stack=new StackPanel{Width=145};
            var pic=new Image{Height=76,Width=145,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,145,76),5,5)};
            var place=new Grid{Height=76,Width=145,Background=B("#111721")};place.Children.Add(pic);
            var badge=new Border{CornerRadius=new CornerRadius(4),Background=B("#B3111820"),HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Bottom,Padding=new Thickness(5,1,5,1),Margin=new Thickness(5),
                Child=new TextBlock{FontSize=10,Text=f.Kind,Foreground=Brushes.White}};
            place.Children.Add(badge);stack.Children.Add(place);
            stack.Children.Add(new TextBlock{Text=f.Title,FontSize=11.5,Margin=new Thickness(2,6,2,1),TextTrimming=TextTrimming.CharacterEllipsis});
            var card=new Button{Width=157,Height=111,Content=stack,Margin=new Thickness(3,3,3,5),Padding=new Thickness(4),ToolTip=f.Title+"\n"+f.Id};
            card.Click+=delegate{draft.File=f.FileName;Highlight();Select(false);};
            items[f.FileName]=card;wrap.Children.Add(card);
            tiles.Add(new KeyValuePair<Image,string>(pic,f.Preview));
        }
        if(filtered.Count==0)wrap.Children.Add(new TextBlock{Text="没有匹配的本地壁纸。",Margin=new Thickness(5,16,0,0),Foreground=B("#A9B5C6")});
        Get<ScrollViewer>("Scroll").ScrollToHome();Highlight();
        panel.Dispatcher.BeginInvoke(DispatcherPriority.Background,(Action)LoadTiles);
    }
    async void LoadTiles(){
        if(decoding)return;
        decoding=true;
        try{
            while(!disposed&&editing&&draft.Mode=="library"){
                var scroll=Get<ScrollViewer>("Scroll");
                int first=Math.Max(0,((int)(scroll.VerticalOffset/119)-1)*2);
                int end=Math.Min(first+14,tiles.Count);
                string path=null;
                for(int j=first;j<end;j++){
                    var pair=tiles[j];
                    if(pair.Key.Source!=null||String.IsNullOrEmpty(pair.Value))continue;
                    if(cache.ContainsKey(pair.Value)){pair.Key.Source=cache[pair.Value];continue;}
                    path=pair.Value;break;
                }
                if(path==null)break;
                try{cache[path]=await System.Threading.Tasks.Task.Run(()=>MediaFile.Bitmap(path,192));}
                catch{cache[path]=null;}
            }
        }finally{decoding=false;}
    }
    void Highlight(){foreach(var it in items)Theme(it.Value,it.Key.Equals(draft.File,StringComparison.OrdinalIgnoreCase));}
    void Browse(){
        var dlg=new Microsoft.Win32.OpenFileDialog{Title="选择本地壁纸",CheckFileExists=true,Multiselect=false,
            Filter="图片、视频或 Wallpaper Engine 场景|*.jpg;*.jpeg;*.png;*.bmp;*.tiff;*.gif;*.webp;*.mp4;*.mov;*.m4v;*.wmv;*.webm;*.avi;*.mkv;project.json;scene.pkg;scene.json|所有文件|*.*"};
        if(dlg.ShowDialog(panel)==true)LoadPath(dlg.FileName);
    }
    void LoadPath(string path){
        string f=Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')).Replace('/','\\');
        if(f.Length>2&&f[1]==':'&&(Directory.Exists(f)||Path.GetFileName(f).Equals("project.json",StringComparison.OrdinalIgnoreCase))){
            var m=MediaFile.Project(Directory.Exists(f)?f:Path.GetDirectoryName(f),false);if(m!=null)f=m.FileName;
        }
        Edit("PathInput").Text=f;draft.Mode="local";draft.File=f;Tabs();Select(true);
    }
    void Select(bool reload){feed.Select(draft,reload);UpdatePicture();}
    void UpdatePicture(){
        if(disposed)return;
        if(!editing||previewPaused){
            if(feed.Valid){QueueBinding();BindToHost();}
            else{glass.Conceal();glass.Frost.SetImage(null);}
            return;
        }
        preview.SetImage(feed.Picture);original.Source=feed.Picture;Compare();
        string f=feed.PathNow;
        var p=String.IsNullOrEmpty(f)?null:MediaFile.Project(Path.GetDirectoryName(f),false);
        string name=p!=null?p.Title:Path.GetFileName(f);
        if(string.IsNullOrEmpty(name))name=draft.Mode=="library"?"请在左侧选择壁纸":draft.Mode=="local"?"未选择文件":"主屏幕";
        Txt("Selected").Text=name;Txt("Selected").ToolTip=f;Txt("FollowTitle").Text=name;
        if(draft.Mode=="follow")Get<Image>("FollowImage").Source=feed.Picture;else Get<Image>("FollowImage").Source=null;
        Txt("Info").Text=draft.Mode=="library"&&f==""?"使用已下载的场景或视频，不切换系统桌面。":feed.Message;
        Txt("Info").ToolTip=Txt("Info").Text;Btn("Apply").IsEnabled=feed.Valid;
    }
    void Compare(){
        bool raw=Check("Original").IsChecked==true;
        original.Visibility=raw?Visibility.Visible:Visibility.Collapsed;
        preview.Visibility=raw||feed.Picture==null?Visibility.Hidden:Visibility.Visible;
        Get<Grid>("Sample").Visibility=raw?Visibility.Hidden:Visibility.Visible;
    }
    void Preset(int mix,int blur,int light,string tint){
        busy=true;Bar("Strength").Value=mix;Bar("Blur").Value=blur;Bar("Light").Value=light;draft.Tint=tint;busy=false;Tune();
    }
    void Tune(){
        if(busy)return;
        draft.Strength=(int)Bar("Strength").Value;draft.Blur=(int)Bar("Blur").Value;draft.Light=(int)Bar("Light").Value;
        draft.Protect=Check("Protect").IsChecked==true;
        Txt("V1").Text=draft.Strength+"%";Txt("V2").Text=draft.Blur+" px";Txt("V3").Text=draft.Light.ToString("+0;-0;0")+"%";
        if(draft.Tint==null||!tones.ContainsKey(draft.Tint))draft.Tint="neutral";
        Txt("TintName").Text=tones[draft.Tint];
        foreach(var item in swatches)item.Value.BorderBrush=item.Key==draft.Tint?B("#BFF9EB"):Brushes.Transparent;
        Theme(Btn("Soft"),draft.Strength==28&&draft.Blur==16&&draft.Light==-8);
        Theme(Btn("Clear"),draft.Strength==32&&draft.Blur==3&&draft.Light==-4);
        Theme(Btn("Deep"),draft.Strength==34&&draft.Blur==23&&draft.Light==-37);
        Theme(Btn("Paper"),draft.Strength==16&&draft.Blur==38&&draft.Light==-20);
        preview.Apply(draft);
    }
    void Pulse(object sender,EventArgs e){
        if(stop.WaitOne(0)){Quit();return;}
        if(resume.WaitOne(0)&&!enabled)Restore();
        if(show.WaitOne(0))Open();
        long ms=Now;
        H f=Native.GetForegroundWindow();
        // Focus chooses the preferred Codex window, not whether the wallpaper
        // exists. Keep tracking it when another process becomes active.
        bool lost=host!=H.Zero&&(!Native.OnDesktop(host)||Native.Pid(host)!=hostPid);
        if(f!=foreground||lost||ms>=recheck){
            H prior=host;
            foreground=f;
            if(Native.IsCodex(f))host=f;
            else if(lost||!Native.IsCodex(host))host=Native.Target();
            hostPid=host==H.Zero?0:Native.Pid(host);
            recheck=ms+(host==H.Zero?350:2500);
            if(host!=H.Zero&&prior!=host)QueueBinding();
        }
        // A panel behind Codex must never suppress the saved wallpaper. Keep
        // the draft separate; returning to the panel resumes that preview.
        if(editing){
            if(enabled&&host!=H.Zero&&!previewPaused&&!panel.IsActive&&
                (f==host||Native.Pid(f)!=selfPid)){
                previewPaused=true;feed.Select(applied,false);QueueBinding();
            }
            if(!previewPaused){
                feed.Tick(draft);lastUse=ms;
                if(enabled&&host!=H.Zero&&feed.Valid&&draft.Mode==applied.Mode&&draft.File==applied.File){
                    if(!glass.IsVisible)BindToHost();
                    glass.Track(host,feed.Picture);
                }else glass.Conceal();
                return;
            }
        }
        if(!enabled)return;
        if(host==H.Zero){
            glass.Conceal();
            if(feed.Active&&ms-lastUse>6000){feed.Stop();glass.Frost.SetImage(null);}
            return;
        }
        if(!feed.Active)feed.Select(applied,true);
        else if(ms-lastUse>480&&applied.Mode=="follow")feed.Select(applied,false);
        lastUse=ms;feed.Tick(applied);
        if(feed.Valid&&feed.Picture!=null){
            if(bindPending&&ms>=bindRetry)BindToHost();
            bool ready=glass.Track(host,feed.Picture);
            if(glass.Misses>0&&ms>=orderReport){
                orderReport=ms+10000;
                Log("Layer still below Codex; retry scheduled, pid="+Native.Pid(host));
            }
            if(ready&&glass.Repairs!=repairsReported){
                repairsReported=glass.Repairs;
                Log("Verified repaired layer above Codex pid="+Native.Pid(host)+" via "+glass.Placement);
            }
            if(ready&&bindPending){
                Log("Verified layer above Codex pid="+Native.Pid(host)+" hwnd="+host+" via "+glass.Placement+
                    "; media="+feed.Message+"; delay="+Math.Max(0,ms-bindAt)+"ms; panel="+editing);
                bindPending=false;
            }else if(!ready&&!bindPending)QueueBinding();
            if(!ready&&ms-bindAt>3000){
                glass.Conceal();QueueBinding();Log("Retry display after layout timeout");
            }
            if(feed.Frames>8&&shownFrames==0){shownFrames=1;Log("Live scene: 9 frames. Surface visible="+glass.IsVisible);}
        }else glass.Conceal();
    }
    void Quit(){Dispose();Application.Current.Shutdown();}
    public void Dispose(){
        if(disposed)return;disposed=true;tick.Stop();tray.Visible=false;
        if(glass!=null)glass.Close();if(feed!=null)feed.Dispose();if(panel!=null)panel.Close();
        tray.Dispose();menu.Dispose();show.Dispose();resume.Dispose();stop.Dispose();Log("Exited; all presentation windows released.");
    }
}
