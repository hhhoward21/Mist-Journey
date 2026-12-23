using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
namespace HiddenVillage {
 // Original GN samples stay in world coordinates. Only nearby tiles are decoded.
 public sealed class HVMeadowRenderer {
  [Serializable]sealed class Spot {
   public string id="",cell="";
   public float x=0,y=0,z=0,turn=0,size=1;
   [NonSerialized]public Detail live;
   [NonSerialized]public bool visible;
  }
  // All HVNature prefabs have three identity-transform mesh children and no scripts or colliders.
  // Submit their original meshes without changing the scene hierarchy while the player moves.
  sealed class Detail {
   readonly Matrix4x4 matrix;
   readonly Vector3 centre;
   readonly float size;
   readonly (float threshold,Mesh mesh,Material[] materials,ShadowCastingMode cast)[] levels;
   public Detail(GameObject prefab,Spot spot,Vector3 p){
    var group=prefab.GetComponent<LODGroup>();
    var lods=group.GetLODs();
    matrix=Matrix4x4.TRS(p,Quaternion.Euler(0,spot.turn,0),Vector3.one*spot.size);
    centre=matrix.MultiplyPoint3x4(group.localReferencePoint);size=group.size*spot.size;
    levels=new (float,Mesh,Material[],ShadowCastingMode)[lods.Length];
    for(int i=0;i<lods.Length;i++){
     var r=lods[i].renderers[0];
     levels[i]=(lods[i].screenRelativeTransitionHeight,r.GetComponent<MeshFilter>().sharedMesh,r.sharedMaterials,r.shadowCastingMode);
    }
   }
   public void Draw(Camera view,float scale){
    float height=size*scale/(view.orthographic?view.orthographicSize:Mathf.Max(.01f,Vector3.Distance(view.transform.position,centre)));
    foreach(var l in levels){
     if(height<l.threshold)continue;
     for(int i=0;i<l.materials.Length;i++)
      Graphics.DrawMesh(l.mesh,matrix,l.materials[i],0,view,i,null,l.cast,true,null,LightProbeUsage.Off);
     break;
    }
   }
  }
  [Serializable]sealed class Cover {public Spot[] spots=Array.Empty<Spot>();}
  readonly Spot[] cover;
  readonly List<Detail> visibleCover=new List<Detail>();
  ResourceRequest incoming;
  Spot waiting;
  float nextCover;
  public int Batches{get;private set;}
  public int Count{get;private set;}public int Loaded=>patches.Count;
  readonly HVMeadowData data;
  readonly List<HVAssetCache.Part>[] tufts=new List<HVAssetCache.Part>[8];
  readonly Dictionary<string,HVMeadowData.Patch> patches=new Dictionary<string,HVMeadowData.Patch>();
  readonly List<string> remove=new List<string>();
  readonly Plane[] planes=new Plane[6];
  readonly Matrix4x4[][] matrices=new Matrix4x4[8][];
  readonly Matrix4x4[] local=new Matrix4x4[256];
  readonly int[] totals=new int[8];
  readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
  readonly CancellationToken token;
  Task<HVMeadowData.Patch> request;string pending;
  public bool Busy=>request!=null||incoming!=null;
  public HVMeadowRenderer(HVMeadowData d,CancellationToken ct){
   cover=JsonUtility.FromJson<Cover>(Resources.Load<TextAsset>("HVGroundDetails").text).spots;
   data=d;token=ct;var colors=new Vector4[256];for(int i=0;i<colors.Length;i++)colors[i]=Vector4.one;
   props.SetVectorArray("_HV_InstanceTintArray",colors);
   for(int i=0;i<8;i++){tufts[i]=new List<HVAssetCache.Part>();matrices[i]=new Matrix4x4[256];}
  }
  // Only the additional native LOD groups stream here. Source placements stay under HVWorldStreamer.
  void CoverNear(Vector3 eye,float density,HashSet<string> allowed,Func<string,bool> ground){
   if(incoming!=null&&!incoming.isDone)return;
   if(incoming==null&&Time.unscaledTime<nextCover)return;
   nextCover=Time.unscaledTime+.3f;visibleCover.Clear();
   Spot nearest=null;float best=float.MaxValue;
   foreach(var s in cover){
    var p=new Vector3(s.x,s.y,s.z);
    float d=(p-eye).sqrMagnitude;
    if(d>=58*58&&s.live==null)continue;
    s.visible=d<(s.visible?58*58:48*48)&&density>0&&patches.ContainsKey(s.cell)
     &&(allowed==null||allowed.Contains(s.cell))&&(ground==null||ground(s.cell));
    if(!s.visible){if(d>160*160||density<=0)s.live=null;continue;}
    if(s.live==null){
     if(s!=waiting){if(d<best){nearest=s;best=d;}continue;}
     var prefab=incoming.asset as GameObject;
     HVIO.Check(prefab,"Missing native LOD group "+s.id);
     s.live=new Detail(prefab,s,p);
    }
    visibleCover.Add(s.live);
   }
   waiting=nearest;incoming=nearest==null?null:Resources.LoadAsync<GameObject>("HVNature/"+nearest.id);
  }
  public void Release(){
   visibleCover.Clear();foreach(var s in cover)s.live=null;
  }
  public async Task Load(HVBundle b,HVAssetCache.Lease scope,Material template,Func<CancellationToken,Task> gate,Action finish){
   for(int i=0;i<8;i++)foreach(var p in data.models[i]){
    token.ThrowIfCancellationRequested();
    tufts[i].Add(await HVAssetCache.Acquire(scope,b,p,template,token,gate,true,finish));
    finish?.Invoke();await Task.Yield();
   }
  }
  void Flush(Camera view,int k){
   int n=totals[k];if(n==0)return;
   foreach(var part in tufts[k]){
    Matrix4x4[] buf=matrices[k];
    if(part.origin.sqrMagnitude>0){
     var o=Matrix4x4.Translate(part.origin);for(int i=0;i<n;i++)local[i]=buf[i]*o;buf=local;
    }
    for(int sub=0;sub<part.materials.Length;sub++){
     var rp=new RenderParams(part.materials[sub]){camera=view,matProps=props,shadowCastingMode=k<4||HVPreviewScope.Compact?ShadowCastingMode.Off:ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off};
     Batches++;Graphics.RenderMeshInstanced(rp,part.mesh,sub,buf,n);
    }
   }
   Count+=n;totals[k]=0;
  }
  void Add(Camera view,in HVMeadowData.Root r,int kind,float scale){
   if(scale<.004f)return;
   float size=scale*r.amount;
   Matrix4x4 tr=default;tr.m33=1;
   tr.m00=tr.m22=r.cos*size;tr.m02=r.sin*size;tr.m20=-tr.m02;tr.m11=size;
   // Match the base to the slope without tilting the vertical stem.
   if(r.host!=0){
    float gx=((r.host&255)-128)/127f,gz=(((r.host>>8)&255)-128)/127f;
    tr.m10=gx*tr.m00+gz*tr.m20;tr.m12=gx*tr.m02+gz*tr.m22;
   }
   tr.m03=r.x;tr.m13=r.y;tr.m23=r.z;
   matrices[kind][totals[kind]++]=tr;
   if(totals[kind]==256)Flush(view,kind);
  }
  public int Reflected{get;private set;}
  public void Render(Camera cam,float density,bool mayRead,HashSet<string> allowed,Func<string,bool> ground,Camera mirror){
   Batches=Count=Reflected=0;var eye=cam.transform.position;
   if(request!=null&&request.IsCompleted){
    var done=request;request=null;var result=done.GetAwaiter().GetResult();patches[pending]=result;
   }
   remove.Clear();foreach(var pair in patches){
    if(HVRules.TileRange(pair.Value.x,pair.Value.z,eye.x,eye.z)>252)remove.Add(pair.Key);
   }
   foreach(string k in remove)patches.Remove(k);
   CoverNear(eye,density,allowed,ground);
   if(density<=0)return;
   string want=Draw(cam,eye,density,allowed,ground);
   if(mirror){
    int main=Count;Draw(mirror,eye,density,allowed,ground,true);
    Reflected=Count-main;Count=main;
   }
   if(request==null&&want!=null&&mayRead){
    pending=want;request=Task.Run(()=>data.Generate(want,token),token);
   }
  }
  string Draw(Camera cam,Vector3 eye,float density,HashSet<string> allowed,Func<string,bool> ground,bool reflected=false){
   float projection=.5f*QualitySettings.lodBias/(cam.orthographic?1:Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
   foreach(var item in visibleCover)item.Draw(cam,projection);
   GeometryUtility.CalculateFrustumPlanes(cam,planes);
   // Transition to the matching terrain pigment before the blades become sub-pixel.
   bool compact=reflected||HVPreviewScope.Compact;
   float reach=compact?62:125;
   float far=reach*reach,fadeStart=compact?34:65;
   int cx=HVRules.Coord(eye.x),cz=HVRules.Coord(eye.z);
   string want=null;double best=double.MaxValue;
   for(int x=cx-2;x<=cx+2;x++)for(int z=cz-2;z<=cz+2;z++){
    double gap=HVRules.TileRange(x,z,eye.x,eye.z);if(gap>reach)continue;
    string k=data.TileKey(x,z);if(k==null||(allowed!=null&&!allowed.Contains(k))||(ground!=null&&!ground(k)))continue;
    if(!patches.TryGetValue(k,out var patch)){
     if(gap<best){want=k;best=gap;}continue;
    }
    if(patch.roots.Count==0)continue;
    Bounds tile=new Bounds(new Vector3(-128*x-64,(patch.minY+patch.maxY)*.5f,-128*z-64),new Vector3(130,patch.maxY-patch.minY+3,130));
    if(!GeometryUtility.TestPlanesAABB(planes,tile))continue;
    for(int bin=0;bin<64;bin++){
     int end=patch.start[bin+1];if(patch.start[bin]==end)continue;
     var bounds=new Bounds(new Vector3(-128*x-16*(bin/8)-8,tile.center.y,-128*z-16*(bin%8)-8),new Vector3(18,tile.size.y,18));
     if(bounds.SqrDistance(eye)>=far)continue;
     // A bin wholly inside a plane needs no per-blade test against that plane.
     int edges=0;var centre=bounds.center;var ext=bounds.extents;
     for(int j=0;j<6;j++){
      var normal=planes[j].normal;
      float radius=Mathf.Abs(normal.x)*ext.x+Mathf.Abs(normal.y)*ext.y+Mathf.Abs(normal.z)*ext.z;
      float signed=planes[j].GetDistanceToPoint(centre);
      if(signed< -radius){edges=-1;break;}
      if(signed<radius)edges|=1<<j;
     }
     if(edges<0)continue;
     for(int i=patch.start[bin];i<end;i++){
      var r=patch.roots[i];float dx=r.x-eye.x,dy=r.y-eye.y,dz=r.z-eye.z;
      float sq=dx*dx+dy*dy+dz*dz;
      if(sq>=far||r.random>=density)continue;
      if(edges!=0){
       var pos=new Vector3(r.x,r.y,r.z);bool inside=true;
       for(int j=0;j<6;j++)if((edges&(1<<j))!=0&&planes[j].GetDistanceToPoint(pos)<-.6f){inside=false;break;}
       if(!inside)continue;
      }
      float distance=Mathf.Sqrt(sq);
      float fade=0;
      if(distance>fadeStart){
       float t=(distance-fadeStart)/(reach-fadeStart);
       fade=-2*t*t*t+3*t*t;
      }
      float keep=density*(1-fade);
      if(r.random>=keep)continue;
      // Blender selects one of the two tuft collections per point, never both.
      int kind=r.kind+(distance<38&&r.detail<HVMeadowData.DetailScale(distance)?4:0);
      float scale=distance<=42?1.13f:HVMeadowData.MainScale(distance);
      Add(cam,in r,kind,scale*r.edge*(1-fade));
     }
    }
   }
   for(int i=0;i<8;i++)Flush(cam,i);
   return want;
  }
 }
}
