using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public class HudArt {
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
    static void Dial(){
        Start(180,180);
        Disk("091114",0,0,75);Face(69,"214745","0c2026");
        using(var p=new GraphicsPath()){
          p.AddEllipse(-68,-68,136,136);g.SetClip(p);
          for(int j=-4;j<=4;j++){
            L("81c7a622",.55f,16*j,-69,16*j,69);L("81c7a622",.55f,-69,16*j,69,16*j);
          }
          // Engraved contour lines on the instrument face.
          for(int k=0;k<3;k++){
            float cx=k==0?-54:k==1?58:4,cy=k==0?-29:k==1?30:84;
            for(int j=0;j<8;j++){
              float[] line=new float[242];
              for(int i=0;i<=120;i++){
                double t=i*Math.PI/60;float r=(float)((6+j*5.8)*(1+.15*Math.Cos(3*t+k)+.11*Math.Sin(5*t+1)+.025*Math.Sin(12*t-k))+.7*Math.Sin(t*7+j*.4));
                line[2*i]=cx+r*(float)Math.Cos(t);line[2*i+1]=cy+r*(float)Math.Sin(t);
              }
              L(j%4==0?"8cc7a871":"9cdbbf46",j%4==0?.95f:.65f,line);
            }
          }
          g.ResetClip();
        }
        Ring("85ccbe55",32,.6f);Ring("95bf9840",51,.6f);Ring("dfc58397",68,.8f);Ring(gold,72.6f,1.6f);
        Ring("88704b",75.6f,.65f);
        for(int i=0;i<72;i++){
            if(i!=0)L(i%9==0?ivory:i%3==0?gold:"d8c39896",i%9==0?1.45f:.7f,0,-66,0,i%9==0?-56:i%3==0?-61:-64);
            g.RotateTransform(5);
        }
        for(int i=0;i<4;i++){
            Ring(brass,78,.85f,6,21);Ring(brass,78,.85f,63,21);
            if(i>0){
              Poly(ink,0,-84,5,-73,0,-66,-5,-73);
              L(gold,1,0,-84,5,-73,0,-66,-5,-73,0,-84);
              Gem(0,-74,2.2f,ivory);
            }
            Gem(52,-52,2.7f,ivory);
            g.RotateTransform(90);
        }
        Poly("102729",-12,-72,0,-89,12,-72,0,-57);L(gold,1.15f,-15,-72,-9,-76,0,-88,9,-76,15,-72);
        L(brass,1,-10,-70,0,-58,10,-70);
        Ring("7eeed488",17,.55f);
        for(int i=0;i<4;i++){L("f3e2b499",.75f,0,-22,0,-28);g.RotateTransform(90);}
        Save("Dial");
        Start(40,40);
        Poly("07191d",-13,14,0,-16,13,14,0,8);
        Poly("c0f9e5",-11,12,0,-14,11,12,0,6);
        Poly("55c8b2",0,6,0,-13,10,11);
        L(ivory,1,-11,12,0,-14,11,12,0,6,-11,12);
        Save("North");
    }
    static void Badge(){
        Start(96,96);
        Disk("071315",0,0,39);Face(36,"224242","0c1b21");
        Ring(gold,38.4f,1.2f);Ring("a28c6299",34.6f,.7f);
        for(int i=0;i<4;i++){Ring(brass,41.3f,.9f,10,70);Gem(0,-39,4.4f,gold);Gem(0,-39,2.5f,ink);g.RotateTransform(90);}
        L(ink,6,-8,-14,-7,-20,-4,-23,4,-23,7,-20,8,-14);
        L(gold,2.5f,-8,-14,-7,-20,-4,-23,4,-23,7,-20,8,-14);
        Poly("6f5540",-16,-5,-21,-1,-22,13,-18,16,18,16,22,13,21,-1,16,-5);
        L(gold,1.45f,-16,-5,-21,-1,-22,13,-18,16,18,16,22,13,21,-1,16,-5);
        Poly("aa7542",-16,-10,16,-10,17,15,13,20,-13,20,-17,15);
        L(ivory,1.7f,-16,-10,-17,15,-13,20,13,20,17,15,16,-10);
        Poly("593827",-12,5,12,5,12,14,10,16,-10,16,-12,14);
        L(gold,1.2f,-12,6,12,6,12,14,10,16,-10,16,-12,14,-12,6);
        Poly("edc588",-17,-12,-12,-17,12,-17,17,-12,17,-4,0,3,-17,-4);
        Poly("c39457",-17,-7,0,0,17,-7,17,-3,0,4,-17,-3);
        L(ivory,1.8f,-17,-12,-12,-17,12,-17,17,-12,17,-4,0,3,-17,-4,-17,-12);
        for(int x=-10;x<=10;x+=20){L("684432",4,x,-16,x,2);L(gold,1.4f,x-2,-3,x+2,-3,x+2,1,x-2,1,x-2,-3);}
        Gem(0,2,5,ink);Gem(0,2,3,ivory);Gem(0,2,1.7f,"379b8c");
        Save("Satchel");
    }
    static void Action(int n){
        Start(80,80);Disk("0a1317",0,0,34);Face(31.8f,"1d3839","0b181c");
        Ring("ddc58f",33,1.2f);Ring("af9a6777",29.8f,.6f);
        Ring("b99461",36,.85f,197,146);Gem(0,-36,2.7f,gold);
        if(n==2){
            Disk(ivory,2,-13,4.1f);
            L(ivory,3.6f,-12,-1,-6,-8,5,-5,12,-17);
            L(ivory,6,-1,-6,-4,4);
            L(ivory,4,-4,3,6,1,11,7);L(ivory,4,-5,4,-9,11,-16,10);
            L(gold,1.5f,-7,17,0,12,7,17);
        }else{
            if(n==1){L(gold,1.55f,-20,-8,-12,-8);L(gold,1.55f,-23,-2,-14,-2);L(gold,1.55f,-22,4,-12,4);}
            if(n==1){g.TranslateTransform(3,0);g.RotateTransform(16);}
            Disk(ivory,6,-13,4.25f);
            L(ivory,3.6f,-13,-4,-7,-9,2,-7,8,0,15,-4);
            L(ivory,6.3f,1,-7,-5,3);
            L(ivory,4.45f,-4,3,5,7,7,16);L(ivory,4.2f,-5,4,-10,11,-18,10);
        }
        Save(new[]{"Jog","Dash","Jump"}[n]);
    }
    public static void Build(){Dial();Badge();for(int i=0;i<3;i++)Action(i);}
}
