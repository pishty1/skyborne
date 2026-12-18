using UnityEngine;

public sealed partial class FlightLandscape
{
    internal readonly struct TownView
    {
        internal readonly string Name, Quarter;
        internal readonly Vector3 Floor;
        internal readonly float Yaw;
        internal Vector3 Eye => Floor + Vector3.up * 1.58f;
        internal Quaternion Facing => Quaternion.Euler(0, Yaw, 0);
        internal TownView(string name, string quarter, Vector3 floor, float yaw)
        { Name = name; Quarter = quarter; Floor = floor; Yaw = yaw; }
    }

    internal static readonly TownView[] TownViews = {
        new("Baker's window", "Oven Row", new(96, 3.2f, -71), -38),
        new("Ferry landing", "Spindle Quay", new(144, 1.8f, 45), -101),
        new("Bell keeper's terrace", "Belfry Ward", new(-139, 3.8f, 82), 112)
    };
    static readonly Color Wood = Hex(0x765440), BeamInk = Hex(0x493C38), Brass = Hex(0xDBA855);
    static readonly Color Lime = Hex(0xE3CB9F), Teal = Hex(0x357B79), Copper = Hex(0xB96749);
    Transform ferryCar, townBell, hourHand, minuteHand;
    Vector3 ferryStart, ferryEnd;
    Renderer ovenSmoke, ferryPassengers;
    AudioSource bellVoice, ferryWheels;
    int bellHour = -1;
    readonly Material[] quarterMaterials = new Material[TownViews.Length];

    void BuildTown(Material masonry)
    {
        var random = new System.Random(5483);
        var smokeMaterial = LandscapeMaterial("OvenSmoke", "Woodsmoke in the morning air");
        var peopleMaterial = LandscapeMaterial("Townspeople", "Coats, aprons and woven scarves");
        for (int i = 0; i < TownViews.Length; ++i)
        {
            var place = TownViews[i];
            var root = new GameObject(place.Quarter).transform;
            root.SetParent(transform, false);
            root.SetLocalPositionAndRotation(place.Floor, place.Facing);
            var district = new Material(masonry) { name = place.Quarter + " stone and windows" };
            district.SetFloat("_Quarter", i + 1);
            quarterMaterials[i] = district;
            generatedAssets.Add(district);
            var g = new Geometry();
            // The lower streets sit beneath the flying lanes. Roofs step down
            // toward the valley and the higher old town rises behind the quay.
            Island(g, random, new(0,-1.35f,-3), 14, 11, 32);
            Block(g, new(0,-1.5f,-2), 5.6f, 6, 1.48f, Hex(0xAC9580));
            if (i == 0) BuildOvenRow(g, root, random, smokeMaterial);
            if (i == 1) BuildSpindleQuay(g, root, random, masonry);
            if (i == 2) BuildBelfryWard(g, root, random, masonry);
            MakeMesh(place.Name, g, root, district, blocksSight:true);
            MakeNeighbors(i, root, peopleMaterial);
        }
        UpdateTown();
    }

    // A four-sided spar works for sash frames, clotheslines, hitching rails and cables.
    static void Spar(Geometry g, Vector3 a, Vector3 b, float radius, Color tint)
    {
        Vector3 direction = (b - a).normalized;
        Vector3 u = Vector3.Cross(direction, Mathf.Abs(direction.y) > .9f ? Vector3.forward : Vector3.up).normalized * radius;
        Vector3 v = Vector3.Cross(direction, u);
        var end = new[] { a-u-v, a+u-v, a+u+v, a-u+v };
        var other = new[] { b-u-v, b+u-v, b+u+v, b-u+v };
        g.Band(end, other, tint, .12f);
        Surface(g, other[0], other[1], other[2], other[3], tint, 0);
    }

