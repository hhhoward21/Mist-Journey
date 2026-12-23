using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HiddenVillage {
 // Each preview holds one lease per distinct asset. Only the main thread touches slots or Unity objects.
 public sealed class HVAssetCache : IDisposable {
  internal sealed class Slot {
   public Object asset; public int users; public float retire;public long estimate;
  }
  readonly Dictionary<string,Slot> slots=new Dictionary<string,Slot>();
  readonly int main=Thread.CurrentThread.ManagedThreadId;
  public readonly long budget;
  public long Bytes{get;private set;}
  public int Count=>slots.Count;
  bool disposed;
  public HVAssetCache(long limit=384L*1024*1024){budget=limit;}
  void Guard(){
   if(disposed)throw new ObjectDisposedException("HVAssetCache");
   if(Thread.CurrentThread.ManagedThreadId!=main)throw new InvalidOperationException("Unity main thread required");
  }
  public sealed class Lease:IDisposable {
   readonly HVAssetCache owner;
   readonly Dictionary<string,Slot> held=new Dictionary<string,Slot>();
   public Lease(HVAssetCache cache){owner=cache;owner.Guard();}
   public T Find<T>(string key) where T:Object {
    owner.Guard();
    if(held.TryGetValue(key,out var current))return (T)current.asset;
    if(!owner.slots.TryGetValue(key,out var slot))return null;
    slot.users++;held.Add(key,slot);return (T)slot.asset;
   }
   public T Put<T>(string key,long bytes,Func<T> create) where T:Object {
    var present=Find<T>(key);if(present)return present;
    if(owner.Bytes+bytes>owner.budget)owner.Collect(true);
    if(owner.Bytes+bytes>owner.budget)throw new InvalidOperationException("Preview budget exceeded. Unload the previous selection first.");
    var slot=new Slot{asset=create(),users=1,estimate=bytes};
    owner.Bytes+=bytes;owner.slots.Add(key,slot);held.Add(key,slot);return (T)slot.asset;
   }
   public void Dispose(){
    if(!owner.disposed)foreach(var slot in held.Values)if(--slot.users==0)slot.retire=Time.realtimeSinceStartup+2;
    held.Clear();
   }
  }
  readonly List<string> expired=new List<string>();
  public void Collect(bool immediate=false){
   Guard();expired.Clear();float now=Time.realtimeSinceStartup;
   foreach(var x in slots)if(x.Value.users==0&&(immediate||x.Value.retire<=now))expired.Add(x.Key);
   foreach(var key in expired){var x=slots[key];Object.Destroy(x.asset);Bytes-=x.estimate;slots.Remove(key);}
  }
  public void Dispose(){
   if(disposed)return;Guard();foreach(var slot in slots.Values)Object.Destroy(slot.asset);
   slots.Clear();Bytes=0;disposed=true;
  }
  static Vector3[] Vectors(HVGeometry.Channel src,int n){
   HVIO.Check(src.width==3,"Invalid vector");var v=new Vector3[n];var a=src.data;
   for(int i=0,j=0;i<n;i++,j+=3)v[i]=new Vector3(a[j],a[j+1],a[j+2]);return v;
  }
  internal static Mesh Upload(HVGeometry g,string path){
   var a=g.attributes;int n=g.vertices;var mesh=new Mesh{name=path};
   try{
    mesh.indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16;
    mesh.vertices=Vectors(a["POSITION"],n);
    if(a.TryGetValue("NORMAL",out var norm))mesh.normals=Vectors(norm,n);
    if(a.TryGetValue("TANGENT",out var tan)){
     var v=new Vector4[n];var x=tan.data;
     for(int i=0,j=0;i<n;i++,j+=4)v[i]=new Vector4(x[j],x[j+1],x[j+2],x[j+3]);mesh.tangents=v;
    }
    var colors=new Color[n];a.TryGetValue("COLOR_0",out var c);
    for(int i=0;i<n;i++){
     if(c==null){colors[i]=Color.white;continue;}
     int j=i*c.width;colors[i]=new Color(c.data[j],c.data[j+1],c.data[j+2],c.width>3?c.data[j+3]:1);
    }
    mesh.colors=colors;
    for(int uv=0;uv<=4;uv++){
     if(!a.TryGetValue("TEXCOORD_"+uv,out var channel))continue;
     HVIO.Check(channel.width==2,"Invalid UV");var x=channel.data;var data=new List<Vector2>(n);
     for(int j=0;j<x.Length;j+=2)data.Add(new Vector2(x[j],x[j+1]));mesh.SetUVs(uv,data);
    }
    a.TryGetValue("_AW4_COVER",out var cover);a.TryGetValue("_AW4_SUNBLOCK",out var sun);
    if(cover!=null||sun!=null){
     var aw=new List<Vector2>(n);
     for(int j=0;j<n;j++)aw.Add(new Vector2(cover==null?0:cover.data[j*cover.width],sun==null?0:sun.data[j*sun.width]));
     mesh.SetUVs(5,aw);
    }
    a.TryGetValue("_BLADETIP",out var tip);a.TryGetValue("_HV_WIND",out var wind);a.TryGetValue("_HV_MASK",out var mask);
    if(tip!=null||wind!=null||mask!=null){
     var blade=new List<Vector3>(n);
     for(int i=0;i<n;i++)blade.Add(new Vector3(tip==null?0:tip.data[i*tip.width],wind==null?1:wind.data[i*wind.width],mask==null?0:mask.data[i*mask.width]));
     mesh.SetUVs(6,blade);
    }
    a.TryGetValue("_FALL",out var fall);a.TryGetValue("_FOAM",out var foam);
    a.TryGetValue("_RIFFLE",out var riffle);a.TryGetValue("_B2_CONTACT",out var contact);
    if(fall!=null||foam!=null||riffle!=null||contact!=null){
     var hydro=new List<Vector4>(n);
     for(int j=0;j<n;j++)hydro.Add(new Vector4(fall?.data[j]??0,foam?.data[j]??0,riffle?.data[j]??0,contact?.data[j]??0));
     mesh.SetUVs(7,hydro);
    }
    mesh.subMeshCount=g.draws.Count;
    for(int i=0;i<g.draws.Count;i++)mesh.SetTriangles(g.draws[i].indices,i,false);
    if(norm==null)mesh.RecalculateNormals();
    if(tan==null&&a.ContainsKey("TEXCOORD_0")&&g.flow!=0)mesh.RecalculateTangents();
    mesh.RecalculateBounds();
    if(tip!=null||wind!=null||a.ContainsKey("TEXCOORD_3")||path.Contains("Prototypes/")||path.StartsWith("B3/")){
     var wide=mesh.bounds;wide.Expand(2.4f);mesh.bounds=wide;
    }
    mesh.UploadMeshData(true);return mesh;
   }catch{Object.Destroy(mesh);throw;}
  }
  public sealed class Part {
   public Mesh mesh;public Material[] materials;public Vector3 origin;
  }
  internal static async Task<Texture2D> Texture(Lease lease,HVBundle b,JToken info,CancellationToken token,Func<CancellationToken,Task> gate,Action finish){
   string hash=(string)info["sha256"],key="tex/"+hash+"/"+(string)info["space"];
   var cached=lease.Find<Texture2D>(key);if(cached)return cached;
   string path=HVIO.PathIn(b.root,(string)info["file"]);bool linear=(string)info["space"]!="sRGB";
   finish?.Invoke();
   var bytes=await Task.Run(()=>{var data=HVIO.Read(path);HVIO.Check(HVIO.Hash(data)==hash,"Texture checksum "+path);return data;},token);
   token.ThrowIfCancellationRequested();
   int w=(int)info["size"][0],h=(int)info["size"][1];
   if(gate!=null)await gate(token);
   return lease.Put(key,6L*w*h,()=>{
    var t=new Texture2D(2,2,TextureFormat.RGBA32,true,linear){name=key};
    try{HVIO.Check(ImageConversion.LoadImage(t,bytes,true)&&t.width==w&&t.height==h,"Texture decoding "+key);return t;}
    catch{Object.Destroy(t);throw;}
   });
  }
  public static async Task<Part> Acquire(Lease lease,HVBundle b,string path,Material template,CancellationToken token,Func<CancellationToken,Task> gate=null,bool instanced=false,Action finish=null,bool diagnosticOnly=false){
   if(gate!=null)await gate(token);
   var spec=b.geometry[path];string key="mesh/"+path+"/"+(string)spec["unityDigest"];
   Mesh mesh=lease.Find<Mesh>(key);
   if(!mesh){
    finish?.Invoke();
    var g=await Task.Run(()=>b.Model(path,token),token);token.ThrowIfCancellationRequested();
    if(gate!=null)await gate(token);
    mesh=lease.Put(key,g.Cost+32L*g.vertices+(g.attributes.ContainsKey("_FALL")?16L*g.vertices:0),()=>Upload(g,path));
   }
   var xyz=spec["translation"].Values<float>().ToArray();
   var part=new Part{mesh=mesh,origin=new Vector3(xyz[0],xyz[1],xyz[2]),materials=new Material[mesh.subMeshCount]};
   for(int i=0;i<part.materials.Length;i++){
    var look=HVAtmosphere.Active;
    if(look&&look.UsingLook&&!diagnosticOnly){
     part.materials[i]=await HVSurfaceBinder.Resolve(look,lease,b,path,i,instanced,token,gate,finish);
     continue;
    }
    string mk=(string)spec["materials"][i];var mat=b.inventory["materials"][mk];
    string id=(instanced?"inst/":"mat/")+mk;var existing=lease.Find<Material>(id);

    string img=(string)mat["previewImage"];Texture2D tex=null;
    if(!String.IsNullOrEmpty(img))tex=await Texture(lease,b,b.inventory["images"][img],token,gate,finish);
    token.ThrowIfCancellationRequested();
    if(existing){part.materials[i]=existing;continue;}
    if(gate!=null)await gate(token);
    var v=mat["base"].Values<float>().ToArray();
    part.materials[i]=lease.Put(id,4096,()=>{
     var item=new Material(template){name=mk,enableInstancing=instanced};
     item.SetVector("_BaseColor",new Vector4(v[0],v[1],v[2],1));
     if(tex){item.SetTexture("_BaseMap",tex);item.SetFloat("_Clip",((string)mat["category"]).Contains("VEGETATION")?.42f:0f);}
     return item;
    });
   }
   return part;
  }
 }
}
