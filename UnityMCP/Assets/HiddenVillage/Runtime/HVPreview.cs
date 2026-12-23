using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using Input = HiddenVillage.HVPreviewInput;
#endif
using UnityEngine.Rendering;

namespace HiddenVillage {
 [RequireComponent(typeof(Camera))]
 public sealed class HVPreview:MonoBehaviour {
  public Material diagnostic;
  public static HVPreview Active{get;private set;}
  public string Status{get;private set;}="尚未載入樣區";
  public string Stats=>cache==null?"":$"{cache.Count} 個快取項目   約 {cache.Bytes/1048576f:F1} MiB   ·   {queue.Count} 個繪製部件";
  public bool Showing=>queue.Count>0;
  public bool Loading=>load!=null;
  HVAssetCache cache;
  HVAssetCache.Lease held;
  Camera view;
  string source;
  CancellationTokenSource load;
  struct Command {public HVAssetCache.Part part;public Matrix4x4 matrix;public MaterialPropertyBlock tint;}
  List<Command> queue=new List<Command>();
  Vector3 focus,eye;
  float radius,azimuth,elevation;
  void OnEnable(){Active=this;if(!GetComponent<HVAtmosphere>())gameObject.AddComponent<HVAtmosphere>().Wire();view=GetComponent<Camera>();cache=new HVAssetCache(1024L*1048576);}
  void OnDisable(){
   if(Active==this)Active=null;
   Clear();cache?.Dispose();cache=null;
  }
  public void Cancel(){if(load!=null&&!Showing){HVAtmosphere.Active?.End();cache?.Collect(true);}load?.Cancel();load=null;Status="已取消讀取";}
  public void Clear(){Cancel();HVAtmosphere.Active?.End();queue.Clear();held?.Dispose();held=null;cache?.Collect(true);Status="已卸載樣區";}
  static Vector3 Point(float[] v)=>new Vector3(v[0],v[1],v[2]);
  public async void Show(string root,int pilot,string model=null){
   Cancel();root=Path.GetFullPath(root);
   if(root!=source){Clear();cache.Dispose();cache=new HVAssetCache(1024L*1048576);source=root;}
   var call=new CancellationTokenSource();load=call;var ct=call.Token;
   HVAssetCache.Lease scope=null;
   try{
    HVIO.Check(diagnostic!=null&&diagnostic.shader.isSupported,"Diagnostic shader is missing or unsupported");
    Status="背景檢查索引與樣區";scope=new HVAssetCache.Lease(cache);
    var bundle=await Task.Run(()=>new HVBundle(root,false,ct),ct);
    ct.ThrowIfCancellationRequested();var look=HVAtmosphere.Active;if(look)await look.Prepare(bundle,ct);
    var plan=await Task.Run(()=>HVSelection.Choose(bundle,pilot,model),ct);
    ct.ThrowIfCancellationRequested();
    var parts=new Dictionary<string,HVAssetCache.Part>();var paths=plan.Paths;
    for(int i=0;i<paths.Length;i++){
     ct.ThrowIfCancellationRequested();
     Status=$"{plan.label}    {i+1} / {paths.Length}";
     parts.Add(paths[i],await HVAssetCache.Acquire(scope,bundle,paths[i],diagnostic,ct,diagnosticOnly:plan.cell==null&&(string)bundle.route[paths[i]]["domain"]=="Proxy"));
     if(i%4==3)await Task.Yield();
    }
    ct.ThrowIfCancellationRequested();
    var pending=new List<Command>();
    foreach(var instance in plan.items){
     var p=parts[instance.path];int i=instance.row;var m=Matrix4x4.identity;
     var block=new MaterialPropertyBlock();var rgba=Vector4.one;
     if(i>=0){
      for(int j=0;j<12;j++)m[j/4,j%4]=plan.cell.matrices[i*12+j];
      for(int j=0;j<4;j++)rgba[j]=plan.cell.rgba[i*4+j];
     }
     if(i>=0)block.SetVector("_Tint",rgba);else block=null;
     pending.Add(new Command{part=p,matrix=m*Matrix4x4.Translate(p.origin),tint=block});
    }
    held?.Dispose();held=scope;scope=null;queue=pending;
    focus=Point(plan.target);eye=Point(plan.eye);ResetCamera();if(look)look.Begin(bundle,cache,diagnostic,plan);
    Status=$"已載入 {plan.label}  ·  {paths.Length} 個網格";Debug.Log("[HV] "+Status);
   }catch(OperationCanceledException){}
    catch(Exception e){if(!ct.IsCancellationRequested){Status=e.Message;Debug.LogException(e);}}
   finally{scope?.Dispose();if(load==call){load=null;if(!Showing)HVAtmosphere.Active?.End();}call.Dispose();}
  }
  public void ResetCamera(){
   if(queue.Count==0)return;
   var d=eye-focus;radius=Mathf.Max(.05f,d.magnitude);
   azimuth=Mathf.Atan2(d.x,d.z);elevation=Mathf.Asin(Mathf.Clamp(d.y/radius,-1,1));
   Place();
  }
  void Place(){
   float c=Mathf.Cos(elevation);
   view.nearClipPlane=Mathf.Clamp(radius*.001f,.002f,.15f);
   view.farClipPlane=Mathf.Max(2000f,radius*3);
   transform.position=focus+new Vector3(Mathf.Sin(azimuth)*c,Mathf.Sin(elevation),Mathf.Cos(azimuth)*c)*radius;
   transform.LookAt(focus,Vector3.up);
  }
  void LateUpdate(){
   cache.Collect();if(queue.Count==0)return;
#if ENABLE_LEGACY_INPUT_MANAGER || ENABLE_INPUT_SYSTEM
   if(Input.GetKeyDown(KeyCode.R))ResetCamera();
   if(Input.GetMouseButtonDown(1))prior=Input.mousePosition;
   if(Input.GetMouseButton(1)){
    Vector3 current=Input.mousePosition,delta=current-prior;prior=current;
    azimuth-=delta.x*.006f;elevation=Mathf.Clamp(elevation-delta.y*.006f,-1.53f,1.53f);Place();
   }
   float wheel=Input.mouseScrollDelta.y;
   if(Mathf.Abs(wheel)>.001f){radius=Mathf.Clamp(radius*Mathf.Exp(-.12f*wheel),.03f,2000);Place();}
#endif
   foreach(var cmd in queue){
    var p=cmd.part;
    for(int i=0;i<p.materials.Length;i++)
     Graphics.DrawMesh(p.mesh,cmd.matrix,p.materials[i],0,view,i,cmd.tint,ShadowCastingMode.On,true,null,LightProbeUsage.Off);
   }
  }
#if ENABLE_LEGACY_INPUT_MANAGER || ENABLE_INPUT_SYSTEM
  Vector3 prior;
#endif
 }
}
