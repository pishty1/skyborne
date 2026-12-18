using UnityEngine;

internal sealed partial class ArrivalDrive
{
    const int Leather=0x302823, Charcoal=0x202327, Alloy=0xA8A397, Walnut=0x69452F;
    readonly Material cabin, glow, dials, radio;
    readonly Transform speedNeedle, revNeedle, steering;
    static readonly Quaternion PanelTilt=Quaternion.Euler(26,0,0);

    static Material Backlit(Material source,string artwork)
    {
        var m=new Material(source);
        m.SetFloat("_Lit",1);
        if(artwork!=null) m.mainTexture=Resources.Load<Texture2D>("Arrival/"+artwork);
        return m;
    }

    static void Faceplate(Transform parent,Material material,float width,float height)
    {
        var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.Destroy(panel.GetComponent<Collider>());
        panel.name=material.mainTexture.name;
        panel.transform.SetParent(parent,false);
        panel.transform.localScale=new Vector3(width,height,1);
        panel.GetComponent<MeshRenderer>().sharedMaterial=material;
    }

    static void Ring(Shape s,Vector3 center,float radius,float thickness,int finish,float start=0,float sweep=360)
    {
        const int count=64;
        Vector3 Surface(int i,int j)
        {
            float angle=(start+i*sweep/count)*Mathf.Deg2Rad;
            float section=j*Mathf.PI/6;
            float r=radius+thickness*Mathf.Cos(section);
            return center+new Vector3(r*Mathf.Cos(angle),r*Mathf.Sin(angle),thickness*Mathf.Sin(section));
        }
        for(int i=0;i<count;i++)
            for(int j=0;j<12;j++)
                s.Wing(Surface(i,j),Surface(i+1,j),Surface(i+1,j+1),Surface(i,j+1),finish);
    }

    Transform Gauge(Transform panel,Shape frame,float x,float radius,float angle)
    {
        Vector3 center=new(x,0,-.003f);
        Ring(frame,center,radius+.003f,.0038f,Alloy);
        Ring(frame,center,radius-.001f,.0016f,0x695135);
        frame.Rod(center+Vector3.back*.004f,center+Vector3.back*.010f,.009f,Charcoal,24);
        frame.Rod(center+Vector3.back*.01f,center+Vector3.back*.011f,.004f,Alloy,16);
        var needle=Node("Gauge needle",panel,center+Vector3.back*.003f);
        var pointer=new Shape();
        float tip=radius*.85f;
        pointer.Wing(new(-.002f,-.009f,0),new(-.0008f,tip,0),new(.0008f,tip,0),new(.002f,-.009f,0),0xFF6834);
        Install(needle,pointer,glow);
        needle.localRotation=Quaternion.Euler(0,0,angle);
        return needle;
    }

    void BuildDashboard(Shape s)
    {
        s.Box(new(0,.72f,.72f),new(1.86f,.32f,.245f),Charcoal);
        s.Box(new(0,.882f,.69f),new(1.86f,.046f,.21f),Leather);
        s.Rod(new(-.92f,.879f,.586f),new(.92f,.879f,.586f),.024f,Leather,24);
        s.Box(new(0,.787f,.58f),new(1.85f,.143f,.036f),Walnut);
        foreach(float y in new[]{.72f,.851f})
            s.Box(new(0,y,.559f),new(1.84f,.005f,.008f),Alloy);
        s.Box(new(0,.577f,.564f),new(1.82f,.261f,.11f),0x15181A);
        s.Box(new(0,.701f,.52f),new(1.82f,.025f,.052f),Leather);
        s.Box(new(.079f,.51f,.31f),new(.255f,.258f,.43f),0x1C2023);
        s.Box(new(.079f,.638f,.257f),new(.205f,.016f,.234f),Walnut);
        s.Oval(new(.079f,.643f,.27f),new(.079f,.036f,.088f),Charcoal);
        s.Rod(new(.079f,.651f,.27f),new(.079f,.765f,.206f),.009f,Alloy,16);
        s.Oval(new(.079f,.765f,.206f),new(.035f,.033f,.035f),Leather);
        s.Oval(new(.079f,.79f,.206f),new(.021f,.009f,.021f),Walnut);
        s.Rod(new(-.32f,.807f,.46f),new(-.514f,.835f,.399f),.008f,Charcoal);
        s.Rod(new(-.512f,.835f,.399f),new(-.579f,.846f,.386f),.014f,Leather,16);
        // A deep binnacle shields the glass from the pale sky.
        s.Box(new(-.32f,.85f,.619f),new(.565f,.226f,.074f),Charcoal);
        s.Rod(new(-.57f,.959f,.543f),new(-.07f,.959f,.543f),.018f,Leather,24);
        s.Box(new(-.32f,.959f,.607f),new(.50f,.032f,.128f),Leather);
        for(int side=-1;side<=1;side+=2)
        {
            float x=-.32f+side*.251f;
            s.Rod(new(x,.96f,.542f),new(x+side*.021f,.792f,.475f),.014f,Leather,16);
        }
        // Passenger glovebox, latch, split vents and heater sliders.
        s.Box(new(.57f,.782f,.554f),new(.431f,.113f,.017f),Charcoal);
        s.Box(new(.57f,.782f,.543f),new(.42f,.105f,.009f),Walnut);
        s.Box(new(.57f,.811f,.53f),new(.061f,.012f,.021f),Alloy);
        foreach(float x in new[]{-.732f,.849f,.292f})
        {
            s.Box(new(x,.79f,.55f),new(.104f,.102f,.032f),Alloy);
            s.Box(new(x,.79f,.54f),new(.098f,.096f,.027f),0x101315);
            for(int i=-3;i<=3;i++) s.Box(new(x,.79f+i*.012f,.525f),new(.09f,.004f,.014f),0x454649);
        }
        s.Box(new(.103f,.753f,.533f),new(.244f,.187f,.075f),Charcoal);
        s.Box(new(.103f,.796f,.493f),new(.226f,.066f,.013f),Alloy);
        s.Box(new(.103f,.796f,.482f),new(.219f,.059f,.014f),0x191919);
        Faceplate(Node("Tuner",car,new(.103f,.796f,.473f)),radio,.16f,.030f);
        foreach(float x in new[]{.009f,.197f})
        {
            s.Rod(new(x,.796f,.476f),new(x,.796f,.455f),.015f,Alloy,24);
            s.Rod(new(x,.796f,.454f),new(x,.796f,.45f),.012f,Charcoal,24);
        }
        for(int j=0;j<6;j++) s.Box(new(.026f+j*.031f,.737f,.48f),new(.026f,.016f,.033f),0x887C66);
        for(int i=0;i<2;i++)
        {
            s.Box(new(.103f,.70f-.021f*i,.491f),new(.165f,.005f,.013f),0x0D1012);
            s.Box(new(.066f+i*.052f,.70f-.021f*i,.475f),new(.026f,.011f,.025f),Alloy);
        }
    }

