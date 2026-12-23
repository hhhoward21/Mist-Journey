using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public class StepArt {
    const string Dir="work/move3/";
    const string ivory="fff3d2",gold="e9c586", brass="b08853",jade="79e6d2",ink="0d2125";
    static Graphics g; static Bitmap b;
    static Color C(string s){return Color.FromArgb(s.Length<7?255:Convert.ToInt32(s.Substring(6),16),Convert.ToInt32(s.Substring(0,2),16),Convert.ToInt32(s.Substring(2,2),16),Convert.ToInt32(s.Substring(4,2),16));}
    static void Start(int w,int h,int scale=4){
        b=new Bitmap(w*scale,h*scale);g=Graphics.FromImage(b);g.SmoothingMode=SmoothingMode.AntiAlias;
        g.ScaleTransform(scale,scale);g.TranslateTransform(w/2f,h/2f);
    }
    static void Save(string n){g.Dispose();b.Save(Dir+n+".png",ImageFormat.Png);b.Dispose();}
    static PointF[] Points(float[] xy){var p=new PointF[xy.Length/2];for(int i=0;i<p.Length;i++)p[i]=new PointF(xy[i*2],xy[i*2+1]);return p;}
    static void Poly(string col,params float[] xy){using(var brush=new SolidBrush(C(col)))g.FillPolygon(brush,Points(xy));}
    static void L(string col,float w,params float[] xy){using(var pen=new Pen(C(col),w){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLines(pen,Points(xy));}
    static void Disk(string col,float x,float y,float r){using(var brush=new SolidBrush(C(col)))g.FillEllipse(brush,x-r,y-r,r*2,r*2);}
    static void Ring(string col,float r,float w,float start=0,float sweep=360){using(var pen=new Pen(C(col),w))g.DrawArc(pen,-r,-r,2*r,2*r,start,sweep);}
    static void Face(float r,string top,string bottom){
        using(var brush=new LinearGradientBrush(new PointF(0,-r),new PointF(0,r),C(top),C(bottom)))g.FillEllipse(brush,-r,-r,2*r,2*r);
    }
    static void Gem(float x,float y,float r,string c){Poly(c,x,y-r,x+r,y,x,y+r,x-r,y);}
    public static void Build(){
        for(int i=0;i<3;i++){
            Start(80,80);Disk("0a1317",0,0,34);Face(31.8f,"1d3839","0b181c");
            Ring("ddc58f",33,1.2f);Ring("af9a6777",29.8f,.6f);
            Ring("b99461",36,.85f,197,146);Gem(0,-36,2.7f,gold);
            g.RotateTransform(i==0?-90:i==1?180:90);
            Poly(ivory,0,-18,17,-1,12,4,0,-8,-12,4,-17,-1);
            Poly(gold,0,-1,13,12,9,16,0,7,-9,16,-13,12);
            Save(new[]{"StepLeft","StepBack","StepRight"}[i]);
        }
    }
}

