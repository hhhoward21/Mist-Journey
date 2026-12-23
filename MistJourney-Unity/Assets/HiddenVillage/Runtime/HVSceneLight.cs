using System;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HiddenVillage {
 // Values are exported from the linked Scene Light .blend in Unity metres.
 // Only analytic lighting and weather are taken here. E1 and E2 own all visible meshes.
 public sealed class HVSceneLight {
  const int Count=9;
  readonly Vector4[] centres=new Vector4[Count],axes=new Vector4[Count],colours=new Vector4[Count];
  readonly Vector4[] liveCentres=new Vector4[Count],liveAxes=new Vector4[Count],liveColours=new Vector4[Count];
  readonly JObject settings,waveGroups,waterMaterials;
  readonly Vector3 sunDirection;
  readonly Color sunColour;
  readonly float energy;
  readonly int[] ids;
  readonly Vector4[] previous;
  readonly Vector4[] profile;
  readonly int priorCount;
  int lastMask=-1;
  static readonly int LightCount=Shader.PropertyToID("_HV_AreaCount");
  static readonly int Centres=Shader.PropertyToID("_HV_AreaCentres");
  static readonly int Axes=Shader.PropertyToID("_HV_AreaAxes");
  static readonly int Colours=Shader.PropertyToID("_HV_AreaColours");
  public readonly float Spray,DropSize,Eaves,FadeEnd,EaveDuration,DryingSpeed,PuddleDuration;
  public readonly bool Shelter,AutomaticFlora,UseProbes;
  public readonly Vector3 RainDirection;
  public readonly int Quality;
  public readonly HVWeatherState Weather;
  public readonly Bounds[] ProbeBounds=new Bounds[3];
  public float SunIntensity=>energy*1.17f/Mathf.PI;
  public readonly float RainWetness;
  public int ActiveDiscs{get;private set;}
  static Vector3 V(JToken p)=>new Vector3((float)p[0],(float)p[1],(float)p[2]);
  float F(string name)=>(float)settings["AW_"+name];
  bool B(string name)=>(bool)settings["AW_"+name];

  public HVSceneLight(HVAtmosphere atmosphere,bool sourceDefaults){
   var raw=Resources.Load<TextAsset>("HVSceneLight");
   HVIO.Check(raw,"Missing Resources/HVSceneLight");
   var doc=JObject.Parse(raw.text);
   settings=(JObject)doc["controls"];
   var scene=(JObject)doc["atmosphere"];
   AutomaticFlora=(int)settings["HV_Flora_LOD_Mode"]==1;
   RainWetness=F("Wetness");
   RainDirection=new Vector3(-F("WindX"),-1,-F("WindY"));
   Quality=Mathf.Clamp((int)F("Quality"),0,2);UseProbes=B("Probe")&&Quality>=1;
   Weather=new HVWeatherState(settings,scene);
   var probes=(JArray)scene["probes"];
   HVIO.Check(probes.Count==ProbeBounds.Length,"Missing Blender reflection planes");
   for(int j=0;j<probes.Count;j++){
    var probe=probes[j];var p=V(probe["location"]);var scale=V(probe["scale"]);
    ProbeBounds[j]=new Bounds(new Vector3(-p.x,p.z,-p.y),2*new Vector3(scale.x,(float)probe["distance"],scale.y));
   }
   waveGroups=(JObject)doc["waveGroups"];waterMaterials=(JObject)doc["waterMaterials"];
   HVIO.Check(waveGroups.Count==11&&waterMaterials.Count==24,"Missing Blender water optics");
   var main=doc["sun"];
   var discs=(JArray)doc["areaLights"];
   HVIO.Check((string)main["kind"]=="SUN"&&discs.Count==Count,"Incomplete Scene Light rig");
   sunDirection=V(main["direction"]).normalized;
   var rgb=V(main["rgb"]);sunColour=new Color(rgb.x,rgb.y,rgb.z).gamma;
   energy=(float)main["energy"];
   for(int i=0;i<Count;i++){
    var disc=discs[i];
    HVIO.Check((string)disc["shape"]=="DISK","Unknown area light shape");
    Vector3 pos=V(disc["position"]),axis=V(disc["direction"]).normalized;
    float radius=(float)disc["size"]*.5f;
    // Disk irradiance attenuates continuously, including directly beneath a wide source.
    float power=(float)disc["energy"]/(Mathf.PI*Mathf.PI);
    float range=Mathf.Max(4f*radius,Mathf.Sqrt(power/.008f));
    Vector3 spectrum=V(disc["rgb"])*power;
    centres[i]=new Vector4(pos.x,pos.y,pos.z,radius*radius);
    axes[i]=new Vector4(axis.x,axis.y,axis.z,1f/(range*range));
    colours[i]=new Vector4(spectrum.x,spectrum.y,spectrum.z,range);
   }
   if(sourceDefaults){
    atmosphere.density=1;atmosphere.rain=F("Rain");atmosphere.flow=F("FlowSpeed");
    if(!atmosphere.overrideWetness)atmosphere.wetness=atmosphere.rain<=.001f?0:RainWetness*atmosphere.rain;
    atmosphere.degrees=Mathf.Atan2(-F("WindY"),-F("WindX"))*Mathf.Rad2Deg;
   }
   Spray=F("Spray");DropSize=F("DropSize");Eaves=F("Eaves");FadeEnd=F("FadeEnd");
   EaveDuration=F("EaveDuration");PuddleDuration=F("PuddleDuration");DryingSpeed=F("DryingSpeed");Shelter=B("Shelter");
   ids=new[]{Shader.PropertyToID("_HV_Waves"),Shader.PropertyToID("_HV_Glints"),
     Shader.PropertyToID("_HV_WaterFX"),Shader.PropertyToID("_HV_Puddles"),Shader.PropertyToID("_HV_Dream"),
     Shader.PropertyToID("_HV_Horizon")};
   profile=new[]{
    new Vector4(F("WaveScale"),F("WindWave"),F("FallSpeed"),F("Reflection")),
    new Vector4(B("SparkleEnabled")?F("SparkleStrength"):0,F("SparkleSize"),F("SparkleDensity"),F("SparkleSpeed")),
    new Vector4(F("Foam"),F("Mist"),F("Curtain"),F("RippleLife")),
    new Vector4(F("PuddleAmount"),F("PuddleReflection"),F("WindX"),F("WindY")),
    new Vector4(F("Style"),F("DreamLake"),F("DreamGlint"),F("DreamSoft")),
    sourceDefaults?new Vector4(HVStreamPlan.GroundRange-166,HVStreamPlan.GroundRange-24,0,0):Vector4.zero};
   priorCount=Shader.GetGlobalInt(LightCount);
   previous=new Vector4[ids.Length];
   for(int i=0;i<ids.Length;i++){previous[i]=Shader.GetGlobalVector(ids[i]);Shader.SetGlobalVector(ids[i],profile[i]);}
  }
  // Material names, wave node groups, metric coefficients, velocity, light and
  // roughness are from the linked Blender file. The noise is evaluated in URP.
  public void SetWater(Material material,string key){
   var optics=waterMaterials[key];
   HVIO.Check(optics!=null,"Missing Blender water material "+key);
   var groups=(JArray)optics["waves"];var input=optics["inputs"];
   var modes=new Vector4(0,0,0,groups.Count);
   var strengths=Vector4.zero;
   var crests=Vector4.zero;
   for(int i=0;i<3;i++){
    string label=(string)groups[Math.Min(i,groups.Count-1)];
    var data=waveGroups[label];var scale=V(data["metric"]);
    string drive=(string)data["drive"];
    modes[i]=drive=="WindWave"?1:drive=="FallSpeed"?2:0;
    strengths[i]=F(label)*F("Style");crests[i]=(float)data["crest"];
    material.SetVector(i==0?"_AW_A":i==1?"_AW_B":"_AW_C",new Vector4(scale.x,scale.y,scale.z,(float)data["velocity"]));
   }
   string primary=(string)groups[0];
   strengths.w=primary=="Tarn"?F("DreamTarn"):primary=="Pond"?F("DreamPools"):0f;
   crests.w=(float?)input["Rough"]??.074f;
   var colour=input["Light"]==null?Vector3.zero:V(input["Light"]);
   material.SetVector("_AW_Optical",new Vector4((float?)input["Alpha"]??1,(float?)input["Trans"]??0,0,0));
   material.SetVector("_AW_Emission",new Vector4(colour.x,colour.y,colour.z,(float?)input["Power"]??0));
   material.SetVector("_AW_Modes",modes);
   material.SetVector("_AW_Strength",strengths);
   material.SetVector("_AW_Crest",crests);
  }
  public void SetSun(Light lamp){
   lamp.transform.rotation=Quaternion.LookRotation(sunDirection);
   lamp.color=sunColour;lamp.intensity=SunIntensity;lamp.shadows=LightShadows.Soft;
  }
  public void ApplyDay(Light lamp,float rain,float dusk){
   var horizon=new Vector3(sunDirection.x,0,sunDirection.z).normalized;
   var sunset=(horizon-Vector3.up*Mathf.Tan(12.5f*Mathf.Deg2Rad)).normalized;
   lamp.transform.rotation=Quaternion.LookRotation(Vector3.Slerp(sunDirection,sunset,dusk));
   lamp.color=Color.Lerp(sunColour,new Color(1f,.664f,.365f),dusk);
   lamp.intensity=SunIntensity*(1-.48f*rain);
   lamp.shadowStrength=1-.65f*rain;
  }
  public void UpdateLights(Vector3 eye){
   int mask=0;
   for(int i=0;i<Count;i++){
    float r=colours[i].w+210;
    if((eye-(Vector3)centres[i]).sqrMagnitude<r*r)mask|=1<<i;
   }
   if(lastMask==mask)return;
   lastMask=mask;int n=0;
   for(int i=0;i<Count;i++)if((mask&(1<<i))!=0){
    liveCentres[n]=centres[i];liveAxes[n]=axes[i];liveColours[n]=colours[i];n++;
   }
   if(n>0){
    Shader.SetGlobalVectorArray(Centres,liveCentres);
    Shader.SetGlobalVectorArray(Axes,liveAxes);
    Shader.SetGlobalVectorArray(Colours,liveColours);
   }
   Shader.SetGlobalInt(LightCount,n);ActiveDiscs=n;
  }
  public void Release(){
   Shader.SetGlobalInt(LightCount,priorCount);
   for(int i=0;i<ids.Length;i++)Shader.SetGlobalVector(ids[i],previous[i]);
  }
 }
}
