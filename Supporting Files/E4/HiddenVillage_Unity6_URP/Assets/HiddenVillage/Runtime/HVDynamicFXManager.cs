using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace HiddenVillage {
 public sealed class HVDynamicFXManager:IDisposable {
  readonly HVEmitterData data;readonly Mesh quad;
  readonly Material[] materials=new Material[2];
  readonly Matrix4x4[][] batches={new Matrix4x4[256],new Matrix4x4[256]};
  readonly int[] n={0,0};readonly Plane[] planes=new Plane[6];
  readonly float[] floor=new float[144];float nextTest;Vector3 previous;
  public int Batches{get;private set;}
  public int Count{get;private set;}
  public HVDynamicFXManager(HVEmitterData d,Shader shader){
   data=d;quad=new Mesh{name="HV transient droplet quad"};
   quad.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
   quad.triangles=new[]{0,1,2,0,2,3};quad.RecalculateBounds();
   for(int i=0;i<2;i++){materials[i]=new Material(shader){enableInstancing=true};materials[i].SetColor("_Color",i==0?new Color(.75f,.88f,.95f,.71f):new Color(.71f,.84f,.98f,.44f));}
  }
  public void Dispose(){Object.Destroy(quad);foreach(var mat in materials)Object.Destroy(mat);}
  void Flush(Camera cam,int i){
   if(n[i]==0)return;
   var rp=new RenderParams(materials[i]){camera=cam,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
   Batches++;Graphics.RenderMeshInstanced(rp,quad,0,batches[i],n[i]);Count+=n[i];n[i]=0;
  }
  void Roof(Vector3 eye,bool enabled){
   if(enabled&&nextTest>Time.unscaledTime&&(previous-eye).sqrMagnitude<1)return;
   previous=eye;nextTest=Time.unscaledTime+.25f;
   for(int i=0;i<floor.Length;i++){
    var origin=eye+new Vector3((i%12)*3-16.5f,18,(i/12)*3-16.5f);
    floor[i]=enabled&&Physics.Raycast(origin,Vector3.down,out var hit,36,(1<<8)|(1<<9)|(1<<10),QueryTriggerInteraction.Ignore)?hit.point.y:float.NegativeInfinity;
   }
  }
  public void Render(Camera view,float rain,float speed,bool activePhysics){
   Batches=0;Count=0;var eye=view.transform.position;GeometryUtility.CalculateFrustumPlanes(view,planes);
   if(rain>0)Roof(eye,activePhysics);
   float t=Time.time;
   foreach(var p in data.points){
    if(!p.At(p.rain||p.eave?t:t*speed,rain,out float u))continue;
    var origin=new Vector3(p.x,p.y,p.z);if(p.rain)origin+=eye;
    if((origin-eye).sqrMagnitude>230*230)continue;
    Vector3 vel=new Vector3(p.vx,p.vy,p.vz),acc=new Vector3(p.gx,p.gy,p.gz);
    var point=origin+vel*u+acc*(u*u);
    if(p.rain){
     var delta=point-previous;int x=Mathf.Clamp(Mathf.FloorToInt((delta.x+18)/3),0,11),z=Mathf.Clamp(Mathf.FloorToInt((delta.z+18)/3),0,11);
     if(point.y<floor[12*z+x])continue;
    }
    bool ok=true;for(int j=0;j<6;j++)if(planes[j].GetDistanceToPoint(point)<-.6f){ok=false;break;}
    if(!ok)continue;
    int group=p.rain?1:0;
    Vector3 axis=vel+2*acc*u;Vector3 forward=view.transform.forward;
    var up=Vector3.ProjectOnPlane(axis,forward);
    var rot=up.sqrMagnitude>.00001f?Quaternion.LookRotation(forward,up):view.transform.rotation;
    float width=Mathf.Max(.002f,Mathf.Max(p.rx,p.rz)),height=Mathf.Max(width,p.ry);
    batches[group][n[group]++]=Matrix4x4.TRS(point,rot,new Vector3(width,height,.01f));
    if(n[group]==256)Flush(view,group);
   }
   Flush(view,0);Flush(view,1);
  }
 }
}
