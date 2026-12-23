using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HiddenVillage {
 sealed class HVStonework {
  // Local scans have a unit box; placement, culling and collision stay in the authored world.
  readonly Dictionary<(string,int),List<HVAssetCache.Part>> levels=new();
  readonly Dictionary<string,Material> finishes=new();
  readonly List<(string id,Matrix4x4 pose,Bounds bounds)> vault=new();
  // Some gravel is baked into the same E1 mesh as ferns and reeds.
  // The spans are in source triangle order, before native mesh upload or LOD creation.
  internal sealed class Bed {
   internal readonly Bounds[] rocks;
   internal Matrix4x4[][] poses;
   readonly int[] spans;
   public readonly bool whole;
   readonly int triangles;
   public Bed(System.IO.BinaryReader input){
    triangles=input.ReadUInt16();
    spans=new int[input.ReadUInt16()*2];
    rocks=new Bounds[input.ReadUInt16()];
    for(int i=0;i<spans.Length;i++)spans[i]=input.ReadUInt16()*3;
    whole=spans.Length==2&&spans[1]==triangles*3;
    Vector3 V()=>new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
    for(int i=0;i<rocks.Length;i++)rocks[i]=new Bounds(V(),V());
   }
   public void KeepPlants(HVGeometry geometry){
    var sub=geometry.draws[0];var ix=sub.indices;
    HVIO.Check(ix.Length==3*triangles,"Unexpected creek gravel layout");
    int from=0,to=0;
    for(int j=0;j<spans.Length;j+=2){
     int count=spans[j]-from;
     System.Array.Copy(ix,from,ix,to,count);
     from=spans[j]+spans[j+1];to+=count;
    }
    System.Array.Copy(ix,from,ix,to,ix.Length-from);
    System.Array.Resize(ref sub.indices,to+ix.Length-from);
   }
  }
  static readonly Dictionary<string,Bed> deposits=new();
  internal static IEnumerable<Bed> Beds(){
   if(deposits.Count==0){
    using var data=new System.IO.BinaryReader(new System.IO.MemoryStream(Resources.Load<TextAsset>("Stonework/Riverside").bytes));
    while(data.BaseStream.Position<data.BaseStream.Length)deposits.Add(data.ReadString(),new Bed(data));
   }
   return deposits.Values;
  }
  public static Bed FindBed(string source,string path){
   if(source is not ("O0035" or "O1692" or "O1717" or "O1775" or "O1776" or "O1777" or "O1796" or "O1815"))return null;
   deposits.TryGetValue(path,out var bed);return bed;
  }
  public static string PebbleName(int row)=>row%3==0?"Boulder":row%3==1?"B08":"A02";
  public HVAssetCache.Part Pebble(int row,int lod)=>levels[(PebbleName(row),lod)][0];

  public HVStonework(){
   foreach(var mesh in Resources.LoadAll<Mesh>("Stonework/Scans")){
    // Unity names the main mesh after Scans.asset. Its source is A01, level zero.
    string name=mesh.name=="Scans"?"A010":mesh.name;
    string id=name.Substring(0,name.Length-1);
    string surface=id.Length>3?id:id[0]=='A'?"MossA":"MossB";
    if(!finishes.TryGetValue(surface,out var mat)){
     mat=new Material(Shader.Find("Hidden Village/TriplanarLit")){name=surface,enableInstancing=true};
     mat.EnableKeyword("HV_BASE_SURFACE");
     mat.SetTexture("_BaseMap",Resources.Load<Texture2D>("Stonework/"+surface));
     mat.SetTexture("_DetailNormal",Resources.Load<Texture2D>("Stonework/"+surface+"Normal"));
     mat.SetTexture("_RoughMap",Resources.Load<Texture2D>("Stonework/"+surface+"Rough"));
     mat.SetVector("_Maps",new Vector4(surface=="Cliff"?0:1,1,0,0));
     mat.SetVector("_Response",new Vector4(.79f,0,0,surface=="Cliff"?-2:-1));
     if(surface=="Cliff"){
      mat.SetVector("_Flags",new Vector4(0,0,1,0));
      mat.SetVector("_AxisScale",new Vector4(.133f,.133f,.133f,0));
     }
     float value=surface=="Cliff"?.98f:surface=="MossA"?.9f:.94f;
     mat.SetVector("_BaseColor",new Vector4(value,value,value,1));
     finishes.Add(surface,mat);
    }
    levels.Add((id,name[name.Length-1]-'0'),new List<HVAssetCache.Part>{
     new HVAssetCache.Part{mesh=mesh,materials=new[]{mat}}});
   }
   for(int lod=0;lod<3;lod++){
    foreach(var id in new[]{"A04","B10"})
     levels.Add((id+"Wall",lod),new List<HVAssetCache.Part>{
      new HVAssetCache.Part{mesh=levels[(id,lod)][0].mesh,materials=new[]{finishes["Cliff"]}}});
   }
   var flame=new Material(finishes["Boulder"]){name="Lamp ember"};
   flame.SetVector("_SourceEmission",new Vector4(1,.34f,.052f,1.4f));
   flame.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
   flame.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
   flame.SetFloat("_ZWrite",0);
   flame.renderQueue=(int)RenderQueue.Transparent+2;
   flame.SetShaderPassEnabled("ShadowCaster",false);
   flame.SetShaderPassEnabled("DepthOnly",false);
   finishes.Add("Lamp",flame);
   levels.Add(("Lamp",0),new List<HVAssetCache.Part>{
    new HVAssetCache.Part{mesh=Resources.GetBuiltinResource<Mesh>("Sphere.fbx"),materials=new[]{flame}}});
   var floor=new Material(finishes["Cliff"]){name="Limestone pavement"};
   floor.SetVector("_AxisScale",new Vector4(.63f,.63f,.63f,0));
   floor.SetVector("_Response",new Vector4(.88f,0,0,-3));
   finishes.Add("Floor",floor);
   var bank=new Material(finishes["Cliff"]){name="Inlet rock"};
   bank.SetVector("_AxisScale",new Vector4(.25f,.25f,.25f,0));
   bank.SetVector("_Response",new Vector4(.87f,0,0,-4));
   finishes.Add("Bank",bank);
  }
  // O1650 ends exactly at lake level. Continue its 1.6 m foot with six
  // treads resting 12 cm into the surveyed -11.20 m lake bed.
  internal static readonly Vector3 Landing=new(-252.314f,0,606.37f);
  internal static readonly Quaternion Facing=Quaternion.Euler(0,30.89f,0);
  internal static Bounds Tread(int i){
   float top=-5.27f-.222f*i;
   return new Bounds(new Vector3(0,(top-11.32f)*.5f,i==0?0:-.17f-.36f*i),
     new Vector3(2.06f+.056f*i,top+11.32f,i==0?.70f:.36f));
  }
  HVAssetCache.Part tread;
  public void LandingStones(HVInstancedRenderer renderer){
   tread??=new HVAssetCache.Part{mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx"),materials=new[]{Bank}};
   for(int i=0;i<6;i++){
    var block=Tread(i);
    renderer.QueueStone(tread,Matrix4x4.TRS(Landing+Facing*block.center,Facing,block.size),1);
   }
  }
  public Material Floor=>finishes["Floor"];
  public Material Bank=>finishes["Bank"];
  public void Dispose(){foreach(var m in finishes.Values)Object.Destroy(m);}
  public List<HVAssetCache.Part> Scatter(HVFamily f,int lod)=>levels[(f.stone,lod)];

  void Place(string id,float x,float y,float z,float width,float height,float depth,float yaw,float tilt=0,float bank=0){
   var span=new Vector3(width,height,depth);
   var origin=new Vector3(x,y,z);
   var tr=Matrix4x4.TRS(origin,Quaternion.Euler(tilt,yaw,bank),span);
   Vector3 Abs(Vector3 v)=>new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
   vault.Add((id,tr,new Bounds(origin,Abs(tr.GetColumn(0))+Abs(tr.GetColumn(1))+Abs(tr.GetColumn(2)))));
  }
  void Chamber(){
   // Overlap short beds on the limestone shoulders and crown, leaving the west entrance open.
   var random=new System.Random(1937);
   float R()=> (float)random.NextDouble();
   string[] blocks={"Boulder","A01","A03","A04","B08","B09","B10","B13"};
   string[] caps={"A03","B09","A01","Boulder","B13","A04"};
   for(int side=-1;side<=1;side+=2){
    float face=side==1?0:180;
    for(int j=0;j<6;j++){
     float x=790.45f+10.6f*j,edge=-31.91f+side*(11.08f+.43f*R());
     Place("Cliff",x,6.7f+.6f*R(),edge,15.5f+R()*2.2f,10.7f,4.15f,face+7*R()-3.5f,7,6*R()-3);
     Place("Cliff",x+.42f,12.3f,edge-side*.56f,17.6f,10.3f,4.5f,face,-14,6*R()-3);
     Place("Cliff",x,12.2f,-31.91f+7.5f*side,17,10.2f,2.72f,face,-45,4*R()-2);
     Place("Cliff",x,15.3f+.6f*R(),-31.91f+4.15f*side,17.3f,13.7f,4.5f,face,-90);
    }
    for(int i=0;i<3;i++){
     int pillar=i+(side>0?3:0);
     float x=808.88f+12*i,z=-31.91f+side*7.8f;
     var pick=new System.Random(2911+pillar*919);
     float Roll()=> (float)pick.NextDouble();
     int last=-1;
     for(int layer=0;layer<6;layer++){
      int type=pick.Next(blocks.Length);
      if(type==last)type=(type+3)%blocks.Length;
      last=type;
      float width=1.92f+.3f*Roll()+(layer==0||layer==5?.4f:0);
      Place(blocks[type],x+.18f*(Roll()-.5f),4.39f+layer*1.14f,z+.13f*(Roll()-.5f),
          width,2.12f,width*.96f,360*Roll(),20*Roll()-10,21*Roll()-10);
     }
     Place(caps[pillar],x,10.59f,z,3.18f,2.34f,2.82f,360*Roll(),22*Roll()-11,26*Roll()-13);
     Place("Cliff",x,7.8f,z+1.48f*side,5.25f,10.15f,2.75f,face+18*Roll()-9,4,12*Roll()-6);
     Place("A03",x-.18f,5.72f,z-1.09f*side,.99f,.41f,1.29f,12);
     Place("Lamp",x-.25f,6.06f,z-1.36f*side,.31f,.63f,.31f,15);
     for(int j=0;j<11;j++){
      float turn=6.28f*Roll(),d=.13f+.32f*Roll();
      Place(PebbleName(j),x+1.18f*Mathf.Cos(turn),4.045f,z+1.18f*Mathf.Sin(turn),d,.63f*d,d*1.48f,360*Roll());
     }
    }
    for(int i=0;i<34;i++){
     float d=.27f+R()*.92f;
     Place(PebbleName(i),790+48*R(),3.99f,-31.91f+side*(8.08f+R()),d,.65f*d,.8f*d,R()*360);
    }
    for(int j=0;j<10;j++){
     float d=.14f+.44f*R();
     Place(PebbleName(j),835.21f+R(),4,-31.91f+4.2f*R()*side,d,.52f*d,d*1.31f,360*R());
    }
   }
   // Overlap the two oblique limestone backs of the last row of pillars.
   for(int side=-1;side<=1;side+=2){
    // Close the seams behind the footings and under the pitched vault.
    Place("Cliff",829.68f,6.42f,-31.91f+9.45f*side,16.1f,9.6f,3.92f,side>0?-3:183,-2,4*side);
    Place("Cliff",836.91f,8.22f,-31.91f+8.43f*side,11.8f,10.68f,3.33f,side>0?16:164,-4,-5*side);
    Place(side>0?"B10Wall":"A04Wall",838.15f,6.57f,-31.91f+7.91f*side,5.75f,7.71f,5.2f,21*side,7,-8*side);
    Place("Cliff",837.4f,7.87f,-31.91f+9.63f*side,8.8f,9.34f,3.74f,side>0?5:176,8,4*side);
    Place(side>0?"B08":"B13",836.94f,5.3f,-31.91f+8.55f*side,5.27f,4.86f,2.32f,-18*side,4,3);
   }
   Place("Cliff",838.63f,14.77f,-34.41f,16.22f,11.53f,4.66f,89,-68,7);
   Place("A03",786.25f,4.27f,-37.45f,5.06f,1.18f,4.38f,-22,-8,2);
   Place("B09",786.53f,4.29f,-26.41f,5.24f,1.27f,4.31f,21,7,3);
   Place("Boulder",787.75f,4.18f,-38.94f,4.61f,1.23f,3.61f,14,3,-5);
   Place("B08",787.15f,4.21f,-29.26f,3.84f,1.27f,2.34f,12,4,2);
   // Seat two broken shoulders against the exposed sides of the portal. Keep the path clear.
   for(int i=0;i<12;i++){
    int side=(i&1)==1?1:-1;
    float d=.68f+.47f*R(),x=785.55f+.41f*(i/2);
    Place(PebbleName(i),x,side<0?4.14f:4.12f,-31.91f+side*(4.12f+.48f*R()),d*1.33f,d*.85f,d*1.2f,360*R(),3,7);
   }
   // Smaller pieces tie the raised, walkable threshold to both sides of the pool.
   for(int i=0;i<24;i++){
    float t=R(),d=.27f+R()*.49f;
    Place(PebbleName(i),785+t*5,4.04f,-32.05f+(i%2==0?1:-1)*(1.41f+.3f*R()),d,.61f*d,d*.84f,R()*360);
   }
   for(int k=0;k<3;k++)Place("Cliff",842.51f,6+4.2f*k,-31.91f+R(),31.4f,8.34f,4.4f,90,10*R()-5,4*R()-2);
   Place("B10",841.9f,5.8f,-39.2f,6.2f,7.1f,8,24,0,12);
   Place("A04",841.5f,6.3f,-24.7f,5.8f,7.4f,7.7f,-30,0,-7);
   // Original altar slab spans x 835.78–839.98 and z -35.71–-28.11, top y 5.26.
   Place("Boulder",837.9f,4.13f,-31.9f,4.75f,1.22f,8.75f,1);
   Place("A01",836.77f,4.27f,-29.39f,2.5f,1.06f,2.86f,13);
   Place("B08",836.54f,4.24f,-31.84f,2.05f,1.27f,3.55f,-11);
   Place("A03",837.27f,4.23f,-34.4f,3.07f,1.45f,3.11f,25);
   Place("B09",838.12f,4.66f,-31.87f,4.75f,1.05f,8.47f,-2);
   Place("A05",837.72f,4.84f,-30.19f,3.99f,.77f,4.29f,4);
   Place("Boulder",837.93f,4.86f,-33.5f,4.23f,.81f,4.01f,-11);
   Place("B13",839.41f,6.29f,-31.93f,1.84f,3.66f,2.28f,19,-8,2);
   Place("A06",839.12f,5.76f,-30.35f,1.44f,1.96f,1.42f,30,8,0);
   Place("B07",839.26f,5.53f,-33.31f,1.26f,1.33f,1.82f,-21,3,8);
   Place("A02",838.86f,5.26f,-32.37f,.87f,.59f,1.33f,-24);
   Place("B12",836.1f,4.03f,-35.48f,1.21f,.94f,1.26f,46);
   Place("A04",835.99f,3.96f,-28.43f,1.03f,.76f,1.36f,64);
  }
  public void DrawVault(HVInstancedRenderer renderer,Plane[] planes,Plane[] casters,Vector3 eye,float shadowRange){
   if((eye-new Vector3(817,8,-32)).sqrMagnitude>145*145)return;
   if(vault.Count==0)Chamber();
   foreach(var item in vault){
    float d=item.bounds.SqrDistance(eye);
    bool visible=GeometryUtility.TestPlanesAABB(planes,item.bounds);
    bool shadow=d<shadowRange*shadowRange&&item.id!="Lamp"&&(visible||GeometryUtility.TestPlanesAABB(casters,item.bounds));
    if(!visible&&!shadow)continue;
    int lod=d>52*52?2:d>16*16||!visible?1:0;
    if(item.bounds.size.sqrMagnitude<5)lod=d<64?1:2;
    // A part uniquely identifies the scan, LOD and material. Flush once per group.
    var part=levels[(item.id,item.id=="Lamp"?0:lod)][0];
    renderer.QueueStone(part,item.pose,visible?shadow?1:9:2);
   }
  }
 }
}
