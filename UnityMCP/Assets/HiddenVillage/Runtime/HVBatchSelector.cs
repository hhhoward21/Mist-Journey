using System;
namespace HiddenVillage {
 // Called in the render loop and by the headless tests. No Unity objects or allocations per batch.
 public sealed class HVBatchSelector {
  public const int Capacity=256;
  public readonly int[][] rows=new int[96][];
  public HVBatchSelector(){for(int i=0;i<rows.Length;i++)rows[i]=new int[511];}
  public readonly int[] count=new int[96];
  public readonly int[] requested=new int[96],mode=new int[96];
  public readonly int[] mainCount=new int[96],reflectedCount=new int[96],casterCount=new int[96];
  public int groups,skipped,offscreen;
  public static sbyte[] Cold(int size){
   var a=new sbyte[size];for(int i=0;i<a.Length;i++)a[i]=-1;return a;
  }
  // Bounds already enclose all source instances. Only edge batches need individual tests.
  static bool Inside(float[] b,float[] planes,float pad){
   for(int i=0;i<24;i+=4){
    float x=planes[i],y=planes[i+1],z=planes[i+2];
    if(x*b[x>=0?0:3]+y*b[y>=0?1:4]+z*b[z>=0?2:5]+planes[i+3]<.01f-pad)return false;
   }
   return true;
  }
  // Conservative lower bounds of the two O0987 ridges between the lake and village.
  // Reject a batch only if every ray to its wind-expanded box crosses solid ground.
  static bool BehindRidge(double x,double y,double z,float[] b,double pad){
   if(x< -640||x> -512||z<460||z>640||y>-.6||y< -5.5)return false;
   double high=b[4]+pad-y;
   if(b[5]+pad<431){
    double t=(z-431)/(z-b[5]-pad);
    double s=(z-431)/(z-b[2]+pad);
    double lo=b[0]-pad-x,hi=b[3]+pad-x;
    if(y+Math.Max(0,high)*t<-.04&&x+lo*(lo<0?t:s)>=-576&&x+hi*(hi>0?t:s)<=-475)return true;
   }
   if(b[0]-pad> -511&&b[5]+pad<z){
    double t=(-511-x)/(b[0]-pad-x),s=(-511-x)/(b[3]+pad-x);
    if(y+Math.Max(0,high)*t<-.50&&z+(b[2]-pad-z)*t>=416&&z+(b[5]+pad-z)*s<=493)return true;
   }
   return false;
  }
  public bool Select(HVCellReader cell,HVCellReader.Batch batch,HVFamily f,sbyte[] lod,float[] planes,double x,double y,double z,double scale,float pad=0,bool automaticFlora=true,float[] reflected=null,float[] casters=null,float shadowRange=0,bool coarseTreeShadows=false,double focalPixels=0,float[] shadowSweep=null){
   groups=skipped=offscreen=0;
   bool main=f.renderKey!=null||HVRules.Visible(batch.bounds,planes,pad);
   bool mirror=reflected!=null&&(f.renderKey!=null||HVRules.Visible(batch.bounds,reflected,pad));
   // The reflected eye is lower, so it cannot see over the same terrain ridge.
   if((main||mirror)&&focalPixels>0&&f.renderKey==null&&BehindRidge(x,y,z,batch.bounds,pad))main=mirror=false;
   bool shadow=casters!=null&&(f.renderKey!=null||HVRules.Visible(batch.bounds,casters,pad));
   if(!main&&!mirror&&!shadow)return false;
   bool compact=focalPixels>0&&f.renderKey==null;
   bool herb=f.category=="Flora",plant=herb||f.category=="Tree";
   double shrubRange=coarseTreeShadows?40:82;
   bool adjust=!plant&&!f.structure&&compact&&coarseTreeShadows&&f.GameplayScale>1&&(!f.sourceFloraLOD||automaticFlora);
   var box=batch.bounds;double edge=shadowRange+pad;
   bool far=compact&&(box[0]>x+edge||box[3]<x-edge||box[1]>y+edge||box[4]<y-edge||box[2]>z+edge||box[5]<z-edge);
   // Single-mesh kits have no coarser source LOD. Follow the
   // static five-pixel limit from 100 m and ease out smaller distant props.
   bool trim=!plant&&!f.structure&&compact&&coarseTreeShadows&&f.GameplayScale==1&&!f.wheelPegs&&
    (box[0]>x+100||box[3]<x-100||box[1]>y+100||box[4]<y-100||box[2]>z+100||box[5]<z-100);
   if(far)shadow=false;
   if(!main&&!mirror&&!shadow)return false;
   bool whole=f.renderKey==null&&batch.count>=5;
   bool fullyVisible=whole&&main&&Inside(batch.bounds,planes,pad);
   bool fullyReflected=whole&&mirror&&Inside(batch.bounds,reflected,pad);
   for(int r=batch.start;r<batch.start+batch.count;r++){
    if(cell.excluded!=null&&cell.excluded[r])continue;
    // These five E2 roots are on the concrete faces of the 0_0 canal (normal.y 0.50–0.57).
    if(herb&&cell.x==0&&cell.y==0){
     int row=cell.records[r].matrixRow;
     if(row==100378||row==100386||row==100405||row==100406||row==100407)continue;
    }
    int p=r*12;double dx=cell.matrices[p+3]-x,dy=cell.matrices[p+7]-y,dz=cell.matrices[p+11]-z;
    double distance=Math.Sqrt(dx*dx+dy*dy+dz*dz);
    int extra=0,last=lod[r],level=f.Level(distance,scale,last,automaticFlora);
    if(plant&&focalPixels>0&&level<3&&(!f.sourceFloraLOD||automaticFlora)){
     level=distance<=(last==0?21:20)?0:distance<=(last==1?54:52)?1:2;
    }
    // Bound far herb overdraw by screen diameter. Keep source meshes and all near vegetation.
    if(herb&&compact&&distance>150&&level==2){
     double pixels=Math.Min(10,(distance-145)*.064);
     if(f.DiameterSquared(cell.matrices,p)*focalPixels*focalPixels<pixels*pixels*distance*distance*(last==3?1.10:.92))level=3;
    }
    if(trim&&level<3){
     double cutoff=Math.Min(16,Math.Max(5,(distance-200)/15));
     if(f.DiameterSquared(cell.matrices,p)*focalPixels*focalPixels<cutoff*cutoff*(last==3?1.18:.84)*distance*distance)level=3;
    }
    if(adjust&&level<3&&distance>5){
     double area=focalPixels*focalPixels*f.DiameterSquared(cell.matrices,p)/(distance*distance);
     double cutoff=f.category=="Arch_and_Rock"?100:16;
     if(distance>16&&area<cutoff*(last==3?1.18:.84))level=3;
     else if(area<f.triangles[1]*(last>=2?2.4:1.8))level=2;
     else if(level==0&&area<f.triangles[0]*(last>0?2.4:1.8))level=1;
     if(level==2&&f.triangles[2]>=480&&distance>7){
      extra=area<Math.Min(16900,f.triangles[2]*7)||distance>33?2:
            area<Math.Min(57600,f.triangles[2]*24)||distance>13?1:0;
     }
    }
    // High keeps authored distances. Reduce subpixel triangle work on the selected mesh only.
    if(!plant&&!f.structure&&compact&&!coarseTreeShadows&&level<3&&distance>12){
     double area=focalPixels*focalPixels*f.DiameterSquared(cell.matrices,p)/(distance*distance);
     if(f.triangles[level]>=480){
      double pixels=area/f.triangles[level];
      extra=(pixels<1.3&&distance>28)||distance>124?2:pixels<5||distance>63?1:0;
     }
    }
    if(f.stone!=null&&focalPixels>0&&level<3){
     double pixels=focalPixels*focalPixels*f.DiameterSquared(cell.matrices,p)/Math.Max(.01,distance*distance);
     extra=pixels>156*156?0:pixels>40*40?1:2;
    }
    lod[r]=(sbyte)level;
    if(level==3){skipped++;continue;}
    bool visible=fullyVisible||main&&f.Within(cell,r,planes,pad);
    bool reflect=fullyReflected||mirror&&f.Within(cell,r,reflected,pad);
    bool shadowless=herb&&compact&&(distance>shrubRange||distance>13&&f.DiameterSquared(cell.matrices,p)<.09);
    bool casts=!visible&&!shadowless&&shadow&&distance<=shadowRange&&f.Within(cell,r,shadowSweep==null?casters:planes,pad,shadowSweep);
    if(!visible&&!reflect&&!casts){offscreen++;continue;}
    // Preserve the hand-authored leaf and flower cards in every pass, including reflected and shadow views.
    int id=f.renderKey==null?f.ids[level]:f.renderKey(cell.records[r].seed,level),a=0;
    int pass=compact?(visible?1:casts?2:0)|(reflect?4:0):0;
    if(visible&&(far||shadowless))pass|=8;
    pass|=extra<<4;
    while(a<groups&&(requested[a]!=id||mode[a]!=pass))a++;
    if(a==groups){count[a]=mainCount[a]=reflectedCount[a]=casterCount[a]=0;requested[a]=id;mode[a]=pass;groups++;}
    if(visible)mainCount[a]++;
    if(casts)casterCount[a]++;
    if(reflect)reflectedCount[a]++;
    rows[a][count[a]++]=r;
   }
   return true;
  }
 }
}
