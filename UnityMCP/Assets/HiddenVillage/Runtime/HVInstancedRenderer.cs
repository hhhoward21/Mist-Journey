using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace HiddenVillage {
 public sealed class HVInstancedRenderer {
  public int swapped,mirrorOnly,offscreenCasters;
  public int individualCull,submissions,drawn,culled,unavailable,staticSubmissions,visibleBatches;
  readonly Plane[] planes=new Plane[6],casterPlanes=new Plane[6];
  readonly float[] frustum=new float[24],reflectedFrustum=new float[24],casterFrustum=new float[24],shadowSweep=new float[6];
  float shadowRange;double focalPixels;
  readonly HVBatchSelector selector=new HVBatchSelector();
  HVStonework stonework;
  internal HVGrounding grounding;
  public void Dispose(){stonework?.Dispose();stonework=null;}
  readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
  readonly Vector4[] tints=new Vector4[HVBatchSelector.Capacity];
  readonly Matrix4x4[] matrices=new Matrix4x4[HVBatchSelector.Capacity];
  static readonly int Tint=Shader.PropertyToID("_HV_InstanceTintArray");
  Camera camera,mirror;bool automaticFlora,compact,grouped,lakeView;Vector3 eye;double scale;float margin,windPad;
  readonly Plane[] reflectedPlanes=new Plane[6];
  static void Frustum(Camera view,Plane[] planes,float[] frustum){
   GeometryUtility.CalculateFrustumPlanes(view,planes);
   for(int i=0,j=0;i<6;i++,j+=4){
    Vector3 n=planes[i].normal;frustum[j]=n.x;frustum[j+1]=n.y;frustum[j+2]=n.z;frustum[j+3]=planes[i].distance;
   }
  }
  public void Begin(Camera view,Camera reflection=null,bool lake=false){
   mirror=reflection;lakeView=lake;
   grouped=HVWorldStreamer.Active&&HVWorldStreamer.Active.GameplayAnchor!=null;
   compact=grouped&&HVPreviewScope.Compact;
   automaticFlora=!HVAtmosphere.Active||HVAtmosphere.Active.SceneLight==null||HVAtmosphere.Active.SceneLight.AutomaticFlora;
   if(mirror)Frustum(mirror,reflectedPlanes,reflectedFrustum);
   margin=HVAtmosphere.Active&&HVAtmosphere.Active.UsingLook?2f:0f;camera=view;eye=view.transform.position;scale=HVRules.Fov(view.fieldOfView);
   // Wind peaks at .36 * 1.56 * force. Allow another .56 m for contact bending.
   windPad=grouped&&margin>0?.56f+.57f*HVAtmosphere.Active.force:margin;
   Frustum(view,planes,frustum);
   // Streamed renderers are culled before Unity can collect shadow casters.
   // Extend the receiver frustum toward the sun for nearby trees and buildings.
   var sun=RenderSettings.sun;
   shadowRange=sun&&sun.enabled&&sun.shadows!=LightShadows.None&&GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline?pipeline.shadowDistance:0;
   focalPixels=grouped&&GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset current?
    Screen.height*current.renderScale*.5/Math.Tan(view.fieldOfView*Math.PI/360):0;
   if(shadowRange>0){
    var ray=sun.transform.forward*shadowRange;
    Array.Copy(frustum,casterFrustum,24);
    for(int i=0;i<6;i++){
     casterPlanes[i]=planes[i];
     shadowSweep[i]=Vector3.Dot(planes[i].normal,ray);
     casterPlanes[i].distance+=Mathf.Max(0,shadowSweep[i]);
     casterFrustum[4*i+3]=casterPlanes[i].distance;
    }
   }
   offscreenCasters=mirrorOnly=swapped=individualCull=submissions=drawn=culled=unavailable=staticSubmissions=visibleBatches=0;
  }
  List<(Matrix4x4 matrix,Vector4 tint)> Buffer(HVAssetCache.Part part,int family,int sign,int mode){
   var key=(part,family,sign,mode);
   if(!groups.TryGetValue(key,out var items)){
    if(groups.Count==buffers.Count)buffers.Add(new List<(Matrix4x4,Vector4)>(8));
    items=buffers[groups.Count];groups.Add(key,items);
   }
   return items;
  }
  void Creek(HVStonework.Bed bed){
   for(int i=0;i<bed.rocks.Length;i++){
    var poses=bed.poses[i];if(poses[0].m33==0)continue;
    var b=bed.rocks[i];b.center=poses[0].GetColumn(3);b.Expand(b.size*.25f);
    float distance=(eye-b.center).sqrMagnitude;
    double size=b.size.sqrMagnitude*focalPixels*focalPixels/Math.Max(distance,.001);
    if(size<9||distance>240*240)continue;
    bool lit=shadowRange>0&&distance<shadowRange*shadowRange;
    bool visible=GeometryUtility.TestPlanesAABB(planes,b);
    bool reflect=mirror&&GeometryUtility.TestPlanesAABB(reflectedPlanes,b);
    int pass=(visible?lit?1:9:lit&&GeometryUtility.TestPlanesAABB(casterPlanes,b)?2:0)|(reflect?4:0);
    if(pass==0)continue;
    int lod=size>160*160?0:size>42*42?1:2;
    var rock=(stonework??=new HVStonework()).Pebble(i,lod);
    QueueStone(rock,poses[lod],pass);
   }
  }
  internal void QueueStone(HVAssetCache.Part part,Matrix4x4 pose,int mode){
   var set=Buffer(part,0,0,mode);
   set.Add((pose,Vector4.one));
   if(set.Count==HVBatchSelector.Capacity)Flush(part,0,mode,set);
  }
  public void Static(HVAssetCache.Part part){
   if(part.deposit!=null){Creek(part.deposit);if(part.deposit.whole)return;}
   if(grouped&&part.chamber){(stonework??=new HVStonework()).DrawVault(this,planes,casterPlanes,eye,shadowRange);return;}
   if(grouped&&part.retired)return;
   float pad=grouped&&part.structure&&part.motion==null?.06f:margin;
   var bounds=part.mesh.bounds;bounds.center+=part.origin;bounds.Expand(2*pad);
   bool retain=part.structure||lakeView&&bounds.SqrDistance(eye)<=HVStreamPlan.LakeRange*HVStreamPlan.LakeRange;
   // Thin water strips vanish below a pixel at grazing angles. Keep them when looking down into the valley.
   if(compact&&!retain&&part.waterTerrain!=null&&bounds.min.y>eye.y-34&&bounds.size.y<32&&bounds.SqrDistance(eye)>240*240)return;
   float nearest=bounds.SqrDistance(eye);
   // Beyond the streamed building ring, keep the terrain, skyline and large
   // silhouettes. Small props well beyond this ring occupy very few pixels.
   if(compact&&!retain&&nearest>260*260&&(part.mesh.bounds.extents.sqrMagnitude<36||
    nearest>320*320&&part.mesh.bounds.size.sqrMagnitude*focalPixels*focalPixels<24*24*nearest))return;
   if(compact&&bounds.SqrDistance(eye)>808*808&&bounds.SqrDistance(new Vector3(eye.x,bounds.center.y,eye.z))>808*808)return;
   var tr=Matrix4x4.Translate(part.origin);
   if(part.motion!=null){
    var m=HVWheelMotion.Motion(part.motion,Time.timeAsDouble);
    tr=m*tr;bounds=new Bounds(m.MultiplyPoint3x4(bounds.center),Vector3.one*bounds.size.magnitude);
   }
   bool visible=GeometryUtility.TestPlanesAABB(planes,bounds);
   bool reflect=mirror&&GeometryUtility.TestPlanesAABB(reflectedPlanes,bounds);
   nearest=bounds.SqrDistance(eye);
   bool nearShadow=shadowRange>0&&nearest<shadowRange*shadowRange;
   bool casts=!visible&&nearShadow&&GeometryUtility.TestPlanesAABB(casterPlanes,bounds);
   if(!visible&&!reflect&&!casts)return;
   if(casts)offscreenCasters++;
   var mode=casts?ShadowCastingMode.ShadowsOnly:grouped&&!nearShadow?ShadowCastingMode.Off:ShadowCastingMode.On;
   bool levels=compact&&!part.structure&&part.mesh.lodCount>1;
   for(int j=0;j<part.materials.Length;j++){
    var pass=mode;
    bool inView=visible||casts,inMirror=reflect;
    // Shared meshes can contain many small details far from the part visible in this camera.
    if(grouped&&part.motion==null&&part.submeshes!=null){
     var sub=part.submeshes[j];sub.center+=part.origin;sub.Expand(2*pad);
     nearest=sub.SqrDistance(eye);
     float cutoff=compact&&!retain&&nearest>320*320?24:5;
     if(!retain&&nearest>100*100&&part.submeshes[j].size.sqrMagnitude*focalPixels*focalPixels<cutoff*cutoff*nearest)continue;
     bool lit=shadowRange>0&&nearest<shadowRange*shadowRange;
     if(inView&&(!visible||!GeometryUtility.TestPlanesAABB(planes,sub))){
      inView=lit&&GeometryUtility.TestPlanesAABB(casterPlanes,sub);
      pass=ShadowCastingMode.ShadowsOnly;
     }else if(!lit)pass=ShadowCastingMode.Off;
     inMirror=reflect&&GeometryUtility.TestPlanesAABB(reflectedPlanes,sub);
    }
    if(!inView&&!inMirror)continue;
    var material=part.materials[j];
    if(grouped&&part.cavePaving)material=(stonework??=new HVStonework()).Floor;
    if(grouped&&part.inletBank&&j==1)material=(stonework??=new HVStonework()).Bank;
    var rp=new RenderParams(material){camera=camera,shadowCastingMode=pass,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off};
    if(inMirror&&part.materials[j].renderQueue<(int)RenderQueue.Transparent){
     var reflected=rp;reflected.camera=mirror;reflected.shadowCastingMode=ShadowCastingMode.Off;
     if(levels)reflected.forceMeshLod=nearest>40*40?2:1;
     else if(!part.structure&&part.mesh.lodCount>1)reflected.forceMeshLod=nearest>72*72?2:nearest>36*36?1:0;
     Graphics.RenderMesh(reflected,part.mesh,j,tr);
    }
    if(!inView)continue;
    if(part.mesh.lodCount>1)rp.forceMeshLod=levels?(nearest>120*120?2:nearest>56*56?1:0):0;
    Graphics.RenderMesh(rp,part.mesh,j,tr);
    staticSubmissions++;
   }
  }
  // Reuse one set of buffers per frame. The family controls wind and stem properties.
  // Keep reflected, shadow-only, and mirrored transforms in their original passes.
  readonly Dictionary<(HVAssetCache.Part part,int family,int sign,int mode),List<(Matrix4x4 matrix,Vector4 tint)>> groups=new();
  readonly List<List<(Matrix4x4 matrix,Vector4 tint)>> buffers=new();
  void Flush(HVAssetCache.Part part,int family,int mode,List<(Matrix4x4 matrix,Vector4 tint)> items){
   int length=items.Count;if(length==0)return;
   for(int i=0;i<length;i++){var v=items[i];matrices[i]=v.matrix;tints[i]=v.tint;}
   items.Clear();properties.SetVectorArray(Tint,tints);
   var biome=HVAtmosphere.Active?HVAtmosphere.Active.Biomes:null;
   biome?.Bind(properties,family,part.origin);
   for(int s=0;s<part.materials.Length;s++){
    var rp=new RenderParams(part.materials[s]){camera=camera,matProps=properties,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off};
    if(part.mesh.lodCount>1)rp.forceMeshLod=mode>>4;
    if((mode&3)!=0){
     if((mode&2)!=0)rp.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
     else if((mode&8)!=0)rp.shadowCastingMode=ShadowCastingMode.Off;
     Graphics.RenderMeshInstanced(rp,part.mesh,s,matrices,length);
    }
    if((mode&4)!=0){
     rp.camera=mirror;rp.shadowCastingMode=ShadowCastingMode.Off;
     Graphics.RenderMeshInstanced(rp,part.mesh,s,matrices,length);
    }
    submissions++;
   }
  }
  public void Draw(HVCellReader c,HVFamily[] families,sbyte[] state,Func<int,List<HVAssetCache.Part>> require,HVTreeSpeciesSwapper trees){
   foreach(var batch in c.batches){
    var family=families[batch.family];
    // Keep near detail, then use the source plant and small rock LODs sooner on shared graphics.
    double drawScale=scale;
    if(compact)drawScale=scale*family.GameplayScale;
    float pad=family.stone!=null?3:family.wheelPegs?margin+4:grouped&&family.category=="Arch_and_Rock"?.08f:
     family.category=="Tree"||family.category=="Flora"?windPad:margin;
    if(!selector.Select(c,batch,family,state,frustum,eye.x,eye.y,eye.z,drawScale,pad,automaticFlora,mirror?reflectedFrustum:null,shadowRange>0?casterFrustum:null,shadowRange,compact,focalPixels,shadowSweep)){culled++;continue;}
    var wheel=family.wheelPegs?HVWheelMotion.Motion("O1108",Time.timeAsDouble):Matrix4x4.identity;
    visibleBatches++;individualCull+=selector.offscreen;
    for(int k=0;k<selector.groups;k++){
     int id=selector.requested[k],count=selector.count[k];
     var extra=Matrix4x4.identity;
     bool scanned=grouped&&family.stone!=null;
     var parts=scanned?(stonework??=new HVStonework()).Scatter(family,selector.mode[k]>>4):
      id<0?trees.Parts(id,out extra):require(id);
     if(id<0)swapped+=selector.mainCount[k];
     if(parts==null){
      for(int q=2;q>=0&&parts==null;q--)if(family.ids[q]!=selector.requested[k])parts=require(-family.ids[q]);
     }
     if(parts==null){unavailable+=count;continue;}
     drawn+=selector.mainCount[k];mirrorOnly+=count-selector.mainCount[k]-selector.casterCount[k];offscreenCasters+=selector.casterCount[k];
     int mode=(selector.mainCount[k]>0?1:selector.casterCount[k]>0?2:0)|(selector.reflectedCount[k]>0?4:0);
     mode|=selector.mode[k]&~7;
     foreach(var part in parts){
      var items=Buffer(part,batch.family,batch.sign,mode);
      bool offsetNeeded=id<0||!part.origin.Equals(Vector3.zero);
      var offset=offsetNeeded?extra*Matrix4x4.Translate(part.origin):Matrix4x4.identity;
      var a=c.matrices;var t=c.rgba;
      for(int i=0;i<count;i++){
       int row=selector.rows[k][i],p=row*12,q=row*4;
       var m=Matrix4x4.identity;
       m.m00=a[p];m.m01=a[p+1];m.m02=a[p+2];m.m03=a[p+3];
       m.m10=a[p+4];m.m11=a[p+5];m.m12=a[p+6];m.m13=a[p+7];
       m.m20=a[p+8];m.m21=a[p+9];m.m22=a[p+10];m.m23=a[p+11];
       if(family.wheelPegs)m=wheel*m;
       if(offsetNeeded)m=m*offset;
       Vector4 pigment=scanned?Vector4.one:new Vector4(t[q],t[q+1],t[q+2],t[q+3]);
       if(scanned)m=grounding.Pose(c.records[row].matrixRow,mode>>4);
       items.Add((m,pigment));
       if(items.Count==HVBatchSelector.Capacity)Flush(part,batch.family,mode,items);
      }
      if(part.transparent)Flush(part,batch.family,mode,items);
     }
    }
   }
   if(!grouped)EndFrame();
  }
  public void EndFrame(){
   if(grouped&&(eye-HVStonework.Landing).sqrMagnitude<125*125&&
      GeometryUtility.TestPlanesAABB(planes,new Bounds(HVStonework.Landing+new Vector3(-.5f,-8,-.8f),new Vector3(4,7,4))))
    (stonework??=new HVStonework()).LandingStones(this);
   foreach(var pair in groups)Flush(pair.Key.part,pair.Key.family,pair.Key.mode,pair.Value);
   groups.Clear();
  }
 }
}
