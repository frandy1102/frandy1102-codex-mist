using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using H=System.IntPtr;

public class Preferences {
    public string Mode="follow",File="",Tint="neutral";
    public int Strength=28,Blur=16,Light=-8;
    public bool Protect=true;
    public Preferences Copy(){return (Preferences)MemberwiseClone();}
    public static string Location{get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"偏好.json");}}
    public static Preferences Load(){
        try{var p=new JavaScriptSerializer().Deserialize<Preferences>(System.IO.File.ReadAllText(Location));
            if(p!=null&&(p.Mode=="follow"||p.Mode=="local"||p.Mode=="library")){
                p.Strength=Math.Max(3,Math.Min(55,p.Strength));p.Blur=Math.Max(0,Math.Min(60,p.Blur));p.Light=Math.Max(-75,Math.Min(60,p.Light));return p;}
        }catch{}return new Preferences();
    }
    public void Save(){
        var s=new JavaScriptSerializer().Serialize(this);
        System.IO.File.WriteAllText(Location,s,new System.Text.UTF8Encoding(false));
    }
}
public class MediaFile {
    public string FileName,Preview,Id,Title,Kind;
    public bool General;
    static readonly string[] Movies={".mp4",".m4v",".mov",".wmv",".webm",".avi",".mkv"};
    static readonly string[] Pictures={".png",".jpg",".jpeg",".bmp",".tif",".tiff",".gif",".webp"};
    public static bool Scene(string p){string n=Path.GetFileName(p).ToLowerInvariant();return n=="scene.pkg"||n=="scene.json";}
    public static bool Movie(string p){return Movies.Contains(Path.GetExtension(p).ToLowerInvariant());}
    public static bool Image(string p){return Pictures.Contains(Path.GetExtension(p).ToLowerInvariant());}
    public static bool Local(string p){
        return !string.IsNullOrEmpty(p)&&p.Length>3&&p[1]==':'&&(p[2]=='\\'||p[2]=='/')&&p.IndexOfAny(new char[]{'"','\r','\n','\0'})<0&&File.Exists(p);
    }
    static string Child(string root,string s){
        if(String.IsNullOrWhiteSpace(s)||Path.IsPathRooted(s))return "";
        string f=Path.GetFullPath(Path.Combine(root,s));
        return f.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)&&Local(f)?f:"";
    }
    static string Value(Dictionary<string,object> o,string k){
        object v;return o.TryGetValue(k,out v)&&v!=null?v.ToString():"";
    }
    public static MediaFile Project(string folder,bool builtin){
        try {
            string j=Path.Combine(folder,"project.json");if(!File.Exists(j)||new FileInfo(j).Length>4194304)return null;
            var data=new JavaScriptSerializer{MaxJsonLength=4194304}.Deserialize<Dictionary<string,object>>(File.ReadAllText(j));
            string type=Value(data,"type").ToLowerInvariant(),target=Child(folder,Value(data,"file"));
            if(type=="scene"){
                string pkg=Child(folder,"scene.pkg");if(pkg!="")target=pkg;
                if(!Scene(target))return null;
            }else if(type=="video"){
                if(!Movie(target))return null;
            }else return null;
            if(!Local(target))return null;
            string name=Value(data,"title").Replace("\n"," ").Replace("\r"," ").Trim();
            string id=Path.GetFileName(folder);
            return new MediaFile{FileName=target,Preview=Child(folder,Value(data,"preview")),Id=id,Title=name==""?id:name,
                Kind=type=="scene"?"场景":"视频",General=builtin||Value(data,"contentrating").Equals("Everyone",StringComparison.OrdinalIgnoreCase)};
        }catch{return null;}
    }
    public static List<MediaFile> Index(){
        var result=new List<MediaFile>();
        foreach(string root in SteamPaths.Catalogs()){
            if(!Directory.Exists(root))continue;
            try{
                bool built=String.Equals(Path.GetFileName(root),"defaultprojects",StringComparison.OrdinalIgnoreCase);
                foreach(string d in Directory.GetDirectories(root).OrderByDescending(x=>Directory.GetLastWriteTimeUtc(x))){
                    MediaFile m=Project(d,built);if(m!=null)result.Add(m);
                }
            }catch(UnauthorizedAccessException){}catch(IOException){}
        }
        return result;
    }
    public static BitmapSource Bitmap(string file,int width){
        if(!Local(file))return null;
        using(var fs=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            BitmapImage b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
            b.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            b.StreamSource=fs;b.DecodePixelWidth=width;b.EndInit();b.Freeze();return b;
        }
    }
}
sealed class Feed:IDisposable {
    Engine we;
    Dispatcher ui;
    public string PathNow="",Message="准备中";
    public ImageSource Picture;
    public bool Valid,Active;
    public Action Updated;
    public int Frames;
    SceneCapture cap;
    WriteableBitmap live;
    MediaPlayer video;

