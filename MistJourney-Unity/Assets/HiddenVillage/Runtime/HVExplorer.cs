using UnityEngine;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using Input = HiddenVillage.HVPreviewInput;
#endif
using Newtonsoft.Json.Linq;

namespace HiddenVillage {
 // Test camera only. A first ground step requires loaded support, including after teleports.
 public sealed class HVExplorer:MonoBehaviour {
  HVWorldStreamer world;JArray sites;CharacterController body;
  float yaw,pitch,fall;Vector3 mouse;
  const float EyeHeight=1.62f;
  public bool Guided{get;private set;}
  public bool Walking=>body!=null&&body.enabled;
  public string Message{get;private set;}="";
  public Vector3 Anchor=>Walking?body.transform.position:transform.position;
  public void Begin(HVWorldStreamer stream,JArray pilots){
   world=stream;sites=pilots;
   var go=new GameObject("HV test capsule"){hideFlags=HideFlags.DontSave};
   body=go.AddComponent<CharacterController>();body.enabled=false;body.center=new Vector3(0,.9425f,0);
   body.radius=.36f;body.height=1.885f;body.stepOffset=.28f;body.skinWidth=.035f;body.minMoveDistance=0;
   var cam=GetComponent<Camera>();cam.nearClipPlane=.055f;cam.farClipPlane=4200;cam.fieldOfView=60;
  }
  public void End(){Guided=false;if(body){body.enabled=false;Destroy(body.gameObject);}body=null;world=null;sites=null;}
  static Vector3 Point(JToken p)=>new Vector3((float)p[0],(float)p[1],(float)p[2]);
  public void Pilot(int index){if(Guided||!body)return;var p=sites[index];Set(Point(p["eye"]),Point(p["target"]));}
  public void Route(int index){
   if(Guided||!body)return;
   float[] p=world.World.starts[index];var eye=new Vector3(p[0],p[1],p[2]);
   Set(eye,eye+Vector3.forward);
  }
  public void Guide(bool enabled){Guided=enabled;if(enabled&&body)body.enabled=false;}
  public void Aim(Vector3 p,Vector3 target,bool jump){
   if(!body)return;if((target-p).sqrMagnitude<.000001f)target=p+Vector3.forward;
   if(jump){Set(p,target);return;}
   transform.position=p;transform.LookAt(target,Vector3.up);
   yaw=transform.eulerAngles.y;pitch=Mathf.DeltaAngle(0,transform.eulerAngles.x);
  }
  void Set(Vector3 eye,Vector3 target){
   body.enabled=false;transform.position=eye;transform.LookAt(target,Vector3.up);
   yaw=transform.eulerAngles.y;pitch=Mathf.DeltaAngle(0,transform.eulerAngles.x);fall=0;
   world.Jumped();Message="飛行中。等待物理格就緒後可切換步行。";
  }
  public void Walk(){
   if(!body||Guided)return;
   if(Walking){body.enabled=false;Message="已切回自由飛行";return;}
   if(!world.ReadyAt(transform.position)){Message="物理格未就緒，仍維持飛行。";return;}
   int mask=(1<<8)|(1<<9)|(1<<10);
   if(!Physics.Raycast(transform.position+Vector3.up*.5f,Vector3.down,out var hit,12,mask,QueryTriggerInteraction.Ignore)||hit.normal.y<.65f){
    Message="下方 12 公尺內沒有合適的踏面，請下降或選擇路線起點。";return;
   }
   var feet=hit.point+Vector3.up*.05f;
   if(Physics.CheckCapsule(feet+Vector3.up*.36f,feet+Vector3.up*1.525f,.36f,mask,QueryTriggerInteraction.Ignore)){
    Message="站立空間有阻擋，保留原位置。";return;
   }
   body.transform.position=feet;body.enabled=true;fall=0;transform.position=feet+Vector3.up*EyeHeight;Message="步行中";
  }
#if ENABLE_LEGACY_INPUT_MANAGER || ENABLE_INPUT_SYSTEM
  static float Axis(KeyCode plus,KeyCode minus)=>(Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0);
  void Update(){
   if(!body||Guided)return;
   if(Input.GetKeyDown(KeyCode.F))Walk();
   if(Input.GetMouseButtonDown(1))mouse=Input.mousePosition;
   if(Input.GetMouseButton(1)){
    Vector3 d=Input.mousePosition-mouse;mouse=Input.mousePosition;
    pitch=Mathf.Clamp(pitch-d.y*.19f,-85,85);yaw+=d.x*.19f;transform.rotation=Quaternion.Euler(pitch,yaw,0);
   }
   float dt=Mathf.Min(.05f,Time.deltaTime);
   Vector3 dir=Vector3.ClampMagnitude(new Vector3(Axis(KeyCode.D,KeyCode.A),0,Axis(KeyCode.W,KeyCode.S)),1);
   bool fast=Input.GetKey(KeyCode.LeftShift);
   if(!Walking){
    transform.position+=(transform.rotation*dir+Vector3.up*Axis(KeyCode.E,KeyCode.Q))*dt*(fast?88f:16f);return;
   }
   if(!world.ReadyAt(Anchor)){Message="等待周圍碰撞資料，暫停步行";return;}
   Message="步行中";fall=body.isGrounded?-2:Mathf.Max(-40,fall-18*dt);
   body.Move((Quaternion.Euler(0,yaw,0)*dir*(fast?6:3.2f)+Vector3.up*fall)*dt);
   transform.position=body.transform.position+Vector3.up*EyeHeight;
  }
#endif
 }
}
