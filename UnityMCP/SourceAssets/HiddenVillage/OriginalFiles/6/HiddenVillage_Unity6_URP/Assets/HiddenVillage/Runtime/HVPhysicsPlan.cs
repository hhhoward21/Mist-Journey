using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace HiddenVillage {
 // Physics is built from the current registry, independently of the display selection.
 public sealed class HVPhysicsPlan {
  public sealed class Piece {
   public int layer;public string shared;
   public float[] xyz;public int[] indices;
   public List<HVPhysicalRow> transforms;
  }
  public readonly List<Piece> pieces=new List<Piece>();
  public int staticParts,frames,proxies,sharedInstances;
  public long triangles,storedTriangles;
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
  // High resolution repeated rock shapes keep their original shared collision mesh.
  // Other authorised pieces are grouped into 16-bit meshes with transforms applied exactly once.
  public HVPhysicsPlan(HVLandmarkAndWaterManager world,HVTile tile,HVCellReader cell,CancellationToken ct){
   var raw=new Dictionary<string,HVGeometry>();var shapes=new Dictionary<string,Piece>();
   var batch=new Dictionary<int,Tuple<List<float>,List<int>>>();
   void Flush(int layer){
    if(!batch.TryGetValue(layer,out var q)||q.Item1.Count==0)return;
    pieces.Add(new Piece{layer=layer,xyz=q.Item1.ToArray(),indices=q.Item2.ToArray()});
    storedTriangles+=q.Item2.Count/3;batch.Remove(layer);
   }
   void Add(string uri,int layer,HVPhysicalRow? transform){
    ct.ThrowIfCancellationRequested();
    if(!raw.TryGetValue(uri,out var g)){g=world.bundle.Model(uri,ct);if(transform.HasValue)raw.Add(uri,g);}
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
    Add(uri,world.ground.Contains(src)?8:9,null);staticParts++;
   }
   foreach(var r in Rows(world,tile,cell)){
    if(r.source<0)frames++;else proxies++;
    foreach(var uri in world.paths[r.model])Add(uri,r.layer,r);
   }
   for(int k=8;k<=10;k++)Flush(k);
  }
 }
}
