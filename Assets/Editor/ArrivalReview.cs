using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

// Run in a graphics-enabled editor: -batchmode -executeMethod ArrivalReview.Run.
// Play mode needs its own frames, so this entry point exits the editor itself.
public static class ArrivalReview
{
    const string Pending = "Skyborne.ArrivalReview";
    const string Output = "Builds/QA/Arrival";
    const string FirstSubtitle = "Start from the beginning.";
    static readonly string[] NarrationStarts = {
        "Start from the beginning", "The beginning?", "Did anything strike", "No. Fifth missing",
        "It was just getting light","Morning. You're early.","Sorry. Is that a problem?","No, your room's ready.","I'd love a cup."
    };
    static SkyborneRide ride;
    static Keyboard keys;
    static Mouse mouse;
    static bool running;
    static double deadline;

    public static void Run()
    {
        Directory.CreateDirectory(Output);
        EditorSceneManager.OpenScene("Assets/Scenes/Skyborne.unity");
        SessionState.SetBool(Pending, true);
        Register();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Register()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        deadline = EditorApplication.timeSinceStartup + 245;
        EditorApplication.update -= StartWhenReady;
        EditorApplication.update += StartWhenReady;
    }

    static void StartWhenReady()
    {
        if (EditorApplication.timeSinceStartup > deadline) { Stop(1, "Play mode or review timed out."); return; }
        if (running || !EditorApplication.isPlaying) return;
        ride = Object.FindAnyObjectByType<SkyborneRide>();
        if (!ride || ride.ArrivalStage == null) return;
        running = true;
        Application.runInBackground = true;
        // Keep the project's real input settings asset untouched.
        var settings = Object.Instantiate(InputSystem.settings);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        keys = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        ride.StartCoroutine(RunChecked());
    }

    static IEnumerator RunChecked()
    {
        // Unity schedules nested coroutines separately. Walk them here so any
        // failed assertion or capture reliably becomes a nonzero process exit.
        var steps = new Stack<IEnumerator>();
        bool capture = Array.IndexOf(Environment.GetCommandLineArgs(), "-recordRoadOpening") >= 0;
        steps.Push(capture ? RecordRoad() : Review());
        while (steps.Count > 0)
        {
            object yielded;
            try
            {
                var step = steps.Peek();
                if (!step.MoveNext()) { steps.Pop(); continue; }
                yielded = step.Current;
                if (yielded is IEnumerator nested) { steps.Push(nested); continue; }
            }
            catch (Exception ex) { Stop(1, ex.ToString()); yield break; }
            yield return yielded;
        }
        Stop(0, capture ? "Captured the aerial opening." : "PASS: narrated drive into town, five drive lines and four hotel lines, player-controlled landing, notebook, skip/replay, cake transfer, all interviews, visible wiping gesture, gaze observation and all town leads.");
    }

    static void Stop(int code, string message)
    {
        SessionState.EraseBool(Pending);
        EditorApplication.update -= StartWhenReady;
        if (code == 0) Debug.Log("Arrival review | " + message);
        else Debug.LogError("Arrival review | " + message);
        EditorApplication.Exit(code);
    }