    static void Lathe(Geometry g, Vector3 basePoint, Color tint, Vector2[] profile, float depth = 1, int sides = 10)
    {
        Vector3[] previous = null;
        foreach (var ring in profile)
        {
            var row = new Vector3[sides];
            for (int j = 0; j < sides; ++j)
            {
                float a = j * Tau / sides;
                row[j] = basePoint + new Vector3(Mathf.Sin(a) * ring.y, ring.x, Mathf.Cos(a) * ring.y * depth);
            }
            if (previous != null) g.Band(previous, row, tint, .10f);
            previous = row;
        }
    }

    static void Cottage(Geometry g, System.Random r, Vector3 p, float w, float depth, float h, Color roof)
    {
        Island(g, r, p - Vector3.up * .45f, w + 3, depth + 3.3f, 19f + w);
        int start=g.Colors.Count;
        Lodge(g, p, w, depth, h, roof);
        byte windowGroup=(byte)(8+Mathf.RoundToInt(Mathf.Repeat(p.x*.374f+p.z*.217f,1)*40));
        for(int i=start;i<g.Colors.Count;i++)
        {
            var pigment=g.Colors[i];
            if(pigment.a!=0) continue;
            pigment.a=windowGroup;
            g.Colors[i]=pigment;
        }
        Block(g, p + new Vector3(-w * .55f,h,0), .30f,.34f,depth * .92f + 1f, Hex(0x977263));
    }

    internal void LightScoutLamp(int site, int star)
    {
        Material district = quarterMaterials[site];
        Color tint = StarColor(star);
        if (district.GetColor("_ScoutLamp") == tint) return;
        district.SetColor("_ScoutLamp", tint);
        district.SetFloat("_LampLitAt", Time.time);
    }

    static void Lamp(Geometry g, Vector3 p, bool receivesScout = false)
    {
        Block(g,p - Vector3.up * .1f,.19f,.16f,.1f, BeamInk);
        // The three signal lamps share the district mesh. Glass alpha 2 marks
        // their panes for the highlands shader, distinct from household windows.
        Color32 glass = new(211,159,82,receivesScout ? (byte)2 : (byte)0);
        Vector3 x = Vector3.right * .15f, z = Vector3.forward * .13f, h = Vector3.up * .33f;
        var corners = new[] { p-x-z,p+x-z,p+x+z,p-x+z };
        for (int i = 0; i < 4; ++i)
        {
            Vector3 a = corners[i], b = corners[(i+1)%4];
            g.Triangle(a,a+h,b+h,glass,glass,glass); g.Triangle(a,b+h,b,glass,glass,glass);
            Spar(g,a,a+h,.018f,BeamInk);
        }
        Block(g,p+h,.20f,.17f,.07f,Brass);
    }

    static void Loaf(Geometry g, Vector3 p, float size)
    {
        Lathe(g, p, Hex(0xD99554), new Vector2[] { new(0,.32f*size), new(.10f*size,.39f*size),
            new(.24f*size,.28f*size), new(.31f*size,.09f*size), new(.315f*size,0) }, .62f);
        for (int j=-1;j<=1;j++)
        {
            float x=j*.13f*size, y=(j==0?.31f:.285f)*size;
            Spar(g,p+new Vector3(x-.03f*size,y,-.09f*size),p+new Vector3(x+.04f*size,y,.07f*size),.014f*size,Lime);
        }
    }

    static void Footbridge(Geometry g, Vector3 a, Vector3 b, float width, Color planks)
    {
        Vector3 span=b-a, right=Vector3.Cross(Vector3.up,span).normalized*width*.5f;
        int count=Mathf.Max(3,Mathf.CeilToInt(span.magnitude/.56f));
        for(int j=0;j<count;j++)
        {
            Vector3 back=a+span*(j/(float)count), front=back+span*(.96f/count);
            front.y=back.y;
            Surface(g,back-right,back+right,front+right,front-right,j%5==0?Color.Lerp(planks,Wood,.25f):planks,.12f);
            if(j%4==0 || j==count-1)
                for(int s=-1;s<=1;s+=2) Spar(g,back+right*s-Vector3.up*.18f,back+right*s+Vector3.up*.84f,.052f,Wood);
        }
        for(int s=-1;s<=1;s+=2)
        {
            Vector3 side=right*s;
            Spar(g,a+side+Vector3.up*.79f,b+side+Vector3.up*.79f,.048f,Wood);
            Spar(g,a+side-Vector3.up*.14f,b+side-Vector3.up*.14f,.12f,BeamInk);
        }
    }