    bool requested,waiting;
    int sequence;
    long deadline,sourceTime,followAt,videoDeadline,videoProgress,videoPoll;
    int videoRetries;
    H handle;
    public Feed(Dispatcher dispatcher){ui=dispatcher;we=new Engine();}
    static long Now{get{return DateTime.UtcNow.Ticks/10000;}}
    void State(string s,bool ok){Message=s;Valid=ok;Updated();}
    public void Stop(){
        sequence++;waiting=false;Valid=false;Active=false;requested=false;
        if(cap!=null){cap.Dispose();cap=null;}
        we.CloseScene();handle=H.Zero;
        if(video!=null){video.Close();video=null;}
        videoDeadline=0;videoPoll=0;videoRetries=0;
        live=null;Picture=null;PathNow="";Frames=0;
    }
    public void Select(Preferences p,bool force){
        string f=p.Mode=="follow"?we.Current():p.File;
        followAt=Now+12000;
        if(!force&&Active&&f==PathNow)return;
        Stop();Active=true;
        if(!MediaFile.Local(f)){
            if(p.Mode=="follow")followAt=Now+3500;
            State(p.Mode=="follow"?"等待 Wallpaper Engine 启动，将自动重试":"请选择本机文件",false);return;
        }
        f=Path.GetFullPath(f);PathNow=f;
        try{
            if(MediaFile.Scene(f)){
                if(!we.OpenScene(f)){followAt=Now+3500;State("等待 Wallpaper Engine 启动，将自动重试",false);return;}
                sourceTime=Now;deadline=Now+8000;waiting=true;requested=true;
                State("正在载入动态场景…",false);
            }else if(MediaFile.Movie(f)){
                int id=sequence;
                videoDeadline=Now+7500;videoProgress=-1;videoPoll=Now+750;
                var mp=new MediaPlayer();video=mp;mp.IsMuted=true;mp.Volume=0;
                mp.MediaOpened+=delegate{
                    if(sequence!=id)return;
                    if(!mp.HasVideo){State("此视频无法解码，请更换文件",false);return;}
                    Picture=new DrawingImage(new VideoDrawing{Player=mp,Rect=new Rect(0,0,mp.NaturalVideoWidth,mp.NaturalVideoHeight)});
                    mp.Play();videoDeadline=Now+6000;State("视频 · 静音循环",true);
                };
                mp.MediaEnded+=delegate{if(sequence==id){mp.Position=TimeSpan.Zero;mp.Play();}};
                mp.MediaFailed+=delegate{if(sequence==id)State("视频无法解码，请尝试 H.264 格式的 MP4",false);};
                State("正在载入视频…",false);mp.Open(new Uri(f,UriKind.Absolute));
            }else if(MediaFile.Image(f)){
                Picture=MediaFile.Bitmap(f,1920);State("本地图片",true);
            }else State("不支持这个格式，请选择图片、视频或场景",false);
        }catch(Exception ex){State("加载失败："+ex.Message,false);}
    }
    void Receive(byte[] data,int w,int h,int id){
        if(id!=sequence)return;
        // Never queue a second copy while the UI thread is busy.
        if(Interlocked.Exchange(ref busy,1)!=0)return;
        byte[] target=staging;
        if(target==null||target.Length!=data.Length)target=staging=new byte[data.Length];
        Buffer.BlockCopy(data,0,target,0,data.Length);
        ui.BeginInvoke(DispatcherPriority.Render,(Action)delegate{
            try{
                if(id!=sequence)return;
                if(live==null||live.PixelWidth!=w||live.PixelHeight!=h){
                    live=new WriteableBitmap(w,h,96,96,PixelFormats.Bgr32,null);Picture=live;
                }
                live.WritePixels(new Int32Rect(0,0,w,h),target,w*4,0);
                Frames++;
                if(!Valid)State("动态场景 · 已连接",true);
            }finally{Interlocked.Exchange(ref busy,0);}
        });
    }
    int busy;byte[] staging;
    public void Tick(Preferences p){
        if(!Active)return;
        if(video!=null&&Now>=videoPoll){
            videoPoll=Now+750;
            long position=Valid?video.Position.Ticks:-1;
            if(position>=0&&position!=videoProgress){
                videoProgress=position;videoDeadline=Now+6000;
            }else if(Now>videoDeadline&&videoRetries<3){
                int retries=videoRetries+1;
                Select(p,true);
                videoRetries=retries;
                return;
            }
        }
        if(p.Mode=="follow"&&Now>=followAt)Select(p,!Valid&&!requested);
        else if(!Valid&&!requested&&video==null&&Now>=followAt&&
                !String.IsNullOrEmpty(p.File)&&MediaFile.Scene(p.File))Select(p,true);
        if(!requested)return;
        if(waiting){
            if(Now>deadline){Fail("场景未响应，请点刷新");return;}
            if(Now-sourceTime<300)return;
            var w=we.Popup();
            if(w==H.Zero)return;
            we.Locate(w);handle=w;waiting=false;
            int id=sequence;
            cap=new SceneCapture();
            cap.NewFrame=(a,b,c)=>Receive(a,b,c,id);
            cap.Error=s=>ui.BeginInvoke((Action)delegate{if(id==sequence)Fail("无法读取场景画面");});
            try{cap.Start(w);}catch(Exception ex){Fail("场景连接失败："+ex.Message);}
        }else if(we.Popup()!=handle||(!Valid&&Now>deadline)){Fail("场景窗口已关闭，请点刷新");}
    }
    void Fail(string why){
        Stop();Active=true;followAt=Now+5500;State(why,false);
    }
    public void Dispose(){Stop();we.Dispose();}
}
