using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public class WheelArt {
    const string Dir="UnityMCP/Assets/GameScreen/Resources/Journey/";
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
    static void ArcSeg(string a,string b, float r1,float r2){
        using(var geo=new GraphicsPath()){
            geo.AddArc(-r2,-r2,r2*2,r2*2,-119.3f,58.6f);
            geo.AddArc(-r1,-r1,r1*2,r1*2,-61.8f,-56.4f);
            geo.CloseFigure();
            using(var brush=new LinearGradientBrush(new PointF(0,-r2-1),new PointF(0,-r1+10),C(a),C(b)))
                g.FillPath(brush,geo);
        }
    }
    static void Wheel(){
        Start(540,540,3);
        Disk("030d11ee",0,0,243); Ring("8b7047",245,1);Ring(gold,241,1.6f);
        for(int i=0;i<6;i++){
            ArcSeg("173234","0d1e22",87,235);
            Ring("c69e6199",235,1,-119,58);
            Ring("c79e6199",87,1,-118,56);
            Ring(brass,251,1,-117,54);
            for(int j=-7;j<=7;j++) {
                var tr=g.Save();g.RotateTransform(j*3.75f);
                L(j%4==0?gold:"967a4d",j%4==0?1.7f:.85f,0,-250,0,j%4==0?-258:-254);
                g.Restore(tr);
            }
            g.RotateTransform(30);
            L("b6905666",1,0,-228,0,-96);
            Gem(0,-242,9,"b99258");Gem(0,-242,7,"10282c");Gem(0,-242,3.7f,ivory);
            Gem(0,-93,2.4f,brass);g.RotateTransform(30);
        }
        Face(81,"183539","0b1a1c");Ring(gold,81,1.4f);Ring("8e794f",76,.7f);
        for(int i=0;i<4;i++){
            Ring("a50bd600",60,1.1f,10,70);
            Gem(0,-81,4,gold);Gem(0,-81,2,ink);g.RotateTransform(90);
        }
        L(brass,1,-36,1,-8,1);L(brass,1,8,1,36,1);Gem(0,1,3.5f,gold);
        Save("Wheel");
        Start(540,540,3);
        ArcSeg("297268","133b3d",87,235);
        Ring("94f2ce",235,2,-119,58);Ring(jade,87,1.5f,-118,56);
        Ring(ivory,251,1.6f,-115,50);
        Poly("93f3d3",0,-102,-7,-88,7,-88);Save("Wedge");
        Start(80,80);Disk("0a1317",0,0,34);Face(31.8f,"1d3839","0b181c");
        Ring(gold,33,1.2f);Ring("af9a6777",29.8f,.6f);
        Ring(brass,36,.85f,197,146);Gem(0,-36,2.7f,gold);
        for(int j=0;j<6;j++){Ring(j==0?jade:ivory,15,7,-113,46);g.RotateTransform(60);}
        Gem(0,0,6,gold);Save("Gesture");
    }
    static void Poses(){
        Start(80,80);
        Disk(ivory,4,-24,5.5f);L(ivory,8.5f,2,-13,-3,4);
        L(ivory,4.5f,-19,0,-11,-12,0,-14,10,-4,20,-8);
        L(ivory,6,-3,3,8,11,13,26,19,26);L(gold,5.5f,-6,6,-10,16,-23,23,-20,27);
        L(brass,1.3f,-8,30,22,30);Save("Pose0");
        for(int i=0;i<2;i++){
            Start(80,80);
            if(i==1)g.ScaleTransform(-1,1);
            Ring(gold,30,2.3f,149,216);Poly(gold,31,12,23,1,36,3);
            Disk(ivory,14,9,5.5f);
            L(ivory,8.5f,12,-2,4,-10,-7,-11);
            if(i==0){
                L(gold,5,-7,-11,-12,5,0,13);L(ivory,6.2f,-6,-10,-3,4,-18,9);
                L(ivory,4.3f,11,-3,5,7,-1,10);
            }else{
                L(gold,5,-7,-11,-15,2,-11,17);
                L(ivory,6,-7,-11,-4,3,-19,14);L(ivory,4.4f,13,-3,19,8,12,20);
            }
            Save("Pose"+(i+1));
        }
        Start(80,80);
        L(brass,1.5f,-34,20,34,20);Disk(ivory,25,-11,5.5f);
        L(ivory,8,-6,1,14,-7);L(ivory,6,-5,1,-18,6,-30,12,-29,17);
        L(ivory,5,13,-5,8,5,16,16,22,16);
        L(gold,2.2f,-12,-20,-12,-7);L(gold,2.2f,-17,-12,-12,-7,-7,-12);Save("Pose3");
        Start(80,80);
        Disk(ivory,15,-10,5);L(ivory,8,7,-4,-8,4);
        L(ivory,4.7f,8,-2,17,9,18,21,23,21);L(gold,4.5f,5,-3,1,9,3,19);
        L(ivory,6,-7,4,-15,-12,-15,-26);L(ivory,5.5f,-7,5,-19,9,-31,4);
        using(var pen=new Pen(C(gold),1.8f))g.DrawArc(pen,-33,8,60,19,18,150);
        Poly(gold,-33,10,-31,19,-25,14);Save("Pose4");
        Start(80,80);Disk(ivory,-4,-23,5.5f);
        L(ivory,8,-3,-12,4,4);L(ivory,4.5f,-15,1,-10,-11,-3,-13,7,-6,15,-10);
        L(gold,5.3f,3,5,0,17,-15,21,-14,25);L(ivory,6,5,4,16,11,11,24,20,24);
        L(gold,2,-4,29,-29,29);L(gold,2,-24,24,-29,29,-24,34);
        L(gold,1.7f,-26,10,-11,10);L(gold,1.5f,-21,15,-14,15);Save("Pose5");
    }
    public static void Build(){Wheel();Poses();}
}

