using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HiddenVillage {
 public sealed class HVPhysicsStreamer : IDisposable {
  readonly GameObject root;
  public int Count{get;private set;}
  public HVPhysicsStreamer(string key){
   root=new GameObject("HV Physics "+key){hideFlags=HideFlags.DontSave};root.SetActive(false);
  }
  public void Enable(){root.SetActive(true);}
  public void Dispose(){if(root){root.SetActive(false);Object.Destroy(root);}}
  static Mesh Shape(HVPhysicsPlan.Piece p,string name){
   var mesh=new Mesh{name=name};
   try{
    var xyz=new Vector3[p.xyz.Length/3];for(int i=0,j=0;i<xyz.Length;i++,j+=3)xyz[i]=new Vector3(p.xyz[j],p.xyz[j+1],p.xyz[j+2]);
    mesh.vertices=xyz;mesh.triangles=p.indices;mesh.RecalculateBounds();return mesh;
   }catch{Object.Destroy(mesh);throw;}
  }
  void Attach(Mesh mesh,int layer,HVPhysicalRow? transform){
   var go=new GameObject(mesh.name){hideFlags=HideFlags.DontSave,layer=layer};go.transform.SetParent(root.transform,false);
   if(transform.HasValue){
    var row=transform.Value;var a=row.data;int p=row.offset;
    Vector3 Col(int n)=>new Vector3(a[p+n],a[p+n+4],a[p+n+8]);
    var rot=Quaternion.LookRotation(Col(2),Col(1));
    go.transform.SetPositionAndRotation(Col(3),rot);
    go.transform.localScale=new Vector3(Col(0).magnitude,Col(1).magnitude,Col(2).magnitude);
    var w=go.transform.localToWorldMatrix;
    for(int j=0;j<12;j++)HVIO.Check(Mathf.Abs(w[j/4,j%4]-a[p+j])<.0001f,"Rock transform drift");
   }
   go.AddComponent<MeshCollider>().sharedMesh=mesh;Count++;
  }
  public async Task Upload(HVPhysicsPlan plan,HVAssetCache.Lease lease,string tile,Func<CancellationToken,Task> gate,CancellationToken ct){
   int ix=0;
   foreach(var piece in plan.pieces){
    await gate(ct);string id="solid/"+(piece.shared??(tile+"/"+ix++));
    var mesh=lease.Put(id,8L*(piece.xyz.Length+piece.indices.Length),()=>Shape(piece,id));
    if(piece.transforms==null){await gate(ct);Attach(mesh,piece.layer,null);}
    else foreach(var r in piece.transforms){await gate(ct);Attach(mesh,piece.layer,r);}
   }
  }
 }
}
