using System.Collections.Generic;
using UnityEngine;

// The camera path and passing scenery are car-relative. The XR rig adds live head pose.
internal sealed partial class ArrivalDrive
{
    readonly Transform stage, road, car, hotel;
    readonly Material paint, needles, headlamp, beams;
    readonly Transform coachwork, lamps;
    readonly AudioSource doorChime;
    readonly Transform[] crossingBirds=new Transform[7];
    readonly List<TextMesh> lettering=new();
    readonly List<Mesh> meshes = new();
    readonly AudioSource motor;
    const float PullIn = 102f;
    float distance, time;
    bool running;
    internal bool Active => stage.gameObject.activeSelf;
    const float FirstMark = -109f;
    // A raised cosine squared meets the straight with zero slope and curvature.
    static float Bend(float z)
    {
        if (z >= 0) return 0;
        float c = 1 - Mathf.Cos(z * .041f);
        return 1.12f * c * c;
    }

    const float SeatTime = 14.2f;
    const float Cruise = 7.25f, Approach = 3.6f;
    const float BrakeAt = 20f, BrakeSeconds = 6f, StopSeconds = 6f;
    const float StopAt = BrakeAt + BrakeSeconds +
        (PullIn-FirstMark-Cruise*BrakeAt-(Cruise+Approach)*BrakeSeconds*.5f-Approach*StopSeconds*.5f)/Approach;

    // Integral of smoothstep. Position and gauge speed share the same time base,
    // including the final few metres and the instant the engine settles to idle.
    static float RampDistance(float elapsed, float duration, float from, float to)
    {
        float t = Mathf.Clamp01(elapsed/duration);
        return duration * (from*t + (to-from)*t*t*t*(1-.5f*t));
    }

    static float RoadPosition(float seconds, out float speed)
    {
        if (seconds <= BrakeAt)
        {
            speed = Cruise;
            return FirstMark + seconds*Cruise;
        }
        if (seconds < BrakeAt + BrakeSeconds)
        {
            speed = Mathf.SmoothStep(Cruise,Approach,(seconds-BrakeAt)/BrakeSeconds);
            return FirstMark + BrakeAt*Cruise + RampDistance(seconds-BrakeAt,BrakeSeconds,Cruise,Approach);
        }
        if (seconds < StopAt)
        {
            speed = Approach;
            return PullIn - Approach*(StopAt-seconds+StopSeconds*.5f);
        }
        speed = Mathf.SmoothStep(Approach,0,(seconds-StopAt)/StopSeconds);
        return PullIn - RampDistance(StopAt+StopSeconds-seconds,StopSeconds,0,Approach);
    }


