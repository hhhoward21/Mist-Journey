using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
public sealed class TitleMenu : MonoBehaviour {
    [SerializeField] private Button startButton;
    [SerializeField] private string gameScene = "SampleScene";
    void Start() {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Screen.SetResolution(1600,900,false);
        DontDestroyOnLoad(gameObject.transform.root.gameObject);
        foreach (var canvas in gameObject.transform.root.GetComponentsInChildren<Canvas>()) canvas.enabled=false;
        StartCoroutine(Launch());
    }
    System.Collections.IEnumerator Launch(){
        yield return SceneManager.LoadSceneAsync(gameScene);
        for(int i=0;i<12;i++) yield return null;
        Record();
    }

    void Record(){StartCoroutine(RunTests());}
    System.Collections.IEnumerator RunTests(){
       var p=UnityEngine.Object.FindAnyObjectByType<AdventurePlayer>();
       var h=UnityEngine.Object.FindAnyObjectByType<AdventureHud>();
       object Get(string name)=>typeof(AdventurePlayer).GetField(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(p);
       void Log(string v)=>System.IO.File.AppendAllText("C:/Users/TUF/Documents/Codex/2026-12-12/new-chat/outputs/work/move6/tests.txt",v+"\n");
       var k=(Keyboard)InputSystem.AddDevice("Keyboard","GameTests");
       var m=(Mouse)InputSystem.AddDevice("Mouse","TestMouse");
       void Keys(params Key[] keys){k.MakeCurrent();InputSystem.QueueStateEvent(k,new KeyboardState(keys));}
       void Right(bool down){m.MakeCurrent();InputSystem.QueueStateEvent(m,new MouseState().WithButton(MouseButton.Right,down));}
       int active()=>(int)Get("active");
       int failed=0;
       void Check(bool good,string v){if(!good) failed++;Log((good?"PASS ":"FAIL ")+v);}
       Time.captureFramerate=30;
       int[] lengths={31,50,65,46,30,31};
       var numbers=new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4,Key.Digit5,Key.Digit6};
       for(int i=0;i<6;i++){
          Keys(Key.Tab);yield return null;Keys();yield return null;
          var start=p.transform.position;
          Keys(numbers[i]);yield return null;Keys();
          for(int j=0;j<lengths[i]*4+12;j++)yield return null;
          var delta=p.transform.position-start;
          bool moved=(i==0||i==1)?delta.z>5:(i==2||i==5)?delta.z < -3:delta.magnitude<.005f;
          Check(active()==i+4 && moved,"loop "+i+" active "+active()+" delta "+delta.ToString("F2"));
          if(i==1||i==2){
             for(int frame=0;frame<90 && p.transform.position.y<.16f;frame++)yield return null;
          }
          bool jump=(i==1||i==3||i==5);
          Keys(jump?Key.Space:Key.D);yield return null; Keys();
          bool interrupted=active()==-1,air=(bool)Get("jumping");
          for(int j=0;j<42;j++){yield return null;air|=(bool)Get("jumping");}
          Check(interrupted && (!jump||air) && p.GetComponent<CharacterController>().isGrounded,"interrupt "+i+" jumped "+air);
       }
       Keys(Key.Tab);yield return null;Keys();yield return null;
       Right(true);yield return null;Right(false);yield return null;
       Check(!p.SprintEnabled && !h.IsPanelOpen,"right while wheel open");
       var keys8=new[]{new[]{Key.W},new[]{Key.D},new[]{Key.S},new[]{Key.A},new[]{Key.W,Key.A},new[]{Key.W,Key.D},new[]{Key.S,Key.D},new[]{Key.S,Key.A}};
       for(int mode=0;mode<2;mode++){
          Right(true);yield return null;Right(false);yield return null;
          float target=mode==0?6.25f:3.8f;
          foreach(var keys in keys8){
             Keys(keys);
             for(int j=0;j<18;j++)yield return null;
             Vector2 v=(Vector2)Get("velocity");
             float diff=Mathf.Abs(Mathf.DeltaAngle(p.FacingDegrees,Mathf.Atan2(v.x,v.y)*Mathf.Rad2Deg));
             var mix=(AnimationMixerPlayable)Get("mixer");
             Check(Mathf.Abs(v.magnitude-target)<.01f&&diff<.05f&&mix.GetInputWeight(1)>.99f,string.Join("+",keys)+" speed "+v.magnitude.ToString("F2")+" yaw "+p.FacingDegrees);
          }
       }
       Keys();yield return null;
       Log("COMPLETE "+failed+" failures");
       Application.Quit();
    }
}