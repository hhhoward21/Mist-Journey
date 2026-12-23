using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HiddenVillage.EditorTools {
 // Unity's build pipeline copies the runtime payload without importing 4,179 models
 // into the AssetDatabase. Archives, Blender sources and verification scenes stay out.
 public sealed class HVWorldBuild : BuildPlayerProcessor {
  public override void PrepareForBuild(BuildPlayerContext context){
   var options=context.BuildPlayerOptions;
   if(options.scenes==null||Array.IndexOf(options.scenes,"Assets/Scenes/SampleScene.unity")<0)return;
   string root=Path.GetFullPath(Path.Combine(Application.dataPath,"..","HV_Assembled"));
   try {
     ValidatePayload(root);
     foreach(string folder in new[]{"B3","E1","E2","E3_Binary","Textures","WeatherTiles"})
      context.AddAdditionalPathToStreamingAssets(Path.Combine(root,folder),"HV_Assembled/"+folder);
     foreach(string file in new[]{"Verification.json","Dependency_Manifest.json","Resolved_Models.json"})
      context.AddAdditionalPathToStreamingAssets(Path.Combine(root,file),"HV_Assembled/"+file);
     Debug.Log("[HV] Added validated village cells and runtime data to StreamingAssets.");
   }catch(Exception e){throw new BuildFailedException("Hidden Village packaging stopped. "+e.Message);}
  }

  // The editor audit and PrepareForBuild use the same strict checks, without building a player.
  public static void ValidatePayload(string root){
     var bundle=new HVBundle(root,true);
    var catalog=new HVLandmarkAndWaterManager(bundle);
    var surface=Resources.Load<TextAsset>("HVSurfaceIndex");
    if(!Resources.Load<TextAsset>("HVBiomes")||!surface||!Resources.Load<TextAsset>("HVWater")||!Resources.Load<TextAsset>("HVWaterChannels")||!Resources.Load<TextAsset>("HVSceneLight")||
       !Resources.Load<Texture2D>("VillageSky"))throw new InvalidDataException("Village runtime resources are incomplete.");
    var bindings=new HVSurfaceIndex(surface.text);
    bindings.Verify(bundle);
    string village=Path.Combine(Application.dataPath,"HiddenVillage");
    var lut=Resources.Load<TextAsset>("HVAgX");
    if(!lut||lut.dataSize!=57*57*57*8||HVIO.Hash(lut.bytes)!="cf08465c25a50199e641538f902c2fce8f852cf643107dd7544392b2c6d18131")
     throw new InvalidDataException("Invalid AgX display transform.");
    if(HVIO.FileHash(Path.Combine(village,"Shaders","HVSourceFinishes.hlsl"))!=bindings.finishHash)
     throw new InvalidDataException("Finish graph checksum mismatch.");
    if(HVIO.FileHash(Path.Combine(village,"Shaders","HVWaterInputs.hlsl"))!=bindings.waterInputHash)
     throw new InvalidDataException("Water material graph checksum mismatch.");
    var renderer=AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/HiddenVillage/Settings/HV_Renderer.asset");
    if(!renderer||!renderer.rendererFeatures.Exists(feature=>feature is HVAgXFeature view&&view.isActive&&view.display))
     throw new InvalidDataException("AgX is absent from the village renderer.");
    void CheckGround(string id,string source){
     var imported=Resources.Load<Texture2D>(id);
     var file=Path.Combine(Application.dataPath,"HiddenVillage","Resources",id+".png");
     if(!imported||imported.width!=4096||imported.height!=4096||
        HVIO.FileHash(file)!=(string)bundle.inventory["images"][source]["sha256"])
      throw new InvalidDataException("Invalid shared ground texture "+id);
    }
    CheckGround("HVGroundColor","A|CampusGround_Albedo.png");
    CheckGround("HVGroundRoad","A|RoadSoilCoverage.png");
    CheckGround("HVGroundTracks","A|RoadWheelTracks.png");
    CheckGround("HVGroundClearance","A|GrassMask_Clearance.png");
    if(catalog.tiles.Count!=195||catalog.routeNames.Count!=44)
     throw new InvalidDataException("Invalid world cell or route catalogue.");
    HVRainMap.ValidatePayload(root);
    var botany=Newtonsoft.Json.Linq.JObject.Parse(Resources.Load<TextAsset>("HVBiomes").text);
    if(((Newtonsoft.Json.Linq.JObject)botany["Canopy"]).Count!=91||
       ((Newtonsoft.Json.Linq.JObject)botany["Understory"]).Count!=42||
       ((Newtonsoft.Json.Linq.JObject)botany["quality"]).Count!=8)
     throw new InvalidDataException("Incomplete HVBiomes runtime profiles.");
     void Require<T>(string folder,params string[] names) where T:UnityEngine.Object{
      foreach(string name in names)if(!Resources.Load<T>(folder.Length==0?name:folder+"/"+name))
       throw new InvalidDataException("Missing or invalid resource "+folder+"/"+name);
     }
     Require<GameObject>("WaterVFX","DropSplash");
     var splash=Resources.Load<GameObject>("WaterVFX/DropSplash");
     if(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(splash)) is not ModelImporter {isReadable:true})
      throw new InvalidDataException("DropSplash must be readable by the player particle system.");
     Require<Texture2D>("WaterVFX","ImpactSplashParticle","RippleAlbedo","RippleNormal","SplashAlbedo",
      "SplashDropAlbedo","SplashDropNormal","SplashNormal","SplatAlbedo","SplatNormal","WaterDropParticle",
      "WaterMistSoftParticle","WaterRippleEdgeParticle");
     Require<Shader>("","HVWaterParticles","HVWaterStep");
     Require<Shader>("Stonework","Drift");
     Require<TextAsset>("Stonework","Riverside");
     Require<Mesh>("Stonework","Scans");
     Require<Texture2D>("Stonework","DustMote","wispySmoke");
     foreach(string scan in new[]{"Boulder","Cliff","MossA","MossB"})
      Require<Texture2D>("Stonework",scan,scan+"Normal",scan+"Rough");
     Require<AudioClip>("Journey/Water","Dive","Falls","Stream","Wade1","Wade2","Wade3","Wade4","Wade5","Wade6");
     Require<TextAsset>("Journey/Water","Waterways");
     Require<TextAsset>("","HVBankMeadow");
     Require<Font>("Journey","VillageSerif");
     Require<TextAsset>("Journey","Introductions");
     Require<Shader>("Journey","Traveller");
  }

  [MenuItem("Hidden Village/Build Windows game")]
  public static void BuildWindows(){
   string location=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Builds","MistJourney-HiddenVillage-3B","MistJourney.exe"));
   Directory.CreateDirectory(Path.GetDirectoryName(location));
   var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
    scenes=new[]{"Assets/Scenes/TitleScreen.unity","Assets/Scenes/SampleScene.unity"},
    locationPathName=location,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None
   });
   if(result.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Hidden Village player build failed.");
   Debug.Log($"[HV] BuildResult.{result.summary.result} errors={result.summary.totalErrors} warnings={result.summary.totalWarnings} bytes={result.summary.totalSize} at {location}");
  }
 }
}