    static void HerbBox(Geometry g, Vector3 p)
    {
        Lathe(g,p,Hex(0xBB7656),new Vector2[]{new(0,.18f),new(.29f,.24f),new(.32f,.265f),new(.37f,.265f),new(.37f,.225f)},.90f);
        for(int i=0;i<14;i++)
        {
            float a=i*2.4f;
            var stem=p+new Vector3(Mathf.Cos(a)*.08f,.34f,Mathf.Sin(a)*.08f);
            Vector3 top=stem+new Vector3(Mathf.Cos(a)*.18f,.22f+.19f*Mathf.Sin(i*3.2f),Mathf.Sin(a)*.18f);
            Vector3 side=new(-Mathf.Sin(a)*.058f,0,Mathf.Cos(a)*.058f);
            Vector3 mid=Vector3.Lerp(stem,top,.55f)+Vector3.up*.04f;
            Surface(g,stem,mid+side,top,mid-side,i%3==0?Hex(0x7EAD70):Hex(0x548560),.15f);
        }
    }

    void BuildOvenRow(Geometry g, Transform root, System.Random r, Material smokeMaterial)
    {
        // The high halves of the shutters swing out, leaving the upper sky open.
        Block(g,new(0,0,2.3f),2.75f,.27f,.83f,Hex(0xBB8B71));
        Block(g,new(0,.83f,2.30f),2.85f,.43f,.12f,Wood);
        for(int x=-2;x<=2;x++) Block(g,new(x*.97f,.15f,2.02f),.39f,.024f,.48f,Hex(0xA17A65));
        Block(g,new(0,.78f,2.02f),2.72f,.034f,.033f,Brass);
        // A woven cooling cloth gives the scored crusts a pale background.
        Block(g,new(-1.19f,.949f,2.29f),.92f,.30f,.008f,Hex(0xDFCAA3));
        for (int j=0;j<3;j++) Block(g,new(-2.00f+.06f*j,.957f,2.29f),.011f,.301f,.002f,Teal);
        for (int s=-1;s<=1;s+=2)
        {
            Block(g,new(s*2.65f,0,2.36f),.23f,.30f,3.55f,Lime);
            Block(g,new(s*2.48f,.97f,2.04f),.07f,.11f,2.52f,Wood);
            Block(g,new(s*2.66f,3.31f,2.36f),.31f,.34f,.13f,Wood);
            Vector3 hinge=new(s*2.48f,1f,2.68f), tip=hinge+new Vector3(s*.52f,0,.85f);
            Surface(g,hinge,tip,tip+Vector3.up*1.92f,hinge+Vector3.up*1.92f,Teal,.12f);
            for (int slat=0;slat<8;slat++)
            {
                Vector3 y=Vector3.up*(.10f+.24f*slat);
                Spar(g,hinge+y,tip+y,.035f,Hex(0x74AAAA));
            }
        }
        Spar(g,new(-2.9f,3.52f,2.4f),new(2.9f,3.52f,2.4f),.12f,BeamInk);
        for(int s=-1;s<=1;s+=2)
            Spar(g,new(s*2.58f,2.88f,2.41f),new(s*1.95f,3.47f,2.41f),.075f,Wood);
        // An awning down the side street, russet tiled roofs and a lit oven mouth.
        for(int j=0;j<7;j++)
        {
            float x=-7.3f+j*.63f;
            Surface(g,new(x,3.55f,3.1f),new(x+.63f,3.55f,3.1f),new(x+.63f,2.8f,5.75f),new(x,2.8f,5.75f),j%2==0?Copper:Lime,.12f);
        }
        Spar(g,new(-3.1f,0,5.72f),new(-3.1f,2.86f,5.72f),.065f,Wood);
        Block(g,new(-4.7f,0,4.7f),1.3f,.52f,.9f,Wood);
        for(int j=0;j<4;j++) Loaf(g,new(-5.58f+j*.55f,.9f,4.68f),.8f);
        Loaf(g,new(-.84f,.96f,2.3f),1); Loaf(g,new(-1.59f,.96f,2.36f),.86f);
        HerbBox(g,new(1.32f,.95f,2.32f));
        Lamp(g,new(2.04f,.95f,2.26f),true);
        Lodge(g,new(0,0,-5.4f),4.7f,2.6f,2.8f,Copper);
        Cottage(g,r,new(8,-3.7f,9),2.9f,1.8f,3.6f,Copper);
        Cottage(g,r,new(-12,-4.2f,14),3.8f,2,4,Hex(0x974F45));
        Cottage(g,r,new(17,-1.5f,-3),3.5f,2.1f,3.1f,Hex(0xCC855F));
        Cottage(g,r,new(-10,-.5f,-12),3.8f,2.0f,3.5f,Copper);
        Cottage(g,r,new(24,-4.4f,19),3.4f,1.7f,3.2f,Hex(0xB47656));
        Footbridge(g,new(4.4f,-.04f,2.5f),new(8,-3.72f,6.3f),1.3f,Wood);
        Footbridge(g,new(-5.2f,-.06f,3.3f),new(-10f,-4.23f,11.4f),1.4f,Hex(0xAE8573));
        Footbridge(g,new(11f,-3.73f,10.3f),new(21f,-4.44f,17.5f),1.2f,Wood);
        var smoke = new Geometry();
        foreach (Vector3 chimney in new Vector3[] { new(6.405f,2.55f,9),new(-14.09f,2.63f,14),new(15.075f,4.53f,-3) })
        {
            for(int k=0;k<5;k++)
            {
                int first=smoke.Vertices.Count;
                Surface(smoke,chimney+new Vector3(-1,0,0),chimney+new Vector3(1,0,0),
                    chimney+new Vector3(1,1,0),chimney+new Vector3(-1,1,0),Color.white,0);
                for(int j=first;j<smoke.Vertices.Count;j++)
                {
                    smoke.Data.Add(new Vector2(k*.20f, chimney.x * .137f));
                    var delta=smoke.Vertices[j]-chimney;
                    smoke.Colors[j]=new Color(delta.x*.5f+.5f,delta.y,0,1);
                }
            }
        }
        ovenSmoke=MakeMesh("Morning oven smoke",smoke,root,smokeMaterial).GetComponent<MeshRenderer>();
        ovenSmoke.localBounds = new Bounds(new(0,6,5),new(48,19,40));
    }

