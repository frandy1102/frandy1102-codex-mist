using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
class Badge {
    static GraphicsPath Shape(float x,float y,float w,float h,float r){
        GraphicsPath path=new GraphicsPath();path.AddArc(x,y,r,r,180,90);
        path.AddArc(x+w-r,y,r,r,270,90);path.AddArc(x+w-r,y+h-r,r,r,0,90);
        path.AddArc(x,y+h-r,r,r,90,90);path.CloseFigure();return path;
    }
    static void Main(){
        using(Bitmap bmp=new Bitmap(64,64,PixelFormat.Format32bppArgb))
        using(Graphics g=Graphics.FromImage(bmp)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var bg=Shape(1,1,62,62,26))g.FillPath(new SolidBrush(Color.FromArgb(23,36,53)),bg);
            g.TranslateTransform(32,32);g.RotateTransform(-17f);
            using(var left=Shape(-21,-22,28,35,12))g.FillPath(new SolidBrush(Color.FromArgb(131,162,228)),left);
            g.ResetTransform();g.TranslateTransform(32,32);g.RotateTransform(14f);
            using(var right=Shape(-7,-14,28,35,12)){
                g.FillPath(new LinearGradientBrush(new Point(-8,-14),new Point(24,24),Color.FromArgb(230,180,247,231),Color.FromArgb(155,57,184,169)),right);
                g.DrawPath(new Pen(Color.FromArgb(204,255,242),1.8f),right);
            }
            using(Icon ic=Icon.FromHandle(bmp.GetHicon()))using(Stream outp=File.Create("Mist.ico"))ic.Save(outp);
        }
    }
}
