using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HiddenVillage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Standalone acceptance uses the same input, menus and rendering as the normal game.
// Nothing is scheduled on an ordinary launch. A missing continuation never starts a game.
public sealed partial class AdventureHud
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void VerifyContinuation()
    {
        if (JourneySave.ReviewRoot == null) return;
        var host = new GameObject("Isolated release check");
        DontDestroyOnLoad(host);
        host.AddComponent<Review>().StartCoroutine(new ReviewRun().Run());
    }

    sealed class Review : MonoBehaviour { }

    sealed class ReviewRun
    {
        static string PathFor(string name) => Path.Combine(JourneySave.ReviewRoot, name);
        static void Record(string line) => File.AppendAllText(PathFor("live.log"), $"{Time.realtimeSinceStartup:F3} {line}\n");
        static void Check(bool ok, string error)
        {
            if (!ok) throw new InvalidOperationException(error);
        }
        AdventureHud ui;
        Keyboard pad;
        Font face;
        readonly HashSet<char> seen = new();
        int checkedLabels, branches, talks, lines;
        string failure;
        void Messages(string line, string stack, LogType type)
        {
            if (type != LogType.Log) failure = type + " " + line + " " + stack;
            if (line.StartsWith("[HV] Village loading draws")) Record(line);
        }
        public IEnumerator Run()
        {
            var work = new Stack<IEnumerator>();
            work.Push(Verify());
            Application.logMessageReceived += Messages;
            double until = Time.realtimeSinceStartupAsDouble + 780;
            while (work.Count != 0 && failure == null)
            {
                object next;
                try
                {
                    Check(Time.realtimeSinceStartupAsDouble < until, "Timeout");
                    Check(AudioListener.volume == 0, "Audio enabled");
                    var part = work.Peek();
                    if (!part.MoveNext()) { work.Pop(); continue; }
                    next = part.Current;
                    if (next is IEnumerator nested) { work.Push(nested); continue; }
                }
                catch (Exception e) { failure = e.ToString(); break; }
                yield return next;
            }
            Application.logMessageReceived -= Messages;
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            if (failure != null) Record("FAIL " + failure);
            else Record($"PASS talks={talks} choices={branches} spoken={lines} checkedTexts={checkedLabels} glyphs={seen.Count} missing=0 truncated=0 muted=true only=ScratchSaves");
            if (!Application.isEditor) Application.Quit(failure == null ? 0 : 1);
        }
        void Glyphs(string value)
        {
            foreach (char c in value)
                if (!char.IsWhiteSpace(c) && seen.Add(c))
                    Check(c != '□' && c != '�' && face.HasCharacter(c), $"missing U+{(int)c:X4} {c}");
        }
        void LabelCheck(Text label)
        {
            if (!label || !label.isActiveAndEnabled || string.IsNullOrEmpty(label.text)) return;
            Check(label.font == face, "wrong face " + label.text);
            Glyphs(label.text);
            if (label.verticalOverflow == VerticalWrapMode.Truncate && !label.text.Contains("<"))
            {
                Check(label.cachedTextGenerator.characterCountVisible >= label.text.Length, "truncated " + label.text);
            }
            checkedLabels++;
        }
        IEnumerator Capture(string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (var label in FindObjectsByType<Text>()) LabelCheck(label);
            Check(Screen.width == 1600 && Screen.height == 900, $"resolution {Screen.width}x{Screen.height}");
            // Synchronous end-of-frame capture also works in an unfocused standalone player.
            yield return new WaitForEndOfFrame();
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            try
            {
                frame.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                File.WriteAllBytes(PathFor(name + ".png"), frame.EncodeToPNG());
            }
            finally { Destroy(frame); }
            Record($"shot {name} 1600x900");
            yield return null;
            yield return null;
        }
        static Button ButtonNamed(string title) => FindObjectsByType<Button>()
            .First(b => b.interactable && b.GetComponentInChildren<Text>()?.text == title);
        IEnumerator KeyPress(Key key)
        {
            foreach (var value in new[] { new KeyboardState(key), new KeyboardState() })
            {
                bool done = false;
                void Apply()
                {
                    if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                    InputSystem.onAfterUpdate -= Apply;
                    InputState.Change(pad, value, InputUpdateType.Dynamic);
                    pad.MakeCurrent();
                    done = true;
                }
                InputSystem.onAfterUpdate += Apply;
                while (!done) yield return null;
            }
        }
        IEnumerator Open(Key key, string name)
        {
            yield return KeyPress(key);
            Check(ui.IsPanelOpen && !ui.hud.gameObject.activeInHierarchy, "HUD visible behind " + name);
            yield return Capture(name);
        }
        void Hover(int id, bool enter)
        {
            var pointer = new PointerEventData(EventSystem.current);
            var icon = ui.fullStops[id];
            if (enter)
            {
                ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Check(ui.tooltip.gameObject.activeInHierarchy && ui.waypointLabel.text == waypoints[id].name &&
                    icon.GetChild(0).gameObject.activeSelf && icon.GetChild(1).localScale.x > 1, "pin " + id);
            }
            else ExecuteEvents.Execute(icon.gameObject, pointer, ExecuteEvents.pointerExitHandler);
        }
        IEnumerator Atlas()
        {
            yield return KeyPress(Key.M);
            Check(ui.fullStops.Length == 40 && !ui.hud.gameObject.activeInHierarchy && ui.map.gameObject.activeInHierarchy, "Map");
            float smallest = float.MaxValue;
            for (int i = 0; i < 40; i++)
            {
                var hit = ui.fullStops[i];
                for (int j = 0; j < i; j++) smallest = Mathf.Min(smallest,Vector3.Distance(hit.position, ui.fullStops[j].position));
                Hover(i,true);Glyphs(ui.waypointLabel.text);Hover(i,false);
            }
            Check(smallest >= 24.9f,"Map spacing " + smallest);
            Record($"40/40 Traditional Chinese hover targets nearest={smallest:F3}px normal={ui.fullStops[0].GetChild(1).GetComponent<RectTransform>().rect.width*ui.map.GetComponentInParent<Canvas>().scaleFactor:F2}px");
            Hover(2,true);
            yield return Capture("VillageMap");
            Hover(2,false);
            yield return KeyPress(Key.Escape);
        }
        IEnumerator Travel(int id)
        {
            yield return KeyPress(Key.M);
            Hover(id,true);
            ui.fullStops[id].GetComponent<Button>().onClick.Invoke();
            Check(ui.playingFilm, "no travel");
            yield return Capture("Travel" + id);
            while (ui.playingFilm) yield return null;
            float delta = Vector3.Distance(ui.motor.transform.position, waypoints[id].feet);
            Check(delta < 6.3f, "teleport failed " + id);
            Record($"teleport {id} {waypoints[id].name} landed={ui.motor.transform.position:F3} offset={delta:F2}m");
            if (id != 2) yield return Capture("Arrival" + id);
        }
        IEnumerator Visit(int index,bool early = false)
        {
            var talk = ui.story.talks[index];
            if (index < Lake)
            {
                var npc = AdventurePlayer.residents[talk.resident];
                Check(npc.model == talk.model,"misbound " + talk.model);
                bool arrived = false;
                ui.playingFilm = true;
                yield return ui.motor.TravelTo(npc.feet + Quaternion.Euler(0,npc.yaw,0)*Vector3.forward*1.81f, npc.yaw+180, ok => arrived=ok);
                ui.playingFilm = false;
                Check(arrived,"no ground " + talk.model);
                double limit = Time.realtimeSinceStartupAsDouble + 20;
                while (ui.NearbyResident()!=index || !ui.interactPrompt.gameObject.activeInHierarchy)
                {
                    Check(Time.realtimeSinceStartupAsDouble < limit,"F not available " + talk.model);
                    yield return null;
                }
                if (index == 0) yield return Capture("TalkPrompt");
                yield return KeyPress(Key.F);
            }
            else
            {
                double limit = Time.realtimeSinceStartupAsDouble + 10;
                while (!ui.InDialogue)
                {
                    Check(Time.realtimeSinceStartupAsDouble < limit, "lake did not start");
                    yield return null;
                }
            }
            Check(ui.speaking==index && ui.guest.texture && ui.hero.texture, "speaker " + talk.model);
            Record($"begin {talk.name} {talk.model} F={index<Lake} early={early} visits={ui.visits}");
            int choice = 0, spoken = 0, before=ui.visits;
            string last = "";
            while (ui.dialogue.gameObject.activeSelf)
            {
                if (ui.replies && ui.replies.gameObject.activeSelf)
                {
                    Check(choice<3 && ui.speech.text==last && ui.heroName.color==Gold && ui.guestName.color!=Gold, "lost context " + talk.model);
                    foreach (var prompt in ui.prompts) LabelCheck(prompt);
                    if (choice==0)
                    {
                        yield return KeyPress(Key.DownArrow);
                        Check(ui.replyFocus==1,"no reply focus");
                        yield return Capture("Choices" + talk.model);
                    }
                    Record($"option {choice+1} {ui.prompts[choice].text} context={last}");
                    yield return KeyPress(new[]{Key.Digit1,Key.Digit2,Key.Digit3}[choice]);
                    Check(!ui.replies.gameObject.activeSelf && ui.conversation[0].text==talk.answers[choice].prompt,"incorrect response");
                    branches++;choice++;
                    continue;
                }
                Check(spoken<60,"stuck text");
                var line=ui.conversation[ui.lineIndex];
                if (ui.revealed<line.text.Length) yield return KeyPress(Key.Space);
                Check(ui.speech.text==line.text,"incomplete utterance "+line.text);
                if (early) Check(ui.speech.text==ui.story.early,"missing early gate");
                LabelCheck(ui.speech);LabelCheck(ui.guestName);LabelCheck(ui.heroName);
                Check((ui.heroName.color==Gold)!=(ui.guestName.color==Gold),"speaker highlight");
                last=line.text;
                Record($"  {(line.speaker==Speaker.Hero?"亞倫":talk.name)} {last}");
                if (spoken==0)
                {
                    yield return Capture(early?"ChiefEarly":"Dialogue"+talk.model);
                    if (index==0)
                    {
                        yield return KeyPress(Key.Escape);
                        yield return Capture("SkipPrompt");
                        yield return KeyPress(Key.Escape);
                    }
                }
                spoken++;lines++;
                yield return KeyPress(Key.Space);
            }
            if (early)Check(ui.visits==before && spoken==1,"premature chief");
            else
            {
                Check((ui.visits&(1<<index))!=0 && choice==talk.answers.Length,"missing visit or choice");
                Check(spoken==talk.lines.Length+talk.answers.Sum(a=>a.reply.Length+1),"line count " + talk.name);
                talks++;
            }
            Record($"end {talk.model} spoken={spoken} choices={choice} visits={ui.visits} next={ui.nextVisit}");
        }
        IEnumerator Landscape()
        {
            var motor=ui.motor;
            var cam=motor.GameCamera;
            var world=HVWorldStreamer.Active;
            var sky=HVAtmosphere.Active;
            var scope=cam.GetComponent<HVPreviewScope>();
            var body=motor.GetComponent<CharacterController>();
            var anchor=world.GameplayAnchor;
            ui.playingFilm=true;
            ui.gameplay.gameObject.SetActive(false);
            motor.enabled=false;body.enabled=false;
            foreach (var v in new (string name,Vector3 root,Vector3 eye,float yaw,float pitch)[] {
                ("4_1",new(-535.9883f,3.3414f,-214.4202f),new(-541.27f,6.14f,-215.88f),74.52f,16.68f),
                ("TravelCanal",new(-599.391f,2.795f,-224.173f),new(-604.66f,5.6f,-225.67f),74.15f,16.68f),
                ("Continue",new(-593.81f,2.585f,-224f),new(-593.11f,4.91f,-227.52f),349f,23f),
                ("Map4_-4",new(-579.042f,-.2f,447.97f),new(-575.26f,4.25f,451.94f),223.63f,16.68f),
                ("6_1",new(-831.736f,3.332f,-191.635f),new(-837.01f,6.13f,-193.11f),74.43f,16.68f),
                ("6_1Canopy",new(-831.736f,3.332f,-191.635f),new(-829.8f,5.1f,-189.8f),51.7f,-28f)})
            {
                Vector3 root=v.root;
                world.GameplayAnchor=()=>root;
                motor.transform.position=root;
                motor.LookOverLake(v.yaw);
                cam.transform.SetPositionAndRotation(v.eye,Quaternion.Euler(v.pitch,v.yaw,0));
                world.Jumped();
                foreach(var quality in new[]{HVPreviewScope.Profile.Balanced,HVPreviewScope.Profile.High})
                {
                    scope.SetQuality(quality,false);
                    int stable=0;
                    double until=Time.realtimeSinceStartupAsDouble+210;
                    while(stable<42)
                    {
                        yield return null;
                        Check(world.Running && Time.realtimeSinceStartupAsDouble<until,"stream "+v.name+" "+world.State+" "+world.RecentIssue);
                        bool ready=world.Settled;
#if UNITY_EDITOR
                        ready&=!UnityEditor.ShaderUtil.anythingCompiling;
#endif
                        stable=ready?stable+1:0;
                    }
                    if (Physics.Raycast(v.root+Vector3.up*1.2f,Vector3.down,out var hit,4,1792,QueryTriggerInteraction.Ignore))
                        motor.transform.position=hit.point+Vector3.up*.025f;
                    Vector3 feet=motor.transform.position;
                    Shader.SetGlobalVector("_HV_AaronFoot",new Vector4(feet.x,feet.y,feet.z,1));
                    Shader.SetGlobalVector("_HV_AaronTrail",new Vector4(feet.x,feet.y,feet.z,1));
                    var times=new double[120];
                    double prev=Time.realtimeSinceStartupAsDouble;
                    for(int j=0;j<times.Length;j++)
                    {
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        times[j]=(now-prev)*1000;prev=now;
                    }
                    string name=quality+v.name;
                    var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                    Check(Vector3.Distance(cam.transform.position,v.eye)<.001f,"camera moved");
                    Record($"view {name} eye={v.eye:F3} yaw={v.yaw:F2} pitch={v.pitch:F2} feet={feet:F3} foot={Shader.GetGlobalVector("_HV_AaronFoot"):F3} frames=120 fps={1000/times.Average():F2} low={1000/times.OrderByDescending(d=>d).Take(2).Average():F2} maxMs={times.Max():F2} renderScale={pipeline.renderScale:F2} MSAA={pipeline.msaaSampleCount} missing={world.Missing} {sky.Status.Replace("\n"," ")}");
                    yield return Capture(name);
                }
            }
            world.GameplayAnchor=anchor;
            scope.SetQuality(HVPreviewScope.Profile.Balanced,false);
            // The test ends here. Never persist the camera survey in the continued slot.
            ui.exploring=false;
        }
        IEnumerator Verify()
        {
            Record($"platform={Application.platform} unity={Application.unityVersion} GPU={SystemInfo.graphicsDeviceName} graphics={SystemInfo.graphicsDeviceType} api={SystemInfo.graphicsShaderLevel} mute={AudioListener.volume} size={Screen.width}x{Screen.height} data={Application.dataPath}");
            Application.runInBackground=true;
            Check(JourneySave.HasSaves(),"No saved journey");
            var old=JourneySave.Read(0);
            Check(old!=null && old.village, "Need a saved village");
            Record($"Continue ScratchSaves player={old.player:F3} items={string.Join(",",old.items)} visits={old.visits}");
            face=TitleMenu.VillageFont;
            Check(face && face.dynamic, "font");
            Glyphs(File.ReadAllText(PathFor("characters.txt")));
            Record($"Embedded TC font {face.name}, unique glyphs={seen.Count}, missing=0");
            yield return new WaitForSecondsRealtime(.7f);
            yield return Capture("Title");
            ButtonNamed("點擊進入").onClick.Invoke();
            yield return Capture("SaveMenu");
            ButtonNamed("繼續旅程").onClick.Invoke();
            while (!(ui=FindAnyObjectByType<AdventureHud>())) yield return null;
            double start=Time.realtimeSinceStartupAsDouble;
            while (!ui.exploring)
            {
                Check(Time.realtimeSinceStartupAsDouble-start<228 && !ui.InDialogue,"did not resume");
                yield return null;
            }
            Check(ui.visits==old.visits && ui.collected.SequenceEqual(old.items),"legacy inventory");
            Check(ItemLabel("Jade Shard")=="翠玉碎片" && ItemLabel("Amber Shard")=="琥珀碎片","legacy names");
            Check(ui.story.talks.Length==10 && ui.story.talks.Take(9).Select(t=>t.resident).Distinct().Count()==9, "residents");
            Record($"resume {ui.motor.transform.position:F3} visits={ui.visits} inventory={ui.bagSummary.text} legacy={ItemLabel("Amber Shard")} models=9/9 data={HVWorldStreamer.WorldPath()}");
            pad=InputSystem.AddDevice<Keyboard>("Village acceptance");
            pad.MakeCurrent();
            yield return Capture("Resume");
#if UNITY_EDITOR
            if (Path.GetFileName(JourneySave.ReviewRoot).StartsWith("Run3B-Grass"))
            {
                yield return Landscape();
                yield break;
            }
#endif
            yield return Open(Key.B,"Bag");
            Check(ui.bagSummary.text.Contains("翠玉碎片"),"Jade Shard unavailable");
            yield return KeyPress(Key.Escape);
            yield return Atlas();
            yield return Open(Key.Tab,"ActionWheel");
            yield return KeyPress(Key.Escape);
            yield return Open(Key.F1,"Settings");
            ButtonNamed("操作說明").onClick.Invoke();
            yield return Capture("Controls");
            ButtonNamed("返回設定").onClick.Invoke();
            ButtonNamed("儲存與讀取").onClick.Invoke();
            yield return Capture("SaveSlots");
            yield return KeyPress(Key.Escape);
            yield return KeyPress(Key.Escape);
            yield return Travel(24);
            yield return new WaitForSecondsRealtime(2.6f);
            Check(!ui.coordinates.gameObject.activeInHierarchy && ui.hud.gameObject.activeInHierarchy,"debug coordinates");
            ui.hintUntil=Time.unscaledTime+7;
            yield return Capture("MarketHud");
            yield return KeyPress(Key.F7);
            yield return KeyPress(Key.F8);
            Check(HVPreviewScope.TravelSpeed==3 && HVPreviewScope.Quality==HVPreviewScope.Profile.High,"F7 F8");
            yield return Capture("Quality");
            yield return KeyPress(Key.F7);
            yield return KeyPress(Key.F7);
            yield return KeyPress(Key.F8);
            yield return KeyPress(Key.F8);
            Check(HVPreviewScope.TravelSpeed==1 && HVPreviewScope.Quality==HVPreviewScope.Profile.Balanced,"reset F7 F8");
            yield return Capture("QualityBalanced");
            // The real save was restored and checked first. Replay only the visit flags in memory.
            ui.visits=0;ui.SetObjective();ui.SetDusk(0);
            Record("Isolated story replay sets just the scratch visit flags to 0");
            yield return Visit(Chief,true);
            for(int id=0;id<=Chief;id++)yield return Visit(id);
            Check(ui.nextVisit==Lake,"lake objective");
            yield return new WaitForSecondsRealtime(6.3f);
            Check(Shader.GetGlobalFloat("_HV_Dusk")>.99f,"dusk");
            yield return Capture("ReturnLake");
            yield return Travel(2);
            yield return Visit(Lake);
            yield return new WaitForSecondsRealtime(7.2f);
            yield return Capture("Epilogue");
            while(ui.playingFilm)yield return null;
            var reloaded=JourneySave.Read(0);
            Check(reloaded.visits==1023 && reloaded.items.SequenceEqual(old.items) && branches==24 && talks==10,"reloaded quest");
            Record($"Scratch reload visits={reloaded.visits} items={string.Join(",",reloaded.items)} ending complete");
            yield return Landscape();
        }
    }
}