    Vector3 FerryCable(float t) => Vector3.Lerp(ferryStart, ferryEnd, t) - Vector3.up * (22f*t*(1f-t));

    void BuildSpindleQuay(Geometry g, Transform root, System.Random r, Material masonry)
    {
        Color boards=Hex(0xAE8670);
        for(int i=0;i<26;i++) Block(g,new(0,-.12f,-4.5f+i*.39f),5.1f,.185f,.12f,i%4==0?Wood:boards);
        // The first cable shoe is on the platform. The other is mounted on the
        // existing upper village quay, in that landmark's own coordinates.
        ferryStart=new(-4.1f,4.37f,5.05f);
        Vector3 upperQuay=ValleyCenter+Quaternion.Euler(0,116,0)*new Vector3(31,33,273-18);
        ferryEnd=root.InverseTransformPoint(upperQuay);
        Vector3 cross = Vector3.Cross(Vector3.up,ferryEnd-ferryStart).normalized;
        for(int i=0;i<20;i++)
        {
            Vector3 a=FerryCable(i/20f), b=FerryCable((i+1)/20f);
            for(int s=-1;s<=1;s+=2) Spar(g,a+cross*.20f*s,b+cross*.20f*s,.052f,BeamInk);
        }
        for(int s=-1;s<=1;s+=2)
        {
            Vector3 post = ferryStart + cross * (s*1.90f);
            Spar(g,new(post.x,0,post.z),post,.14f,Teal);
            Vector3 far = ferryEnd + cross*(s*2.2f);
            Spar(g,far-Vector3.up*11.45f,far,.17f,Teal);
        }
        Spar(g,ferryStart-cross*2.1f,ferryStart+cross*2.1f,.17f,Brass);
        Spar(g,ferryEnd-cross*2.4f,ferryEnd+cross*2.4f,.20f,Brass);
        Vector3 rail=Vector3.ProjectOnPlane(ferryEnd-ferryStart,Vector3.up).normalized;
        Vector3 upperDeck=ferryEnd+cross*2.12f-Vector3.up*4.38f;
        Footbridge(g,upperDeck-rail*2.5f,upperDeck+rail*2.5f,2.1f,boards);
        Footbridge(g,upperDeck+rail*2.5f,upperDeck+rail*10-cross*2-Vector3.up*5.8f,1.6f,boards);
        var cabin=new Geometry();
        Block(cabin,new(0,-4.1f,0),1.04f,1.35f,.80f,Teal);
        Block(cabin,new(0,-4.14f,0),.98f,1.29f,.09f,BeamInk);
        Block(cabin,new(0,-3.87f,0),1.045f,1.355f,.045f,Hex(0xD4B178));
        Block(cabin,new(0,-3.34f,0),1.10f,1.4f,.09f,Brass);
        for(int s=-1;s<=1;s+=2)
        for(int t=-1;t<=1;t+=2) Block(cabin,new(s*.98f,-3.29f,t*1.26f),.07f,.07f,1.25f,Teal);
        Block(cabin,new(0,-2.08f,0),1.17f,1.46f,.16f,Hex(0x416266));
        Block(cabin,new(0,-1.925f,0),1.04f,1.33f,.062f,Teal);
        for(int s=-1;s<=1;s+=2)
        {
            Spar(cabin,new(s*1.048f,-3.51f,-.26f),new(s*1.048f,-3.68f,0),.022f,Lime);
            Spar(cabin,new(s*1.048f,-3.68f,0),new(s*1.048f,-3.47f,.33f),.022f,Lime);
        }
        Spar(cabin,new(0,-1.94f,-.93f),new(0,-.15f,0),.075f,BeamInk);
        Spar(cabin,new(0,-1.94f,.93f),new(0,-.15f,0),.075f,BeamInk);
        Block(cabin,new(0,-.21f,0),.29f,.42f,.21f,Brass);
        Lamp(cabin,new(.02f,-3.2f,1.36f));
        ferryCar=MakeMesh("Passenger cable car",cabin,root,masonry);
        var passengers=new Geometry();
        Passenger(passengers,new(.39f,-4.02f,.60f),Copper,false);
        Passenger(passengers,new(-.46f,-4.02f,-.40f),Hex(0x555F81),false);
        ferryPassengers=MakeMesh("Passengers",passengers,ferryCar,masonry).GetComponent<Renderer>();
        var carBody=ferryCar.gameObject.AddComponent<BoxCollider>();
        carBody.center=new(0,-3.70f,0); carBody.size=new(2.08f,.80f,2.70f);
        ferryCar.localRotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(ferryEnd-ferryStart,Vector3.up));
        ferryWheels=ferryCar.gameObject.AddComponent<AudioSource>();
        ferryWheels.playOnAwake=false; ferryWheels.spatialBlend=1; ferryWheels.dopplerLevel=0;
        ferryWheels.rolloffMode=AudioRolloffMode.Linear; ferryWheels.minDistance=4; ferryWheels.maxDistance=64;
        const int hz=16000;
        var hum=AudioClip.Create("Cable on the sheaves",hz,1,hz,false);
        var samples=new float[hz];
        for(int n=0;n<hz;n++)
        {
            float a=n*Tau/hz;
            samples[n]=(.23f+.035f*Mathf.Cos(7*a))*Mathf.Sin(91*a)+.12f*Mathf.Sin(184*a)
                +.05f*Mathf.Cos(13*a)*Mathf.Sin(367*a);
        }
        hum.SetData(samples,0); generatedAssets.Add(hum);
        ferryWheels.clip=hum; ferryWheels.loop=true; ferryWheels.volume=0;
        Block(g,new(3.25f,0,3.8f),.28f,.28f,2.5f,Teal);
        Spar(g,new(3.25f,2.55f,3.8f),new(2.47f,2.55f,3.8f),.06f,Brass);
        Lamp(g,new(2.53f,2.08f,3.8f),true);
        for(int i=0;i<3;i++)
        {
            Vector3 p=new(2.9f+i*.84f,0,4.48f+i%2*.6f);
            Block(g,p,.39f,.34f,.64f,boards);
            Spar(g,p+new Vector3(-.37f,.03f,-.35f),p+new Vector3(.37f,.60f,-.35f),.045f,Wood);
        }
        Cottage(g,r,new(9,-2.4f,7.2f),3.4f,2.1f,2.9f,Teal);
        Cottage(g,r,new(13,-1.4f,-4),4.8f,2.4f,3.3f,Hex(0x49666E));
        Lodge(g,new(-2.2f,0,-5.6f),4.1f,2.2f,2.9f,Teal);
        Footbridge(g,new(4.1f,0,2.8f),new(7.2f,-2.4f,4.8f),1.75f,boards);
        Footbridge(g,new(5.3f,-.02f,-2.8f),new(9,-1.4f,-2.8f),1.6f,boards);
    }

    void BuildBelfryWard(Geometry g, Transform root, System.Random r, Material masonry)
    {
        Color stone=Hex(0xABA0AC), coping=Hex(0xE0C49D);
        Block(g,new(0,0,3.9f),5.4f,.36f,.52f,stone);
        for(int i=0;i<11;i++) Block(g,new(-4.96f+i*.99f,.52f,3.90f),.483f,.41f,.12f,coping);
        // The open belfry hangs beside the viewing terrace.
        Vector3 bell=new(3.85f,3.52f,4.8f);
        for(int s=-1;s<=1;s+=2)
        {
            Vector3 p=bell+Vector3.right*(s*1.48f);
            Block(g,new(p.x,0,p.z),.25f,.38f,3.6f,stone);
            Block(g,new(p.x,2.85f,p.z),.31f,.43f,.23f,coping);
        }
        // Individual voussoirs span the opening. A line of dark mortar
        // between them stays legible against the evening sky.
        Vector3 Arch(float a,float radius,float z) => bell+new Vector3(Mathf.Cos(a)*radius,.01f+Mathf.Sin(a)*radius*.78f,z);
        for(int i=0;i<9;i++)
        {
            float a=Mathf.PI*i/9+.009f,b=Mathf.PI*(i+1)/9-.009f;
            float outer=i==4?1.88f:1.75f;
            var p=Arch(a,1.22f,-.39f); var q=Arch(b,1.22f,-.39f);
            var u=Arch(a,outer,-.39f); var v=Arch(b,outer,-.39f);
            var depth=Vector3.forward*.78f;
            Color block=i==4?coping:i%2==0?stone:Hex(0x928796);
            Surface(g,p,q,v,u,block,.16f); Surface(g,p+depth,u+depth,v+depth,q+depth,block,.14f);
            Surface(g,p,p+depth,q+depth,q,Hex(0x877D86),.1f);
            Surface(g,u,v,v+depth,u+depth,block,.1f);
            Surface(g,p,u,u+depth,p+depth,block,.1f);
            Surface(g,q,q+depth,v+depth,v,block,.1f);
        }
        Spar(g,bell-Vector3.right*1.6f,bell+Vector3.right*1.6f,.124f,Wood);
        var metal=new Geometry();
        Lathe(metal,Vector3.zero,Hex(0xC59565),new Vector2[] { new(-1.27f,.77f),new(-1.20f,.80f),
            new(-1.11f,.67f),new(-.85f,.48f),new(-.47f,.37f),new(-.26f,.32f),new(-.18f,.21f),new(-.18f,0) },1,16);
        Lathe(metal,Vector3.zero,Brass,new Vector2[]{new(-1.19f,.799f),new(-1.15f,.75f)},1,16);
        Lathe(metal,Vector3.zero,Brass,new Vector2[]{new(-.73f,.459f),new(-.70f,.448f)},1,16);
        Spar(metal,new(0,-.20f,0),new(0,-1.35f,0),.08f,BeamInk);
        Lathe(metal,new(0,-1.42f,0),BeamInk,new Vector2[] { new(-.06f,0),new(0,.14f),new(.16f,.1f) });
        townBell=MakeMesh("Hours bell",metal,root,masonry);
        townBell.localPosition=bell;
        Spar(g,bell+Vector3.right*.91f,bell+new Vector3(.91f,-2.7f,.1f),.026f,Wood);
        Lamp(g,new(-4.38f,.64f,3.89f),true);
        Cottage(g,r,new(-8.7f,-3f,8.4f),3.1f,1.95f,3.15f,Hex(0x766481));
        Cottage(g,r,new(-17,-1.9f,1),4.5f,2.5f,3.1f,Hex(0x617379));
        Cottage(g,r,new(15,-2,11),3,1.85f,3.15f,Hex(0x827785));
        Lodge(g,new(0,0,-6.5f),4.2f,2.8f,3f,Hex(0x726785));
        Footbridge(g,new(-4.2f,-.04f,3.2f),new(-7.1f,-3f,5.95f),1.45f,coping);
        Footbridge(g,new(5.15f,-.03f,2.3f),new(12.4f,-2f,8.1f),1.5f,coping);
        BuildWardClock(g,root,masonry);
        // A flower bed on the quiet parapet, planted where a resident can reach it.
        Block(g,new(-2.95f,.57f,3.82f),.84f,.25f,.24f,Copper);
        for(int i=0;i<12;i++)
        {
            Vector3 p=new(-3.68f+.13f*i,.77f,3.8f+.11f*Mathf.Sin(i*2.4f));
            var blossom=p+new Vector3(.09f*Mathf.Sin(i),.24f+.13f*Mathf.Cos(i),0);
            Spar(g,p,blossom,.021f,Teal);
            Vector3 leaf=Vector3.Lerp(p,blossom,.4f);
            g.Face(leaf,leaf+new Vector3(.14f,.09f,0),leaf+new Vector3(.09f,-.01f,.04f),Hex(0x78955D));
            Lathe(g,blossom,i%3==0?Lime:Hex(0xAB769D),new Vector2[] {new(-.04f,.025f),new(.04f,.073f),new(.06f,0)},1,5);
        }
        bellVoice=townBell.gameObject.AddComponent<AudioSource>();
        bellVoice.playOnAwake=false; bellVoice.spatialBlend=1; bellVoice.dopplerLevel=0;
        bellVoice.rolloffMode=AudioRolloffMode.Linear; bellVoice.minDistance=6; bellVoice.maxDistance=175;
        bellVoice.volume=.23f;
        const int hz=22050;
        var clip=AudioClip.Create("Belfry bronze",hz*3,1,hz,false);
        var samples=new float[clip.samples];
        for(int n=0;n<samples.Length;n++)
        {
            float t=n/(float)hz, a=Tau*261.6f*t;
            samples[n]=Mathf.Min(1f,t*95f)*Mathf.Min(1f,(3f-t)*8f)*
                (.48f*Mathf.Sin(a)*Mathf.Exp(-1.6f*t)+.25f*Mathf.Sin(2.405f*a)*Mathf.Exp(-2.4f*t)+.13f*Mathf.Sin(3.018f*a)*Mathf.Exp(-3.6f*t));
        }
        clip.SetData(samples,0); bellVoice.clip=clip; generatedAssets.Add(clip);
    }

    void BuildWardClock(Geometry g,Transform root,Material masonry)
    {
        Vector3 basePoint=new(-8.5f,-.2f,8.45f);
        Color stone=Hex(0xCABBAA), slate=Hex(0x66747F);
        Block(g,basePoint,1.37f,1.27f,4.7f,stone);
        Block(g,basePoint+Vector3.up*2.04f,1.44f,1.32f,.19f,slate);
        Block(g,basePoint+Vector3.up*4.61f,1.55f,1.42f,.24f,slate);
        Lathe(g,basePoint+Vector3.up*4.85f,Teal,new Vector2[]{new(0,2.01f),new(.79f,1.14f),new(1.85f,.24f),new(2.03f,0)},.94f,8);
        Vector3 center=basePoint+new Vector3(0,3.39f,-1.29f);
        Vector3 Rim(float angle,float radius,float z) => center+new Vector3(Mathf.Sin(angle)*radius,Mathf.Cos(angle)*radius,z);
        for(int i=0;i<24;i++)
        {
            float a=i*Tau/24,b=(i+1)*Tau/24;
            g.Face(center,Rim(a,.98f,0),Rim(b,.98f,0),Hex(0x354E56));
            Surface(g,Rim(a,.98f,-.008f),Rim(b,.98f,-.008f),Rim(b,1.072f,-.008f),Rim(a,1.072f,-.008f),Brass,.05f);
            if(i%2==0) Spar(g,Rim(a,i%6==0?.72f:.80f,-.03f),Rim(a,.88f,-.03f),i%6==0?.034f:.019f,Lime);
        }
        Transform Hand(string name,float length,float width,float z)
        {
            var hand=new Geometry();
            Surface(hand,new(-width,0,0),new(0,length,0),new(width,0,0),new(0,-.14f,0),Lime,0);
            var result=MakeMesh(name,hand,root,masonry); result.localPosition=center+Vector3.forward*z;
            return result;
        }
        hourHand=Hand("Hour hand",.55f,.065f,-.052f);
        minuteHand=Hand("Minute hand",.80f,.039f,-.067f);
    }

    void UpdateTown()
    {
        float day=DayFraction;
        bool ovens=day>.94f || day<.36f;
        ovenSmoke.enabled=ovens;
        // Five round trips, starting and ending at rest at the lower quay.
        float timetable=Mathf.Repeat(day-.978f,1f);
        bool inService=timetable<.625f;
        float leg=inService ? Mathf.PingPong(timetable*16f,1) : 0;
        float crossing=Mathf.InverseLerp(.20f,.80f,leg);
        ferryCar.localPosition=FerryCable(Mathf.SmoothStep(0,1,crossing));
        ferryPassengers.enabled=inService;
        float pace=4f*crossing*(1f-crossing);
        if(pace>0)
        {
            ferryWheels.volume=pace*.23f;
            ferryWheels.pitch=.83f+.23f*pace;
            if(!ferryWheels.isPlaying) ferryWheels.Play();
        }
        else if(ferryWheels.isPlaying) ferryWheels.Stop();
        float hours=Mathf.Repeat(day+.25f,1f)*24f;
        hourHand.localRotation=Quaternion.Euler(0,0,-hours*30f);
        minuteHand.localRotation=Quaternion.Euler(0,0,-hours*360f);
        int hour=Mathf.FloorToInt(hours);
        float seconds=(hours-hour)*(DaySeconds/24f);
        bool awake=hour>=6 && hour<=21;
        float swing=awake && seconds<4f ? 23f*Mathf.Sin(seconds*5.8f)*Mathf.Exp(-seconds*.70f) : 0;
        townBell.localRotation=Quaternion.Euler(swing,0,0);
        if (hour!=bellHour && awake && seconds<.45f && bellHour>=0) bellVoice.Play();
        bellHour=hour;
        UpdateNeighbors(day);
    }
}
