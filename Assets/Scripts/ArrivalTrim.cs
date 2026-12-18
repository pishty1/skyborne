using System.Collections.Generic;
using UnityEngine;

internal sealed partial class ArrivalDrive
{
    const int Hide=0x85462F, Piping=0xC48B57, Black=0x17191B, Brass=0xC19962;
    Material stationery;

    // A single static batch for trim, a second for the atlas. All dimensions in metres.
    void BuildTrim()
    {
        var s = new Shape();
        var print = new Shape();
        var uv = new List<Vector2>();
        void Paper(Vector3 centre, Vector3 across, Vector3 up, int x, int y, int w, int h)
        {
            Vector3 a=across*.5f,b=up*.5f;
            print.Wing(centre-a-b,centre-a+b,centre+a+b,centre+a-b,0xFFFFFF);
            float l=(x+3)/1024f,r=(x+w-3)/1024f,top=1-(y+3)/1024f,bottom=1-(y+h-3)/1024f;
            uv.Add(new(l,bottom)); uv.Add(new(l,top)); uv.Add(new(r,top));
            uv.Add(new(l,bottom)); uv.Add(new(r,top)); uv.Add(new(r,bottom));
        }

        // Clock pod, analogue switchgear and parking wipers below the glass.
        Vector3 dial=new(.104f,.944f,.603f);
        s.Rod(dial,dial+Vector3.forward*.1f,.053f,Leather,40);
        Ring(s,dial,.049f,.004f,Alloy);
        Ring(s,dial-Vector3.forward*.002f,.044f,.002f,Brass);
        Paper(dial-Vector3.forward*.002f,Vector3.right*.087f,Vector3.up*.087f,0,512,512,512);
        Paper(new(.55f,.765f,.537f),Vector3.right*.157f,Vector3.up*.034f,512,768,512,112);
        for(int i=0;i<2;i++)
        {
            float x=-.762f+i*.063f;
            s.Rod(new(x,.665f,.522f),new(x,.665f,.494f),.017f,Alloy,16);
            s.Rod(new(x,.665f,.493f),new(x,.665f,.482f),.015f,Black,16);
            Paper(new(x,.696f,.503f),Vector3.right*.052f,Vector3.up*.029f,656+i*176,907,176,84);
            float baseX=-.72f+i*.78f;
            s.Rod(new(baseX,.849f,.875f),new(baseX,.889f,.875f),.017f,Alloy);
            s.Rod(new(baseX,.89f,.875f),new(baseX+.34f,.91f,.852f),.006f,Black);
            s.Rod(new(baseX+.076f,.891f,.85f),new(baseX+.613f,.93f,.85f),.007f,Black);
            s.Rod(new(baseX+.16f,.902f,.85f),new(baseX+.52f,.928f,.85f),.002f,Alloy);
        }
        // Dash-top demister slots, leather seam and individual saddle stitches.
        for(int j=0;j<50;j++)
        {
            float x=-.842f+.034f*j;
            if(Mathf.Abs(x)>.16f) s.Box(new(x,.906f,.742f),new(.011f,.003f,.054f),Black);
        }
        s.Rod(new(-.89f,.899f,.571f),new(.89f,.899f,.571f),.002f,0x100F0F);
        for(int i=0;i<119;i++) s.Box(new(-.88f+i*.015f,.901f,.574f),new(.009f,.002f,.002f),Piping);

        // Moss-coloured carpet, heel pads, a rear bench and the roof lining.
        s.Box(new(0,.369f,.014f),new(1.7f,.012f,1.17f),0x283233);
        s.Box(new(0,.548f,-.966f),new(1.73f,.03f,1.35f),0x253133);
        s.Box(new(0,.593f,-1.196f),new(1.661f,.107f,.459f),Leather);
        s.Box(new(0,.781f,-1.481f),new(1.662f,.401f,.106f),0x613425);
        for(int i=-10;i<=10;i++)
        {
            float x=.076f*i;
            s.Rod(new(x,.646f,-1.421f),new(x,.646f,-.982f),.04f,Hide,10);
            s.Rod(new(x,.653f,-1.429f),new(x,.964f,-1.429f),.04f,Hide,10);
        }
        s.Rod(new(-.83f,.967f,-1.46f),new(.83f,.967f,-1.46f),.047f,Hide,16);
        s.Box(new(0,1.475f,-.487f),new(1.53f,.022f,1.402f),0x98826B);
        s.Box(new(0,1.454f,-.605f),new(.21f,.026f,.089f),Charcoal);
        s.Box(new(0,1.439f,-.605f),new(.168f,.009f,.068f),0xEBD2A4);
        s.Rod(new(0,1.453f,.18f),new(0,1.414f,.29f),.016f,Charcoal);
        s.Box(new(0,1.416f,.26f),new(.238f,.054f,.008f),0x627276);
        s.Box(new(0,1.38f,.27f),new(.036f,.009f,.022f),Black);

        // Key and leather tag, gear gaiter, handbrake and ribbed pedal rubbers.
        var ignition=new Vector3(-.097f,.687f,.468f);
        s.Rod(ignition,ignition+Vector3.forward*.06f,.021f,Alloy,18);
        s.Rod(ignition-Vector3.forward*.038f,ignition,.006f,Brass);
        s.Box(new(-.097f,.686f,.431f),new(.036f,.024f,.014f),Black);
        s.Rod(new(-.097f,.684f,.429f),new(-.097f,.658f,.426f),.004f,Alloy);
        FitAccessories(s,dial);
        for(int i=0;i<5;i++) s.Rod(new(.079f,.651f+i*.009f,.27f-i*.005f),
            new(.079f,.659f+i*.009f,.27f-i*.005f),.061f-.009f*i,Black,18);
        Paper(new(.079f,.8005f,.206f),Vector3.right*.031f,Vector3.forward*.031f,512,880,144,144);
        s.Box(new(.066f,.549f,-.018f),new(.19f,.089f,.27f),Charcoal);
        s.Rod(new(.04f,.56f,-.09f),new(.04f,.648f,.113f),.014f,Alloy);
        s.Rod(new(.04f,.609f,.02f),new(.04f,.662f,.144f),.02f,Leather,16);
        s.Rod(new(.04f,.662f,.144f),new(.04f,.667f,.158f),.01f,Alloy);
        for(int i=0;i<3;i++)
        {
            float x=-.52f+i*.146f;
            s.Rod(new(x,.563f,.585f),new(x,.42f,.403f),.011f,Alloy);
            s.Box(new(x,.434f,.40f),new(.082f,.076f,.019f),Black);
            for(int j=-3;j<=3;j++) s.Box(new(x,.434f+j*.009f,.389f),new(.076f,.003f,.003f),0x474643);
        }
        for(int side=-1;side<=1;side+=2)
        {
            TrimDoor(s,side);
            TrimSeat(s,side);
        }
        // A fitted document case with an unfolded survey and the interview file.
        s.Box(new(.48f,.681f,.014f),new(.46f,.088f,.33f),0x43291F);
        s.Box(new(.48f,.72f,.014f),new(.467f,.023f,.333f),0x6D402B);
        foreach(float x in new[]{.287f,.675f})
        {
            s.Box(new(x,.7f,.014f),new(.031f,.07f,.34f),0x99653F);
            s.Box(new(x,.697f,.188f),new(.034f,.03f,.009f),Brass);
            s.Box(new(x,.695f,.194f),new(.01f,.012f,.005f),Black);
        }
        s.Rod(new(.41f,.69f,.217f),new(.55f,.69f,.217f),.012f,Leather);
        foreach(float x in new[]{.41f,.55f}) s.Rod(new(x,.69f,.18f),new(x,.69f,.217f),.006f,Brass);
        s.Box(new(.48f,.735f,.016f),new(.378f,.006f,.278f),0xC4AA7D);
        Paper(new(.48f,.739f,.016f),Vector3.right*.378f,Vector3.forward*.278f,512,0,512,512);
        // Face the file towards the driver.
        Quaternion turn=Quaternion.Euler(0,56,0);
        Paper(new(.415f,.742f,.031f),turn*Vector3.right*.168f,turn*Vector3.forward*.221f,0,0,512,512);
        Paper(new(.539f,.745f,-.045f),Vector3.right*.113f,Vector3.forward*.054f,512,512,512,256);
        s.Rod(new(.614f,.746f,-.06f),new(.625f,.746f,.096f),.0045f,0xE0A237,6);
        s.Rod(new(.625f,.746f,.096f),new(.626f,.746f,.109f),.0048f,Alloy);
        s.Rod(new(.614f,.746f,-.06f),new(.613f,.746f,-.07f),.002f,Black);

        Install(Node("Touring interior",car,Vector3.zero),s,cabin);
        stationery=Backlit(cabin,"SaloonPrints");
        var details=Node("Case papers and instruments",car,Vector3.zero);
        Install(details,print,stationery);
        details.GetComponent<MeshFilter>().sharedMesh.SetUVs(0,uv);
    }