    static IEnumerator RecordRoad()
    {
        string folder=Environment.GetEnvironmentVariable("SKYBORNE_TAKE_DIR") ?? Path.Combine(Output,"RoadTake");
        Directory.CreateDirectory(folder);
        bool tour=Array.IndexOf(Environment.GetCommandLineArgs(),"-tourCabin")>=0;
        var camera=Camera.main;
        // A filter on the camera binds to the first ambience source instead of the mix.
        var originalListener=camera.GetComponent<AudioListener>();
        originalListener.enabled=false;
        var recorder=new GameObject("Interview mix");
        recorder.transform.SetParent(camera.transform,false);
        recorder.AddComponent<AudioListener>();
        var sound=recorder.AddComponent<RoadTakeAudio>();
        var target=RenderTexture.GetTemporary(1280,720,24);
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        var original=camera.targetTexture;
        var active=RenderTexture.active;
        double start=Time.realtimeSinceStartupAsDouble;
        int last=-1;
        var car=GameObject.Find("Detective's saloon").transform;
        var road=GameObject.Find("Road to Spindle Quay").transform;
        using var path=new StreamWriter(Path.Combine(folder,"motion.csv"));
        path.WriteLine("seconds,road,trail,height,pitch,yaw,roll,stage");
        sound.Begin(Path.Combine(folder,"mix.f32"));
        File.WriteAllText(Path.Combine(folder,"rate.txt"),AudioSettings.outputSampleRate.ToString());
        try
        {
            while(Time.realtimeSinceStartupAsDouble-start<(tour?39:57))
            {
                double elapsed=Time.realtimeSinceStartupAsDouble-start;
                Vector3 pos=camera.transform.position-car.position;
                Vector3 angles=camera.transform.eulerAngles;
                path.WriteLine(FormattableString.Invariant($"{elapsed:F6},{-road.localPosition.z:F6},{-pos.z:F6},{pos.y:F6},{angles.x:F6},{angles.y:F6},{angles.z:F6},{ride.ArrivalStage}"));
                int frame=(int)(elapsed*24);
                if(frame>last)
                {
                    if(last<24*40 && frame>=24*40) yield return Tap(Key.Enter);
                    // Editor-only preview of a player looking around the seated cabin.
                    var originalHead=camera.transform.localPosition;
                    var originalLook=camera.transform.localRotation;
                    if(tour && elapsed>=15)
                    {
                        if(last<15*24) yield return Tap(Key.H);
                        float t=(float)elapsed;
                        float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                        float yaw=14*Ease(16,19)+53*Ease(19,24)+113*Ease(24,29)-180*Ease(31,37);
                        float pitch=28*Ease(15,18)-12*Ease(19,22)+11*Ease(22,24)-6*Ease(24,28)-21*Ease(33,37);
                        camera.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
                        camera.transform.localPosition+=new Vector3(.32f,.106f,0)*(Ease(23,27)-Ease(33,36));
                    }
                    camera.targetTexture=target;
                    camera.Render();
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,1280,720),0,0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(folder,$"{frame:D5}.jpg"),image.EncodeToJPG(90));
                    camera.transform.localPosition=originalHead;
                    camera.transform.localRotation=originalLook;
                    camera.targetTexture=original;
                    RenderTexture.active=active;
                    last=frame;
                }
                yield return null;
            }
        }
        finally
        {
            sound.Finish();
            recorder.SetActive(false);
            Object.Destroy(recorder);
            originalListener.enabled=true;
            camera.targetTexture=original;
            RenderTexture.active=active;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }
    }

    static IEnumerator Review()
    {
        Check(ride.ArrivalStage == "Arrival", "First scene should open in the car.");
        var camera = Camera.main.transform;
        Vector3 ferryEye = camera.position;
        var car = GameObject.Find("Detective's saloon").transform;
        var head = car.Find("Detective portrait");
        Check(camera.position.y-car.position.y>12 && InFrame(car.position),"Start above the moving saloon.");
        Capture("drive-opening");
        var layout = Object.FindAnyObjectByType<ArrivalLayout>();
        var road = GameObject.Find("Road to Spindle Quay").transform;
        var start = road.position;
        var train = road.Find("ValleyExpress");
        Check(train && train.localPosition.x < -15 && road.Find("TrackBed"),"Train must approach from the left on the viaduct.");
        Check(road.Find("CutoffWoods").GetComponentsInChildren<MeshRenderer>().Length >= 10,"Missing woodland sections.");
        var hub=train.Find("Wheelset");
        Check(hub,"Missing rolling wheelsets.");
        Check(!layout.ferry.gameObject.activeInHierarchy, "Old ferry is visible.");
        var lines = new HashSet<AudioClip>(Resources.LoadAll<AudioClip>("Arrival/Narration"));
        lines.UnionWith(Resources.LoadAll<AudioClip>("Arrival/HotelVoice"));
        Check(lines.Count == NarrationStarts.Length, "Missing voice performance.");
        yield return SpokenBeat(0, lines);
        var narration = PlayingNarration(lines);
        var clipsHeard = new HashSet<AudioClip> { narration.clip };
        Capture("drive");
        yield return Tap(Key.H);
        Check(!HasText(FirstSubtitle), "The subtitle failed to hide.");
        Check(narration.isPlaying, "Folding the notebook interrupted the voice.");
        Capture("drive-clean");
        yield return Tap(Key.H);
        Check(HasText(FirstSubtitle), "The subtitle failed to reappear.");
        for (int i = 1; i < 4; ++i)
        {
            yield return SpokenBeat(i, lines);
            Check(clipsHeard.Add(PlayingNarration(lines).clip), "Two drive beats played the same clip.");
            if(i==1)
            {
                Check(train.gameObject.activeInHierarchy && Mathf.Abs(train.localPosition.x-car.localPosition.x)<10 &&
                    InFrame(train.position+2*Vector3.up),"The engine missed the centre arch.");
                Check(train.GetComponent<AudioSource>().isPlaying,"Railway sound missing.");
                Capture("morning-express");
                float x=train.localPosition.x;
                var rotation=hub.localRotation;
                yield return Wait(.14f);
                Check(train.localPosition.x>x && Quaternion.Angle(rotation,hub.localRotation)>1,"Train or wheels stopped.");
            }
            if(i==2)
            {
                Check(!train.gameObject.activeSelf,"The train should have cleared the viaduct.");
                double limit=Time.realtimeSinceStartupAsDouble+8;
                while(camera.position.y-car.position.y > 1.5f && Time.realtimeSinceStartupAsDouble<limit)
                {
                    Check(InFrame(car.position+Vector3.up*1.4f),"Lost the car during descent.");
                    yield return null;
                }
                yield return Wait(.42f);
                Check(Quaternion.Angle(camera.rotation,car.rotation)<1 && ride.ArrivalNarrationIndex==2,
                    "The view should settle behind the wheel during the interview.");
                var wheel = car.Find("Leather steering wheel");
                Check(wheel.gameObject.activeInHierarchy && InFrame(wheel.position), "Wheel hub outside the forward view.");
                var kit=car.Find("TouringKit");
                Check(kit && kit.GetComponentsInChildren<MeshRenderer>().Length==1,"Missing travel accessories.");
                Check(car.Find("Clock seconds") && car.Find("Ignition tag"),"Missing moving dash details.");
                var hand=car.Find("Clock seconds");
                var before=hand.localRotation;
                Capture("drive-match-cut");
                Capture("dashboard");
                yield return Wait(1.05f);
                Check(Quaternion.Angle(before,hand.localRotation)>5,"Dashboard clock did not advance.");
            }
            if(i==3)
            {
                Check(!HasCaptionContaining("I thought Martin"), "The notebook revealed the clue early.");
                yield return Tap(Key.H);
                double until=Time.realtimeSinceStartupAsDouble+9;
                var bird=GameObject.Find("Road shearwater").transform;
                while(!InFrame(bird.position) && Time.realtimeSinceStartupAsDouble<until) yield return null;
                Check(InFrame(bird.position),"The roadside flock missed the windscreen.");
                Capture("windshield-flock");
                var originalLook = camera.localRotation;
                foreach(var view in new[]{("instruments",26f,18f),("passenger",25f,65f),
                    ("door",32f,-63f),("papers",29f,78f),("rear",10f,148f),("camera",9f,45f),("radio",32f,34f)})
                {
                    camera.localRotation=Quaternion.Euler(view.Item2,view.Item3,0);
                    Capture(view.Item1);
                }
                // Lean into the gap between the headrests, as a tracked player can.
                Vector3 originalPosition=camera.localPosition;
                camera.localPosition+=new Vector3(.32f,.11f,0);
                camera.localRotation=Quaternion.Euler(21,180,0);
                Capture("luggage");
                camera.localPosition=originalPosition;
                camera.localRotation=originalLook;
                yield return Tap(Key.H);
            }
        }
        var lastClip = PlayingNarration(lines).clip;
        yield return Wait(1.15f);
        Check(Vector3.Distance(start,road.position) > 10, "The road did not pass the car.");
        Capture("drive-landed");
        double finishBy=Time.realtimeSinceStartupAsDouble+lastClip.length+2;
        while (!HasCaptionContaining("I thought Martin would too.") && Time.realtimeSinceStartupAsDouble<finishBy) yield return null;
        Check(HasCaptionContaining("I thought Martin would too."), "Final subtitle missing.");
        yield return Wait(2.6f);
        Check(!PlayingNarration(lines), "Narration is still playing after the final line.");
        Check(ride.ArrivalStage == "Arrival" && ride.ArrivalNarrationIndex == 3 &&
            !HasCaptionContaining("I thought Martin would too."), "Final line did not clear.");
        Check(!HasCaptionContaining("Check in"), "Prompt interrupted the drive.");
        yield return SpokenBeat(4,lines);
        var front=GameObject.Find("MileEnd").GetComponentInChildren<MeshRenderer>();
        Check(front && front.bounds.size.x>30 && front.sharedMaterial.shader.isSupported,"Hotel failed to load.");
        yield return Wait(3.8f);
        Capture("hotel-approach");
        while (!HasCaptionContaining("Check in") && Time.realtimeSinceStartupAsDouble<finishBy+21) yield return null;
        Check(HasCaptionContaining("Check in"),"Missing hotel prompt.");
        Capture("hotel-parked");
        Check(Vector3.Distance(camera.position, car.TransformPoint(new Vector3(-.32f,1.13f,-.15f))) < .01f &&
            Quaternion.Angle(camera.rotation,car.rotation)<.1f && head == null,"First person did not settle into the detective.");
        yield return Tap(Key.Enter);
        yield return Stage("RoadStop");
        yield return Wait(.38f);
        yield return CheckIn(lines);
        yield return Tap(Key.Enter);
        yield return Stage("Arrival");
        yield return SpokenBeat(0, lines);
        Check(Vector3.Distance(start,road.position) < 48, "Drive did not reset.");
        yield return HoldGuide("FreePlay");
        Check(HasText("Spindle Quay") && !PlayingNarration(lines), "Skipping the crossing should silence the voice and open town play.");
        yield return HoldGuide("Arrival");

        // The ferry-book branch returns here, the cake branch goes one stop
        // before here, and the bell-keeper branch ends above town.
        var leads = new HashSet<string>();
        for (int pass = 0; pass < 3; ++pass)
        {
            int choice = (pass + 1) % 3;
            yield return SpokenBeat(0, lines);
            Check(camera.position.y-car.position.y>12 && InFrame(car.position), "Replay should restore the aerial viewpoint.");
            yield return Tap(Key.Enter);
            yield return Stage("RoadStop");
            yield return Wait(.38f);
            yield return CheckIn(lines);
            yield return Tap(Key.Space);
            Check(HasCaptionContaining("Continue to the quay"),"Legacy scene unavailable.");
            yield return Tap(Key.Enter); yield return Stage("Greeting");
            yield return Wait(.38f);
            Check(ride.ArrivalNarrationIndex == -1 && !PlayingNarration(lines), "The crossing voice continued over the porter.");
            Check(Vector3.Distance(camera.position, ferryEye) > 1f, "Stepping ashore did not move the detective to the quay.");
            Check(!road.gameObject.activeInHierarchy, "The arrival ferry is still active after stepping ashore.");
            if (pass == 0)
            {
                Check(HasText("ARDEN   /   QUAY PORTER"), "The porter should speak after landing.");
                Capture("ground");
                yield return Tap(Key.H);
                Capture("ground-clean");
                yield return Tap(Key.H);
            }
            var carrier = ScenePart("BirthdayCake", "Carrier");
            var trolley = ScenePart("BirthdayCake", "Trolley");
            Vector3 cakeOnTrolley = carrier.position, parkedTrolley = trolley.position;
            yield return Tap(Key.Enter);
            yield return Stage("Question");
            Check(Vector3.Distance(carrier.position, cakeOnTrolley) > .5f &&
                Vector3.Distance(carrier.position, Camera.main.transform.position) < 1.4f,
                "Taking the cake should bring the carrier within reach.");
            Check(Vector3.Distance(trolley.position, parkedTrolley) < .005f, "The trolley moved with the cake.");
            if (pass == 0)
            {
                yield return Tap(Key.H);
                yield return Look(-64, -218);
                Check(InFrame(carrier.GetComponentInChildren<MeshRenderer>().bounds.center), "Held cake is out of view.");
                Capture("cake");
                yield return Look(64, 218);
                yield return Tap(Key.H);
            }
            for (int i = 0; i < choice; i++) yield return Tap(Key.Space);
            string[] questions = { "Who else can open the ferry cabin?", "When did you last see Martin?", "Can you see the landing from your desk?" };
            Check(HasText(questions[choice]), "Question selection failed.");
            yield return Tap(Key.Enter);
            yield return Stage("Answer");
            string[] answers = { "Only two made. I wear mine on a chain.", "Before last Thursday. He asked me for a match.", "Only the near steps. The cabin blocks the rest." };
            Check(HasText(answers[choice]), "Incorrect witness answer.");
            yield return Tap(Key.Enter);
            yield return Stage("BirdWatch");
            yield return Wait(.28f);
            if (pass == 0)
            {
                yield return Look(590, 0);
                yield return Wait(1.65f);
                Check(ride.ArrivalStage == "BirdWatch", "The clue registered while facing away.");
                yield return Look(-590, -107);
                yield return CheckWindowGesture();
            }
            else yield return Look(0, -107);
            yield return Stage("Witness");
            if (pass == 0)
            {
                Capture("bird");
                yield return Tap(Key.H);
                Capture("bird-clean");
                yield return Tap(Key.H);
            }
            yield return Tap(Key.Enter);
            yield return Stage("Decision");
            yield return Wait(.3f);
            yield return Look(0, 107);
            for (int i = 0; i < choice; i++) yield return Tap(Key.Space);
            yield return Tap(Key.Enter);
            yield return Stage("Reply");
            string outcome = ride.ArrivalOutcome;
            Check(!string.IsNullOrEmpty(outcome) && leads.Add(outcome), "The notebook did not record a distinct lead.");
            yield return Tap(Key.Enter);
            yield return Stage("FreePlay");
            yield return Wait(.35f);
            string[] districts = { "Belfry Ward", "Spindle Quay", "Oven Row" };
            Check(HasText(districts[choice]) && HasText(outcome), "The lead or destination is missing from the town journal.");
            if (pass == 1)
            {
                yield return Tap(Key.V);
                yield return Wait(.5f);
                Check(HasText("Spindle Quay"), "Normal station travel failed.");
            }
            if (pass < 2) yield return HoldGuide("Arrival");
        }
    }

    static IEnumerator CheckIn(HashSet<AudioClip> lines)
    {
        for(int i=5;i<NarrationStarts.Length;i++)
        {
            yield return SpokenBeat(i,lines);
            if(i==7)
            {
                yield return Wait(.87f);
                Capture("hotel-reception");
            }
        }
        yield return Wait(2.8f);
        Check(ride.ArrivalStage=="RoadStop" && HasCaptionContaining("Replay the opening") && !PlayingNarration(lines),
            "The opening should end quietly at reception.");
    }

    static bool HasText(string text)
    {
        foreach (var mesh in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            if (mesh.text == text) return true;
        return false;
    }

    static bool HasCaptionContaining(string text)
    {
        foreach (var mesh in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            if (mesh.text.Contains(text)) return true;
        return false;
    }

    static AudioSource PlayingNarration(HashSet<AudioClip> clips)
    {
        foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (clips.Contains(source.clip) && source.isPlaying) return source;
        return null;
    }

    static IEnumerator SpokenBeat(int index, HashSet<AudioClip> clips)
    {
        double until = Time.realtimeSinceStartupAsDouble + 18;
        AudioSource voice = null;
        while (Time.realtimeSinceStartupAsDouble < until)
        {
            if (ride.ArrivalNarrationIndex == index)
            {
                voice = PlayingNarration(clips);
                if (voice && voice.timeSamples > 0) break;
            }
            yield return null;
        }
        Check(ride.ArrivalStage == (index<5 ? "Arrival" : "RoadStop") && voice && voice.timeSamples > 0 &&
            !voice.mute && voice.volume > 0, $"Narration beat {index + 1} did not play.");
        Check(HasCaptionContaining(NarrationStarts[index]) && !HasCaptionContaining("INTERVIEW   /   ") && !HasCaptionContaining("Check in") && !GameObject.Find("Notebook leaf"),
            $"The notebook is missing the caption for spoken beat {index + 1}.");
    }

    static Transform ScenePart(string modelName, string partName)
    {
        var model = GameObject.Find(modelName);
        Check(model, "Missing scene model " + modelName + ".");
        foreach (var part in model.GetComponentsInChildren<Transform>())
            if (part.name == partName) return part;
        throw new InvalidOperationException("Missing " + partName + " on " + modelName + ".");
    }

    static bool InFrame(Vector3 point)
    {
        var pos = Camera.main.WorldToViewportPoint(point);
        return pos.z > 0 && pos.x > .02f && pos.x < .98f && pos.y > .02f && pos.y < .98f;
    }

    static IEnumerator CheckWindowGesture()
    {
        var sleeve = GameObject.Find("WipingSleeve").GetComponentInChildren<MeshRenderer>();
        Vector3 start = sleeve.bounds.center;
        double until = Time.realtimeSinceStartupAsDouble + 6;
        while (Time.realtimeSinceStartupAsDouble < until)
        {
            Vector3 hand = sleeve.bounds.center;
            if (Vector3.Distance(start, hand) > .035f && InFrame(hand)) yield break;
            yield return null;
        }
        Check(false, "The figure did not move its wiping sleeve in view of the perched bird.");
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message + " Stage: " + ride.ArrivalStage);
    }

    static IEnumerator Stage(string expected)
    {
        double limit = Time.realtimeSinceStartupAsDouble + 10;
        while (ride.ArrivalStage != expected && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        Check(ride.ArrivalStage == expected, "Expected stage " + expected + ".");
    }

    static IEnumerator Tap(Key key)
    {
        InputSystem.QueueStateEvent(keys, new KeyboardState(key));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(keys, new KeyboardState());
        yield return null;
        yield return null;
    }

    static IEnumerator HoldGuide(string next)
    {
        InputSystem.QueueStateEvent(keys, new KeyboardState(Key.H));
        yield return Stage(next);
        InputSystem.QueueStateEvent(keys, new KeyboardState());
        yield return Wait(.38f);
    }

    static IEnumerator Look(float x, float y)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(x, y) }.WithButton(MouseButton.Right));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return null;
    }

    static IEnumerator Wait(float seconds)
    {
        double until = Time.realtimeSinceStartupAsDouble + seconds;
        while (Time.realtimeSinceStartupAsDouble < until) yield return null;
    }

    static void Capture(string name)
    {
        var camera = Camera.main;
        Check(camera, "The ride has no main camera.");
        const int width = 1600, height = 1000;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var originalTarget = camera.targetTexture;
        var originalActive = RenderTexture.active;
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(Output, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = originalTarget;
            RenderTexture.active = originalActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
