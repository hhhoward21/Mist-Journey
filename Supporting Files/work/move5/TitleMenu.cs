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
    void Record(){
var hud=UnityEngine.Object.FindAnyObjectByType<AdventureHud>();
var player=UnityEngine.Object.FindAnyObjectByType<AdventurePlayer>();
var dir="C:/Users/TUF/Documents/Codex/2026-12-12/new-chat/outputs/work/clip5";
System.IO.Directory.CreateDirectory(dir);
void Drive(string keys){
var type=typeof(AdventureHud);
type.GetProperty("RightHeld").SetValue(hud,keys.Contains("D"));
type.GetProperty("LeftHeld").SetValue(hud,keys.Contains("A"));
type.GetProperty("BackHeld").SetValue(hud,keys.Contains("S"));
type.GetProperty("RunHeld").SetValue(hud,keys.Contains("W"));
}
System.Collections.IEnumerator Film(){
 int old=UnityEngine.Time.captureFramerate; int count=0;
 try{
 UnityEngine.Time.captureFramerate=30;
 var end=new UnityEngine.WaitForEndOfFrame();
 yield return null;
 string[] parts={"W","D","S","A","WA","SD"};
 for(int i=0;i<parts.Length;i++){
 var start=player.transform.position;
 for(int f=0;f<54;++f){
 bool move=(i>0||f>=6)&&(i<5||f<39);
 Drive(move?parts[i]:"");
 yield return null;
 yield return end;
 var pic=UnityEngine.ScreenCapture.CaptureScreenshotAsTexture();
 System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,count.ToString("D4")+".jpg"),UnityEngine.ImageConversion.EncodeToJPG(pic,97)); UnityEngine.Object.Destroy(pic);
 count++;
 if(f==24){
 var mix=(AnimationMixerPlayable)typeof(AdventurePlayer).GetField("mixer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(player);
 System.IO.File.AppendAllText(dir+"/angles.txt",parts[i]+" yaw="+player.FacingDegrees+" run weight="+mix.GetInputWeight(1).ToString("F3")+"\n");
 }
 }
 System.IO.File.AppendAllText(dir+"/report.txt",parts[i]+" "+count+" "+(player.transform.position-start).ToString("F4")+"\n");
 }
 }finally{UnityEngine.Time.captureFramerate=30;Drive("");}
yield return null;
string[] keys2={"A","W","S","D","AS","WD","AW","SD","AD","WS"};
foreach(string keys in keys2){
 Drive(keys);
 for(int t=0;t<30;t++) yield return null;
 var b=player.transform.position;
 for(int t=0;t<20;t++) yield return null;
 var dist=(player.transform.position-b);
 var mix=(AnimationMixerPlayable)typeof(AdventurePlayer).GetField("mixer",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(player);
 System.IO.File.AppendAllText(dir+"/tests.txt",keys+" yaw="+player.FacingDegrees+" run="+mix.GetInputWeight(1).ToString("F3")+" displacement="+dist.ToString("F4")+"\n");
}
Application.Quit();
}
hud.StartCoroutine(Film());

    }
}