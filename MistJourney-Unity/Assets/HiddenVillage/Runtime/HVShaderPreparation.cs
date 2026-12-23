using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

namespace HiddenVillage {
 // Draw into private buffers during the loading screen. The shipping player and the editor
 // use the same material keywords, instanced paths, depth passes and render target formats.
 internal static class HVShaderPreparation {
  public static IEnumerator Draw(HVAtmosphere look) {
   var variants=new List<Material>();
   void Add(Shader shader,params string[] keys) {
    HVIO.Check(shader&&shader.isSupported,"Missing village shader: "+(shader?shader.name:"null"));
    variants.Add(new Material(shader));
    foreach(string key in keys){
     var item=new Material(shader);
     item.EnableKeyword(key);variants.Add(item);
    }
   }
   var drift=Resources.Load<Shader>("Stonework/Drift");
   var step=Resources.Load<Shader>("HVWaterStep");
   var traveller=Resources.Load<Shader>("Journey/Traveller");
   var agx=Shader.Find("Hidden Village/AgX");
   Add(look.lit,"HV_BASE_SURFACE","HV_PLAIN_UV","HV_BANK","HV_LOAM","HV_SANDSTONE","HV_FIBRE",
     "HV_AQUEDUCT","HV_ARCH_STONE","HV_PLANTS","HV_METAL","HV_WALL","HV_OAK","HV_ROOF");
   Add(look.leaves,"HV_OAK_Z");Add(look.grass);Add(look.water,"HV_RIVER","HV_LAKE","HV_RUNOFF");
   Add(look.drops,"FOG_EXP2");Add(look.sky);Add(drift);Add(Resources.Load<Shader>("HVWaterParticles"));
   Add(step);Add(traveller,"_MAIN_LIGHT_SHADOWS_CASCADE");variants[variants.Count-1].EnableKeyword("_SHADOWS_SOFT");Add(agx);
   var quad=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
   var frame=look.transform;
   var transform=Matrix4x4.TRS(frame.position+frame.forward,frame.rotation,Vector3.one);
   var poses=new[]{transform,transform};
   using var draws=new CommandBuffer{name="Village loading draws"};
   var single=RenderTexture.GetTemporary(16,16,24,RenderTextureFormat.DefaultHDR);
   var desc=single.descriptor;
   desc.msaaSamples=4;
   desc.msaaSamples=SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc);
   var multi=RenderTexture.GetTemporary(desc);
   var depth=RenderTexture.GetTemporary(16,16,24,RenderTextureFormat.Shadowmap);
   var wave=RenderTexture.GetTemporary(new RenderTextureDescriptor(16,16,GraphicsFormat.R16G16_SFloat,0));
   int submitted=0;
   try{
    foreach(var m in variants){
     Shader shader=m.shader;
     bool batch=shader==look.lit||shader==look.water||shader==look.leaves||shader==look.grass||shader==look.drops||shader==drift;
     m.enableInstancing=batch;
     void DrawPass(RenderTexture target,int pass){
      draws.SetRenderTarget(target);
      draws.ClearRenderTarget(true,true,Color.clear);
      if(shader==agx)draws.DrawProcedural(Matrix4x4.identity,m,pass,MeshTopology.Triangles,3);
      else draws.DrawMesh(quad,transform,m,0,pass);
      submitted++;
      if(batch){draws.DrawMeshInstanced(quad,0,m,pass,poses,2);submitted++;}
     }
     if(shader==step)DrawPass(wave,0);
     else if(shader==agx)for(int j=0;j<m.passCount;j++)DrawPass(single,j);
     else{
      DrawPass(single,0);
      if(multi.antiAliasing>1){
       if(m.HasProperty("_A2C")){
        Graphics.ExecuteCommandBuffer(draws);draws.Clear();
        m.SetFloat("_A2C",1);
       }
       DrawPass(multi,0);
      }
      if(m.shaderKeywords.Length==0){
       int shadow=m.FindPass("ShadowCaster"),z=m.FindPass("DepthOnly"),guide=m.FindPass("HVWaterSurfaceB2");
       if(shadow>=0)DrawPass(depth,shadow);
       if(z>=0)DrawPass(depth,z);
       if(guide>=0)DrawPass(single,guide);
      }
     }
     Graphics.ExecuteCommandBuffer(draws);draws.Clear();
     // Spread the cold driver work over loading frames, not the first camera turn.
     yield return null;
    }
    if(SystemInfo.supportsGraphicsFence){
     var fence=Graphics.CreateGraphicsFence(GraphicsFenceType.AsyncQueueSynchronisation,SynchronisationStageFlags.PixelProcessing);
     while(!fence.passed)yield return null;
    }
    Debug.Log($"[HV] Village loading draws complete. 11 shaders, {variants.Count} material variants, {submitted} submissions, {single.antiAliasing}x/{multi.antiAliasing}x.");
   }finally{
    foreach(var m in variants)Object.Destroy(m);
    RenderTexture.ReleaseTemporary(wave);RenderTexture.ReleaseTemporary(depth);
    RenderTexture.ReleaseTemporary(multi);RenderTexture.ReleaseTemporary(single);
   }
  }
 }
}