    static void TrimDoor(Shape s,int side)
    {
        Vector3 P(float x,float y,float z)=>new(side*x,y,z);
        s.Box(P(.84f,.703f,-1.023f),new(.045f,.322f,1.056f),Leather);
        s.Box(P(.814f,.79f,-1.023f),new(.029f,.083f,1.04f),Walnut);
        s.Rod(P(.795f,.74f,-1.53f),P(.795f,.74f,-.499f),.004f,Alloy);
        s.Rod(P(.775f,1.458f,.197f),P(.775f,1.458f,-1.178f),.029f,Charcoal);
        s.Rod(P(.853f,.859f,-.51f),P(.763f,1.458f,-.534f),.028f,Charcoal);
        s.Box(P(.434f,.379f,.291f),new(.5f,.006f,.487f),0x151B1D);
        for(int j=-7;j<=7;j++) s.Box(P(.434f+j*.029f,.383f,.341f),new(.009f,.003f,.36f),0x303030);
        s.Box(P(.854f,.61f,.025f),new(.04f,.45f,1.02f),0x472D26);
        s.Box(P(.824f,.79f,.025f),new(.034f,.107f,1.02f),Walnut);
        s.Rod(P(.841f,.856f,-.49f),P(.841f,.856f,.55f),.029f,Leather,16);
        foreach(float y in new[]{.733f,.839f,.468f}) s.Rod(P(.805f,y,-.48f),P(.805f,y,.53f),.004f,Alloy);
        for(int i=0;i<16;i++)
        {
            float z=-.447f+.062f*i;
            s.Rod(P(.835f,.477f,z),P(.835f,.727f,z),.032f,Hide,10);
        }
        s.Box(P(.781f,.64f,-.013f),new(.118f,.059f,.414f),Leather);
        s.Rod(P(.729f,.663f,-.208f),P(.729f,.663f,.19f),.012f,Hide);
        s.Box(P(.802f,.773f,.276f),new(.013f,.052f,.145f),Black);
        s.Rod(P(.83f,.584f,.314f),P(.771f,.584f,.314f),.023f,Alloy,16);
        s.Rod(P(.771f,.584f,.314f),P(.764f,.642f,.379f),.01f,Alloy);
        s.Rod(P(.767f,.642f,.379f),P(.725f,.642f,.379f),.016f,Black);
        s.Rod(P(.848f,.865f,-.385f),P(.848f,.911f,-.385f),.005f,Alloy);
        s.Rod(P(.848f,.906f,-.385f),P(.848f,.917f,-.385f),.009f,Black);
        s.Rod(P(.872f,.868f,.365f),P(.797f,1.321f,.353f),.011f,Charcoal);
        s.Rod(P(.872f,.854f,.411f),P(1.049f,.972f,.405f),.014f,Alloy);
        s.Oval(P(1.065f,.997f,.408f),new(.106f,.067f,.041f),Charcoal);
        s.Oval(P(1.057f,.997f,.391f),new(.098f,.059f,.034f),0x617681);
        s.Rod(P(.721f,1.422f,-.326f),P(.721f,1.422f,-.087f),.012f,Leather);
        foreach(float z in new[]{-.326f,-.087f})
            s.Rod(P(.721f,1.422f,z),P(.747f,1.467f,z),.01f,Alloy);
        s.Box(P(.386f,1.451f,.121f),new(.468f,.032f,.175f),0x826850);
        s.Rod(P(.17f,1.425f,.186f),P(.608f,1.425f,.186f),.008f,Alloy);
    }

