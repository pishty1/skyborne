using UnityEngine;

internal sealed partial class ArrivalDrive
{
    const int Oak=0x754631, Pine=0x214747, Gold=0xDAAC5C, Ivory=0xFFE6B2;
    internal Vector3 HotelEye => hotel.TransformPoint(new(0,1.56f,-1.91f));
    internal bool NearHotel => time >= StopAt+StopSeconds-.35f;

    Material inn, reception, receptionist;
    readonly float[] speech=new float[256];
    float mouth, lobbyTime;

    internal void Welcome(AudioSource source,bool speaking,float dt)
    {
        lobbyTime+=dt;
        float peak=0;
        if(speaking && source.isPlaying)
        {
            source.GetOutputData(speech,0);
            foreach(float sample in speech) peak=Mathf.Max(peak,Mathf.Abs(sample));
        }
        mouth=Mathf.MoveTowards(mouth,Mathf.Clamp01(peak*4),dt*12);
        receptionist.SetFloat("_Speech",mouth);
        float glance=-.23f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.93f,lobbyTime)));
        receptionist.SetFloat("_Nod",glance+.029f*Mathf.Sin(lobbyTime*2.4f)-mouth*.064f);
    }

    void BuildHotel()
    {
        inn=new Material(Resources.Load<Shader>("Arrival/Inn"));
        var building=Node("Mile End forecourt",road,Vector3.forward*4.8f);
        var front=Scenery("MileEnd",inn);
        front.SetParent(building,false);
        front.localPosition=new(4.8f,0,117);
        var sign=Node("Mile End Hotel",building,new(10.51f,4.9f,111.32f));
        var trim=new Shape();
        trim.Box(Vector3.zero,new(7.7f,1.06f,.19f),Pine);
        for(int i=-1;i<=1;i+=2)
        {
            trim.Box(new(0,i*.468f,-.105f),new(7.59f,.041f,.022f),Gold);
            trim.Box(new(i*3.76f,0,-.105f),new(.04f,.94f,.022f),Gold);
        }
        Install(sign,trim);
        Label(sign,"M I L E   E N D   H O T E L",new(0,0,-.123f),.366f,Ivory);
        // A lantern at the gravel drive and lit sconces either side of the porch.
        var posts=new Shape();
        var glass=new Shape();
        foreach(float x in new[]{6.5f,10.5f,14.5f})
        {
            posts.Box(new(x,1.83f,111.39f),new(.125f,3.66f,.125f),Oak);
            posts.Box(new(x,2.92f,111.16f),new(.093f,.082f,.53f),Pine);
            glass.Box(new(x,2.63f,110.99f),new(.196f,.42f,.196f),0xFFCE78);
            posts.Cone(new(x,2.84f,110.99f),.221f,.13f,Pine,4);
        }
        posts.Box(new(12,-.033f,99),new(18,.048f,28),0x8B8277);
        for(int i=0;i<3;i++)
            posts.Box(new(8.2f,.07f+i*.138f,110.47f+i*.28f),new(2.36f,.15f,1.38f-i*.28f),0x917462);
        foreach(float x in new[]{5.81f,11.39f,15.33f})
        {
            posts.Rod(new(x,0,110.3f),new(x,.68f,110.3f),.36f,Oak,12);
            posts.Rod(new(x,.59f,110.3f),new(x,.66f,110.3f),.381f,Gold,12);
            for(int k=0;k<5;k++)
                posts.Cone(new(x+.19f*Mathf.Sin(k*5),.62f,110.3f+.19f*Mathf.Cos(k*5)),.28f,.78f+.36f*Mathf.Sin(k*7),k%2==0?0x416453:0x384B34,8);
        }
        var marker=Node("Hotel entrance",road,new(6.7f,1.54f,91));
        marker.localRotation=Quaternion.Euler(0,11,0);
        
        var board=new Shape();
        board.Box(new(0,-.81f,0),new(.16f,1.52f,.16f),Oak);
        board.Box(Vector3.zero,new(2.38f,.92f,.16f),Pine);
        board.Box(new(0,.44f,0),new(2.42f,.065f,.21f),Gold);
        Install(marker,board);
        Label(marker,"MILE END",new(0,.131f,-.086f),.196f,Ivory);
        Label(marker,"H O T E L",new(0,-.18f,-.086f),.129f,Gold);
        Install(Node("Portico",building,Vector3.zero),posts);
        Install(Node("Porch lamps",building,Vector3.zero),glass,glow);
        var lobby=new Shape();
        BuildDesk(lobby);
        lobby.Box(new(0,1.5f,-3.1f),new(5.7f,3.1f,.16f),Pine);
        lobby.Box(new(0,1.4f,-3),new(1.6f,2.8f,.14f),Oak);
        for(int side=-1;side<=1;side+=2)
        {
            lobby.Box(new(side*2.65f,1.46f,0),new(.18f,3.1f,6),0x476059);
            lobby.Box(new(side*2.55f,.48f,0),new(.08f,.96f,6),Oak);
            lobby.Box(new(side*2.51f,1.01f,0),new(.12f,.074f,6),Gold);
            lobby.Box(new(side*1.87f,1.82f,-.018f),new(.17f,.53f,.22f),Gold);
            lobby.Box(new(side*1.87f,1.82f,-.132f),new(.123f,.412f,.084f),Ivory);
        }
        lobby.Box(new(0,.053f,-1.81f),new(2.53f,.024f,2.17f),0x852F23);
        lobby.Box(new(0,2.47f,.05f),new(5.4f,.36f,.19f),Oak);
        for(int i=0;i<9;i++) lobby.Box(new(-2.32f+i*.58f,.51f,-.642f),new(.052f,.95f,.042f),Oak);
        // Reception bell, open register, key fob and key pigeonholes.
        lobby.Box(new(-.68f,1.076f,-.4f),new(.68f,.035f,.4f),0x462619);
        for(int i=0;i<2;i++)
        {
            lobby.Box(new(-.84f+.32f*i,1.102f,-.4f),new(.31f,.025f,.36f),Ivory);
            for(int j=0;j<9;j++) lobby.Box(new(-.84f+.32f*i,1.116f,-.55f+j*.036f),new(.23f,.003f,.004f),Oak);
        }
        lobby.Rod(new(.64f,1.06f,-.41f),new(.64f,1.105f,-.41f),.119f,Pine,20);
        lobby.Oval(new(.64f,1.11f,-.41f),new(.105f,.088f,.105f),Gold);
        lobby.Rod(new(.64f,1.19f,-.41f),new(.64f,1.227f,-.41f),.028f,Oak);
        lobby.Box(new(.24f,1.075f,-.55f),new(.098f,.021f,.155f),0x9B3524);
        lobby.Rod(new(.24f,1.09f,-.5f),new(.24f,1.09f,-.35f),.013f,Gold);
        for(int i=0;i<6;i++) for(int j=0;j<3;j++)
        {
            float x=(i-2.5f)*.33f,y=1.29f+j*.34f;
            lobby.Box(new(x,y,1.77f),new(.32f,.33f,.15f),Oak);
            lobby.Box(new(x,y,1.68f),new(.27f,.28f,.05f),0x34211A);
            if(i+j!=6) lobby.Box(new(x,y,1.64f),new(.075f,.17f,.04f),Gold);
        }
        Label(hotel,"M I L E   E N D   H O T E L",new(0,2.45f,-.065f),.13f,Ivory);
        Label(hotel,"RECEPTION",new(-1.12f,1.52f,.02f),.068f,Pine);
        Label(hotel,"Please sign in",new(-1.12f,1.34f,.014f),.051f,Oak);
        Label(hotel,"BREAKFAST",new(1.1f,1.57f,.03f),.06f,Oak);
        Label(hotel,"7  to  10",new(1.1f,1.38f,.024f),.062f,Oak);
        // Frame the stationery and recess the desk in a pool of lamplight.
        for(int side=-1;side<=1;side+=2)
        {
            for(int i=0;i<4;i++) lobby.Box(new(side*(i==0?.723f:1.12f+.42f*i),1.5f,.004f),new(.035f,1.57f,.063f),Oak);
            lobby.Box(new(side*1.87f,1.82f,-.074f),new(.245f,.61f,.059f),Oak);
            for(int i=-1;i<=1;i+=2)
                lobby.Box(new(side*1.87f,1.82f+i*.21f,-.151f),new(.18f,.047f,.092f),Gold);
            lobby.Box(new(0,2.47f+side*.158f,-.057f),new(5.31f,.018f,.016f),Gold);
        }
        lobby.Box(new(0,1.018f,-.736f),new(4.56f,.021f,.023f),Gold);
        lobby.Rod(new(.94f,1.07f,-.31f),new(.94f,1.218f,-.31f),.074f,Ivory,18);
        lobby.Rod(new(.94f,1.216f,-.31f),new(.94f,1.22f,-.31f),.062f,Oak,18);
        lobby.Rod(new(.94f,1.065f,-.31f),new(.94f,1.077f,-.31f),.135f,Ivory,20);
        lobby.Rod(new(1,1.19f,-.31f),new(1.056f,1.16f,-.31f),.012f,Ivory);
        lobby.Rod(new(1.056f,1.16f,-.31f),new(1,1.103f,-.31f),.012f,Ivory);
        reception=new Material(Resources.Load<Shader>("Arrival/Reception"));
        receptionist=new Material(reception);
        receptionist.SetFloat("_Keeper",1);
        Install(Node("Reception",hotel,Vector3.zero),lobby,reception);
        var keeper=Object.Instantiate(Resources.Load<GameObject>("Arrival/Nell"),hotel,false);
        foreach(var r in keeper.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=receptionist;
    }
}
