using UnityEngine;

public sealed partial class FlightLandscape
{
    sealed class Neighbor
    {
        internal Transform Body;
        internal Renderer Renderer;
        internal readonly MaterialPropertyBlock Pose = new();
        internal Vector3 From, To;
    }
    readonly Neighbor[] neighbors = new Neighbor[3];
    static readonly int StrideId = Shader.PropertyToID("_Stride");

    static void Passenger(Geometry g, Vector3 p, Color coat, bool baker)
    {
        var skin=baker?Hex(0xAB7153):Hex(0xBD8965);
        Color cloth=Hex(0x394957), hair=Hex(0x443837);
        for(int side=-1;side<=1;side+=2)
        {
            float x=side*.12f;
            Spar(g,p+new Vector3(x,.12f,0),p+new Vector3(x,.75f,0),.082f,cloth);
            Block(g,p+new Vector3(x,0,.035f),.096f,.143f,.13f,BeamInk);
        }
        Lathe(g,p,coat,new Vector2[] { new(.60f,.25f),new(.85f,.235f),new(1.20f,.275f),new(1.34f,.18f),new(1.35f,0) },.70f,8);
        if(baker)
            Surface(g,p+new Vector3(-.16f,.65f,.17f),p+new Vector3(.16f,.65f,.17f),
                p+new Vector3(.13f,1.24f,.18f),p+new Vector3(-.13f,1.24f,.18f),Lime,.08f);
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 shoulder=p+new Vector3(side*.22f,1.24f,0);
            Vector3 elbow=p+new Vector3(side*.32f,.99f,.02f), hand=p+new Vector3(side*.26f,.87f,.17f);
            Spar(g,shoulder,elbow,.087f,coat); Spar(g,elbow,hand,.068f,coat);
            Lathe(g,hand,skin,new Vector2[] {new(-.07f,.045f),new(.045f,.072f),new(.09f,.038f)},.86f,7);
        }
        Lathe(g,p,skin,new Vector2[] {new(1.28f,.095f),new(1.39f,.11f),new(1.47f,.157f),new(1.61f,.155f),new(1.69f,.085f)},.92f,8);
        Lathe(g,p,baker?Lime:hair,new Vector2[] {new(1.56f,.155f),new(1.62f,baker?.195f:.164f),new(1.74f,.12f),new(1.78f,0)},.95f,8);
        Lathe(g,p,baker?Copper:Brass,new Vector2[]{new(1.29f,.15f),new(1.36f,.145f)},.92f,8);
    }

    void MakeNeighbors(int quarter, Transform root, Material material)
    {
        var local = new Geometry();
        Color coat = quarter==0 ? Hex(0x728F91) : quarter==1 ? Hex(0xAB7853) : Hex(0x7A6B90);
        Passenger(local,Vector3.zero,coat,quarter==0);
        if(quarter==0) Loaf(local,new(0,.89f,.25f),.65f);
        if(quarter==1) Block(local,new(.25f,.58f,.18f),.18f,.15f,.28f,Teal);
        if(quarter==2) Lamp(local,new(-.27f,.51f,.21f));
        foreach(Vector3 p in local.Vertices)
        {
            // The lower legs and forearms swing in opposite phases.
            float leg=Mathf.Clamp01((.65f-p.y)/.52f);
            float arm=Mathf.Abs(p.x)>.22f ? Mathf.Clamp01((1.27f-p.y)/.45f) : 0;
            local.Data.Add(new(Mathf.Sign(p.x)*(leg-arm),0));
        }
        var body=MakeMesh(quarter==0?"Morning baker":quarter==1?"Quay porter":"Lantern keeper",local,root,material);
        Vector3[] starts={new(-4.8f,0,2.8f),new(3.2f,0,2.1f),new(-4.45f,0,2.9f)};
        Vector3[] ends={new(-2.9f,0,4.35f),new(-1.7f,0,3.6f),new(3.65f,0,3f)};
        neighbors[quarter]=new Neighbor{Body=body,Renderer=body.GetComponent<Renderer>(),From=starts[quarter],To=ends[quarter]};
    }

    void UpdateNeighbors(float day)
    {
        for(int i=0;i<neighbors.Length;i++)
        {
            var n=neighbors[i];
            float shift=Mathf.Repeat(day-(i==0?.94f:i==1?.958f:.43f),1);
            float duration=i==0?.43f:i==1?.66f:.65f;
            bool working=shift<duration;
            if(n.Renderer.enabled!=working) n.Renderer.enabled=working;
            if(!working) continue;
            float cycle=Mathf.Repeat(day*DaySeconds/(i==0?17f:i==1?24f:34f)+i*.18f,1);
            float phase=cycle*2, leg=Mathf.Repeat(phase,1);
            float walk=Mathf.SmoothStep(0,1,Mathf.Clamp01(leg/.72f));
            float t=phase<1 ? walk : 1f-walk;
            Vector3 path=n.To-n.From;
            float yaw=Mathf.Atan2(path.x,path.z)*Mathf.Rad2Deg + (phase<1?0:180)
                +180f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.77f,.95f,leg));
            float stride=Mathf.Sin(walk*path.magnitude*9f)*Mathf.Sin(walk*Mathf.PI);
            Vector3 work=Vector3.Lerp(n.From,n.To,t);
            float onStreet=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(shift,duration-shift)/.024f));
            if(onStreet<1)
            {
                Vector3 door=i==0?new(-2.8f,0,-4.5f):i==1?new(-2.2f,0,-5.5f):new(1.6f,0,-5.5f);
                Vector3 route=work-door;
                yaw=Mathf.Atan2(route.x,route.z)*Mathf.Rad2Deg+(shift<duration*.5f?0:180);
                stride=Mathf.Sin(onStreet*route.magnitude*9f);
                work=Vector3.Lerp(door,work,onStreet);
            }
            n.Body.SetLocalPositionAndRotation(work+Vector3.up*(.024f*stride*stride),Quaternion.Euler(0,yaw,0));
            n.Pose.SetFloat(StrideId,stride);
            n.Renderer.SetPropertyBlock(n.Pose);
        }
    }
}