    static void TrimSeat(Shape s,int side)
    {
        float x=side*.44f;
        s.Box(new(x,.449f,-.018f),new(.502f,.162f,.472f),Black);
        s.Box(new(x,.824f,-.335f),new(.558f,.508f,.113f),0x4A3027);
        s.Box(new(x,.569f,-.018f),new(.55f,.085f,.55f),0x4A3027);
        for(int i=-3;i<=3;i++)
        {
            float rib=x+i*.06f;
            s.Rod(new(rib,.602f,-.248f),new(rib,.602f,.218f),.034f,Hide,12);
            s.Rod(new(rib,.614f,-.287f),new(rib,1.05f,-.287f),.034f,Hide,12);
        }
        foreach(float edge in new[]{x-.242f,x+.242f})
        {
            s.Rod(new(edge,.588f,-.253f),new(edge,.588f,.228f),.052f,0x673724,16);
            s.Rod(new(edge,.62f,-.312f),new(edge,1.058f,-.312f),.055f,0x673724,16);
            s.Rod(new(edge,.641f,-.253f),new(edge,.641f,.226f),.003f,Piping);
            s.Rod(new(edge,.62f,-.257f),new(edge,1.058f,-.257f),.003f,Piping);
        }
        s.Rod(new(x-.247f,1.05f,-.315f),new(x+.247f,1.05f,-.315f),.049f,Hide,18);
        s.Rod(new(x-.232f,.591f,.222f),new(x+.232f,.591f,.222f),.049f,Hide,18);
        foreach(float rod in new[]{x-.094f,x+.094f}) s.Rod(new(rod,1.07f,-.33f),new(rod,1.159f,-.33f),.011f,Alloy);
        s.Oval(new(x,1.198f,-.345f),new(.209f,.096f,.067f),Hide);
    }
}
