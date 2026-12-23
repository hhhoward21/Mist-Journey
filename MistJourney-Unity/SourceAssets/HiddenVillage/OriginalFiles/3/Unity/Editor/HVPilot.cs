// Optional, self-contained editor preview for the glTF subset emitted by b3_compact.py.
// Import outside Assets. Meshes and textures live in memory for inspection only.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using U = UnityEngine.Object;
#pragma warning disable 0649
static class HVPilot {
 [Serializable] class Slice { public int byteOffset, byteStride, byteLength; }
 [Serializable] class Acc { public int bufferView, componentType, count; public string type; public bool normalized; }
 [Serializable] class Att { public int POSITION,NORMAL,COLOR_0,TEXCOORD_0,TEXCOORD_1,TEXCOORD_2,TEXCOORD_3,TEXCOORD_4; }
 [Serializable] class Pr { public int indices,material; public Att attributes; }
 [Serializable] class Part { public Pr[] primitives; }
 [Serializable] class Pix { public string uri; }
 [Serializable] class Map { public int index; }
 [Serializable] class Pbr { public Map baseColorTexture; public float roughnessFactor; }
 [Serializable] class Mat { public string name,alphaMode; public float alphaCutoff; public Pbr pbrMetallicRoughness; }
 [Serializable] class G { public Slice[] bufferViews; public Acc[] accessors; public Part[] meshes; public Mat[] materials; public Pix[] images; }
 [Serializable] class Row { public string model,id; public float[] p,q,s,tint; }
 [Serializable] class Rows { public Row[] items; }
 class Group { public Mesh mesh; public Material[] mats; }
 static readonly List<U> temporary=new List<U>();
 static T Temp<T>(T x) where T:U {x.hideFlags=HideFlags.DontSave;temporary.Add(x);return x;}
 [MenuItem("Hidden Village/Clear B3 preview")]
 static void Clear(){for(int i=temporary.Count-1;i>=0;--i) if(temporary[i])U.DestroyImmediate(temporary[i]);temporary.Clear();}
 static Group Load(string path,Shader shader,Dictionary<string,Texture2D> pics){
  G g=JsonUtility.FromJson<G>(File.ReadAllText(path));byte[] b=File.ReadAllBytes(Path.ChangeExtension(path,".bin"));
  float F(int id,int i,int c=0){
   Acc a=g.accessors[id];Slice s=g.bufferViews[a.bufferView];int t=a.componentType;
   int n=a.type=="SCALAR"?1:a.type=="VEC2"?2:a.type=="VEC3"?3:4;
   int w=t==5126||t==5125?4:t==5123?2:1;
   int o=s.byteOffset+(s.byteStride>0?s.byteStride:n*w)*i+c*w;
   if(t==5126)return BitConverter.ToSingle(b,o);
   if(t==5125)return BitConverter.ToUInt32(b,o);
   if(t==5123)return BitConverter.ToUInt16(b,o)/(a.normalized?65535f:1f);
   if(t==5120)return Mathf.Max(-1,unchecked((sbyte)b[o])/127f);
   return b[o]/(a.normalized?255f:1f);
  }
  Pr[] pr=g.meshes[0].primitives;Att k=pr[0].attributes;int count=g.accessors[k.POSITION].count;
  Vector3 V(int a,int i){return new Vector3(-F(a,i),F(a,i,1),F(a,i,2));}
  Mesh m=Temp(new Mesh());m.name=Path.GetFileNameWithoutExtension(path);m.indexFormat=IndexFormat.UInt32;
  var v=new Vector3[count];var norm=new Vector3[count];var col=new Color[count];
  for(int i=0;i<count;i++){
   v[i]=V(k.POSITION,i);norm[i]=V(k.NORMAL,i).normalized;
   int a=k.COLOR_0;col[i]=new Color(F(a,i),F(a,i,1),F(a,i,2),F(a,i,3));
  }
  m.vertices=v;m.normals=norm;m.colors=col;
  int[] ids={k.TEXCOORD_0,k.TEXCOORD_1,k.TEXCOORD_2,k.TEXCOORD_3,k.TEXCOORD_4};
  for(int j=0;j<5;j++){int a=ids[j];var uv=new List<Vector2>(count);for(int i=0;i<count;i++){float y=F(a,i,1);uv.Add(new Vector2(F(a,i),j==0?1-y:y));}m.SetUVs(j,uv);}
  m.subMeshCount=pr.Length;var mats=new Material[pr.Length];
  for(int j=0;j<pr.Length;j++){
   int a=pr[j].indices;int[] tri=new int[g.accessors[a].count];
   for(int i=0;i<tri.Length;i+=3){tri[i]=(int)F(a,i);tri[i+1]=(int)F(a,i+2);tri[i+2]=(int)F(a,i+1);}
   m.SetTriangles(tri,j);Mat src=g.materials[pr[j].material];Material mat=mats[j]=Temp(new Material(shader));mat.name=src.name;
   mat.SetFloat("_Cutoff",src.alphaMode=="MASK"?src.alphaCutoff:0);
   mat.SetFloat("_Gloss",1-src.pbrMetallicRoughness.roughnessFactor);
   if(g.images!=null&&g.images.Length>0&&src.pbrMetallicRoughness.baseColorTexture!=null){
    string file=Path.Combine(Path.GetDirectoryName(path),g.images[src.pbrMetallicRoughness.baseColorTexture.index].uri);
    if(!pics.TryGetValue(file,out var tex)){tex=Temp(new Texture2D(2,2,TextureFormat.RGBA32,true));if(!tex.LoadImage(File.ReadAllBytes(file)))throw new IOException(file);pics[file]=tex;}
    mat.mainTexture=tex;
   }
  }
  m.RecalculateBounds();return new Group{mesh=m,mats=mats};
 }
 [MenuItem("Hidden Village/Inspect B3 slice")]
 static void Preview(){
  string json=EditorUtility.OpenFilePanel("Select a B3 Pilot JSON","", "json");if(string.IsNullOrEmpty(json))return;
  Shader shader=Shader.Find("HiddenVillage/B3Preview");
  if(!shader||GraphicsSettings.currentRenderPipeline!=null){EditorUtility.DisplayDialog("B3","This optional preview uses the Built-in Render Pipeline and B3Preview.shader.","OK");return;}
  var rows=JsonUtility.FromJson<Rows>(File.ReadAllText(json));if(rows.items==null||rows.items.Length==0)throw new InvalidDataException("Choose a Pilot/*.json file.");
  Clear();int level=EditorUtility.DisplayDialogComplex("Detail","Select a fixed model level","LOD0","LOD1","LOD2");
  var bank=new Dictionary<string,Group>();var pics=new Dictionary<string,Texture2D>();var root=Temp(new GameObject("B3 • "+Path.GetFileNameWithoutExtension(json)));
  try {
   foreach(var r in rows.items){
    if(!bank.TryGetValue(r.model,out Group a)){string path=Path.Combine(Path.GetDirectoryName(json),"..","Models",r.model+"_LOD"+level+".gltf");a=Load(path,shader,pics);bank[r.model]=a;}
    var o=Temp(new GameObject(r.id+" "+r.model));o.transform.SetParent(root.transform,false);
    o.transform.position=new Vector3(r.p[0],r.p[1],r.p[2]);o.transform.rotation=new Quaternion(r.q[0],r.q[1],r.q[2],r.q[3]);o.transform.localScale=new Vector3(r.s[0],r.s[1],r.s[2]);
    o.AddComponent<MeshFilter>().sharedMesh=a.mesh;var mr=o.AddComponent<MeshRenderer>();mr.sharedMaterials=a.mats;
    var block=new MaterialPropertyBlock();block.SetVector("_Tint",new Vector4(r.tint[0],r.tint[1],r.tint[2],1));mr.SetPropertyBlock(block);
   }
   Selection.activeGameObject=root;if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.FrameSelected();
   Debug.Log("B3 preview • "+bank.Count+" models, "+rows.items.Length+" placements. Inspect UV1–4 and remove preview before leaving the scene.");
  }catch{Clear();throw;}
 }
}
#pragma warning restore 0649
#endif
