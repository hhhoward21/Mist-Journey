using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Experimental.Rendering;
namespace HiddenVillage {
 // Applied once to the main village camera. Reflection buffers remain in scene-linear space.
 public sealed class HVAgXFeature:ScriptableRendererFeature {
  public Shader display;
  #if UNITY_EDITOR
  public static Vector2Int SourceSize,DisplaySize;
  public static int ColorSamples,GuideSamples,LastDisplayPass;
  #endif
  Texture3D lut;Material material;ViewPass pass;
  sealed class ViewPass:ScriptableRenderPass {
   public Material view;public float sharpness;
   sealed class Upscale {public TextureHandle input;public Material material;public Vector2 source,target;public int pass;public float amount;}
   sealed class Surface {public RendererListHandle list;}
   sealed class Display {public TextureHandle input;public Material material;}
   static readonly ShaderTagId SurfaceTag=new ShaderTagId("HVWaterSurfaceB2");
   static readonly int Guide=Shader.PropertyToID("_HV_WaterGuide");
   public ViewPass(){
    renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;requiresIntermediateTexture=true;
    ConfigureInput(ScriptableRenderPassInput.Depth);
   }
   public override void RecordRenderGraph(RenderGraph graph,ContextContainer data){
    var resources=data.Get<UniversalResourceData>();
    if(resources.isActiveTargetBackBuffer||!view)return;
    var input=resources.activeColorTexture;
    var desc=graph.GetTextureDesc(input);desc.clearBuffer=false;desc.name="HV AgX view";
    #if UNITY_EDITOR
    ColorSamples=(int)desc.msaaSamples;
    SourceSize=new Vector2Int(desc.width,desc.height);
    #endif
    desc.msaaSamples=MSAASamples.None;desc.bindTextureMS=false;
    var output=graph.CreateTexture(desc);
    // Original WaterSurfaceB2 AOV. The guide records surface normals and distance, not the river bed.
    var rd=data.Get<UniversalRenderingData>();var cd=data.Get<UniversalCameraData>();
    var draw=RenderingUtils.CreateDrawingSettings(SurfaceTag,rd,cd,data.Get<UniversalLightData>(),SortingCriteria.CommonTransparent);
    var filter=new FilteringSettings(RenderQueueRange.transparent);
    desc.name="HV WaterSurfaceB2";desc.colorFormat=GraphicsFormat.R16G16B16A16_SFloat;
    desc.clearBuffer=true;desc.clearColor=Color.clear;
    desc.msaaSamples=graph.GetTextureDesc(resources.activeDepthTexture).msaaSamples;
    var mask=graph.CreateTexture(desc);
    #if UNITY_EDITOR
    GuideSamples=(int)desc.msaaSamples;
    #endif
    using(var builder=graph.AddRasterRenderPass<Surface>("HV WaterSurfaceB2",out var surface)){
     surface.list=graph.CreateRendererList(new RendererListParams(rd.cullResults,draw,filter));
     // A dry view must clear the previous water guide even when the renderer list is empty.
     builder.AllowPassCulling(false);
     builder.UseRendererList(surface.list);builder.UseTexture(resources.cameraDepthTexture);
     builder.SetRenderAttachment(mask,0,AccessFlags.Write);
     builder.SetRenderAttachmentDepth(resources.activeDepthTexture,AccessFlags.Read);
     builder.SetGlobalTextureAfterPass(mask,Guide);
     builder.SetRenderFunc(static (Surface s,RasterGraphContext c)=>c.cmd.DrawRendererList(s.list));
    }
    using(var builder=graph.AddRasterRenderPass<Display>("HV original mist, water and AgX",out var display)){
     display.input=input;display.material=view;
     builder.UseTexture(input);builder.UseGlobalTexture(Guide);builder.UseTexture(resources.cameraDepthTexture);
     builder.SetRenderAttachment(output,0,AccessFlags.Write);
     builder.SetRenderFunc(static (Display p,RasterGraphContext c)=>Blitter.BlitTexture(c.cmd,p.input,new Vector4(1,1,0,0),p.material,0));
    }
    // The renderer has no PostProcessData. Reconstruct the single AgX result at display size.
    desc=graph.GetTextureDesc(output);
    var source=new Vector2Int(desc.width,desc.height);
    var target=new Vector2Int(cd.camera.pixelWidth,cd.camera.pixelHeight);
    bool upscale=source.x<target.x||source.y<target.y;
    view.SetFloat("_HV_Upscaling",upscale?1:0);
    int last=upscale?(sharpness>0?2:1):0;
    for(int stage=1;stage<=last;stage++){
     desc.width=target.x;desc.height=target.y;desc.filterMode=FilterMode.Point;
     desc.name=stage==1?"HV EASU":"HV RCAS";
     using(var builder=graph.AddRasterRenderPass<Upscale>(desc.name,out var fsr)){
      fsr.material=view;fsr.pass=stage;fsr.amount=sharpness;
      fsr.input=output;fsr.source=source;fsr.target=target;
      builder.UseTexture(output);
      builder.AllowGlobalStateModification(true);
      output=graph.CreateTexture(desc);
      builder.SetRenderAttachment(output,0,AccessFlags.Write);
      builder.SetRenderFunc(static (Upscale p,RasterGraphContext c)=>{
       if(p.pass==1)FSRUtils.SetEasuConstants(c.cmd,p.source,p.source,p.target);
       else FSRUtils.SetRcasConstantsLinear(c.cmd,p.amount);
       Blitter.BlitTexture(c.cmd,p.input,new Vector4(1,1,0,0),p.material,p.pass);
      });
     }
    }
    #if UNITY_EDITOR
    LastDisplayPass=last;DisplaySize=new Vector2Int(desc.width,desc.height);
    #endif
    resources.cameraColor=output;
   }
  }
  public override void Create(){pass=new ViewPass();}
  public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data){
   var atmosphere=HVAtmosphere.Active;var camera=data.cameraData.camera;
   if(!atmosphere||!atmosphere.UsingLook||!camera||camera.gameObject!=atmosphere.gameObject)return;
   if(!material){
    var raw=Resources.Load<TextAsset>("HVAgX");
    HVIO.Check(display&&display.isSupported&&raw&&raw.dataSize==57*57*57*8,"Invalid AgX display transform");
    lut=new Texture3D(57,57,57,TextureFormat.RGBAHalf,false){name="HV AgX",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
    lut.SetPixelData(raw.bytes,0);lut.Apply(false,true);
    material=CoreUtils.CreateEngineMaterial(display);
    material.SetTexture("_AgX",lut);
   }
   material.SetFloat("_HV_ExposureEV",atmosphere.exposureEV);
   pass.sharpness=atmosphere.sharpness;
   pass.view=material;
   renderer.EnqueuePass(pass);
  }
  protected override void Dispose(bool disposing){
   CoreUtils.Destroy(material);CoreUtils.Destroy(lut);material=null;lut=null;
  }
 }
}
