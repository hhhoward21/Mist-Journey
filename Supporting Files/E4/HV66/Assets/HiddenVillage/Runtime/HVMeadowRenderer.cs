using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
namespace HiddenVillage {
 // All cells use the same fixed integer lattice. Camera movement only changes visibility and fade.
 public sealed class HVMeadowRenderer {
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
  public bool Busy=>request!=null;
  public HVMeadowRenderer(HVMeadowData d,CancellationToken ct){
   data=d;token=ct;var colors=new Vector4[256];for(int i=0;i<colors.Length;i++)colors[i]=Vector4.one;
   props.SetVectorArray("_HV_InstanceTintArray",colors);
   for(int i=0;i<8;i++){tufts[i]=new List<HVAssetCache.Part>();matrices[i]=new Matrix4x4[256];}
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
     var rp=new RenderParams(part.materials[sub]){camera=view,matProps=props,shadowCastingMode=k<4?ShadowCastingMode.Off:ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off};
     Batches++;Graphics.RenderMeshInstanced(rp,part.mesh,sub,buf,n);
    }
   }
   Count+=n;totals[k]=0;
  }
  void Add(Camera view,HVMeadowData.Root r,int kind,float scale){
   if(scale<.004f)return;
   var tr=Matrix4x4.TRS(new Vector3(r.x,r.y,r.z),Quaternion.Euler(0,r.turn+(kind>=4?57:0),0),Vector3.one*(scale*r.amount));
   matrices[kind][totals[kind]++]=tr;
   if(totals[kind]==256)Flush(view,kind);
  }
  public void Render(Camera cam,float density,bool mayRead,HashSet<string> allowed,Func<string,bool> ground){
   Batches=0;Count=0;var eye=cam.transform.position;int cx=HVRules.Coord(eye.x),cz=HVRules.Coord(eye.z);
   GeometryUtility.CalculateFrustumPlanes(cam,planes);
   if(request!=null&&request.IsCompleted){
    var done=request;request=null;var result=done.GetAwaiter().GetResult();patches[pending]=result;
   }
   remove.Clear();foreach(var pair in patches){
    var split=pair.Key.Split('_');if(HVRules.TileRange(int.Parse(split[0]),int.Parse(split[1]),eye.x,eye.z)>252)remove.Add(pair.Key);
   }
   foreach(string k in remove)patches.Remove(k);
   if(density<=0)return;
   string want=null;double best=double.MaxValue;
   for(int x=cx-2;x<=cx+2;x++)for(int z=cz-2;z<=cz+2;z++){
    double gap=HVRules.TileRange(x,z,eye.x,eye.z);if(gap>220)continue;
    string k=x+"_"+z;if(!data.files.ContainsKey(k)||(allowed!=null&&!allowed.Contains(k))||(ground!=null&&!ground(k)))continue;
    if(!patches.TryGetValue(k,out var patch)){
     if(gap<best){want=k;best=gap;}continue;
    }
    if(patch.roots.Count==0)continue;
    Bounds tile=new Bounds(new Vector3(-128*x-64,(patch.minY+patch.maxY)*.5f,-128*z-64),new Vector3(130,patch.maxY-patch.minY+3,130));
    if(!GeometryUtility.TestPlanesAABB(planes,tile))continue;
    foreach(var r in patch.roots){
     var pos=new Vector3(r.x,r.y,r.z);var v=pos-eye;float sq=v.sqrMagnitude;
     if(sq>48400||r.random>density)continue;
     float distance=Mathf.Sqrt(sq);if(r.random>density*Mathf.Lerp(1f,.14f,Mathf.InverseLerp(48,210,distance)))continue;
     bool inside=true;for(int j=0;j<6;j++)if(planes[j].GetDistanceToPoint(pos)<-1.4f){inside=false;break;}
     if(!inside)continue;
     Add(cam,r,r.kind,HVMeadowData.MainScale(distance));
     if(distance<38)Add(cam,r,4+r.kind,HVMeadowData.DetailScale(distance));
    }
   }
   for(int i=0;i<8;i++)Flush(cam,i);
   if(request==null&&want!=null&&mayRead){
    pending=want;request=Task.Run(()=>data.Generate(want,token),token);
   }
  }
 }
}
