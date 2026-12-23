using System;
namespace HiddenVillage {
 // Called in the render loop and by the headless tests. No Unity objects or allocations per batch.
 public sealed class HVBatchSelector {
  public const int Capacity=256;
  public readonly int[][] rows=new int[96][];
  public HVBatchSelector(){for(int i=0;i<rows.Length;i++)rows[i]=new int[511];}
  public readonly int[] count=new int[96];
  public readonly int[] requested=new int[96];
  public int groups,skipped,offscreen;
  public static sbyte[] Cold(int size){
   var a=new sbyte[size];for(int i=0;i<a.Length;i++)a[i]=-1;return a;
  }
  public bool Select(HVCellReader cell,HVCellReader.Batch batch,HVFamily f,sbyte[] lod,float[] planes,double x,double y,double z,double scale,float pad=0){
   groups=skipped=offscreen=0;
   if(f.renderKey==null&&!HVRules.Visible(batch.bounds,planes,pad))return false;
   for(int r=batch.start;r<batch.start+batch.count;r++){
    int p=r*12;double dx=cell.matrices[p+3]-x,dy=cell.matrices[p+7]-y,dz=cell.matrices[p+11]-z;
    int level=f.Level(Math.Sqrt(dx*dx+dy*dy+dz*dz),scale,lod[r]);lod[r]=(sbyte)level;
    if(level==3){skipped++;continue;}
    if(!f.Within(cell,r,planes,pad)){offscreen++;continue;}
    int id=f.renderKey==null?f.ids[level]:f.renderKey(cell.records[r].seed,level),a=0;
    while(a<groups&&requested[a]!=id)a++;
    if(a==groups){count[a]=0;requested[a]=id;groups++;}
    rows[a][count[a]++]=r;
   }
   return true;
  }
 }
}
