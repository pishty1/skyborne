using UnityEngine;

internal sealed partial class ArrivalDrive
{
    const float BridgeZ = -51f;
    readonly Transform[] scouts = new Transform[2];
    readonly Transform[] quills = new Transform[4];

    void BuildCutoff(Shape land)
    {
        var light = new Shape();
        const int stone = 0x716B60, cap = 0xAF9C78, iron = 0x2A3538;
        // The upper railway spans the whole hollow. The inner ring is 16 metres wide.
        for(int arch=-2;arch<=2;arch++)
        {
            float x=Bend(BridgeZ)+arch*18;
            Vector3 Point(int i,float radius,float depth)
            {
                float angle=i*Mathf.PI/32;
                return new Vector3(x+Mathf.Cos(angle)*radius,4.3f+Mathf.Sin(angle)*radius,BridgeZ+depth);
            }
            for(int i=0;i<32;i++)
            {
                land.Wing(Point(i,8,-2),Point(i,8,2),Point(i+1,8,2),Point(i+1,8,-2),i%2==0?0x514D49:0x464442);
                foreach(int sign in new[]{-1,1})
                {
                    Vector3 a=Point(i,8.85f,sign*2),b=Point(i+1,8.85f,sign*2);
                    land.Wing(a,b,new(b.x,14,b.z),new(a.x,14,a.z),stone);
                    land.Wing(Point(i,8,sign*2),Point(i+1,8,sign*2),b,a,i%2==0?cap:0x95846E);
                }
            }
            foreach(int side in new[]{-1,1})
            {
                land.Box(new(x+side*8.5f,2.12f,BridgeZ),new(1,4.36f,4),stone);
                land.Box(new(x+side*8.92f,9.15f,BridgeZ),new(.16f,9.7f,4),stone);
                land.Box(new(x+side*8.5f,4.18f,BridgeZ),new(1.38f,.26f,4.48f),cap);
                land.Box(new(x+side*8.5f,.43f,BridgeZ),new(1.5f,.97f,4.6f),stone);
                for(int j=0;j<6;j++)land.Box(new(x+side*8.5f,.99f+j*.53f,BridgeZ),new(1.03f,.04f,4.06f),0x474946);
            }
        }
        land.Box(new(Bend(BridgeZ),14,BridgeZ),new(90,.43f,4.52f),cap);
        for(int i=-40;i<=40;i++)
            land.Box(new(Bend(BridgeZ)+i*1.1f,14.76f,BridgeZ-2),new(.072f,1.18f,.072f),iron);
        foreach(float y in new[]{14.63f,15.31f}) land.Box(new(Bend(BridgeZ),y,BridgeZ-2),new(89,.066f,.07f),iron);

        // Sodium lanterns on the telegraph line. Their pools share this 34 m spacing.
        for(int i=-4;i<=2;i++)
        {
            float z=i*34, x=Bend(z)-3.7f;
            Vector3 lamp=new(x+1.55f,4.52f,z);
            land.Rod(new(x,4.9f,z),lamp+Vector3.up*.19f,.046f,iron);
            land.Rod(new(x,4.24f,z),new(x+.89f,4.79f,z),.025f,iron);
            land.Cone(lamp,.35f,.22f,iron,16);
            light.Rod(lamp,lamp-Vector3.up*.06f,.28f,0xFFCC79,16);
            light.Oval(lamp-Vector3.up*.05f,new(.165f,.123f,.165f),0xFFF0BF);
        }
        Install(Node("Lantern glass",road,Vector3.zero),light,glow);
    }

    void BuildEscorts()
    {
        var body=new Shape();
        body.Oval(Vector3.zero,new(.062f,.061f,.206f),0xD8D1C1);
        body.Oval(new(0,.034f,.156f),new(.054f,.057f,.085f),0xE0CFB6);
        body.Rod(new(0,.03f,.207f),new(0,.026f,.29f),.014f,0x413227);
        body.Wing(new(-.04f,0,-.13f),new(-.114f,.012f,-.297f),new(.114f,.012f,-.297f),new(.04f,0,-.13f),0x3C4248);
        var feather=new Shape();
        feather.Wing(new(0,0,.083f),new(.353f,.045f,.042f),new(.387f,.033f,-.085f),new(0,0,-.098f),0xF4E8D5);
        feather.Wing(new(.353f,.045f,.042f),new(.538f,.003f,-.037f),new(.546f,0,-.135f),new(.387f,.033f,-.085f),0x918F86);
        for(int i=0;i<5;i++)
            feather.Wing(new(.51f,.01f,-.031f-i*.022f),new(.708f-i*.019f,-.036f,-.118f-i*.019f),
                new(.694f-i*.019f,-.04f,-.14f-i*.019f),new(.51f,0,-.066f-i*.022f),0x242D35);
        for(int i=0;i<2;i++)
        {
            var root=scouts[i]=Node("Dawn shearwater",stage,Vector3.zero);
            Install(root,body);
            for(int j=0;j<2;j++)
            {
                var wing=quills[2*i+j]=Node("Primaries",root,Vector3.zero);
                wing.localScale=new Vector3(j==0?-1:1,1,1);
                Install(wing,feather);
            }
        }
    }

    void GlideEscorts()
    {
        for(int i=0;i<2;i++)
        {
            var root=scouts[i];
            if(time>=14) { if(root.gameObject.activeSelf) root.gameObject.SetActive(false); continue; }
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float t=time-i*.79f, side=i==0?-1:1;
            float rise=Mathf.Max(0,t-4);
            float z=-124.2f+8.85f*time+i*2.25f;
            root.position=road.TransformPoint(new Vector3(Bend(z)+1.5f+side*(1.65f-.26f*t+.126f*rise*rise),
                11.1f-.85f*t+.20f*rise*rise+.19f*Mathf.Sin(t*1.7f),z));
            root.rotation=Quaternion.Euler(4-3*rise,side*(-4+rise*2),side*19*Mathf.Sin(t*.92f+1.3f));
            float beat=3+19*Mathf.Sin(t*13)*Mathf.Pow(Mathf.Max(0,Mathf.Cos(t*1.6f)),2);
            for(int j=0;j<2;j++) quills[i*2+j].localRotation=Quaternion.Euler(0,0,(j==0?-1:1)*beat);
        }
    }
}