    internal bool Seated => time >= SeatTime;
    internal float RoofBlink => 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.55f,Mathf.Abs(time-SeatTime)));
    internal Pose Shot
    {
        get
        {
            Vector3 driver = car.TransformPoint(new Vector3(-.32f,1.13f,-.15f));
            if (Seated) return new Pose(driver,car.rotation);
            // Quintic easing brings relative velocity and acceleration to zero at both ends.
            float u = Mathf.Clamp01(time/(SeatTime-.12f));
            float t = u*u*u*(10+u*(-15+6*u));
            float trail = Mathf.Lerp(21f,1.65f,t);
            float height = Mathf.Lerp(13.6f,2.02f,t);
            var eye = road.TransformPoint(new Vector3(Bend(distance-trail)-.32f*t+2.2f*(1-t),height,distance-trail));
            // Fix the yaw to the valley heading. Pitch is for the desktop composition only.
            float pitch = SkyborneRide.HeadsetMode ? 0 : 25f*(1-t);
            return new Pose(eye,Quaternion.Euler(pitch,0,0));
        }
    }


    static Transform Node(string name, Transform parent, Vector3 p)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition=p;
        return t;
    }
    internal ArrivalDrive(Transform owner)
    {
        stage=Node("Alder Cutoff",owner,Vector3.zero);
        stage.SetPositionAndRotation(new Vector3(0,3200,0),Quaternion.identity);
        road=Node("Road to Spindle Quay",stage,Vector3.zero);
        car=Node("Detective's saloon",stage,Vector3.zero);
        hotel=Node("Mile End reception",stage,new Vector3(-74,0,0));
        paint=new Material(Resources.Load<Shader>("Arrival/RoadMist"));
        needles=new Material(Resources.Load<Shader>("Arrival/PineNeedles"));
        needles.mainTexture=Resources.Load<Texture2D>("Arrival/RoadPines");
        lamps=Node("Exterior light scatter",car,Vector3.zero);
        headlamp=new Material(Resources.Load<Shader>("Arrival/Headlamp"));
        beams=new Material(headlamp);
        beams.SetFloat("_Beam",1);
        beams.SetFloat("_Strength",.055f);
        for(int side=-1;side<=1;side+=2)
        {
            var lamp=GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(lamp.GetComponent<Collider>());
            lamp.name="Headlamp";
            lamp.transform.SetParent(lamps,false);
            lamp.transform.localPosition=new Vector3(side*.67f,.67f,2.19f);
            lamp.transform.localRotation=Quaternion.Euler(0,180,0);
            lamp.transform.localScale=Vector3.one*2.8f;
            lamp.GetComponent<MeshRenderer>().sharedMaterial=headlamp;
            // Overlapping slanted sheets approximate scatter in the low fog in stereo.
            for(int j=-2;j<=2;j++)
            {
                var sheet=Object.Instantiate(lamp,lamps,false);
                sheet.name="Headlight scatter";
                float slope=-.024f+j*.029f;
                sheet.transform.localPosition=new Vector3(side*.67f,.67f+9*slope,11.17f);
                sheet.transform.localRotation=Quaternion.Euler(90-slope*Mathf.Rad2Deg,0,0);
                sheet.transform.localScale=new Vector3(6,18,1);
                sheet.GetComponent<MeshRenderer>().sharedMaterial=beams;
            }
        }
        BuildPines();
        var land=new Shape();
        BuildRoad(land);
        // One small flock crosses the windscreen between the first two voice lines.
        var bird=new Shape();
        bird.Oval(Vector3.zero,new Vector3(.052f,.045f,.15f),0x35413D);
        for(int side=-1;side<=1;side+=2)
        {
            bird.Wing(new(side*.035f,0,.07f),new(side*.29f,.049f,-.009f),
                new(side*.48f,.048f,-.13f),new(side*.14f,.004f,-.095f),0x38443F);
        }
        var birdMesh=bird.Mesh("Gliding shearwater");
        meshes.Add(birdMesh);
        for(int i=0;i<crossingBirds.Length;i++)
        {
            var anchor=Node("Road shearwater",road,Vector3.zero);
            anchor.gameObject.AddComponent<MeshFilter>().sharedMesh=birdMesh;
            anchor.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
            crossingBirds[i]=anchor;
        }

        var body=new Shape();
        BuildCar(body);
        Install(car,body);
        coachwork=Node("Exterior coachwork",car,Vector3.zero);
        var shell=new Shape();
        BuildExterior(shell);
        Install(coachwork,shell);
        cabin=new Material(Resources.Load<Shader>("Arrival/Cabin"));
        glow=Backlit(cabin,null);
        dials=Backlit(cabin,"SaloonDials");
        radio=Backlit(cabin,"SaloonRadio");
        var rearLights=new Shape();
        foreach(int side in new[]{-1,1})
        {
            rearLights.Box(new(side*.688f,.649f,-2.414f),new(.289f,.097f,.018f),0xD12B1E);
            rearLights.Box(new(side*.688f,.649f,-2.426f),new(.26f,.029f,.01f),0xFFAE6C);
        }
        Install(Node("Tail lamps",coachwork,Vector3.zero),rearLights,glow);
        var dashboard=new Shape();
        BuildDashboard(dashboard);
        Install(Node("Dashboard",car,Vector3.zero),dashboard,cabin);
        var cluster=Node("Instruments",car,new(-.32f,.849f,.519f));
        cluster.localRotation=PanelTilt;
        Faceplate(cluster,dials,.512f,.2f);
        var bezel=new Shape();
        speedNeedle=Gauge(cluster,bezel,-.084f,.074f,132);
        revNeedle=Gauge(cluster,bezel,.084f,.074f,132);
        Gauge(cluster,bezel,-.203f,.0365f,-29);
        Gauge(cluster,bezel,.203f,.0365f,7);
        Install(cluster,bezel,cabin);
        steering=Node("Leather steering wheel",car,new(-.32f,.915f,.395f));
        BuildWheel();
        BuildTrim();
        BuildCutoff(land);
        BuildUpperLine(land);
        Install(road,land);
        BuildEscorts();
        BuildHotel();
        motor=car.gameObject.AddComponent<AudioSource>();
        motor.playOnAwake=false; motor.loop=true; motor.spatialBlend=0; motor.volume=.19f;
        motor.clip=Resources.Load<AudioClip>("Arrival/SaloonEngine");
        doorChime=Node("Door chime",hotel,new Vector3(0,2,-3)).gameObject.AddComponent<AudioSource>();
        doorChime.playOnAwake=false;
        doorChime.spatialBlend=1;
        doorChime.minDistance=4;
        doorChime.volume=.082f; doorChime.pitch=1.7f;
        doorChime.clip=Resources.Load<AudioClip>("Arrival/PlatformBell");
        Show(false);
    }
    void Label(Transform parent,string text,Vector3 p,float height,int color)
    {
        var label=Node(text,parent,p).gameObject.AddComponent<TextMesh>();
        lettering.Add(label);
        label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
        label.text=text; label.fontSize=64; label.characterSize=height*.15f;
        label.anchor=TextAnchor.MiddleCenter; label.color=Shape.Pigment(color);
    }
    void Install(Transform t, Shape s, Material finish=null)
    {
        var m=s.Mesh(t.name);meshes.Add(m);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish ? finish : paint;
    }
    internal void Show(bool active)
    {
        hotel.gameObject.SetActive(false);
        stage.gameObject.SetActive(active);
        doorChime.Stop();
        railwaySound.Stop(); railPaused=false;
        motor.Stop(); running=false; time=0; distance=FirstMark;
        PositionCar();
        UpdateGauges(0);
        MoveCrossingBirds();
    }
    internal void StartEngine() {running=true; PositionCar(); motor.Play(); railwaySound.Play();}
    void PositionCar()
    {
        road.localPosition=new(-4.85f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(PullIn-31,PullIn,distance)),0,-distance);
        car.localPosition=Vector3.right*Bend(distance);
        car.localRotation=Quaternion.LookRotation(new Vector3(Bend(distance+.25f)-Bend(distance-.25f),0,.5f));
        paint.SetVector("_RoadOrigin",road.position);
        inn.SetVector("_RoadOrigin",road.position);
        woodland.SetVector("_RoadOrigin",road.position);
        enamel.SetVector("_RoadOrigin",road.position);
        MoveUpperLine();
        paint.SetMatrix("_ToCar",car.worldToLocalMatrix);
        paint.SetFloat("_LightsOn",running ? 1f : 0f);
        paint.SetFloat("_Travel",distance);
        bool showLamps=running && !Seated;
        if(lamps.gameObject.activeSelf!=showLamps) lamps.gameObject.SetActive(showLamps);
        paint.SetFloat("_Daylight",Mathf.InverseLerp(PullIn-18,PullIn,distance));
        bool exterior=!Seated || !running && distance>=PullIn;
        if(coachwork.gameObject.activeSelf!=exterior) coachwork.gameObject.SetActive(exterior);
        foreach(var label in lettering)
        {
            float range=label.transform.position.z-car.position.z;
            var color=label.color;
            float opacity=1-Mathf.InverseLerp(19f,48f,range);
            if(Mathf.Approximately(color.a,opacity)) continue;
            color.a=opacity;
            label.color=color;
        }
        motor.spatialBlend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(7,SeatTime,time));
        motor.minDistance=5f;
        motor.volume=Mathf.Lerp(.19f,.49f,motor.spatialBlend);
    }
    internal void Park()
    {
        running=false;
        railwaySound.Stop();
        distance=PullIn;
        PositionCar();
        motor.Stop();
        UpdateGauges(0);
        lobbyTime=mouth=0;
        hotel.gameObject.SetActive(true);
        doorChime.Play();
    }
    internal void Tick(float dt,bool advance)
    {
        if(!running) return;
        bool pauseRail=!advance && express.gameObject.activeSelf;
        if(railPaused!=pauseRail)
        {
            railPaused=pauseRail;
            if(railPaused) railwaySound.Pause();
            else railwaySound.UnPause();
        }
        if(!advance) return;
        dt=Mathf.Min(dt,.05f);
        time+=dt;
        MoveCrossingBirds();
        distance=RoadPosition(time,out float speed);
        PositionCar();
        UpdateGauges(speed);
        motor.pitch=Mathf.Lerp(.64f,.94f,speed/Cruise);
    }
    void MoveCrossingBirds()
    {
        GlideEscorts();
        for(int i=0;i<crossingBirds.Length;i++)
        {
            float flight=Mathf.Max(0,time-17.0f-i*.14f);
            crossingBirds[i].localPosition=new Vector3(-32+flight*4.2f-i*.9f,
                4.7f+.45f*Mathf.Sin(i+flight*.60f),96f+i*.92f-flight*.9f);
            crossingBirds[i].localRotation=Quaternion.Euler(0,103,8f*Mathf.Sin(i+flight*.85f));
        }
    }
    internal void Dispose(){foreach(var m in meshes) Object.Destroy(m); Object.Destroy(receptionist); Object.Destroy(reception); Object.Destroy(inn); Object.Destroy(woodland); Object.Destroy(enamel); Object.Destroy(steam); Object.Destroy(paint); Object.Destroy(needles); Object.Destroy(headlamp); Object.Destroy(beams); Object.Destroy(cabin); Object.Destroy(glow); Object.Destroy(dials); Object.Destroy(radio); Object.Destroy(stationery);}

    static void BuildRoad(Shape s)
    {
        s.Box(new(0,-.28f,0),new(380,.5f,440),0x536257);
        for(int z=-190;z<200;z++)
        {
            Vector3 a=new(1+Bend(z),0,z), b=new(1+Bend(z+1),0,z+1);
            Vector3 edge=Vector3.right*3.25f;
            s.Wing(a-edge,b-edge,b+edge,a+edge,0x4A5356);
        }
        s.Box(new(4,-.027f,PullIn-1),new(4.2f,.045f,22),0x646762);
        for(int k=-36;k<40;k++)
        {
            float z=k*5;
            Vector3 a=new(.88f+Bend(z),.005f,z), b=new(.88f+Bend(z+1.65f),.005f,z+1.65f);
            Vector3 stripe=Vector3.right*.046f;
            s.Wing(a-stripe,b-stripe,b+stripe,a+stripe,0xC0BA99);
        }
        for(int i=-10;i<12;i++){
            float z=i*17, pole=Bend(z)-3.7f; s.Rod(new(pole,0,z),new(pole,6,z),.105f,0x594F44);
            s.Box(new(pole,5.7f,z),new(1.45f,.14f,.14f),0x574B3B);
            for(int side=-1;side<=1;side+=2){
                float x=pole+side*.55f, end=Bend(z+17)-3.7f+side*.55f;
                s.Rod(new(x,5.8f,z),new((x+end)*.5f,5.24f,z+8),.018f,0x373B38);
                s.Rod(new((x+end)*.5f,5.24f,z+8),new(end,5.8f,z+17),.018f,0x373B38);
            }
        }
        for(int i=-19;i<28;i++){
            float z=i*7-19; s.Box(new(Bend(z)-2.65f,.35f,z),new(.13f,.7f,.13f),0xCCC4A9);
            s.Box(new(Bend(z)-2.65f,.57f,z),new(.14f,.10f,.14f),0x805443);
        }
        var verge=new System.Random(773);
        for(int i=0;i<3600;i++)
        {
            float z=(float)verge.NextDouble()*310-160;
            int side=i%2==0 ? -1 : 1;
            float x=1+Bend(z)+side*(3.34f+5*(float)verge.NextDouble());
            if(side>0 && Mathf.Abs(z-114)<26) continue;
            float h=.07f+.28f*(float)verge.NextDouble();
            Vector3 p=new(x,-.04f,z);
            for(int stalk=0;stalk<5;stalk++)
            {
                float lean=(float)verge.NextDouble()-.5f;
                Vector3 stem=p+new Vector3(lean*.43f,0,(float)verge.NextDouble()*.32f);
                Vector3 tip=stem+new Vector3(lean*.31f,h*(.7f+(float)verge.NextDouble()),.09f);
                s.Wing(stem-Vector3.right*.019f,tip,tip+Vector3.right*.003f,stem+Vector3.right*.021f,stalk%2==0?0x627060:0x424E43);
            }
        }
        s.Box(new(0,12,0),new(410,370,480),0xB1C0BC);
    }

    void BuildPines()
    {
        var random=new System.Random(1806);
        float Sample() => (float)random.NextDouble();
        var vertices=new List<Vector3>();
        var indices=new List<int>();
        var uv=new List<Vector2>();
        var colors=new List<Color32>();
        for(int i=0;i<1320;i++)
        {
            float z=Sample()*350-175, x=(i%2==0?-1:1)*(5.6f+Sample()*Sample()*42);
            if(x>0 && Mathf.Abs(z-114)<26 && x<44) continue;
            if(Mathf.Abs(z-BridgeZ)<6 || (Mathf.Abs(z-BridgeZ)<34 && Mathf.Abs(x)<19)) continue;
            float height=5+Sample()*17;
            if(i%4==0) height=1.1f+Sample()*3.5f;
            float width=height*(.15f+Sample()*.088f);
            if(z<0 && Mathf.Abs(x+Bend(z))<6.2f) continue;
            Pine(i,new(x+Bend(z),0,z),height,width);
        }
        for(int side=-1;side<=1;side+=2)
        for(int i=0;i<90;i++)
        {
            float dx=Sample()*42-21, dz=Sample()*30-15;
            float y=22*Mathf.Sqrt(1-dx*dx/1024-dz*dz/625)-3;
            float h=6+Sample()*10;
            Pine(i,new(Bend(BridgeZ)+side*65+dx,y,BridgeZ+dz),h,h*.19f);
        }
        void Pine(int i,Vector3 bottom,float height,float width)
        {
            float yaw=Sample()*Mathf.PI;
            Vector3 top=bottom+Vector3.up*height;
            for(int j=0;j<3;j++)
            {
                float a=yaw+j*Mathf.PI/3;
                Vector3 r=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*width;
                int k=vertices.Count;
                vertices.Add(bottom-r); vertices.Add(top-r); vertices.Add(top+r); vertices.Add(bottom+r);
                indices.Add(k); indices.Add(k+1); indices.Add(k+2); indices.Add(k); indices.Add(k+2); indices.Add(k+3);
                float left=((i+j)%4)*.25f;
                uv.Add(new(left,0)); uv.Add(new(left,1)); uv.Add(new(left+.25f,1)); uv.Add(new(left+.25f,0));
                byte shade=(byte)(212+random.Next(44));
                for(int v=0;v<4;v++) colors.Add(new Color32(shade,shade,shade,255));
            }
        }
        var mesh=new Mesh{name="Alder Cutoff pines"};
        mesh.SetVertices(vertices); mesh.SetTriangles(indices,0); mesh.SetUVs(0,uv); mesh.SetColors(colors);
        meshes.Add(mesh);
        var grove=Node("Roadside pine grove",road,Vector3.zero);
        grove.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        grove.gameObject.AddComponent<MeshRenderer>().sharedMaterial=needles;
    }

    static void BuildExterior(Shape s)
    {
        const int enamel=0x496474, glass=0x32434E, chrome=0xB9B6A8, rubber=0x181C21;
        s.Box(new(0,.58f,2.04f),new(1.77f,.30f,.18f),enamel);
        s.Box(new(0,.48f,2.14f),new(1.83f,.07f,.08f),chrome);
        for(int side=-1;side<=1;side+=2)
            s.Box(new(side*.67f,.67f,2.14f),new(.255f,.14f,.025f),0xFFE2AE);
        // Gutter chrome, heated rear screen wires and a ribbed luggage lid.
        foreach(int side in new[]{-1,1})
        {
            s.Rod(new(side*.784f,1.541f,-1.195f),new(side*.784f,1.541f,.227f),.009f,chrome);
            s.Rod(new(side*.817f,.871f,-1.763f),new(side*.795f,.858f,-2.287f),.012f,chrome);
        }
        for(int i=1;i<=9;i++)
        {
            float f=i*.1f;
            Vector3 edge=new(.91f-.15f*f,.862f+.63f*f,-1.765f+.60f*f);
            s.Rod(edge,new(-edge.x,edge.y,edge.z),.003f,0x74563F,4);
        }
        s.Rod(new(-.758f,1.493f,-1.166f),new(.758f,1.493f,-1.166f),.015f,chrome);
        s.Rod(new(-.907f,.867f,-1.769f),new(.907f,.867f,-1.769f),.015f,chrome);
        // Rear deck, chrome trim and tail lamps seen by the descending bird.
        s.Box(new(0,.824f,-2.005f),new(1.74f,.064f,.67f),enamel);
        s.Box(new(0,.76f,-2.353f),new(1.77f,.025f,.036f),chrome);
        s.Box(new(0,.475f,-2.393f),new(1.86f,.034f,.062f),chrome);
        s.Box(new(0,.59f,-2.387f),new(.38f,.109f,.02f),0xE7C479);
        foreach(int side in new[]{-1,1})
        {
            s.Box(new(side*.688f,.649f,-2.391f),new(.315f,.126f,.035f),rubber);
        }
        // Rounded shoulders, inset windows and a bowed roof, lofted along the chassis.
        var stations=new (float z,float w,float y)[]{
            (-2.37f,.80f,.74f),(-2.22f,.94f,.83f),(-1.69f,.97f,.87f),
            (-1.34f,.974f,.89f),(.66f,.977f,.89f),(1.44f,.961f,.846f),
            (2.03f,.919f,.79f),(2.135f,.853f,.735f)};
        foreach(int side in new[]{-1,1})
        {
            Vector3 Panel(int i,float inset,float drop)
            {
                var a=stations[i];
                return new Vector3(side*(a.w-inset),a.y-drop,a.z);
            }
            for(int i=1;i<stations.Length;i++)
            {
                void Strip(float inset,float drop,float endInset,float endDrop,int color)
                {
                    s.Wing(Panel(i-1,inset,drop),Panel(i,inset,drop),Panel(i,endInset,endDrop),Panel(i-1,endInset,endDrop),color);
                }
                Strip(.13f,0,.04f,.015f,0x69828B);
                Strip(.04f,.015f,0,.075f,enamel);
                Strip(0,.075f,0,.098f,chrome);
                Strip(0,.098f,.016f,.49f,0x344B57);
            }
            Vector3 front=new(side*.897f,.88f,.79f), rear=new(side*.92f,.86f,-1.76f);
            Vector3 a=new(side*.76f,1.483f,.211f), b=new(side*.765f,1.476f,-1.16f);
            s.Wing(front,a,b,rear,glass);
            s.Rod(front,a,.039f,chrome);
            s.Rod(rear,b,.077f,enamel);
            s.Rod(a,b,.027f,chrome);
            s.Rod(new(side*.92f,.86f,-.51f),new(side*.772f,1.49f,-.51f),.036f,rubber);
            s.Rod(new(side*.985f,.76f,-1.77f),new(side*.985f,.76f,.82f),.012f,chrome);
            foreach(float z in new[]{-.93f,-.12f})
            {
                s.Box(new(side*.983f,.684f,z),new(.037f,.029f,.173f),chrome);
                s.Box(new(side*.98f,.57f,z-.18f),new(.008f,.45f,.009f),rubber);
            }
            s.Rod(new(side*.92f,.90f,.43f),new(side*1.043f,.978f,.4f),.021f,chrome);
            s.Oval(new(side*1.077f,1,.403f),new(.103f,.057f,.061f),enamel);
            foreach(float z in new[]{-1.53f,1.28f})
            {
                Vector3 hub=new(side*1.006f,.34f,z);
                s.Rod(hub,hub+Vector3.right*side*.013f,.206f,rubber,32);
                s.Rod(hub+Vector3.right*side*.014f,hub+Vector3.right*side*.022f,.183f,chrome,32);
                s.Oval(hub+Vector3.right*side*.026f,new(.049f,.135f,.135f),0x899A9C);
                for(int j=0;j<12;j++)
                {
                    float t=j*Mathf.PI/6;
                    Vector3 hole=hub+new Vector3(side*.024f,.155f*Mathf.Sin(t),.155f*Mathf.Cos(t));
                    s.Rod(hole,hole+Vector3.right*side*.004f,.016f,rubber);
                }
            }
            for(int j=0;j<2;j++)
            {
                Vector3 center=new(side*(.46f+.218f*j),.66f,2.15f);
                s.Rod(center,center+Vector3.forward*.018f,.104f,chrome,24);
                s.Rod(center,center+Vector3.forward*.023f,.086f,0xFFE8BA,24);
            }
            s.Box(new(side*.762f,.51f,2.16f),new(.144f,.057f,.034f),0xE19039);
        }
        s.Wing(new(-.9f,.88f,.79f),new(-.76f,1.49f,.211f),new(.76f,1.49f,.211f),new(.9f,.88f,.79f),0x435869);
        s.Wing(new(-.92f,.86f,-1.76f),new(-.76f,1.49f,-1.16f),new(.76f,1.49f,-1.16f),new(.92f,.86f,-1.76f),glass);
        s.Box(new(0,.58f,2.14f),new(.716f,.268f,.045f),rubber);
        for(int j=0;j<8;j++) s.Box(new(0,.47f+j*.031f,2.17f),new(.70f,.009f,.012f),chrome);
        s.Box(new(0,.374f,2.126f),new(1.87f,.089f,.137f),chrome);
        s.Box(new(0,.339f,2.203f),new(.445f,.102f,.017f),0xD6CFB6);
        for(int side=-1;side<=1;side+=2)
        {
            s.Box(new(side*.923f,.413f,1.77f),new(.068f,.27f,.56f),enamel);
            s.Box(new(side*.915f,.39f,-1.986f),new(.064f,.21f,.55f),enamel);
            s.Box(new(side*.949f,.264f,-.123f),new(.042f,.07f,2.02f),chrome);
        }
        s.Box(new(0,.206f,0),new(1.67f,.136f,3.98f),rubber);
    }

    static void BuildCar(Shape s)
    {
        const int green=0x34484A, vinyl=0x283637, trim=0xA49B85;
        s.Box(new(0,.29f,-.63f),new(1.93f,.16f,3.5f),green);
        s.Box(new(0,.458f,-1.34f),new(1.93f,.184f,2.08f),green);
        s.Box(new(0,.458f,.854f),new(1.93f,.184f,.532f),green);
        // Crown the bonnet and roll its front edge down below the driver's sightline.
        Vector3 Bonnet(float x,float t)
        {
            float width=.905f-.08f*t*t;
            float y=.87f-.065f*t-.16f*t*t*t-.058f*x*x;
            return new Vector3(x*width,y,.75f+t*(1.38f-.09f*x*x));
        }
        for(int row=0;row<16;row++)
        {
            float a=row/16f, b=(row+1)/16f;
            for(int column=-12;column<12;column++)
            {
                float x=column/12f, y=(column+1)/12f;
                s.Wing(Bonnet(x,a),Bonnet(x,b),Bonnet(y,b),Bonnet(y,a),0x172A32);
            }
        }
        // Crown the steel roof so the dawn reflection rolls across it as we descend.
        Vector3 Roof(float u,float v) => new(.786f*u,1.532f+.048f*(1-u*u)*(1-v*v),-.48f+.714f*v);
        for(int i=0;i<24;i++)
        {
            float x=i/12f-1;
            for(int j=0;j<18;j++)
            {
                float z=j/9f-1;
                s.Wing(Roof(x,z),Roof(x,z+1f/9),Roof(x+1f/12,z+1f/9),Roof(x+1f/12,z),0x2C444D);
            }
        }
        s.Box(new(0,1.501f,-.48f),new(1.57f,.058f,1.42f),green);
        foreach(int side in new[]{-1,1}){
            float x=side*.91f;
            s.Box(new(x,.64f,-.53f),new(.11f,.5f,2.23f),green);
            s.Rod(new(x,.87f,.72f),new(side*.76f,1.49f,.21f),.047f,vinyl);
            s.Rod(new(x,.85f,-.52f),new(side*.765f,1.49f,-.54f),.04f,green);
            s.Box(new(x,.85f,-.5f),new(.09f,.047f,2.28f),trim);

        }
        for(int side=-1;side<=1;side+=2)
        {
            s.Box(new(side*.38f,.53f,-.025f),new(.55f,.105f,.55f),0x282226);
        }
        s.Box(new(0,1.418f,.30f),new(.26f,.072f,.06f),vinyl);
        s.Box(new(0,1.418f,.263f),new(.24f,.056f,.01f),0x889A99);
        s.Box(new(0,.62f,-1.94f),new(1.85f,.36f,.77f),green);
        s.Box(new(0,.46f,-2.36f),new(1.92f,.09f,.12f),trim);
        s.Box(new(0,.57f,-2.337f),new(.38f,.128f,.022f),0xC4BB97);
        for(int side=-1;side<=1;side+=2)
        {
            s.Box(new(side*.73f,.67f,-2.34f),new(.26f,.116f,.030f),0x954C3B);
            s.Rod(new(side*.90f,.83f,-1.61f),new(side*.76f,1.49f,-1.16f),.049f,green);
            foreach(float z in new[]{-1.53f,1.28f})
            {
                s.Rod(new(side*.81f,.34f,z),new(side*.99f,.34f,z),.33f,0x272B2C,24);
                s.Rod(new(side*.989f,.34f,z),new(side*1.001f,.34f,z),.177f,trim,20);
            }
        }
        s.Box(new(0,.83f,-1.64f),new(1.86f,.26f,.14f),green);
    }

    static void BuildDesk(Shape s)
    {
        s.Box(new(0,-.03f,0),new(5.8f,.14f,5.8f),0x836E57);
        s.Box(new(0,1.35f,2.20f),new(5.3f,2.7f,.18f),0x777E70);
        s.Box(new(0,2.68f,0),new(5.8f,.22f,5.8f),0x704739);
        
        foreach(int side in new[]{-1,1})s.Box(new(side*2.57f,1.31f,-2.66f),new(.14f,2.6f,.14f),0x50665C);
        s.Box(new(-1.50f,1.40f,.25f),new(1.65f,2.8f,.20f),0x536C64);
        s.Box(new(1.50f,1.40f,.25f),new(1.65f,2.8f,.20f),0x536C64);
        s.Box(new(0,2.40f,.25f),new(1.36f,.85f,.20f),0x536C64);
        s.Box(new(0,.52f,-.26f),new(4.46f,1,.74f),0x9C7C58);
        s.Box(new(0,1.02f,-.29f),new(4.6f,.09f,.87f),0x513F34);
        s.Box(new(0,2.01f,-.09f),new(1.21f,.05f,.11f),0xAB8058);
        s.Box(new(0,1.98f,-.09f),new(1.14f,.025f,.085f),0xFFE2A7);
        for(int side=-1;side<=1;side+=2) {
            s.Box(new(side*.72f,1.50f,.11f),new(.055f,1.15f,.09f),0xB49B71);
        }
        s.Box(new(0,2.04f,.09f),new(1.51f,.065f,.12f),0xB49B71);
        for(int i=0;i<20;i++){
            float x=-2.27f+i*.236f;
            if(Mathf.Abs(x)>.75f)s.Box(new(x,1.5f,.148f),new(.008f,2.26f,.009f),0x475F5A);
        }
        s.Box(new(-1.12f,1.38f,.075f),new(.87f,.72f,.07f),0xE8D5AC);
        s.Box(new(1.1f,1.44f,.087f),new(.80f,.56f,.08f),0xE7D3AC);
    }

    sealed class Shape
    {
        readonly List<Vector3> v=new(); readonly List<int> tris=new(); readonly List<Color32> colors=new();
        public static Color32 Pigment(int c)=>new((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        void Face(Vector3 a,Vector3 b,Vector3 c,int tint)
        {int i=v.Count;v.Add(a);v.Add(b);v.Add(c);for(int j=0;j<3;j++){tris.Add(i+j);colors.Add(Pigment(tint));}}
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tint){Face(a,b,c,tint);Face(a,c,d,tint);}
        public void Wing(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int tint) => Quad(a,b,c,d,tint);
        public void Box(Vector3 p,Vector3 size,int tint)
        {
            Vector3 a=Vector3.right*size.x*.5f,b=Vector3.up*size.y*.5f,c=Vector3.forward*size.z*.5f;
            Quad(p-a-b-c,p-a+b-c,p+a+b-c,p+a-b-c,tint); Quad(p-a-b+c,p+a-b+c,p+a+b+c,p-a+b+c,tint);
            Quad(p-a+b-c,p-a+b+c,p+a+b+c,p+a+b-c,tint); Quad(p-a-b-c,p+a-b-c,p+a-b+c,p-a-b+c,tint);
            Quad(p-a-b-c,p-a-b+c,p-a+b+c,p-a+b-c,tint); Quad(p+a-b-c,p+a+b-c,p+a+b+c,p+a-b+c,tint);
        }
        public void Oval(Vector3 center,Vector3 size,int tint)
        {
            Vector3 Point(int i,int j)
            {
                float a=i*2*Mathf.PI/20, b=(j/12f-.5f)*Mathf.PI;
                return center+Vector3.Scale(size,new Vector3(Mathf.Cos(b)*Mathf.Cos(a),Mathf.Sin(b),Mathf.Cos(b)*Mathf.Sin(a)));
            }
            for(int j=0;j<12;j++) for(int i=0;i<20;i++)
                Quad(Point(i,j),Point(i,j+1),Point(i+1,j+1),Point(i+1,j),tint);
        }
        public void Rod(Vector3 a,Vector3 b,float radius,int tint,int sides=8)
        {
            Vector3 n=(b-a).normalized,u=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized*radius,w=Vector3.Cross(n,u);
            for(int i=0;i<sides;i++){float t=2*Mathf.PI*i/sides,k=2*Mathf.PI*(i+1)/sides;
                Vector3 x=u*Mathf.Cos(t)+w*Mathf.Sin(t),y=u*Mathf.Cos(k)+w*Mathf.Sin(k);
                Quad(a+x,a+y,b+y,b+x,tint);Face(a,a+y,a+x,tint);Face(b,b+x,b+y,tint);}
        }
        public void Cone(Vector3 a,float r,float h,int tint,int n){
            for(int i=0;i<n;i++){float t=i*2*Mathf.PI/n,k=(i+1)*2*Mathf.PI/n;
                Face(a+new Vector3(r*Mathf.Cos(k),0,r*Mathf.Sin(k)),a+new Vector3(r*Mathf.Cos(t),0,r*Mathf.Sin(t)),a+Vector3.up*h,tint);}
        }
        public Mesh Mesh(string name){var m=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};m.SetVertices(v);m.SetTriangles(tris,0);m.SetColors(colors);m.RecalculateNormals();m.RecalculateBounds();return m;}
    }
}
