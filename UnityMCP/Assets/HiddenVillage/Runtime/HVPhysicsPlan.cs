using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
namespace HiddenVillage {
 // Physics is built from the current registry, independently of the display selection.
 public sealed class HVPhysicsPlan {
  public sealed class Piece {
   public int layer;public string shared,wheel;
   public float[] xyz;public int[] indices;
   public List<HVPhysicalRow> transforms;
  }
  public readonly List<Piece> pieces=new List<Piece>();
  public int staticParts,frames,proxies,sharedInstances;
  public long triangles,storedTriangles;
  // Keep the original faces of bridges, caves and walls. PhysX removes
  // coincident triangles in one mesh, so cook opposite contacts separately.
  internal static int[] UpperContacts(float[] p,int[] tri){
   List<int> tops=null;
   for(int i=0;i<tri.Length;i+=3){
    int a=3*tri[i],b=3*tri[i+1],c=3*tri[i+2];
    float x=p[b]-p[a],y=p[b+1]-p[a+1],z=p[b+2]-p[a+2];
    float u=p[c]-p[a],v=p[c+1]-p[a+1],w=p[c+2]-p[a+2];
    float ny=z*u-x*w;
    float nx=y*w-z*v,nz=x*v-y*u;
    // Downward faces need a floor. Walls steeper than the controller's
    // 45 degree slope limit must block approach from either side.
    if(ny>=0 && ny*ny>=nx*nx+nz*nz)continue;
    if(tops==null)tops=new List<int>();
    tops.Add(tri[i]);tops.Add(tri[i+2]);tops.Add(tri[i+1]);
   }
   return tops?.ToArray();
  }
  // E4's open stair and paving strips have inverted top faces. These indices
  // belong to primitive 0, after the usual Unity conversion and before batching.
  static void RepairTreads(string uri,HVGeometry mesh,HVBundle bundle){
   string digest;
   switch(uri){
    case "E1/Colliders/1_5/O1560_000.glb":digest="14e3821f9d35d8052d48028647e52d557e7f872d494cfca91c9e54f3c3710ea5";break;
    case "E1/Colliders/-7_0/O1756_000.glb":digest="6f527e48829a6d9c0a1bb44e44b135bc6800db2a55cf1077fa4262e14f827bf7";break;
    case "E1/Colliders/-6_0/O1756_000.glb":digest="f652d4dc37693b69fb762ca4078cee7bd0393ae416dfa1a28d01c9fd480cef96";break;
    default:return;
   }
   // HVBundle.Model has verified the decoded mesh against this digest.
   if((string)bundle.geometry[uri]["unityDigest"]!=digest)return;
   var indices=mesh.draws[0].indices;
   var xyz=mesh.attributes["POSITION"].data;
   void Top(int triangle){
    int i=triangle*3,a=3*indices[i],b=3*indices[i+1],c=3*indices[i+2];
    float ny=(xyz[b+2]-xyz[a+2])*(xyz[c]-xyz[a])-(xyz[b]-xyz[a])*(xyz[c+2]-xyz[a+2]);
    if(ny<0)(indices[i+1],indices[i+2])=(indices[i+2],indices[i+1]);
   }
   if(uri=="E1/Colliders/1_5/O1560_000.glb"){
    for(int i=0;i<102;i++)Top(i);
    for(int i=1710;i<2010;i++)Top(i);
   }else{
    // Each paving section has two vertical sides and a pair of treads.
    int end=indices.Length/3-9;
    for(int i=2;i<end;i+=6){Top(i);Top(i+1);}
    for(int i=end+3;i<end+6;i++)Top(i);
   }
  }
  public static bool Orthogonal(float[] m,int i){
   for(int a=0;a<3;a++)for(int b=a+1;b<3;b++){
    double ab=0,aa=0,bb=0;
    for(int r=0;r<3;r++){
     double u=m[i+r*4+a],v=m[i+r*4+b];ab+=u*v;aa+=u*u;bb+=v*v;
    }
    if(aa<=0||bb<=0||Math.Abs(ab)>1e-6*Math.Sqrt(aa*bb))return false;
   }return true;
  }
  public static IEnumerable<HVPhysicalRow> Rows(HVLandmarkAndWaterManager world,HVTile tile,HVCellReader cell){
   foreach(var row in tile.frames)yield return row;
   for(int i=0;i<cell.records.Length;i++){
    var r=cell.records[i];if(r.collider==0)continue;
    var f=world.families[r.family];HVIO.Check(f.collider==r.collider&&f.category!="Flora"&&world.ids[r.collider]!="O0896","Unexpected physics source");
    yield return new HVPhysicalRow{model=r.collider,data=cell.matrices,offset=i*12,layer=f.category=="Tree"?10:9,source=r.matrixRow};
   }
  }
  // The closed E4 trunk proxies face inward. PhysX sees only the front
  // of a triangle. Check signed volume once per model before instancing.
  internal static void OrientTrunk(HVGeometry g){
   var positions=g.attributes["POSITION"].data;
   Vector3 Point(int i)=>new Vector3(positions[i*3],positions[i*3+1],positions[i*3+2]);
   double volume=0;
   foreach(var draw in g.draws){
    var t=draw.indices;
    for(int i=0;i<t.Length;i+=3)
     volume+=Vector3.Dot(Point(t[i]),Vector3.Cross(Point(t[i+1]),Point(t[i+2])));
   }
   if(volume>=-1e-6)return;
   foreach(var draw in g.draws)Array.Reverse(draw.indices);
  }
  // High resolution repeated rock shapes keep their original shared collision mesh.
  // Other authorised pieces are grouped into 16-bit meshes with transforms applied exactly once.
  public HVPhysicsPlan(HVLandmarkAndWaterManager world,HVTile tile,HVCellReader cell,CancellationToken ct){
   var raw=new Dictionary<string,HVGeometry>();var shapes=new Dictionary<string,Piece>();
   var batch=new Dictionary<int,Tuple<List<float>,List<int>>>();
   bool buildingStatic=true;
   void Flush(int layer,string wheel=null){
    if(!batch.TryGetValue(layer,out var q)||q.Item1.Count==0)return;
    var piece=new Piece{layer=layer,xyz=q.Item1.ToArray(),indices=q.Item2.ToArray(),wheel=wheel};
    pieces.Add(piece);
    // A rotating paddle can present either face to the player.
    var tops=wheel!=null?piece.indices.Reverse().ToArray():buildingStatic?UpperContacts(piece.xyz,piece.indices):null;
    if(tops!=null){
     pieces.Add(new Piece{layer=layer,xyz=piece.xyz,indices=tops,wheel=wheel});
     storedTriangles+=tops.Length/3;triangles+=tops.Length/3;
    }
    storedTriangles+=q.Item2.Count/3;batch.Remove(layer);
   }
   void Add(string uri,int layer,HVPhysicalRow? transform){
    ct.ThrowIfCancellationRequested();
    if(!raw.TryGetValue(uri,out var g)){
     g=world.bundle.Model(uri,ct);
     if(layer==10)OrientTrunk(g);
     if(transform.HasValue)raw.Add(uri,g);
    }
    if(!transform.HasValue){
     var source=(string)world.bundle.route[uri]["source"];
     g.FitShore(source);
     // Retain the source perimeter. Character recovery handles the world edge.
     if(g.draws.All(d=>d.indices.Length==0))return;
     if(layer==9)RepairTreads(uri,g,world.bundle);
    }
    int n=g.vertices;var a=g.attributes["POSITION"].data;var t=g.translation;
    var row=transform.GetValueOrDefault();int p=row.offset;float[] m=row.data;
    bool common=transform.HasValue&&row.source>=0&&(world.ids[row.model]=="O0409"||world.ids[row.model]=="O0442")&&Orthogonal(m,p);
    foreach(var dr in g.draws)triangles+=dr.indices.Length/3;
    if(common){
     if(!shapes.TryGetValue(uri,out var shape)){
      shape=new Piece{shared=uri,layer=layer,transforms=new List<HVPhysicalRow>(),xyz=(float[])a.Clone(),indices=g.draws.SelectMany(x=>x.indices).ToArray()};
      for(int i=0;i<a.Length;i++)shape.xyz[i]+=t[i%3];
      shapes.Add(uri,shape);pieces.Add(shape);storedTriangles+=shape.indices.Length/3;
     }
     shape.transforms.Add(row);sharedInstances++;return;
    }
    if(batch.TryGetValue(layer,out var q)&&q.Item1.Count/3+n>=65000)Flush(layer);
    if(!batch.TryGetValue(layer,out q)){q=Tuple.Create(new List<float>(),new List<int>());batch.Add(layer,q);}
    int start=q.Item1.Count/3;
    for(int j=0;j<a.Length;j+=3){
     float x=a[j]+t[0],y=a[j+1]+t[1],z=a[j+2]+t[2];
     if(m==null){q.Item1.Add(x);q.Item1.Add(y);q.Item1.Add(z);}
     else for(int h=p;h<p+12;h+=4)q.Item1.Add(m[h]*x+m[h+1]*y+m[h+2]*z+m[h+3]);
    }
    foreach(var dr in g.draws)foreach(int ix in dr.indices)q.Item2.Add(start+ix);
   }
   foreach(var uri in tile.physics){
    string src=(string)world.bundle.route[uri]["source"];
    int layer=world.ground.Contains(src)?8:9;
    bool wheel=src=="O1108"||src=="O1398";
    if(wheel)Flush(layer);
    Add(uri,layer,null);staticParts++;
    if(wheel)Flush(layer,src);
   }
   Flush(8);Flush(9);buildingStatic=false;
   foreach(var r in Rows(world,tile,cell)){
    if(r.source<0)frames++;else proxies++;
    foreach(var uri in world.paths[r.model])Add(uri,r.layer,r);
   }
   for(int k=8;k<=10;k++)Flush(k);
  }
 }
}
