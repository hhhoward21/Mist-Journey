using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HiddenVillage {
 // Each preview holds one lease per distinct asset. Only the main thread touches slots or Unity objects.
 public sealed class HVAssetCache : IDisposable {
  internal sealed class Slot {
   public Object asset; public int users; public float retire;public long estimate;
  }
  readonly Dictionary<string,Slot> slots=new Dictionary<string,Slot>();
  readonly Dictionary<string,SemaphoreSlim> textureLoads=new Dictionary<string,SemaphoreSlim>();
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
   internal SemaphoreSlim TextureLock(string id){
    owner.Guard();
    if(!owner.textureLoads.TryGetValue(id,out var mutex)){
     mutex=new SemaphoreSlim(1,1);
     owner.textureLoads.Add(id,mutex);
    }
    return mutex;
   }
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
    if(!owner.disposed){
     float due=Time.realtimeSinceStartup+2;
     foreach(var pair in held)if(--pair.Value.users==0){
      pair.Value.retire=due;owner.pending.Enqueue((pair.Key,due));
     }
    }
    held.Clear();
   }
  }
  readonly Queue<(string key,float due)> pending=new Queue<(string,float)>();
  public void Collect(bool immediate=false){
   Guard();
   if(pending.Count==0)return;
   float now=Time.realtimeSinceStartup;
   // Free a small group each frame after crossing a tile. Budget pressure may force an earlier release.
   int left=immediate?pending.Count:8;
   while(pending.Count>0&&left>0&&(immediate||pending.Peek().due<=now)){
    var item=pending.Dequeue();
    if(!slots.TryGetValue(item.key,out var x)||x.users!=0||!immediate&&x.retire!=item.due)continue;
    Object.Destroy(x.asset);Bytes-=x.estimate;slots.Remove(item.key);left--;
   }
  }
  public void Dispose(){
   if(disposed)return;Guard();foreach(var slot in slots.Values)Object.Destroy(slot.asset);
   pending.Clear();slots.Clear();Bytes=0;disposed=true;
  }
  internal static bool IsBank(string source)=>source=="O1164"||source=="O1859"||source=="O1923"||
   source=="O1180"||source=="O1734"||source=="O1735"||source=="O1240"||source=="O1559"||source=="O1499";
  // E1 exports filled troughs as closed boxes. Retain the liquid top, including
  // single-sided rain barrels whose only face is wound in reverse.
  static void OpenPool(HVGeometry.Draw draw,float[] normals){
   var ix=draw.indices;
   float Up(int k)=>normals[3*ix[k]+1]+normals[3*ix[k+1]+1]+normals[3*ix[k+2]+1];
   int tops=0,bottoms=0;
   for(int i=0;i<ix.Length;i+=3){
    float y=Up(i);
    if(y>1.35f)tops++;else if(y< -1.35f)bottoms++;
   }
   bool closed=tops>0&&tops==bottoms;
   int write=0;
   for(int i=0;i<ix.Length;i+=3){
    float y=Up(i);
    if(Math.Abs(y)<1.35f||closed&&y<0)continue;
    ix[write++]=ix[i];ix[write++]=ix[i+1];ix[write++]=ix[i+2];
   }
   if(write>0&&write<ix.Length)Array.Resize(ref draw.indices,write);
  }
  // Join duplicate GLB positions before finding exposed edges. An internal UV
  // split or a 128 m streaming boundary must never open a crack in a spillway.
  static void SpillEdge(HVGeometry g,int[] ix,float[] rgba){
   var xyz=g.attributes["POSITION"].data;
   var ids=new Dictionary<Vector3,int>();
   int Weld(int i){
    var p=new Vector3(xyz[i*3],xyz[i*3+1],xyz[i*3+2]);
    if(!ids.TryGetValue(p,out int id))ids.Add(p,id=i);
    return id;
   }
   var border=new HashSet<(int,int)>();
   void Edge(int a,int b){
    var edge=a<b?(a,b):(b,a);
    if(!border.Add(edge))border.Remove(edge);
   }
   for(int i=0;i<ix.Length;i+=3){
    int a=Weld(ix[i]),b=Weld(ix[i+1]),c=Weld(ix[i+2]);
    Edge(a,b);Edge(b,c);Edge(c,a);
   }
   var rim=new HashSet<int>();
   foreach(var (a,b) in border){rim.Add(a);rim.Add(b);}
   foreach(int i in rim)
    if(Math.Abs(xyz[3*i])<63.999f&&Math.Abs(xyz[3*i+2])<63.999f)rgba[4*i+3]=0;
   // Fade over actual distance, not a triangle's width. The lip has smaller faces than the banks.
   void Soften(int a,int b){
    float dx=xyz[3*a]-xyz[3*b],dy=xyz[3*a+1]-xyz[3*b+1],dz=xyz[3*a+2]-xyz[3*b+2];
    float d=Mathf.Sqrt(dx*dx+dy*dy+dz*dz)/.49f;
    rgba[4*a+3]=Math.Min(rgba[4*a+3],rgba[4*b+3]+d);
    rgba[4*b+3]=Math.Min(rgba[4*b+3],rgba[4*a+3]+d);
   }
   for(int pass=0;pass<2;pass++)for(int i=0;i<ix.Length;i+=3){
    int a=Weld(ix[i]),b=Weld(ix[i+1]),c=Weld(ix[i+2]);
    Soften(a,b);Soften(b,c);Soften(c,a);
   }
   foreach(int i in ix)rgba[4*i+3]=rgba[4*Weld(i)+3];
  }
  // The bank export splits vertices per face. Blend normals and moss colour at
  // coincident positions without changing the silhouette, UVs or collider.
  static HVGeometry ShoreDetail(HVGeometry g,string source){
   g.FitShore(source);
   bool reeds=source=="O1653"||source=="O1391"||source=="O1817"||source=="O1401";
   var a=g.attributes;
   // Close the 55 mm slot below the fourth rail of the boulevard crossing.
   // Its water is 2 m below the deck and should remain continuous underneath.
   if(source=="O0946"&&g.translation[0]==-64&&g.translation[2]==-64){
    var xyz=a["POSITION"].data;
    for(int k=0;k<xyz.Length;k+=3){
     float x=xyz[k]-64,z=xyz[k+2]-64;
     if(x< -28.36f||x> -26.92f||Math.Abs(z+12.81f)>.06f)continue;
     float deck=2.908f+.065f*(x+27.655f);
     if(Math.Abs(xyz[k+1]-deck-.055f)<.009f)xyz[k+1]=deck-.006f;
    }
    // Four cattail groups are baked into the same draw as the rail.
    // Retain the rail, the water and the three groups rooted on soil.
    var reedsAndRail=g.draws.Count>1?g.draws[1]:null;
    if(reedsAndRail?.indices.Length==1447*3){
     var faces=reedsAndRail.indices;
     Array.Copy(faces,924*3,faces,396*3,18*3);
     Array.Copy(faces,954*3,faces,414*3,(1447-954)*3);
     Array.Resize(ref reedsAndRail.indices,(1447-540)*3);
    }
   }
   if((IsBank(source)||source=="O0946"||source=="O0798")&&!a.ContainsKey("COLOR_0")&&a.TryGetValue("COLOR_1",out var bank))
    a.Add("COLOR_0",bank);
   foreach(var draw in g.draws){
    if((draw.material=="A|B2 · pool.001"||draw.material=="A|B2 · pool")&&a.TryGetValue("NORMAL",out var pool))
     OpenPool(draw,pool.data);
    if(source=="O0946"&&draw.material=="A|B4 Calcite • B2 wet · Karst limestone • Color"&&g.translation[2]==-192){
     // The two calcite lips meet opposite sides of an inverted sliver. Weld their
     // profile in world space without touching the neighbouring spill or collider.
     var pos=a["POSITION"].data;
     foreach(int index in new HashSet<int>(draw.indices)){
      int j=3*index;
      float dx=pos[j]+g.translation[0]+33.12f,dz=pos[j+2]+g.translation[2]+214.08f;
      float y=pos[j+1]+g.translation[1];
      if(y>5.65f&&y<6.52f&&dx*dx+dz*dz<2.56f)
       pos[j+1]+=Mathf.Max(0,6.40f-y)*Mathf.SmoothStep(1,0,(dx*dx+dz*dz)/2.56f);
     }
    }
    if(source=="O0946"&&draw.material=="A|B2 · weir"&&a.TryGetValue("COLOR_0",out var film)&&film.width==4)
     SpillEdge(g,draw.indices,film.data);
   }
   if(!reeds&&!IsBank(source))return g;
   if(!a.TryGetValue("NORMAL",out var normals))return g;
   var p=a["POSITION"].data;var n=normals.data;
   a.TryGetValue("COLOR_0",out var c);
   Vector3 Read(float[] x,int j)=>new Vector3(x[j],x[j+1],x[j+2]);
   var groups=new Dictionary<Vector3,(Vector3 normal,Vector3 color,int count)>();
   // Water and foam share the vertex buffer but have their own submeshes.
   var indices=g.draws[0].indices;
   foreach(int i in indices){
    var pos=Read(p,3*i);groups.TryGetValue(pos,out var sum);
    sum.normal+=Read(n,3*i);sum.count++;
    if(c!=null)sum.color+=Read(c.data,c.width*i);
    groups[pos]=sum;
   }
   for(int i=0;i<g.vertices;i++){
    int j=3*i;
    if(!groups.TryGetValue(Read(p,j),out var s)||s.count<2)continue;
    var face=Read(n,j);var avg=s.normal.normalized;
    if(Vector3.Dot(face,avg)<.18f)continue;
    var smooth=Vector3.Lerp(face,avg,reeds?.84f:.94f).normalized;
    n[j]=smooth.x;n[j+1]=smooth.y;n[j+2]=smooth.z;
    if(c==null||reeds)continue;
    int k=i*c.width;var rgb=Vector3.Lerp(Read(c.data,k),s.color/s.count,.84f);
    c.data[k]=rgb.x;c.data[k+1]=rgb.y;c.data[k+2]=rgb.z;
   }
   return g;
  }
  // A render tangent is needed only when one of this mesh's surfaces samples a normal map.
  // Retain authored channels. A cache miss falls back to the original Unity calculation.
  static bool NeedsTangentCalculation(HVGeometry g,HVSurfaceIndex index,string path,string digest,string file){
   if(g.attributes.ContainsKey("TANGENT")||!g.attributes.ContainsKey("TEXCOORD_0")||g.flow==0)return false;
   if(index==null)return true;
   bool required=false;
   foreach(var draw in index.routes[path])if(index.variants[(int)draw]["maps"]["normal"]!=null){required=true;break;}
   if(!required)return false;
   if(!System.IO.File.Exists(file))return true;
   try{
    using var stream=System.IO.File.OpenRead(file);
    using var archive=new System.IO.Compression.ZipArchive(stream);
    var entry=archive.GetEntry(digest);int size=16*g.vertices;
    if(entry==null||entry.Length!=64+size)return true;
    using var input=new System.IO.BinaryReader(entry.Open());
    string hash=System.Text.Encoding.ASCII.GetString(input.ReadBytes(64));var bytes=input.ReadBytes(size);
    if(bytes.Length!=size||HVIO.Hash(bytes)!=hash)return true;
    var values=new float[4*g.vertices];Buffer.BlockCopy(bytes,0,values,0,size);
    g.attributes.Add("TANGENT",new HVGeometry.Channel{width=4,data=values});
    return false;
   }catch(System.IO.InvalidDataException){return true;}
   catch(System.IO.IOException){return true;}
  }
  // Split a tall grove into trunk and crown draws. Each triangle stays in one draw
  // with the original material, so cameras looking up and shadow passes still see it.
  static void SplitCrown(HVGeometry g){
   var trunk=g.draws[g.draws.Count-1];var indices=trunk.indices;
   if(indices.Length<12000)return;
   var positions=g.attributes["POSITION"].data;
   var crown=new List<int>();
   int n=0;
   for(int i=0;i<indices.Length;i+=3){
    float y=positions[3*indices[i]+1]+positions[3*indices[i+1]+1]+positions[3*indices[i+2]+1];
    if(y>3*(32-g.translation[1])){
     crown.Add(indices[i]);crown.Add(indices[i+1]);crown.Add(indices[i+2]);
    }else{
     indices[n++]=indices[i];indices[n++]=indices[i+1];indices[n++]=indices[i+2];
    }
   }
   if(n==0||crown.Count==0)return;
   Array.Resize(ref trunk.indices,n);
   g.draws.Add(new HVGeometry.Draw{material=trunk.material,indices=crown.ToArray()});
  }
  // Supplement distant prototypes with the editor's reduced index lists. All vertex streams are shared.
  static int[][] FarIndices(HVGeometry g,string digest,string file){
   if(!System.IO.File.Exists(file))return null;
   try{
    using var zip=new System.IO.Compression.ZipArchive(System.IO.File.OpenRead(file));
    var entry=zip.GetEntry(digest);
    if(entry==null||entry.Length<65||entry.Length>65+8L*(g.draws.Count+g.draws.Sum(d=>d.indices.Length)))return null;
    using var input=new System.IO.BinaryReader(entry.Open());
    if(input.ReadByte()!=64)return null;
    string hash=System.Text.Encoding.ASCII.GetString(input.ReadBytes(64));
    var bytes=input.ReadBytes((int)entry.Length-65);
    if(HVIO.Hash(bytes)!=hash)return null;
    using var source=new System.IO.BinaryReader(new System.IO.MemoryStream(bytes));
    var levels=new int[2*g.draws.Count][];
    for(int i=0;i<levels.Length;i++){
     int n=source.ReadInt32();
     if(n<3||n%3!=0||n>g.draws[i/2].indices.Length)return null;
     if(source.BaseStream.Length-source.BaseStream.Position<4L*n)return null;
     levels[i]=new int[n];Buffer.BlockCopy(bytes,(int)source.BaseStream.Position,levels[i],0,n*4);
     source.BaseStream.Position+=n*4;
     if(Array.Exists(levels[i],k=>(uint)k>=g.vertices))return null;
     // Sparse pine cards lose entire branches under edge collapse. Keep their authored
     // silhouette while wood and dense canopies still use the reduced index buffers.
     var draw=g.draws[i/2];
     if(draw.indices.Length<=1536*3&&draw.material?.Contains("|B3 leaf ")==true&&
        g.draws.Exists(d=>d.material?.EndsWith("|B3 wood pine",StringComparison.Ordinal)==true))levels[i]=draw.indices;
    }
    return levels;
   }catch(System.IO.InvalidDataException){return null;}
   catch(System.IO.IOException){return null;}
  }
  // Build one interleaved stream on the same worker as the decoded GLB.
  // Each pooled array is returned whether the upload succeeds, is cancelled, or hits the cache.
  sealed class VertexBuffer:IDisposable {
   public readonly HVGeometry geometry;
   public readonly bool calculateTangents;
   public int[][] far;
   readonly VertexAttributeDescriptor[] layout;
   readonly float[] stream;
   readonly int length;
   public VertexBuffer(HVGeometry g,string path,bool calculateTangents=true){
    this.calculateTangents=calculateTangents;
    geometry=g;int n=g.vertices;var a=g.attributes;
    var fields=new List<VertexAttributeDescriptor>(12);
    var columns=new List<(HVGeometry.Channel src,int component,float fallback)>(32);
    void Field(VertexAttribute id,int size)=>fields.Add(new VertexAttributeDescriptor(id,VertexAttributeFormat.Float32,size));
    void Add(HVGeometry.Channel ch,int i=0,float fallback=0){
     if(ch!=null)HVIO.Check(i<ch.width&&ch.data.Length==n*ch.width,"Invalid vertex channel");
     columns.Add((ch,i,fallback));
    }
    void Vector(VertexAttribute id,HVGeometry.Channel ch,int width){
     HVIO.Check(ch.width==width,"Invalid vertex width");Field(id,width);
     for(int i=0;i<width;i++)Add(ch,i);
    }
    void RGBA(VertexAttribute id,HVGeometry.Channel ch){
     if(ch!=null)HVIO.Check(ch.width==3||ch.width==4,"Invalid pigment width");
     Field(id,4);
     for(int i=0;i<4;i++)Add(ch!=null&&i<ch.width?ch:null,i,1);
    }
    Vector(VertexAttribute.Position,a["POSITION"],3);
    if(a.TryGetValue("NORMAL",out var norm))Vector(VertexAttribute.Normal,norm,3);
    if(a.TryGetValue("TANGENT",out var tan))Vector(VertexAttribute.Tangent,tan,4);
    a.TryGetValue("COLOR_0",out var c);
    if(c==null&&path.StartsWith("E1/Water_Systems/")&&!a.TryGetValue("COLOR_1",out c))a.TryGetValue("_WATERPATH",out c);
    RGBA(VertexAttribute.Color,c);
    for(int uv=0;uv<=4;uv++){
     var id=VertexAttribute.TexCoord0+uv;
     if(uv==1&&a.TryGetValue("_IMPACT_RATE",out var rate)){
      Field(id,3);Add(rate);Add(a["_IMPACT_PHASE"]);Add(a["_RING_SPAN"]);
     }else if(uv==2&&a.TryGetValue("_B22_TRAVEL_CORRECTION",out var travel)){
      Field(id,2);Add(travel);Add(null);
     }else if(a.TryGetValue("TEXCOORD_"+uv,out var channel))Vector(id,channel,2);
    }
    a.TryGetValue("_AW4_COVER",out var cover);a.TryGetValue("_AW4_SUNBLOCK",out var sun);
    if(cover!=null||sun!=null){Field(VertexAttribute.TexCoord5,2);Add(cover);Add(sun);}
    a.TryGetValue("_BLADETIP",out var tip);a.TryGetValue("_HV_WIND",out var wind);a.TryGetValue("_HV_MASK",out var mask);
    a.TryGetValue("_B4_AXIS",out var grain);a.TryGetValue("_B4_FOOT",out var foot);
    if(grain!=null||foot!=null){
     Field(VertexAttribute.TexCoord6,4);Add(grain);Add(grain,1);Add(grain,2);Add(foot);
    }else if(tip!=null||wind!=null||mask!=null){
     Field(VertexAttribute.TexCoord6,3);Add(tip);Add(wind,0,1);Add(mask);
    }
    a.TryGetValue("_FALL",out var fall);a.TryGetValue("_FOAM",out var foam);
    a.TryGetValue("_RIFFLE",out var riffle);a.TryGetValue("_B2_CONTACT",out var contact);
    if(fall!=null||foam!=null||riffle!=null||contact!=null){
     Field(VertexAttribute.TexCoord7,4);Add(fall);Add(foam);Add(riffle);Add(contact);
    }else if(a.TryGetValue("_BLADE_WIDTH",out var width))Vector(VertexAttribute.TexCoord7,width,3);
    else if(a.TryGetValue("_B41_FIBRE",out var pigment)||a.TryGetValue("_B41_GREEN",out pigment)||a.TryGetValue("_INSTANCE_TINT",out pigment)){
     RGBA(VertexAttribute.TexCoord7,pigment);
    }
    layout=fields.ToArray();
    int stride=columns.Count;length=checked(n*stride);
    stream=System.Buffers.ArrayPool<float>.Shared.Rent(length);
    try{
     for(int column=0;column<stride;column++){
      var (ch,i,fallback)=columns[column];
      if(ch==null){for(int j=column;j<length;j+=stride)stream[j]=fallback;}
      else for(int j=column;j<length;j+=stride,i+=ch.width)stream[j]=ch.data[i];
     }
    }catch{Dispose();throw;}
   }
   public void Apply(Mesh mesh){
    mesh.SetVertexBufferParams(geometry.vertices,layout);
    mesh.SetVertexBufferData(stream,0,0,length);
   }
   public void Dispose()=>System.Buffers.ArrayPool<float>.Shared.Return(stream);
  }
  public static Mesh Upload(HVGeometry g,string path){
   using var vertices=new VertexBuffer(g,path);
   return Upload(vertices,path);
  }
  static Mesh Upload(VertexBuffer vertices,string path){
   var g=vertices.geometry;var a=g.attributes;int n=g.vertices;var mesh=new Mesh{name=path};
   try{
    mesh.indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16;
    vertices.Apply(mesh);
    if(!a.ContainsKey("_IMPACT_RATE")&&path.Contains("_SystemCarrier_")&&!a.ContainsKey("TEXCOORD_0")&&n==4){
     // The mist uses Blender Generated coordinates. Recover the quad's long and vertical axes from positions.
     var verts=mesh.vertices;var lo=verts[0];var hi=lo;
     foreach(var pos in verts){lo=Vector3.Min(lo,pos);hi=Vector3.Max(hi,pos);}
     var span=hi-lo;int horizontal=span.x>span.z?0:2;
     var coords=new List<Vector2>(n);
     foreach(var pos in verts)coords.Add(new Vector2(Mathf.InverseLerp(lo[horizontal],hi[horizontal],pos[horizontal]),Mathf.InverseLerp(lo.y,hi.y,pos.y)));
     mesh.SetUVs(0,coords);
    }
    mesh.subMeshCount=g.draws.Count;
    if(vertices.far!=null)mesh.lodCount=3;
    for(int i=0;i<g.draws.Count;i++){
     if(vertices.far==null){mesh.SetTriangles(g.draws[i].indices,i,false);continue;}
     mesh.SetTriangles(g.draws[i].indices,i,0,false,0);
     mesh.SetTriangles(vertices.far[i*2],i,1,false,0);
     mesh.SetTriangles(vertices.far[i*2+1],i,2,false,0);
    }
    if(path.Contains("/O1248_")||path.Contains("/O2010_")){
     // The exported chunks split vertices at UV seams. Deltas are indexed in that same order.
     string key=System.IO.Path.GetFileNameWithoutExtension(path);
     string cell=System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path));
     var data=Resources.Load<TextAsset>("HVShapes/"+cell+"-"+key);
     HVIO.Check(data,"Missing shape data for "+path);
     var bytes=data.bytes;
     int keys=BitConverter.ToInt32(bytes,4);
     HVIO.Check(BitConverter.ToInt32(bytes,0)==n&&keys==(key.StartsWith("O1248_")?1:2)&&bytes.Length==8+12*n*keys,"Invalid shape data "+path);
     var delta=new Vector3[n];
     for(int k=0,j=8;k<keys;k++){
      for(int i=0;i<n;i++,j+=12)delta[i]=new Vector3(BitConverter.ToSingle(bytes,j),BitConverter.ToSingle(bytes,j+4),BitConverter.ToSingle(bytes,j+8));
      mesh.AddBlendShapeFrame(k.ToString(),100,delta,null,null);
     }
    }
    if(!a.ContainsKey("NORMAL"))mesh.RecalculateNormals();
    if(vertices.calculateTangents&&!a.ContainsKey("TANGENT")&&a.ContainsKey("TEXCOORD_0")&&g.flow!=0)mesh.RecalculateTangents();
    mesh.RecalculateBounds();
    if(a.ContainsKey("_BLADETIP")||a.ContainsKey("_HV_WIND")||a.ContainsKey("TEXCOORD_3")||path.Contains("Prototypes/")||path.StartsWith("B3/")){
     var wide=mesh.bounds;wide.Expand(2.4f);mesh.bounds=wide;
    }
    mesh.UploadMeshData(true);return mesh;
   }catch{Object.Destroy(mesh);throw;}
  }
  public sealed class Part {
   public Mesh mesh;public Material[] materials;public Vector3 origin;
   public Bounds[] submeshes;
   public string waterTerrain,motion;
   public bool transparent,chamber,structure,retired,cavePaving,inletBank;
   internal HVStonework.Bed deposit;
  }
  internal static async Task<Texture2D> Texture(Lease lease,HVBundle b,JToken info,CancellationToken token,Func<CancellationToken,Task> gate,Action finish){
   string hash=(string)info["sha256"],key="tex/"+hash+"/"+(string)info["space"];
   var cached=lease.Find<Texture2D>(key);if(cached)return cached;
   // A second tile waits for an in-flight decode, then takes its own lease.
   // Cancellation of the first tile does not cancel the second tile's request.
   finish?.Invoke();
   var mutex=lease.TextureLock(key);
   await mutex.WaitAsync(token);
   try{
    token.ThrowIfCancellationRequested();
    cached=lease.Find<Texture2D>(key);if(cached)return cached;
    return await DecodeTexture(lease,b,info,hash,key,token,gate);
   }finally{mutex.Release();}
  }
  static async Task<Texture2D> DecodeTexture(Lease lease,HVBundle b,JToken info,string hash,string key,CancellationToken token,Func<CancellationToken,Task> gate){
   string path=HVIO.PathIn(b.root,(string)info["file"]);bool linear=(string)info["space"]!="sRGB";
   int w=(int)info["size"][0],h=(int)info["size"][1];
   // Keep medium and large PNG and JPEG decoding off the main thread.
   if((long)w*h>=256*256){
    await Task.Run(()=>HVIO.Check(HVIO.FileHash(path)==hash,"Texture checksum "+path),token);
    token.ThrowIfCancellationRequested();
    var options=DownloadedTextureParams.Default;
    options.linearColorSpace=linear;options.mipmapChain=true;options.readable=false;
    using var request=UnityWebRequestTexture.GetTexture(new Uri(path),options);
    await request.SendWebRequest();
    token.ThrowIfCancellationRequested();
    HVIO.Check(request.result==UnityWebRequest.Result.Success,"Texture decoding "+key);
    if(gate!=null)await gate(token);
    var decoded=DownloadHandlerTexture.GetContent(request);
    try{
     HVIO.Check(decoded&&decoded.width==w&&decoded.height==h,"Texture dimensions "+key);
     decoded.name=key;
     var texture=lease.Put(key,6L*w*h,()=>decoded);
     if(texture==decoded)decoded=null;
     return texture;
    }finally{if(decoded)Object.Destroy(decoded);}
   }
   var bytes=await Task.Run(()=>{var data=HVIO.Read(path);HVIO.Check(HVIO.Hash(data)==hash,"Texture checksum "+path);return data;},token);
   token.ThrowIfCancellationRequested();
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
   string source=(string)spec["source"];
   var bed=!instanced&&HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null?
    HVStonework.FindBed(source,path):null;
   // O1939 contains bank profiles as well as complete temple roofs. Never use
   // terrain index reduction on chunks that contain architectural surfaces.
   bool corridor=source=="O1939"&&(path.Contains("/-1_2/")||path.Contains("/0_2/"));
   bool building=corridor||source=="O1939"&&spec["materials"].Any(m=>((string)m).StartsWith("A|B4 ",StringComparison.Ordinal));
   Mesh mesh=lease.Find<Mesh>(key);
   if(!mesh){
    byte[] blades=null;
    if(source!=null&&source.Length==5&&source[0]=='O'&&int.TryParse(source.Substring(1),out int tuft)&&tuft>=1894&&tuft<=1901){
     var layout=Resources.Load<TextAsset>("HVBlades/"+source);
     HVIO.Check(layout,"Missing meadow layout "+path);blades=layout.bytes;
    }
    var index=HVAtmosphere.Active&&!diagnosticOnly?HVAtmosphere.Active.Index:null;
    string tangents=System.IO.Path.Combine(Application.streamingAssetsPath,"HVTangents.bytes");
    // F8 can switch profiles without reloading the current meshes.
    bool gameplay=HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null;
    bool scenery=bed==null&&!instanced&&!building&&(int)spec["triangles"]>=8500&&source!="O1277"&&((string)spec["domain"]=="World"||(string)spec["domain"]=="Landmark");
    string far=gameplay&&(scenery||instanced&&(path.StartsWith("E2/Prototypes/")||path.StartsWith("B3/Models/")))?
     System.IO.Path.Combine(Application.streamingAssetsPath,"HVFarIndices.bytes"):null;
    finish?.Invoke();
    using var vertices=await Task.Run(()=>{
     var geometry=ShoreDetail(b.Model(path,token),(string)b.route[path]["source"]);
     if(bed!=null&&!bed.whole)bed.KeepPlants(geometry);
     // Trim the exposed outer pipe and the separate cap tiles only in the render copy.
     // The first closed O1934 box spans the chamber. Raise its surface to the tiled floor.
     bool entrance=source=="O1927"&&path.Contains("/-6_0/");
     bool hall=path.Contains("/-7_0/")&&source=="O1934";
     if(gameplay&&!instanced&&(entrance||hall)){
      var verts=geometry.attributes["POSITION"].data;
      foreach(var sub in geometry.draws){
       var faces=sub.indices;int write=0;
       for(int j=0;j<faces.Length;j+=3){
        int tri=j/3;
        if(entrance&&tri>=126&&tri<180||source=="O1934"&&tri>=12)continue;
        faces[write++]=faces[j];faces[write++]=faces[j+1];faces[write++]=faces[j+2];
       }
       Array.Resize(ref sub.indices,write);
      }
      if(source=="O1934")for(int j=1;j<verts.Length;j+=3)if(verts[j]+geometry.translation[1]>3.9f)verts[j]+=.09f;
     }
     if(blades!=null&&geometry.attributes.ContainsKey("_BLADETIP")){
      HVIO.Check(blades.Length==geometry.vertices*12,"Invalid meadow layout "+path);
      var points=geometry.attributes["POSITION"].data;
      Buffer.BlockCopy(blades,0,points,0,blades.Length);
      // Each narrow strip has duplicated UV seams. Share the shortest cross-edge at each position.
      var spans=new Dictionary<Vector3,Vector3>();
      Vector3 Point(int j)=>new Vector3(points[3*j],points[3*j+1],points[3*j+2]);
      foreach(var draw in geometry.draws)for(int j=0;j<draw.indices.Length;j++){
       var a=Point(draw.indices[j]);var b=Point(draw.indices[j%3==2?j-2:j+1]);
       var side=a-b;float sq=side.sqrMagnitude;
       if(sq<1e-8f||sq>.0064f||side.y*side.y>.46f*sq)continue;
       if(!spans.TryGetValue(a,out var left)||left.sqrMagnitude>sq)spans[a]=side;
       if(!spans.TryGetValue(b,out var right)||right.sqrMagnitude>sq)spans[b]=-side;
      }
      var widths=new float[points.Length];
      for(int j=0;j<geometry.vertices;j++)if(spans.TryGetValue(Point(j),out var side)){
       widths[3*j]=side.x;widths[3*j+1]=side.y;widths[3*j+2]=side.z;
      }
      geometry.attributes["_BLADE_WIDTH"]=new HVGeometry.Channel{width=3,data=widths};
     }
     token.ThrowIfCancellationRequested();
     bool generate=NeedsTangentCalculation(geometry,index,path,(string)spec["unityDigest"],tangents);
     int[][] levels=far==null?null:FarIndices(geometry,(string)spec["unityDigest"],far);
     if(gameplay&&!instanced&&source=="O1277"&&(string)spec["domain"]=="Landmark")SplitCrown(geometry);
     if(gameplay&&!instanced&&source=="O1337"){
      // This one draw packs the bridge timbers first and both rock abutments last.
      var deck=geometry.draws[0];
      const int cut=2146*3;
      HVIO.Check(deck.indices.Length==4226*3,"Unexpected inlet bridge geometry");
      int[] stones=new int[deck.indices.Length-cut];
      Array.Copy(deck.indices,cut,stones,0,stones.Length);
      Array.Resize(ref deck.indices,cut);
      geometry.draws.Add(new HVGeometry.Draw{material=deck.material,indices=stones});
     }
     return new VertexBuffer(geometry,path,generate){far=levels};
    },token);
    token.ThrowIfCancellationRequested();
    if(gate!=null)await gate(token);
    var g=vertices.geometry;
    long extra=vertices.far?.Sum(a=>4L*a.Length)??0;
    mesh=lease.Put(key,extra+g.Cost+32L*g.vertices+(g.attributes.ContainsKey("_FALL")?16L*g.vertices:0),()=>Upload(vertices,path));
   }
   var xyz=spec["translation"].Values<float>().ToArray();
   var part=new Part{mesh=mesh,origin=new Vector3(xyz[0],xyz[1],xyz[2]),materials=new Material[mesh.subMeshCount]};
   if(!instanced&&mesh.subMeshCount>1&&HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null){
    var bounds=new Bounds[mesh.subMeshCount];
    for(int i=0;i<bounds.Length;i++)bounds[i]=mesh.GetSubMesh(i).bounds;
    if(Array.TrueForAll(bounds,b=>b.extents.sqrMagnitude>0))part.submeshes=bounds;
   }
   part.deposit=bed;
   part.chamber=source=="O1937";
   part.retired=source=="O0124"||source=="O1938"||source=="O1936"&&path.Contains("/-7_0/");
   part.cavePaving=(source=="O1934"||source=="O1756"||source=="O1930")&&path.Contains("/-7_0/");
   part.inletBank=source=="O1337"&&mesh.subMeshCount==2;
   part.structure=building||!instanced&&bed==null&&((string)spec["domain"]=="Landmark"||(string)spec["domain"]=="World")&&
    source is not ("O0987" or "O1686" or "O1106" or "O1939" or "O0946");
   if(source=="O1108"||source=="O1398"||source=="O1057"||source=="O1435")part.motion=source;
   if((string)spec["domain"]=="Water")part.waterTerrain="Terrain/"+(string)b.route[path]["cell"];
   int authored=source=="O1277"||part.inletBank?spec["materials"].Count():part.materials.Length;
   for(int i=0;i<authored;i++){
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
   if(authored<part.materials.Length)part.materials[authored]=part.materials[authored-1];
   if(instanced)foreach(var material in part.materials)if(material.renderQueue>(int)RenderQueue.GeometryLast){part.transparent=true;break;}
   return part;
  }
 }
}
