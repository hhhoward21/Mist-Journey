using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HiddenVillage {
 public enum SplashKind { Step, Impact, Stroke }

 // World-space particles and a 24 m moving window of the surface around the player.
 public sealed class HVWaterInteraction : IDisposable {
  const int Size=256;
  const float Cell=24f/Size,Tick=1f/60;
  readonly Material step;
  readonly RenderTexture[] heights=new RenderTexture[2];
  readonly Vector4[] impulses=new Vector4[32];
  readonly ParticleSystem.Particle[] falling=new ParticleSystem.Particle[256];
  readonly GameObject root;
  readonly ParticleSystem sheet,crown,drops,streaks,spray,mist,splat,ring;
  readonly ParticleSystem[] systems;
  readonly System.Random rng=new System.Random(315);
  readonly float crownScale;
  int count,current;
  float accumulator,until,surface;
  Vector2Int grid;
  bool active;
  public int SimulationSteps{get;private set;}
  public int Returns{get;private set;}
  public Vector3 LastImpact{get;private set;}
  public int Steps{get;private set;}
  public int Strokes{get;private set;}
  public int Obstructions{get;private set;}
  float nextEddy,nextBow;
  public int ActiveParticles {
   get { int n=0;foreach(var ps in systems)n+=ps.particleCount;return n; }
  }
  public int ActiveDrops=>drops.particleCount+streaks.particleCount;
  public RenderTexture Field=>active?heights[current]:null;
  public HVWaterInteraction(Transform player){
   root=new GameObject("Water interaction");
   root.transform.SetParent(player,false);
   var shader=Resources.Load<Shader>("HVWaterParticles");
   step=new Material(Resources.Load<Shader>("HVWaterStep"));
   for(int i=0;i<2;i++){
    var frame=new RenderTexture(Size,Size,0,GraphicsFormat.R16G16_SFloat){
     name="Local surface "+i,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
    };
    frame.Create();heights[i]=frame;
   }
   ParticleSystem Layer(string name,string texture,ParticleSystemRenderMode mode,string normal=null,int cols=1,int rows=1){
    var go=new GameObject(name);go.transform.SetParent(root.transform,false);
    var ps=go.AddComponent<ParticleSystem>();
    ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
    var main=ps.main;
    main.playOnAwake=false;main.loop=true;main.simulationSpace=ParticleSystemSimulationSpace.World;
    main.maxParticles=mode==ParticleSystemRenderMode.Stretch?256:96;main.startSpeed=0;
    main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
    var emission=ps.emission;emission.enabled=false;
    var shape=ps.shape;shape.enabled=false;
    var render=go.GetComponent<ParticleSystemRenderer>();
    render.renderMode=mode;render.shadowCastingMode=ShadowCastingMode.Off;
    render.allowRoll=false;render.maxParticleSize=1;
    bool stretched=mode==ParticleSystemRenderMode.Stretch,flat=mode==ParticleSystemRenderMode.HorizontalBillboard;
    var mat=new Material(shader){name=name,mainTexture=Resources.Load<Texture2D>("WaterVFX/"+texture)};
    if(normal!=null)mat.SetTexture("_NormalMap",Resources.Load<Texture2D>("WaterVFX/"+normal));
    bool mesh=mode==ParticleSystemRenderMode.Mesh;
    main.startRotation3D=mesh;
    int style=texture=="RippleAlbedo"?1:texture=="SplashAlbedo"&&!mesh?2:texture=="ImpactSplashParticle"?3:texture=="SplatAlbedo"?4:0;
    mat.SetVector("_Style",new Vector4(normal==null?0:1,mesh?1:0,flat?1:0,style));
    render.sharedMaterial=mat;
    if(stretched){render.velocityScale=.018f;render.lengthScale=1.2f;main.gravityModifier=1;}
    if(cols>1){
     var flip=ps.textureSheetAnimation;flip.enabled=true;flip.numTilesX=cols;flip.numTilesY=rows;
     flip.animation=ParticleSystemAnimationType.WholeSheet;
     flip.frameOverTime=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,0,1,.999f));
     flip.cycleCount=1;
    }
    var fade=ps.colorOverLifetime;fade.enabled=true;
    var gradient=new Gradient();
    gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
     new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(1,.54f),new GradientAlphaKey(0,1)});
    fade.color=gradient;
    if(flat||mode==ParticleSystemRenderMode.Mesh){
     var growth=ps.sizeOverLifetime;growth.enabled=true;
     growth.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,mesh?.54f:.24f,1,1));
    }
    ps.Play(false);
    return ps;
   }
   sheet=Layer("Splash film","SplashAlbedo",ParticleSystemRenderMode.Billboard,"SplashNormal",4,8);
   sheet.GetComponent<ParticleSystemRenderer>().pivot=new Vector3(0,.45f,0);
   crown=Layer("DropSplash","SplashAlbedo",ParticleSystemRenderMode.Mesh,"SplashNormal",4,8);
   var model=Resources.Load<GameObject>("WaterVFX/DropSplash").GetComponentInChildren<MeshFilter>().sharedMesh;
   crown.GetComponent<ParticleSystemRenderer>().mesh=model;
   crownScale=1/Mathf.Max(model.bounds.size.x,model.bounds.size.z);
   drops=Layer("Drop trails","SplashDropAlbedo",ParticleSystemRenderMode.Stretch,"SplashDropNormal",7,7);
   streaks=Layer("Flying drops","WaterDropParticle",ParticleSystemRenderMode.Stretch);
   spray=Layer("Spray","ImpactSplashParticle",ParticleSystemRenderMode.Billboard);
   mist=Layer("Mist","WaterMistSoftParticle",ParticleSystemRenderMode.Billboard);
   splat=Layer("Broken foam","SplatAlbedo",ParticleSystemRenderMode.HorizontalBillboard,"SplatNormal");
   ring=Layer("Spreading foam","RippleAlbedo",ParticleSystemRenderMode.HorizontalBillboard,"RippleNormal");
   ParticleSystem ReturnRing(ParticleSystem parent){
    var ps=Layer("Return ripples","WaterRippleEdgeParticle",ParticleSystemRenderMode.HorizontalBillboard);
    ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
    ps.transform.SetParent(parent.transform,false);
    var main=ps.main;main.loop=false;main.duration=.04f;main.startLifetime=.38f;main.startSize=.19f;
    var emission=ps.emission;emission.enabled=true;emission.rateOverTime=0;
    emission.SetBursts(new[]{new ParticleSystem.Burst(0,1)});
    var sub=parent.subEmitters;sub.enabled=true;
    sub.AddSubEmitter(ps,ParticleSystemSubEmitterType.Manual,ParticleSystemSubEmitterProperties.InheritNothing);
    return ps;
   }
   systems=new[]{sheet,crown,drops,streaks,spray,mist,splat,ring,ReturnRing(drops),ReturnRing(streaks)};
   // Queue both passes during village loading, without advancing the dry simulation.
   var film=sheet.GetComponent<ParticleSystemRenderer>().sharedMaterial;
   #if UNITY_EDITOR
   UnityEditor.ShaderUtil.CompilePass(step,0,true);
   UnityEditor.ShaderUtil.CompilePass(film,0,true);
   #endif
   step.SetVectorArray("_Sources",impulses);
   step.SetTexture("_State",heights[0]);
   using var draw=new CommandBuffer{name="Prepare water contact"};
   draw.SetRenderTarget(heights[1]);
   draw.SetViewport(new Rect(0,0,1,1));
   draw.DrawMesh(model,Matrix4x4.identity,step,0,0);
   // Prime Unity's billboard, mesh and stretched streams with zero-opacity
   // particles in the loading frame. Do not advance or bind the wave simulation.
   foreach(var ps in systems){
    var renderer=ps.GetComponent<ParticleSystemRenderer>();
    ps.Emit(new ParticleSystem.EmitParams{position=player.position,startLifetime=.025f,startColor=Color.clear,startSize=.05f,velocity=Vector3.up},1);
    draw.DrawRenderer(renderer,renderer.sharedMaterial,0,0);
   }
   Graphics.ExecuteCommandBuffer(draw);
   foreach(var ps in systems)ps.Clear(false);
  }
  float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
  void Activate(Vector3 p){
   if(!active||Mathf.Abs(surface-p.y)>1.5f){
    var old=RenderTexture.active;
    foreach(var target in heights){RenderTexture.active=target;GL.Clear(false,true,Color.clear);}
    RenderTexture.active=old;
    grid=CellAt(p);accumulator=Tick;active=true;count=0;
   }
   if(until==0||Mathf.Abs(surface-p.y)>.002f)
    foreach(var ps in systems)ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Surface",p.y);
   surface=p.y;until=Time.time+3.6f;
  }
  void Source(Vector3 p,float energy,float radius){
   if(count<impulses.Length)impulses[count++]=new Vector4(p.x,p.z,energy,1/(radius*radius));
  }
  void Emit(ParticleSystem ps,Vector3 p,Vector3 velocity,float size,float life,float alpha){
   var item=new ParticleSystem.EmitParams{position=p,velocity=velocity,startLifetime=life,startSize=size,
    randomSeed=((uint)Mathf.RoundToInt((surface+400)*1024)<<12)|(uint)rng.Next(1,4096),
    rotation=Range(0,360),startColor=new Color(1,1,1,alpha)};
   if(ps==crown)item.rotation3D=new Vector3(0,Range(0,360),0);
   ps.Emit(item,1);
  }
  // Sample both sides of the nearest flowing lane, never the deep lake or a fountain pool.
  public void Obstruct(Vector3 p,Vector3 right,HVWaterVolume water,float speed){
   if(speed<.01f||Time.time<nextEddy)return;
   nextEddy=Time.time+.14f/Mathf.Max(.32f,speed);
   if(Mathf.Abs(p.y+5.4f)<.02f||(p-HVDynamicFXManager.Fountain).sqrMagnitude<13*13)return;
   float best=0;Vector3 downstream=default;int wet=0;
   for(int j=0;j<12;j++){
    var axis=new Vector3(Mathf.Sin(j*Mathf.PI/6),0,Mathf.Cos(j*Mathf.PI/6));
    if(!water.Sample(p+axis*4.6f,out float height,out float bed)||height-bed<.02f||Mathf.Abs(p.y-height)>1.8f)continue;
    wet++;
    float rank=.21f+Mathf.Clamp(height-bed,.1f,1.4f)*.06f+(p.y-height)+.015f*axis.z;
    if(rank>best){downstream=axis;best=rank;}
   }
   if(best<=0||wet>=12&&best<.34f)return;
   Activate(p);
   for(int side=-1;side<=1;side+=2){
    Vector3 foot=p+right*(side*.137f);
    var outflow=downstream+Vector3.Cross(Vector3.up,downstream)*(side*Range(.21f,.41f));
    Source(foot-downstream*.084f,.018f*speed,.137f);
    Source(foot+outflow*.23f,-.013f*speed,.133f);
    Source(foot+outflow*.51f,.009f*speed,.145f);
    var drift=outflow*(speed*Range(.68f,.94f));
    var surfacePoint=foot+Vector3.up*.016f;
    Emit(splat,surfacePoint+outflow*.083f,drift,Range(.24f,.35f),Range(.85f,1.19f),.63f);
    Emit(splat,surfacePoint+outflow*Range(.19f,.32f),drift*.88f,Range(.10f,.19f),Range(.66f,1.14f),.7f);
    if((Obstructions&1)==(side>0?1:0))
     Emit(ring,surfacePoint,drift*.36f,Range(.43f,.61f),.61f,.30f);
   }
   Obstructions++;
  }
  public int BowWaves{get;private set;}
  public void Bow(Vector3 neck,Vector3 motion,float level){
   var forward=motion.normalized;
   Shader.SetGlobalVector("_HV_SwimBow",new Vector4(neck.x,neck.z,forward.x,forward.z));
   if(Time.time<nextBow)return;
   nextBow=Time.time+.066f;
   BowWaves++;
   var right=Vector3.Cross(Vector3.up,forward);
   var centre=neck+forward*.70f;
   centre.y=level;
   Activate(centre);
   Source(centre,-.021f,.192f);
   Source(centre-forward*.16f,.017f,.14f);
   for(int side=-1;side<=1;side+=2){
    var start=centre+right*(side*.31f)-forward*.084f;
    Source(start,-.016f,.139f);
    Emit(splat,start+Vector3.up*.018f,side*right*.79f+forward*.68f,Range(.39f,.48f),.38f,.83f);
    Emit(sheet,start+Vector3.up*.014f,side*right*.51f+forward*.65f,.26f,.18f,.79f);
    Emit(streaks,start+Vector3.up*.024f,side*right*.71f+forward*.43f+Vector3.up*Range(.56f,1.08f),Range(.024f,.05f),.25f,.9f);
   }
  }
  public void Hit(Vector3 p,Vector3 velocity,float energy,SplashKind kind){
   if(kind==SplashKind.Impact)LastImpact=p;else if(kind==SplashKind.Step)Steps++;else Strokes++;
   Activate(p);
   bool impact=kind==SplashKind.Impact,stroke=kind==SplashKind.Stroke;
   float force=impact?Mathf.Lerp(.78f,1.18f,Mathf.InverseLerp(2,9,-velocity.y)):energy;
   Source(p,.052f*force,impact?.35f:.16f);
   velocity.y=0;
   var forward=velocity.sqrMagnitude>.01f?velocity.normalized:Vector3.forward;
   var right=Vector3.Cross(Vector3.up,forward);
   var water=p+Vector3.up*.015f;
   if(stroke){
    Source(p+forward*.133f,-.023f,.117f);
    Emit(splat,water+forward*.151f,forward*.42f,.33f,.32f,.81f);
    Emit(sheet,water,-forward*.36f,.38f,.21f,.62f);
   }
   if(impact||energy>.6f){
    Emit(crown,water,impact?Vector3.ClampMagnitude(velocity*.54f,2.65f):Vector3.zero,crownScale*(impact?1.72f:1.08f)*force,impact?.43f:.29f,1);
    Emit(sheet,water,forward*.14f,(impact?.62f:.65f)*force,impact?.33f:.28f,impact?.24f:.48f);
   }
   Emit(ring,water,Vector3.zero,impact?2.36f:1.02f*force,.54f,.27f);
   int n=impact?Mathf.RoundToInt(44*force):stroke?rng.Next(7,11):rng.Next(9,15);
   for(int i=0;i<n;i++){
    float theta=6.283185f*(i+Range(-.32f,.32f))/n;
    var radial=right*Mathf.Sin(theta)+forward*Mathf.Cos(theta);
    var outward=(radial+forward*(impact?0:stroke?-.56f:.46f)).normalized;
    float rise=impact?(i%6==0?.98f:Range(.60f,.9f)):stroke?Range(.45f,.72f):Range(.47f,.9f);
    float speed=impact?Range(2.2f,Mathf.Min(4.5f,4.2f*force)):Range(1.98f,2.69f+force);
    var move=(outward*Mathf.Sqrt(1-rise*rise)+Vector3.up*rise)*speed;
    var start=water+radial*(impact?.235f:.065f);
    if(impact)move+=Vector3.ClampMagnitude(velocity*.29f,1.57f);
    Emit(i%3==0?drops:streaks,start,move,i%3==0?Range(.068f,.138f):Range(.033f,.067f),1.12f,.93f);
    if(i%5==0){
     Emit(splat,start,outward*.25f,Range(.14f,.29f)*force,.4f,.46f);
     Emit(spray,start,outward*.37f+Vector3.up*.32f,.49f*force,.26f,.65f);
    }
   }
   Emit(mist,water+Vector3.up*.09f,Vector3.up*.26f,.76f*force,.32f,impact?.092f:.27f);
  }
  void Land(ParticleSystem ps){
   int n=ps.GetParticles(falling);bool changed=false;
   for(int i=0;i<n;i++){
    ref var part=ref falling[i];
    var p=part.position;
    float level=(part.randomSeed>>12)/1024f-400;
    if(part.velocity.y>=0||p.y>level)continue;
    p.y=level+.015f;
    part.position=p;
    ps.TriggerSubEmitter(0,ref part);
    Source(p,.0035f,.086f);
    part.remainingLifetime=-1;
    Returns++;changed=true;
   }
   if(changed)ps.SetParticles(falling,n);
  }
  static Vector2Int CellAt(Vector3 p)=>new Vector2Int(Mathf.RoundToInt(p.x/Cell),Mathf.RoundToInt(p.z/Cell));
  public void Advance(Vector3 p,Vector3 motion){
   if(Time.time>nextBow+.08f||motion.sqrMagnitude<=.35f*.35f)Shader.SetGlobalVector("_HV_SwimBow",Vector4.zero);
   if(motion.sqrMagnitude>.35f*.35f)Activate(p);
   if(!active)return;
   if(Time.time>=until){active=false;Shader.SetGlobalVector("_HV_WaveArea",Vector4.zero);return;}
   Land(drops);Land(streaks);
   accumulator=Mathf.Min(.1f,accumulator+Time.deltaTime);
   if(accumulator<Tick)return;
   var next=CellAt(p);
   while(accumulator>=Tick){
    accumulator-=Tick;
    var delta=next-grid;
    grid=next;
    step.SetVector("_Grid",new Vector4(grid.x*Cell,grid.y*Cell,delta.x,delta.y));
    var body=p-motion*accumulator;
    step.SetVector("_Boat",new Vector4(body.x,body.z,motion.x,motion.z));
    step.SetFloat("_Count",count);
    if(count>0)step.SetVectorArray("_Sources",impulses);
    step.SetTexture("_State",heights[current]);
    Graphics.Blit(heights[current],heights[1-current],step);
    count=0;current=1-current;
    SimulationSteps++;
   }
   Shader.SetGlobalTexture("_HV_WaveField",Field);
   Shader.SetGlobalVector("_HV_WaveArea",new Vector4(grid.x*Cell,grid.y*Cell,surface,1));
  }
  public void Dispose(){
   Shader.SetGlobalVector("_HV_WaveArea",Vector4.zero);
   Shader.SetGlobalVector("_HV_SwimBow",Vector4.zero);
   Shader.SetGlobalTexture("_HV_WaveField",null);
   foreach(var target in heights){target.Release();Object.Destroy(target);}
   foreach(var ps in systems)if(ps)Object.Destroy(ps.GetComponent<ParticleSystemRenderer>().sharedMaterial);
   Object.Destroy(step);Object.Destroy(root);
  }
 }
}