    void BuildWheel()
    {
        var s=new Shape();
        Ring(s,Vector3.zero,.183f,.016f,Leather);
        Ring(s,new(0,0,-.010f),.172f,.0014f,0x946E50);
        for(int i=0;i<120;i++)
        {
            float a=i*Mathf.PI/60;
            Vector3 p=new(.176f*Mathf.Cos(a),.176f*Mathf.Sin(a),-.0146f);
            s.Rod(p,p+new Vector3(-.004f*Mathf.Sin(a),.004f*Mathf.Cos(a),0),.00065f,0xC19D74,4);
        }
        for(int i=0;i<3;i++)
        {
            float a=i==2 ? -90 : (i==0 ? 8 : 172);
            var q=Quaternion.Euler(0,0,a);
            s.Wing(q*new Vector3(.03f,-.022f,0),q*new Vector3(.03f,.022f,0),
                   q*new Vector3(.18f,.013f,.003f),q*new Vector3(.18f,-.013f,.003f),Alloy);
            for(int k=0;k<3;k++)
            {
                var p=q*new Vector3(.073f+.033f*k,0,-.001f);
                s.Rod(p,p+Vector3.back*.001f,.009f-.001f*k,0x17191A,16);
            }
        }
        s.Rod(new(0,0,.147f),Vector3.zero,.034f,Charcoal,24);
        s.Rod(Vector3.zero,new(0,0,-.025f),.055f,Leather,36);
        Ring(s,new(0,0,-.026f),.042f,.003f,Alloy);
        s.Rod(new(0,0,-.025f),new(0,0,-.031f),.039f,Charcoal,32);
        for(int side=-1;side<=1;side+=2)
            s.Rod(new(0,-.005f,-.033f),new(side*.023f,.007f,-.033f),.0023f,Alloy);
        // Slim horn ring, separated from the spokes by three standoffs.
        Ring(s,new(0,0,-.014f),.143f,.0031f,Alloy,172,196);
        Ring(s,new(0,0,-.031f),.036f,.0014f,Brass);
        for(int i=0;i<3;i++)
        {
            float a=(i==2?-90:(i==0?8:172))*Mathf.Deg2Rad;
            Vector3 post=new(.143f*Mathf.Cos(a),.143f*Mathf.Sin(a),0);
            s.Rod(post,post+Vector3.back*.014f,.004f,Alloy,12);
            for(int j=0;j<2;j++)
            {
                var p=new Vector3(.146f*Mathf.Cos(a),.146f*Mathf.Sin(a),-.001f);
                var tangent=new Vector3(-Mathf.Sin(a),Mathf.Cos(a),0);
                p+=tangent*(j==0?.008f:-.008f);
                s.Rod(p,p+Vector3.back*.002f,.0026f,Brass,8);
            }
        }
        for(int side=-1;side<=1;side+=2)
            for(int j=1;j<=2;j++)
                s.Rod(new(0,-.005f-j*.005f,-.033f),new(side*(.023f-j*.005f),.007f-j*.008f,-.033f),.0013f,Brass);
        Install(steering,s,cabin);
    }

    void UpdateGauges(float metresPerSecond)
    {
        AnimateAccessories();
        float mph=metresPerSecond*2.23694f;
        float rpm=running ? 830+metresPerSecond*131+22*Mathf.Sin(time*12) : 0;
        speedNeedle.localRotation=Quaternion.Euler(0,0,132-mph*2.2f);
        revNeedle.localRotation=Quaternion.Euler(0,0,132-rpm*.033f);
        float turn=(Bend(distance+5)-2*Bend(distance)+Bend(distance-5))*80;
        steering.localRotation=PanelTilt*Quaternion.Euler(0,0,-turn);
    }
}
