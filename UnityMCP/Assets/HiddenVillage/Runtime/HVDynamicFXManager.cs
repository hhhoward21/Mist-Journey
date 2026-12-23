using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace HiddenVillage {
 public sealed class HVDynamicFXManager:IDisposable {
  readonly HVEmitterData data;readonly Mesh[] droplets=new Mesh[3];
  readonly Material[] materials;
  readonly Material blossom;
  readonly Mesh billboard;
  readonly Material drift;
  readonly System.Collections.Generic.List<HVEmitterData.Sample> mistSites;
  readonly Mesh petal;
  readonly Matrix4x4[][] batches;
  readonly int[] n;readonly Plane[] planes=new Plane[6];
  readonly float[] floor=new float[144];float nextTest;Vector3 previous;
  public int Batches{get;private set;}
  public int Count{get;private set;}
  readonly HVSceneLight profile;
  readonly HVBiomes biome;
  readonly float[] coverage,sizing=new float[3];
  internal static readonly Vector3 Fountain=new Vector3(-348,3.334f,0);
  readonly int rainGroup,fountainGroup;
  readonly Mesh splash;
  readonly Material fountainSplash,fallSplash;
  readonly Matrix4x4[] fountainCrowns=new Matrix4x4[24];
  readonly float duration,spread,gravity,scatter,lift,widthFactor,heightFactor,fadeStart,box;
  readonly Vector4 near;
  public int SplashCount{get;private set;}
  public int LeafDropCount{get;private set;}
  public int ContactCount{get;private set;}
  public int PetalCount{get;private set;}
  public HVDynamicFXManager(HVEmitterData d,Shader shader,HVSceneLight scene,HVSurfaceIndex surfaces,HVBiomes biomes){
   profile=scene;data=d;biome=biomes;
   var root=biome.profile;var fx=root["impact"];
   duration=(float)fx["duration"];spread=(float)fx["durationSpread"];gravity=(float)fx["gravity"];
   scatter=(float)fx["scatter"];lift=(float)fx["lift"];widthFactor=(float)fx["width"];heightFactor=(float)fx["height"];
   fadeStart=(float)fx["startFade"];box=(float)fx["box"];
   for(int j=0;j<3;j++)sizing[j]=(float)root["sizing"][j];
   near=new Vector4((float)root["near"][0],(float)root["near"][1],(float)root["near"][2],(float)root["near"][3]);
   rainGroup=d.names.IndexOf("Rain_Field");HVIO.Check(rainGroup>=0,"Missing rain layer");
   fountainGroup=d.names.IndexOf("Fountain_Spray");
   int falls=d.names.IndexOf("B2_Waterfall_Spray");
   mistSites=d.points.FindAll(p=>p.group==falls&&p.index%34==0);
   billboard=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
   drift=new Material(Resources.Load<Shader>("Stonework/Drift")){enableInstancing=true,name="Crown dust and waterfall mist"};
   drift.SetTexture("_Mist",Resources.Load<Texture2D>("Stonework/wispySmoke"));
   drift.SetTexture("_Dust",Resources.Load<Texture2D>("Stonework/DustMote"));
   coverage=new float[d.names.Count];
   for(int i=0;i<coverage.Length;i++)coverage[i]=scene.Quality==0?(float)root["quality"][d.names[i]]:1;
   for(int level=0;level<3;level++){
    var shape=HVEmitterData.Shape(level);var xyz=shape.positions;
    var points=new Vector3[xyz.Length/3];
    for(int j=0;j<points.Length;j++)points[j]=new Vector3(xyz[3*j],xyz[3*j+1],xyz[3*j+2]);
    var mesh=new Mesh{name="HV droplet subdivision "+(level+1),vertices=points,triangles=shape.triangles};
    mesh.RecalculateBounds();mesh.UploadMeshData(true);droplets[level]=mesh;
   }
   int groups=d.names.Count;
   n=new int[groups*3];materials=new Material[groups];batches=new Matrix4x4[groups*3][];
   for(int i=0;i<batches.Length;i++)batches[i]=new Matrix4x4[256];
   for(int i=0;i<groups;i++){
    materials[i]=new Material(shader){enableInstancing=true,name=d.names[i]};
    materials[i].SetFloat("_Cull",(float)CullMode.Back);
    HVSurfaceBinder.ApplyEffect(materials[i],surfaces.emitters[d.names[i]]);
    if(i==fountainGroup)materials[i].SetVector("_Fountain",new Vector4(Fountain.x,Fountain.y,Fountain.z,7));
    if(d.names[i]=="B2_Waterfall_Spray"||d.names[i]=="B2_Weir_Spray")
     materials[i].SetFloat("_CurtainSpray",1);
   }
   splash=Resources.Load<GameObject>("WaterVFX/DropSplash").GetComponentInChildren<MeshFilter>().sharedMesh;
   fountainSplash=new Material(shader){enableInstancing=true,name="Fountain impacts",renderQueue=3011};
   fountainSplash.SetVector("_Fountain",new Vector4(Fountain.x,Fountain.y,Fountain.z,8));
   fountainSplash.SetTexture("_BaseMap",Resources.Load<Texture2D>("WaterVFX/SplashAlbedo"));
   fallSplash=new Material(fountainSplash){name="West falls, impact crests"};
   fallSplash.SetVector("_Fountain",new Vector4(777.61f,4.07f,-32.12f,9));
   blossom=new Material(shader){enableInstancing=true,name="B3 cherry petals"};
   blossom.SetVector("_FX",new Vector4(5,0,0,0));
   blossom.SetVector("_Color",new Vector4(.97f,.49f,.57f,.98f));
   petal=new Mesh{name="B3 cherry petal",vertices=new[]{
    Vector3.zero,new Vector3(0,-.55f,.16f),new Vector3(-.33f,-.09f,.08f),
    new Vector3(-.32f,.29f,.09f),new Vector3(-.13f,.45f,.14f),new Vector3(0,.32f,.11f),
    new Vector3(.13f,.45f,.14f),new Vector3(.32f,.29f,.09f),new Vector3(.33f,-.09f,.08f)},
    triangles=new[]{0,1,2,0,2,3,0,3,4,0,4,5,0,5,6,0,6,7,0,7,8,0,8,1}};
   petal.UploadMeshData(true);
  }
  public void Dispose(){foreach(var mesh in droplets)Object.Destroy(mesh);foreach(var mat in materials)Object.Destroy(mat);Object.Destroy(petal);Object.Destroy(blossom);Object.Destroy(fountainSplash);Object.Destroy(fallSplash);Object.Destroy(drift);}
  void Flush(Camera cam,int i){
   if(n[i]==0)return;
   var rp=new RenderParams(materials[i/3]){camera=cam,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
   Batches++;Graphics.RenderMeshInstanced(rp,droplets[i%3],0,batches[i],n[i]);Count+=n[i];n[i]=0;
  }
  void Roof(Vector3 eye,bool enabled){
   if(enabled&&biome.rain.Ready(eye.x,eye.y,eye.z))return;
   if(enabled&&nextTest>Time.unscaledTime&&(previous-eye).sqrMagnitude<1)return;
   previous=eye;nextTest=Time.unscaledTime+(profile.Quality==0?.5f:profile.Quality==1?.25f:.125f);
   for(int i=0;i<floor.Length;i++){
    var origin=eye+new Vector3((i%12)*3-16.5f,18,(i/12)*3-16.5f);
    floor[i]=enabled&&Physics.Raycast(origin,profile.RainDirection,out var hit,36*profile.RainDirection.magnitude,(1<<8)|(1<<9)|(1<<10),QueryTriggerInteraction.Ignore)?hit.point.y:float.NegativeInfinity;
   }
  }
  static float Smooth(float lo,float hi,float x){
   float u=Mathf.InverseLerp(lo,hi,x);return u*u*(3-2*u);
  }
  bool Visible(Vector3 point){
   for(int j=0;j<6;j++)if(planes[j].GetDistanceToPoint(point)<-.6f)return false;
   return true;
  }
  void Submit(Camera view,int layer,Vector3 point,Vector3 axis,Vector3 size,float sq){
   if(size.x<=.000001f||size.y<=.000001f||size.z<=.000001f)return;
   int lod=HVEmitterData.Lod(sq),id=3*layer+lod;
   var rot=axis.sqrMagnitude>.00001f?Quaternion.FromToRotation(Vector3.up,axis):Quaternion.identity;
   batches[id][n[id]++]=Matrix4x4.TRS(point,rot,size*sizing[lod]);
   if(n[id]==256)Flush(view,id);
  }
  float Surface(Vector3 p){
   if(biome.rain.First(p.x,p.y,p.z,out float y)){ContactCount++;return y;}
   // Only used while a requested source tile is still loading.
   var v=p-previous-profile.RainDirection*(previous.y+18-p.y);
   int x=Mathf.Clamp(Mathf.FloorToInt((v.x+18)/3),0,11),z=Mathf.Clamp(Mathf.FloorToInt((v.z+18)/3),0,11);
   return floor[12*z+x];
  }
  void Drips(Camera view,Vector3 eye,float t,float amount){
   if(amount<=0)return;
   foreach(var d in biome.drips){
    float rnd=(d.seed&65535)/65536f;
    if(rnd>=amount*coverage[rainGroup])continue;
    float age=Mathf.Repeat(t*((d.seed>>16)/65536f*.75f+.25f)+rnd,1)*2.4f;
    float drop=gravity*age*age;
    var p=d.point+new Vector3(profile.RainDirection.x*drop,-drop,profile.RainDirection.z*drop);
    if(!Visible(p)||p.y<Surface(p))continue;
    float size=.012f*profile.DropSize*(1+.35f*rnd);
    Submit(view,rainGroup,p,profile.RainDirection,new Vector3(size,size*(1.5f+age),size),(p-eye).sqrMagnitude);
    LeafDropCount++;
   }
  }
  void FountainImpacts(Camera view,Vector3 eye,float time){
   if((eye-Fountain).sqrMagnitude>48*48||profile.Spray<=0)return;
   var rows=fountainCrowns;int count=0;
   float scale=1/Mathf.Max(splash.bounds.size.x,splash.bounds.size.z);
   for(int jet=0;jet<12;jet++){
    float a=jet*Mathf.PI/6;
    var p=Fountain+new Vector3(Mathf.Cos(a)*1.9f,0,Mathf.Sin(a)*1.9f);
    // Ballistic drops separate from the descending half of each authored jet.
    var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
    var side=new Vector3(-radial.z,0,radial.x);
    float apex=4.6f-.86f*Mathf.Cos(3*a),flight=Mathf.Sqrt(8*apex/9.81f);
    for(int k=0;k<16;k++){
     float seed=Mathf.Repeat((jet*17+k)*.618034f,1);
     float u=.54f+.46f*Mathf.Repeat(time/(.46f*flight)+seed,1);
     float drift=(u-.54f)*(.09f+.64f*seed);
     float height=.193f*(1-u)+4*apex*u*(1-u);
     var bead=Fountain+radial*(7.3f-5.4f*u+drift*(seed-.57f))+side*(Mathf.Sin(seed*43)*drift)+Vector3.up*(height+drift*Mathf.Cos(seed*29));
     if(!Visible(bead)||bead.y<Fountain.y)continue;
     float radius=.008f+.013f*Mathf.Repeat(seed*13.7f,1);
     var tangent=Vector3.up*(4*apex*(1-2*u))-radial*5.4f;
     Submit(view,fountainGroup,bead,tangent,new Vector3(radius,1.46f*radius,radius),(eye-bead).sqrMagnitude);
    }
    if(!Visible(p))continue;
    // Offset two water crowns so each jet lands in a continuous, uneven splash.
    for(int layer=0;layer<2;layer++){
     float seed=Mathf.Repeat(.7731f*jet+.4131f*layer,.999f);
     float phase=time*(2.25f+.88f*seed)+layer*.47f+jet*.618034f;
     float age=phase-Mathf.Floor(phase);
     float spray=Mathf.Repeat(19.73f*seed+Mathf.Floor(phase)*.618034f,1);
     float width=(.26f+.32f*age)*scale*(.84f+.4f*spray);
     float height=(.29f+.36f*spray)*Mathf.Sin(age*Mathf.PI)*scale;
     var spin=Quaternion.Euler(6*seed,137.51f*(Mathf.Floor(phase)+jet+layer),9*spray-4);
     var shift=new Vector3(Mathf.Sin(phase*6.28f),0,Mathf.Cos(phase*5.23f))*.039f;
     rows[count++]=Matrix4x4.TRS(p+shift,spin,new Vector3(width,Mathf.Max(.001f,height),width*(.77f+.36f*seed)));
    }
   }
   if(count==0)return;
   var draw=new RenderParams(fountainSplash){camera=view,shadowCastingMode=ShadowCastingMode.Off,lightProbeUsage=LightProbeUsage.Off};
   Graphics.RenderMeshInstanced(draw,splash,0,rows,count);Batches++;Count+=count;
  }
  void Plunge(Camera view,Vector3 eye,float time){
   var origin=new Vector3(777.61f,4.07f,-32.12f);
   if(profile.Spray<=0||(eye-origin).sqrMagnitude>65*65)return;
   float scale=1/Mathf.Max(splash.bounds.size.x,splash.bounds.size.z);
   int count=0;
   // Follow the same four spillways as HVFallChannel. Each crest collapses before its replacement.
   for(int lane=0;lane<4;lane++){
    float z=lane==0?-3.58f:lane==1?-1.26f:lane==2?1.11f:3.24f;
    var centre=origin+new Vector3(.147f*z,0,z);
    if(!Visible(centre))continue;
    for(int j=0;j<6;j++){
     float seed=Mathf.Repeat(lane*.371f+j*.618034f,1);
     float phase=time*(1.83f+seed*.94f)+j*.79f+lane*.52f;
     float age=Mathf.Repeat(phase,1),toss=Mathf.Repeat(Mathf.Floor(phase)*.618034f+seed,1);
     var direction=new Vector3(Mathf.Sin(29*seed),0,Mathf.Cos(29*seed));
     var p=centre+direction*(.16f+age*(.43f+.49f*toss));
     float width=scale*(.51f+age*1.02f);
     float rise=scale*Mathf.Sin(Mathf.PI*age)*(1.48f+1.35f*toss);
     fountainCrowns[count++]=Matrix4x4.TRS(p,Quaternion.Euler(7*seed,toss*360f,8*toss),new Vector3(width,.001f+rise,width*.74f));
    }
   }
   if(count==0)return;
   var draw=new RenderParams(fallSplash){camera=view,shadowCastingMode=ShadowCastingMode.Off,lightProbeUsage=LightProbeUsage.Off};
   Graphics.RenderMeshInstanced(draw,splash,0,fountainCrowns,count);Batches++;Count+=count;
  }
  void Petals(Camera view,Vector3 eye,float t){
   PetalCount=0;if(biome.petals.Count==0)return;
   var wind=Shader.GetGlobalVector("_HV_WindParams");
   var drift=new Vector3(wind.x,0,wind.y)*wind.z;
   var rp=new RenderParams(blossom){camera=view,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
   var rows=batches[0];int count=0;
   foreach(var site in biome.petals){
    float height=site.point.y-site.floor;if(height<=.1f)continue;
    float seed=(site.seed&65535)/65536f;
    float age=Mathf.Repeat(t*(.65f+.44f*seed)/height+(site.seed>>16)/65536f,1);
    float phase=age*height*2.9f+seed*6.2831853f,fall=height*age;
    var p=site.point+drift*(fall*.42f)+new Vector3(.48f*Mathf.Sin(phase),-fall,.31f*Mathf.Cos(phase*.73f));
    if(!Visible(p))continue;
    float size=(.042f+.025f*seed)*Smooth(0,.1f,age)*(1-Smooth(.93f,1,age))*(1-Smooth(22,30,(p-eye).magnitude));
    if(size<.001f)continue;
    var rotation=Quaternion.Euler(55+33*Mathf.Sin(phase),phase*57,22*Mathf.Cos(phase));
    rows[count++]=Matrix4x4.TRS(p,rotation,Vector3.one*size);PetalCount++;
    if(count==rows.Length){Graphics.RenderMeshInstanced(rp,petal,0,rows,count);count=0;Batches++;}
   }
   if(count>0){Graphics.RenderMeshInstanced(rp,petal,0,rows,count);Batches++;}
  }
  public void Render(Camera view,float rain,float speed,bool activePhysics,float eaves){
   Batches=Count=SplashCount=LeafDropCount=ContactCount=0;
   var eye=view.transform.position;GeometryUtility.CalculateFrustumPlanes(view,planes);
   bool wet=rain>.001f;
   float residual=wet?profile.Weather.AirRemaining:0;
   biome.rain.Update(eye.x,eye.y,eye.z,wet&&profile.Shelter);
   if(wet&&profile.Shelter)Roof(eye,activePhysics);
   float t=Time.time;
   foreach(var p in data.points){
    if(!wet&&(p.rain||p.eave))continue;
    float amount=(p.rain?Mathf.Max(rain,residual):p.eave?eaves*profile.Eaves:profile.Spray)*coverage[p.group];
    float id=p.rain?p.density:Mathf.Repeat(p.index*.618034f+.41f,1);
    if(id>=amount||!p.At(p.rain||p.eave?t:t*speed,amount,out float u))continue;
    var origin=new Vector3(p.x,p.y,p.z);
    var vel=p.rain?profile.RainDirection*box:new Vector3(p.vx,p.vy,p.vz);
    var acc=new Vector3(p.gx,p.gy,p.gz);
    var point=origin+vel*u+acc*(u*u);
    float frequency=p.rate/Mathf.Max(.000001f,p.span);
    var axis=(vel+2*acc*u)*frequency;
    if(p.rain){
     // Blender's rain field wraps by whole boxes; it does not move with the camera.
     var shift=(eye-point)/box;
     point+=new Vector3(Mathf.Floor(shift.x+.5f),Mathf.Floor(shift.y+.5f),Mathf.Floor(shift.z+.5f))*box;
     float age=(eye.y+box*.5f-point.y)/(box*frequency);
     if(id>=rain*coverage[p.group]&&age<profile.Weather.AirAge)continue;
     if(id>=amount*biome.Throughfall(point))continue;
    }
    float range=(point-eye).sqrMagnitude;
    if(range>=profile.FadeEnd*profile.FadeEnd||!Visible(point))continue;
    float distance=Mathf.Sqrt(range);
    float fade=(1-Smooth(100,Mathf.Max(100.01f,profile.FadeEnd),distance))*Mathf.Sqrt(Mathf.Max(0,Mathf.Sin(Mathf.PI*u)));
    var size=new Vector3(p.rx,p.ry,p.rz)*fade;
    if(p.rain){
     float slant=.073f+.104f*p.phase+.046f*Mathf.Sin(t*.98f+p.x*.13f+p.z*.17f);
     axis.x+=slant*Mathf.Abs(axis.y);
     axis.z-=.057f*Mathf.Abs(axis.y);
     size*=profile.DropSize;
     size.y*=1+rain*(.18f+.24f*p.phase);
     if(profile.Shelter){
      float height=Surface(point);
      float after=(height-point.y+size.y)/(box*frequency);
      if(after>=0){
       float life=duration+spread*p.density;if(after>=life)continue;
       float theta=6.2831853f*p.phase;
       point-=profile.RainDirection*(after*box*frequency-size.y);
       point+=new Vector3(-Mathf.Cos(theta)*scatter*after,lift+gravity*after*(life-after),-Mathf.Sin(theta)*scatter*after);
       float w=widthFactor*p.rx*profile.DropSize*(1-Smooth(fadeStart,1,after/life));
       size=new Vector3(w,w*heightFactor,w);SplashCount++;
      }
     }
     size*=Mathf.Lerp(near.z,near.w,Mathf.InverseLerp(near.x,near.y,distance));
    }else{
     float end=Smooth(.87f,1,u);
     float stretch=1+Smooth(.1f,12,axis.magnitude)*(.7f-.2f*Smooth(-4,4,axis.y));
     size.y*=Mathf.Lerp(stretch,.42f,end);size.x*=1-.25f*end;size.z*=1-.25f*end;
    }
    if(p.group==fountainGroup){
     // The original 532 trajectories include the plume, the arcs and twelve impacts.
     // Scale the broad source beads down to individual moving droplets.
     float radius=(origin-Fountain).sqrMagnitude;
     float width=radius<1?.25f:radius>16?.21f:.23f;
     size=new Vector3(size.x*width,size.y*width*1.12f,size.z*width);
     point.y-=origin.y-Fountain.y;
     if(radius>1&&radius<16&&range<26*26){
      // Fine secondary droplets use the existing splash parabola at shorter flight times.
      float age=Mathf.Repeat(u*1.65f+.37f,1);
      var secondary=origin+vel*(age*.55f)+acc*(age*age*.55f);
      secondary.y-=origin.y-Fountain.y;
      Submit(view,p.group,secondary,vel+2*acc*age,size*(.76f*Mathf.Sin(Mathf.PI*age)),range);
     }
    }
    Submit(view,p.group,point,axis,size,range);
    if(p.rain&&rain>.72f&&distance<42&&point.y>eye.y-6){
     int layers=distance<23?3:2;
     for(int layer=1;layer<=layers;layer++){
      float f=Mathf.Repeat(p.phase+.382f*layer,1);
      var second=point+new Vector3((1.87f-f*4)*layer,.43f+Mathf.Repeat(u+f,1)*layer,2.83f*f-1.47f);
      if(!Visible(second)||id>=rain*biome.Throughfall(second)||profile.Shelter&&second.y<=Surface(second)+.17f)continue;
      var gust=axis;gust.x+=(.15f*f-.06f)*Mathf.Abs(axis.y);
      Submit(view,p.group,second,gust,size*(.8f+.31f*f)*Smooth(.72f,.99f,rain),(second-eye).sqrMagnitude);
     }
    }
   }
   if(wet&&profile.Shelter)Drips(view,eye,t,Mathf.Max(eaves,rain));
   FountainImpacts(view,eye,t*speed);
   Plunge(view,eye,t*speed);
   for(int j=0;j<n.Length;j++)Flush(view,j);
   Petals(view,eye,t);
   var rows=batches[0];int cards=0;
   foreach(var site in biome.dustSites){
    if(Visible(site))rows[cards++]=Matrix4x4.TRS(site,Quaternion.identity,Vector3.one*(.031f+.028f*Mathf.Repeat(site.x*2.4f,1)));
   }
   foreach(var gap in biome.sunGaps){
    if(Visible(gap))rows[cards++]=Matrix4x4.TRS(gap,Quaternion.identity,Vector3.one*.5f);
   }
   if(profile.Spray>0)foreach(var p in mistSites){
    float z=-36.61f+9.2f*Mathf.Repeat(p.index*.618034f,1);
    var site=new Vector3(777.61f+.147f*(z+32.12f),4.21f,z);
    if((eye-site).sqrMagnitude<65*65&&cards<rows.Length)
     rows[cards++]=Matrix4x4.TRS(site,Quaternion.identity,Vector3.one*(2.62f+.9f*p.phase));
   }
   if(cards>0){
    var draw=new RenderParams(drift){camera=view,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off};
    Graphics.RenderMeshInstanced(draw,billboard,0,rows,cards);Batches++;Count+=cards;
   }
  }
 }
}
