using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace HiddenVillage {
 public sealed class HVInstancedRenderer {
  public int swapped;
  public int individualCull,submissions,drawn,culled,unavailable,staticSubmissions,visibleBatches;
  readonly Plane[] planes=new Plane[6];
  readonly float[] frustum=new float[24];
  readonly HVBatchSelector selector=new HVBatchSelector();
  readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
  readonly Vector4[] tints=new Vector4[HVBatchSelector.Capacity];
  readonly Matrix4x4[] matrices=new Matrix4x4[HVBatchSelector.Capacity];
  static readonly int Tint=Shader.PropertyToID("_HV_InstanceTintArray");
  Camera camera;Vector3 eye;double scale;float margin;
  public void Begin(Camera view){
   margin=HVAtmosphere.Active&&HVAtmosphere.Active.UsingLook?2f:0f;camera=view;eye=view.transform.position;scale=HVRules.Fov(view.fieldOfView);
   GeometryUtility.CalculateFrustumPlanes(view,planes);
   for(int i=0,j=0;i<6;i++,j+=4){
    Vector3 n=planes[i].normal;frustum[j]=n.x;frustum[j+1]=n.y;frustum[j+2]=n.z;frustum[j+3]=planes[i].distance;
   }
   swapped=individualCull=submissions=drawn=culled=unavailable=staticSubmissions=visibleBatches=0;
  }
  public void Static(HVAssetCache.Part part){
   var bounds=part.mesh.bounds;bounds.center+=part.origin;bounds.Expand(2*margin);
   if(!GeometryUtility.TestPlanesAABB(planes,bounds))return;
   var tr=Matrix4x4.Translate(part.origin);
   for(int j=0;j<part.materials.Length;j++){
    Graphics.DrawMesh(part.mesh,tr,part.materials[j],0,camera,j,null,ShadowCastingMode.On,true,null,LightProbeUsage.Off);
    staticSubmissions++;
   }
  }
  public void Draw(HVCellReader c,HVFamily[] families,sbyte[] state,Func<int,List<HVAssetCache.Part>> require,HVTreeSpeciesSwapper trees){
   foreach(var batch in c.batches){
    var family=families[batch.family];
    if(!selector.Select(c,batch,family,state,frustum,eye.x,eye.y,eye.z,scale,margin)){culled++;continue;}
    visibleBatches++;individualCull+=selector.offscreen;
    for(int k=0;k<selector.groups;k++){
     int id=selector.requested[k],count=selector.count[k];
     var extra=Matrix4x4.identity;
     var parts=id<0?trees.Parts(id,out extra):require(id);
     if(id<0)swapped+=count;
     if(parts==null){
      for(int q=2;q>=0&&parts==null;q--)if(family.ids[q]!=selector.requested[k])parts=require(-family.ids[q]);
     }
     if(parts==null){unavailable+=count;continue;}
     drawn+=count;
     for(int start=0;start<count;start+=HVBatchSelector.Capacity){
      int length=Math.Min(count-start,HVBatchSelector.Capacity);
      for(int i=0;i<length;i++){
       int p=selector.rows[k][start+i]*4;
       tints[i]=new Vector4(c.rgba[p],c.rgba[p+1],c.rgba[p+2],c.rgba[p+3]);
      }
      properties.SetVectorArray(Tint,tints);
      foreach(var part in parts){
       var offset=extra*Matrix4x4.Translate(part.origin);
       for(int i=0;i<length;i++){
        int p=selector.rows[k][start+i]*12;var m=Matrix4x4.identity;
        for(int j=0;j<12;j++)m[j/4,j%4]=c.matrices[p+j];
        matrices[i]=m*offset;
       }
       for(int s=0;s<part.materials.Length;s++){
        var rp=new RenderParams(part.materials[s]){camera=camera,matProps=properties,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off};
        Graphics.RenderMeshInstanced(rp,part.mesh,s,matrices,length);
        submissions++;
       }
      }
     }
    }
   }
  }
 }
}
