using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Interop;
using H=System.IntPtr;

sealed class Frost:Grid {
    readonly Image image=new Image{Stretch=Stretch.UniformToFill};
    readonly BlurEffect blur=new BlurEffect{KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
    readonly Border tint=new Border(),light=new Border(),reflection=new Border();
    readonly Grid content=new Grid{ClipToBounds=true};
    static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
    static LinearGradientBrush Mask(bool horiz,params double[] values){
        var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=horiz?new Point(1,0):new Point(0,1)};
        for(int i=0;i<values.Length;i+=2)g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)values[i+1],255,255,255),values[i]));
        g.Freeze();return g;
    }
    static readonly Brush Side=Mask(true,0,255,.15,238,.32,147,.64,140,.80,181,1,250);
    static readonly Brush Floor=Mask(false,0,240,.12,255,.69,255,.89,164,1,150);
    readonly bool miniature;
    public Frost(bool preview){
        miniature=preview;IsHitTestVisible=false;ClipToBounds=true;
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.Linear);
        Children.Add(content);content.Children.Add(image);content.Children.Add(light);content.Children.Add(tint);
        var glint=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.87)};
        glint.GradientStops.Add(new GradientStop(C("#45ECFAFF"),0));
        glint.GradientStops.Add(new GradientStop(C("#03DEF5FF"),.28));
        glint.GradientStops.Add(new GradientStop(C("#00000000"),.72));
        glint.GradientStops.Add(new GradientStop(C("#22D4DEFF"),1));
        reflection.Background=glint;
        reflection.BorderBrush=new SolidColorBrush(C("#72EAFBFF"));reflection.BorderThickness=new Thickness(1);
        content.Children.Add(reflection);
    }
    public void SetImage(ImageSource picture){image.Source=picture;Visibility=picture!=null?Visibility.Visible:Visibility.Hidden;}
    public bool Ready(ImageSource picture){
        return picture!=null && image.Source==picture && image.IsVisible &&
            image.ActualWidth>10 && image.ActualHeight>10 && IsLoaded && IsVisible;
    }
    public void Apply(Preferences p){
        double radius=p.Blur*(miniature?.30:1.0);
        blur.Radius=radius;image.Effect=radius==0?null:blur;
        image.Margin=new Thickness(-Math.Ceiling(radius*1.1));
        light.Background=p.Light<0?Brushes.Black:Brushes.White;light.Opacity=Math.Abs(p.Light)*.01;
        tint.Background=new SolidColorBrush(C(p.Tint=="blue"?"#527ACA":p.Tint=="mint"?"#4EAF9D":p.Tint=="violet"?"#9573BA":p.Tint=="amber"?"#D29762":"#ABBBCD"));
        tint.Opacity=p.Tint=="neutral"?.035:.25;
        content.OpacityMask=p.Protect?Side:null;OpacityMask=p.Protect?Floor:null;
        Opacity=p.Strength*.01;
    }
}
sealed class GlassWindow:Window {
    public readonly Frost Frost=new Frost(false);
    H hwnd,attached;Native.Box last;
    long retryAfter;
    int misses;
    public string Placement{get;private set;}
    public int Misses{get{return misses;}}
    public int Repairs{get;private set;}
    public GlassWindow(){
        Title="Mist | Codex surface";AllowsTransparency=true;Background=Brushes.Transparent;
        WindowStyle=WindowStyle.None;ShowInTaskbar=false;ShowActivated=false;
        ResizeMode=ResizeMode.NoResize;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-4000;Top=-4000;Width=1;Height=1;
        Content=Frost;
        SourceInitialized+=delegate{
            hwnd=new WindowInteropHelper(this).Handle;
            int flags=Native.GetWindowLong(hwnd,-20);
            Native.SetWindowLong(hwnd,-20,(flags|0x080800A0)&~0x40000);
            HwndSource.FromHwnd(hwnd).AddHook(delegate(H h,int msg,H w,H l,ref bool handled){
                if(msg==0x84){handled=true;return new H(-1);}
                if(msg==0x21){handled=true;return new H(3);}
                return H.Zero;
            });
        };
    }
    // Native activation can restack the host after its first frame. An existing
    // but occluded HWND does not mean the wallpaper is actually being shown.
    bool Above(H host){
        H w=host;
        for(int i=0;i<256;i++){
            w=Native.GetWindow(w,3);
            if(w==hwnd)return true;
            if(w==H.Zero)return false;
            // The layer must be the nearest visible window *above Codex*,
            // not above the application covering it.
            if(Native.OnDesktop(w))return false;
        }
        return false;
    }
    // After a real Codex relaunch, HWND_TOP can return success while leaving the
    // nonactivating surface *below* the new foreground process. Insert behind
    // the actual window preceding the host, rather than asking for global top.
    bool Place(H host,Native.Box b,bool moveInStack){
        const int quiet=0x10|0x200, show=0x40, keepOrder=0x04;
        H predecessor=Native.GetWindow(host,3);
        if(!Native.OnDesktop(host))return false;
        int flags=quiet|show;
        if(!moveInStack||predecessor==hwnd){
            flags|=keepOrder;
            predecessor=H.Zero;
            Placement="keep";
        }else Placement=predecessor==H.Zero?"head":"predecessor";
        bool moved=Native.SetWindowPos(hwnd,predecessor,b.X,b.Y,b.W,b.Height,flags);
        // Do not retain a topmost flag, even if the predecessor was topmost.
        if((Native.GetWindowLong(hwnd,-20)&8)!=0)
            Native.SetWindowPos(hwnd,new H(-2),0,0,0,0,quiet|3);
        if(!Native.OnDesktop(host)){Conceal();return false;}
        if(moved&&Native.IsWindowVisible(hwnd)&&Above(host)&&(Native.GetWindowLong(hwnd,-20)&8)==0){
            if(Opacity!=1)Opacity=1;
            return true;
        }
        Opacity=0;
        // The predecessor can vanish during the call (for example an IME
        // popup). Re-read the order on the next pass without stealing focus.
        misses++;
        retryAfter=DateTime.UtcNow.Ticks/10000+Math.Min(700,90*misses);
        return false;
    }
    public bool Track(H host,ImageSource picture){
        if(!Native.OnDesktop(host)){Conceal();return false;}
        var b=Native.Bounds(host);
        if(b.W<340||b.Height<240){Conceal();return false;}
        long now=DateTime.UtcNow.Ticks/10000;
        if(now<retryAfter)return false;
        bool first=!IsVisible||attached!=host;
        if(!IsVisible){Opacity=0;Show();}
        bool covered=!first&&(Opacity==0||!Native.IsWindowVisible(hwnd)||!Above(host));
        Native.Box rect;
        bool shifted=!Native.GetWindowRect(hwnd,out rect)||rect.W!=b.W||rect.Height!=b.Height||rect.X!=b.X||rect.Y!=b.Y;
        if(first||covered||shifted||b.X!=last.X||b.Y!=last.Y||b.W!=last.W||b.Height!=last.Height){
            if(!Place(host,b,first||covered))return false;
            if(covered||misses>0)Repairs++;
            misses=0;retryAfter=0;
            last=b;attached=host;
            Frost.Clip=new RectangleGeometry(new Rect(0,0,b.W/VisualTreeHelper.GetDpi(this).DpiScaleX,b.Height/VisualTreeHelper.GetDpi(this).DpiScaleY),Native.IsZoomed(host)?0:7,Native.IsZoomed(host)?0:7);
            Frost.InvalidateVisual();
        }
        return Native.IsWindowVisible(hwnd)&&Frost.Ready(picture)&&Above(host);
    }
    public void Conceal(){attached=H.Zero;retryAfter=0;misses=0;if(IsVisible){Opacity=0;Hide();}}
}
