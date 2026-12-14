using System;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using H=System.IntPtr;

// Only attach to the private Wallpaper Engine render window, never the desktop or chat.
public sealed class SceneCapture:IDisposable {
    [ComImport,Guid("3628e81b-3cac-4c60-b7f4-23ce0e0c3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ItemFactory {void CreateForWindow(H h,ref Guid g,out H o);}
    [ComImport,Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Mem {void GetBuffer(out H bytes,out uint capacity);}
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(H adapter,int type,H sw,uint flags,H levels,uint num,uint version,out H device,out int level,out H context);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(H p, out H result);
    IDirect3DDevice device;
    Direct3D11CaptureFramePool pool;
    GraphicsCaptureSession session;
    int working;
    volatile bool disposed;
    public Action<byte[],int,int> NewFrame;
    public Action<string> Error;
    byte[] buffer;
    long next;
    static IDirect3DDevice CreateDevice(){
        H d=H.Zero,c=H.Zero,i=H.Zero,p=H.Zero;int level;
        try{
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(H.Zero,1,H.Zero,32,H.Zero,0,7,out d,out level,out c));
            var g=new Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d,ref g,out i));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(i,out p));
            return (IDirect3DDevice)Marshal.GetObjectForIUnknown(p);
        }finally{foreach(var v in new H[]{d,c,i,p})if(v!=H.Zero)Marshal.Release(v);}
    }
    public void Start(H hwnd){
        if(!GraphicsCaptureSession.IsSupported())throw new Exception("Windows 图形捕获不可用");
        device=CreateDevice();
        GraphicsCaptureItem item;
        var g=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
        var factory=(ItemFactory)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
        H result;factory.CreateForWindow(hwnd,ref g,out result);
        try{item=(GraphicsCaptureItem)Marshal.GetObjectForIUnknown(result);}
        finally{Marshal.Release(result);}
        pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,DirectXPixelFormat.B8G8R8A8UIntNormalized,2,item.Size);
        pool.FrameArrived+=Read;
        session=pool.CreateCaptureSession(item);
        session.IsCursorCaptureEnabled=false;
        session.StartCapture();
    }
    async void Read(Direct3D11CaptureFramePool sender,object arg){
        if(disposed || Interlocked.Exchange(ref working,1)!=0)return;
        try{
            using(var frame=sender.TryGetNextFrame()){
                if(frame==null || disposed || DateTime.UtcNow.Ticks<next)return;
                next=DateTime.UtcNow.Ticks+570000;
                var op=SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
                while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(3);
                using(var bmp=op.GetResults()){
                    if(disposed)return;
                    int w=bmp.PixelWidth,h=bmp.PixelHeight;
                    if(w<=0||h<=0||w>4096||h>4096)return;
                    if(buffer==null||buffer.Length!=w*h*4)buffer=new byte[w*h*4];
                    using(var map=bmp.LockBuffer(BitmapBufferAccessMode.Read))
                    using(var mem=map.CreateReference()){
                        H bytes;uint capacity;
                        ((Mem)mem).GetBuffer(out bytes,out capacity);
                        int stride=map.GetPlaneDescription(0).Stride;
                        if(stride<w*4||capacity<stride*h)return;
                        if(stride==w*4)Marshal.Copy(bytes,buffer,0,buffer.Length);
                        else for(int y=0;y<h;y++)Marshal.Copy(bytes+stride*y,buffer,y*w*4,w*4);
                    }
                    var cb=NewFrame;if(cb!=null)cb(buffer,w,h);
                }
            }
        }catch(Exception ex){if(!disposed&&Error!=null)Error(ex.Message);}
        finally{Interlocked.Exchange(ref working,0);}
    }
    public void Dispose(){
        if(disposed)return;disposed=true;
        if(pool!=null)pool.FrameArrived-=Read;
        if(session!=null)session.Dispose();
        if(pool!=null)pool.Dispose();
        if(device!=null)device.Dispose();
    }
}
