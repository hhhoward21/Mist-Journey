using System;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 // B3 data are in local Unity metres. Current family redirects are resolved once
 // from the E2 slot manifest, including renamed variants in the B41 library.
 public sealed class HVBiomes {
  sealed class Crown {
   public Vector3 centre;
   public bool suspended;
   public float width;
   public byte[] weights;
   public Vector3[] sites,petals;
  }
  public struct Drip {public Vector3 point;public float floor;public uint seed;}
  readonly Crown[] crowns;
  readonly Vector4[] bases,axes;
  public readonly List<Drip> drips=new List<Drip>(256),petals=new List<Drip>(256);
  internal readonly List<Vector3> dustSites=new List<Vector3>(192),sunGaps=new List<Vector3>(16);
  const int Side=48;
  readonly byte[] shade=new byte[Side*Side];
  readonly float[] ceiling=new float[Side*Side];
  Vector3 centre;
  float next;
  bool gathering,wet;
  static readonly int Stem=Shader.PropertyToID("_HV_StemBase");
  static readonly int Axis=Shader.PropertyToID("_HV_StemAxis");
  static readonly int Player=Shader.PropertyToID("_HV_AaronFoot");
  static readonly int Trail=Shader.PropertyToID("_HV_AaronTrail");
  Vector3 previous;bool valid;
  readonly Vector4 originalPlayer,originalTrail;
  public readonly JObject profile;
  public readonly HVRainMap rain;
  public int CrownCount{get;private set;}
  public int UnderstoryCount{get;private set;}
  static Vector3 V(JToken o)=>new Vector3((float)o[0],(float)o[1],(float)o[2]);
  public HVBiomes(HVBundle b,Vector3 wind){
   var asset=Resources.Load<TextAsset>("HVBiomes");HVIO.Check(asset,"Missing B3 profiles");
   profile=JObject.Parse(asset.text);
   int count=(int)profile["families"];
   HVIO.Check(count==((JArray)b.table["families"]).Count,"B3 family table changed");
   bases=new Vector4[count];axes=new Vector4[count];crowns=new Crown[count];
   int samples=0;
   foreach(var p in ((JObject)profile["Canopy"]).Properties()){
    var src=p.Value;var corner=src["originXZ"];var span=src["leafY"];
    var c=new Crown{width=(float)src["width"],weights=new byte[256],sites=new Vector3[((JArray)src["dripSites"]).Count]};
    c.suspended=p.Name.StartsWith("Grove_",StringComparison.Ordinal);
    c.centre=new Vector3((float)corner[0]+c.width*.5f,((float)span[0]+(float)span[1])*.5f,(float)corner[1]+c.width*.5f);
    for(int i=0;i<256;i++)c.weights[i]=(byte)src["tiles"][i];
    for(int i=0;i<c.sites.Length;i++)c.sites[i]=V(src["dripSites"][i]);
    if(src["petalSites"] is JArray flowers){
     c.petals=new Vector3[flowers.Count];
     for(int i=0;i<flowers.Count;i++)c.petals[i]=V(flowers[i]);
    }
    samples+=c.sites.Length;
    foreach(int id in src["families"].Values<int>()){HVIO.Check(crowns[id]==null,"Duplicate crown");crowns[id]=c;CrownCount++;}
   }
   foreach(var p in ((JObject)profile["Understory"]).Properties()){
    var src=p.Value;var b0=V(src["localBase"]);var ax=V(src["growthAxis"]);
    foreach(int id in src["families"].Values<int>()){
     HVIO.Check(bases[id].w==0,"Duplicate stem");
     bases[id]=new Vector4(b0.x,b0.y,b0.z,(float)src["radiusXZ"]);
     axes[id]=new Vector4(ax.x,ax.y,ax.z,(float)src["flexibleFraction"]);UnderstoryCount++;
    }
   }
   HVIO.Check(samples==1444&&CrownCount==103&&UnderstoryCount==49,"Missing crown or stem assignments");
   originalPlayer=Shader.GetGlobalVector(Player);originalTrail=Shader.GetGlobalVector(Trail);
   rain=new HVRainMap(b.root,wind.x,wind.z);
  }
  public void Bind(MaterialPropertyBlock props,int family,Vector3 meshOrigin){
   var b=bases[family];b.x-=meshOrigin.x;b.y-=meshOrigin.y;b.z-=meshOrigin.z;
   props.SetVector(Stem,b);props.SetVector(Axis,axes[family]);
  }
  public void Release(){Shader.SetGlobalVector(Player,originalPlayer);Shader.SetGlobalVector(Trail,originalTrail);}
  public void Begin(Vector3 eye,Vector3 foot,bool hasPlayer,bool raining){
   if(!valid||(foot-previous).sqrMagnitude>9)previous=foot;
   valid=hasPlayer;
   Shader.SetGlobalVector(Player,new Vector4(foot.x,foot.y,foot.z,hasPlayer?1:0));
   Shader.SetGlobalVector(Trail,new Vector4(previous.x,previous.y,previous.z,hasPlayer?1:0));
   previous=Vector3.Lerp(previous,foot,1-Mathf.Exp(-Time.deltaTime*5.5f));
   gathering=raining!=wet||Time.unscaledTime>=next||(eye-centre).sqrMagnitude>1;
   wet=raining;
   if(!gathering)return;
   next=Time.unscaledTime+.2f;centre=eye;drips.Clear();petals.Clear();dustSites.Clear();sunGaps.Clear();
   Array.Clear(shade,0,shade.Length);
  }
  public void Gather(HVCellReader cell){
   if(!gathering||HVRules.TileRange(cell.x,cell.y,centre.x,centre.z)>58)return;
   foreach(var batch in cell.batches){
    var c=crowns[batch.family];if(c==null)continue;
    var r=batch.bounds;
    if(r[0]>centre.x+42||r[3]<centre.x-42||r[2]>centre.z+42||r[5]<centre.z-42)continue;
    var a=cell.matrices;
    for(int k=batch.start;k<batch.start+batch.count;k++){
     int j=k*12;
     if(Mathf.Abs(a[j+3]-centre.x)>58||Mathf.Abs(a[j+11]-centre.z)>58)continue;
     var m=Matrix4x4.identity;for(int q=0;q<12;q++)m[q/4,q%4]=a[j+q];
     if(c.petals!=null)for(int q=0;q<c.petals.Length;q++){
      var pt=m.MultiplyPoint3x4(c.petals[q]);
      if((pt-centre).sqrMagnitude<1024)
       petals.Add(new Drip{point=pt,floor=m.m13,seed=HVMeadowData.Mix(cell.records[k].seed^unchecked((uint)q*2654435761u))});
     }
     if(!wet){
      // Anchor a few motes below real crowns, out of the open fields.
      if(Mathf.Abs(m.m03-centre.x)>22||Mathf.Abs(m.m23-centre.z)>22)continue;
      for(int q=0;q<c.sites.Length&&dustSites.Count<192;q++){
       var pt=m.MultiplyPoint3x4(c.sites[q]);
       if(c.suspended && q>=3)break;
       if(!c.suspended && pt.y-m.m13<1.6f)continue;
       float seed=(HVMeadowData.Mix(cell.records[k].seed^(uint)q)&65535)/65536f;
       if(c.suspended){
        // Grove transforms are crown centres high above the ground. Distribute the
        // motes down the column in stable world-space strata, including eye level.
        float top=pt.y-36*seed;
        pt.y=top-36*Mathf.Max(0,Mathf.Floor((top-centre.y+18)/36));
        if(q==0&&pt.y>centre.y+2&&pt.y<centre.y+12&&sunGaps.Count<16&&(pt-centre).sqrMagnitude<265)
         sunGaps.Add(pt);
       }else pt.y=m.m13+.6f+seed*Mathf.Min((q&1)==0?13.4f:4.6f,pt.y-m.m13-.6f);
       if((pt-centre).sqrMagnitude<441)dustSites.Add(pt);
      }
      continue;
     }
     var cp=m.MultiplyPoint3x4(c.centre);
     float extent=.5f*c.width*Mathf.Max(Mathf.Abs(m.m00)+Mathf.Abs(m.m02),Mathf.Abs(m.m20)+Mathf.Abs(m.m22));
     if(Mathf.Abs(cp.x-centre.x)>24+extent||Mathf.Abs(cp.z-centre.z)>24+extent)continue;
     float det=m.m00*m.m22-m.m02*m.m20;
     if(Mathf.Abs(det)<1e-7f)continue;
     float s=16f/(c.width*det),x0=cp.x-centre.x+24,z0=cp.z-centre.z+24;
     int left=Mathf.Max(0,Mathf.FloorToInt(x0-extent)),right=Mathf.Min(47,Mathf.CeilToInt(x0+extent));
     int low=Mathf.Max(0,Mathf.FloorToInt(z0-extent)),high=Mathf.Min(47,Mathf.CeilToInt(z0+extent));
     for(int z=low;z<=high;z++)for(int x=left;x<=right;x++){
      float u=x+.5f-x0,v=z+.5f-z0;
      int col=Mathf.FloorToInt(8+s*(u*m.m22-v*m.m02)),row=Mathf.FloorToInt(8+s*(v*m.m00-u*m.m20));
      if((uint)col>=16||(uint)row>=16)continue;
      int i=z*Side+x;byte weight=c.weights[row*16+col];
      if(weight>shade[i]){shade[i]=weight;ceiling[i]=cp.y;}
     }
     for(int q=0;q<c.sites.Length;q++){
      var pt=m.MultiplyPoint3x4(c.sites[q]);
      if((pt-centre).sqrMagnitude<=625)
       drips.Add(new Drip{point=pt,seed=HVMeadowData.Mix(cell.records[k].seed^unchecked((uint)q*2654435761u))});
     }
    }
   }
  }
  public float Throughfall(Vector3 p){
   if(!wet)return 1;
   int x=Mathf.FloorToInt(p.x-centre.x+24),z=Mathf.FloorToInt(p.z-centre.z+24);
   if((uint)x>=Side||(uint)z>=Side)return 1;
   int i=z*Side+x;return p.y>=ceiling[i]?1:1f-.72f*shade[i]/255f;
  }
 }
}
