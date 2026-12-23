using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Object=UnityEngine.Object;
namespace HiddenVillage {
 // All stages are private until every model and texture has been uploaded on the Unity thread.
 public sealed class HVTreeSpeciesSwapper {
  sealed class Ready:IDisposable{
   public HVTreeRules.Binding rules;
   public string digest;
   public readonly List<Object> assets=new List<Object>();
   public readonly Dictionary<HVTreeGlb,List<HVAssetCache.Part>> parts=new Dictionary<HVTreeGlb,List<HVAssetCache.Part>>();
   public T Keep<T>(T obj)where T:Object{assets.Add(obj);return obj;}
   public void Dispose(){for(int i=assets.Count-1;i>=0;i--)if(assets[i])Object.Destroy(assets[i]);assets.Clear();parts.Clear();}
  }
  public string Message{get;private set;}="沿用原樹";
  public int Drawn;
  public string Digest=>ready?.digest??"original";
  public bool Busy=>request!=null;
  public HVFamily[] Families=>ready?.rules.families;
  Ready ready;HVBundle source;CancellationTokenSource request;
  Func<CancellationToken,Task> gate;Action finish;
  public void Attach(HVBundle b,Func<CancellationToken,Task> budget,Action done){Stop();source=b;gate=budget;finish=done;}
  public List<HVAssetCache.Part> Parts(int id,out Matrix4x4 extra){
   var entry=ready.rules.external[-id-1];int l=entry.level;var a=entry.choice;
   extra=Matrix4x4.TRS(Vector3.up*(float)a.offsets[l],Quaternion.identity,Vector3.one*(float)a.scales[l]);
   return ready.parts[a.trees[l]];
  }
  void Cancel(){request?.Cancel();request=null;}
  public void Restore(){Cancel();ready?.Dispose();ready=null;Message="沿用原樹";Drawn=0;}
  public void Stop(){Restore();source=null;gate=null;finish=null;}
  public async void Reload(string folder,string json){
   if(source==null)return;
   Cancel();var ticket=request=new CancellationTokenSource();var ct=ticket.Token;var b=source;
   Ready next=null;
   try{
    var look=HVAtmosphere.Active;HVIO.Check(look&&look.UsingLook,"請先使用 E-3C 材質啟動串流");
    Message="讀取與驗證外部樹木";
    var plan=await Task.Run(()=>HVTreeRules.Build(b,folder,json,ct),ct);ct.ThrowIfCancellationRequested();
    if(plan.slots.Count==0){Restore();return;}
    next=new Ready{rules=new HVTreeRules.Binding(b,plan),digest=plan.digest};
    var tex=new Dictionary<byte[],Texture2D>();
    foreach(var model in plan.trees.Values){
     var list=new List<HVAssetCache.Part>();next.parts.Add(model,list);
     foreach(var p in model.pieces){
      await gate(ct);ct.ThrowIfCancellationRequested();
      var mesh=next.Keep(HVAssetCache.Upload(p.geo,"Prototypes/User/"+model.hash.Substring(0,8)));
      var mat=next.Keep(new Material(p.wood?look.lit:look.leaves){enableInstancing=true});
      mat.SetVector("_BaseColor",new Vector4(p.tint[0],p.tint[1],p.tint[2],1));
      mat.SetFloat("_Cutoff",p.cutoff);
      mat.SetFloat("_A2C",look.alphaCoverage?1:0);
      mat.SetVector("_Plant",new Vector4(p.wood?0:2,(float)model.min[1],(float)model.Height,0));
      if(p.image!=null){
       if(!tex.TryGetValue(p.image,out var t)){
        finish();await gate(ct);ct.ThrowIfCancellationRequested();
        t=next.Keep(new Texture2D(2,2,TextureFormat.RGBA32,true,false));
        HVIO.Check(ImageConversion.LoadImage(t,p.image,true)&&t.width==p.width&&t.height==p.height,"Embedded image decode failed");tex.Add(p.image,t);
       }
       mat.SetTexture("_BaseMap",t);
      }
      list.Add(new HVAssetCache.Part{mesh=mesh,materials=new[]{mat},origin=Vector3.zero});
      finish();
     }
     await Task.Yield();ct.ThrowIfCancellationRequested();
    }
    // Only bounds and transforms are required after upload. Release the decoded streams.
    foreach(var tree in plan.trees.Values)tree.pieces.Clear();
    var old=ready;ready=next;next=null;old?.Dispose();
    Message=$"已套用 {plan.slots.Count} 個槽位，{plan.trees.Count} 個外部模型";
   }catch(OperationCanceledException){}
    catch(Exception ex){if(!ct.IsCancellationRequested){Message="保留上次版本。"+ex.Message;Debug.LogWarning("[HV] "+Message);}}
   finally{next?.Dispose();if(request==ticket){request=null;finish?.Invoke();}ticket.Dispose();}
  }
 }
}
