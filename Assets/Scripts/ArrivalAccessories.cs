using UnityEngine;

internal sealed partial class ArrivalDrive
{
    Transform clockHand, keyLoop;
    void FitAccessories(Shape s,Vector3 dial)
    {
        var kit=Scenery("TouringKit",cabin);
        kit.SetParent(car,false);
        // Soft camera pad with two leather keepers under the camera base.
        s.Box(new(.49f,.905f,.674f),new(.236f,.003f,.166f),0x251F1D);
        for(int i=-1;i<=1;i+=2)
        {
            s.Box(new(.49f+i*.111f,.907f,.674f),new(.006f,.003f,.165f),Hide);
            s.Box(new(.49f,.907f,.674f+i*.077f),new(.216f,.003f,.003f),Hide);
        }
        // Mechanical seconds hand, balanced by a short tail.
        clockHand=Node("Clock seconds",car,dial+Vector3.back*.003f);
        var hand=new Shape();
        hand.Box(new(0,.014f,0),new(.0011f,.041f,.0005f),0xFF763C);
        hand.Rod(Vector3.zero,Vector3.back*.001f,.0028f,Brass,12);
        Install(clockHand,hand,glow);
        // Padded leather ignition tag with an inset, brass eye and stitched edging.
        keyLoop=Node("Ignition tag",car,new(-.097f,.666f,.426f));
        var tag=new Shape();
        Ring(tag,Vector3.zero,.017f,.002f,Brass);
        tag.Box(new(0,-.047f,-.003f),new(.038f,.064f,.009f),Hide);
        tag.Box(new(0,-.049f,-.008f),new(.032f,.053f,.002f),0x67301A);
        tag.Rod(new(0,-.027f,-.008f),new(0,-.027f,-.01f),.005f,Brass);
        for(int side=-1;side<=1;side+=2)
        {
            tag.Rod(new(0,-.057f,-.01f),new(side*.011f,-.05f,-.01f),.0015f,Brass);
            for(int j=0;j<10;j++)
                tag.Box(new(side*.015f,-.025f-j*.005f,-.0094f),new(.001f,.0024f,.001f),Piping);
        }
        Install(keyLoop,tag,cabin);
        // Finned aluminium speaker grille and twin tone knobs under the glovebox.
        s.Box(new(.552f,.538f,.515f),new(.235f,.095f,.024f),Leather);
        s.Box(new(.552f,.539f,.5f),new(.207f,.083f,.009f),Alloy);
        s.Box(new(.552f,.539f,.494f),new(.20f,.078f,.006f),Black);
        for(int i=-5;i<=5;i++)
            s.Box(new(.552f,.539f+i*.006f,.49f),new(.177f-.0013f*i*i,.0021f,.004f),0x91816D);
        for(int i=-1;i<=1;i+=2)
        {
            float x=.552f+i*.079f;
            s.Rod(new(x,.539f,.491f),new(x,.539f,.47f),.022f,Charcoal,24);
            s.Rod(new(x,.539f,.47f),new(x,.539f,.467f),.019f,Alloy,24);
            s.Rod(new(x,.539f,.467f),new(x,.539f,.462f),.016f,Leather,24);
            s.Box(new(x,.549f,.461f),new(.002f,.008f,.002f),0xF2D29F);
            float knob=.103f+i*.094f;
            s.Rod(new(knob,.796f,.45f),new(knob,.796f,.448f),.01f,Alloy,24);
            s.Rod(new(knob,.796f,.448f),new(knob,.796f,.447f),.008f,Leather,24);
            s.Box(new(knob,.801f,.446f),new(.0014f,.006f,.001f),Brass);
        }
        for(int j=0;j<6;j++)
        {
            float x=.026f+j*.031f;
            s.Box(new(x,.737f,.462f),new(.024f,.013f,.004f),j==2?0xBE622A:0xE6C38B);
            s.Box(new(x,.737f,.459f),new(.011f,.0015f,.001f),Leather);
        }
        // Dash rail and chrome grab handle on passenger side.
        foreach(float x in new[]{.39f,.716f})
        {
            s.Rod(new(x,.649f,.51f),new(x,.649f,.458f),.014f,Alloy,16);
            s.Rod(new(x,.649f,.511f),new(x,.649f,.505f),.023f,Black,16);
        }
        s.Rod(new(.39f,.649f,.458f),new(.716f,.649f,.458f),.013f,Alloy,16);
        s.Rod(new(.426f,.649f,.458f),new(.68f,.649f,.458f),.016f,Hide,16);
        for(int i=0;i<19;i++)
            s.Box(new(.435f+i*.013f,.649f,.442f),new(.007f,.0015f,.001f),Piping);
        // Inset handles, chrome plates and leather armrest piping.
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 P(float x,float y,float z) => new(side*x,y,z);
            s.Box(P(.806f,.774f,.276f),new(.009f,.066f,.157f),Alloy);
            s.Box(P(.797f,.774f,.276f),new(.007f,.054f,.145f),Black);
            s.Rod(P(.79f,.785f,.214f),P(.775f,.771f,.311f),.009f,Alloy,16);
            s.Rod(P(.789f,.784f,.219f),P(.783f,.784f,.219f),.014f,Brass,16);
            s.Rod(P(.801f,.584f,.314f),P(.795f,.584f,.314f),.034f,Black,20);
            s.Rod(P(.795f,.584f,.314f),P(.789f,.584f,.314f),.031f,Alloy,20);
            s.Rod(P(.724f,.642f,.379f),P(.721f,.642f,.379f),.009f,Brass,12);
            s.Rod(P(.721f,.619f,-.208f),P(.721f,.619f,.189f),.003f,Alloy);
            for(int j=0;j<31;j++)
                s.Box(P(.717f,.663f,-.197f+j*.0125f),new(.002f,.0017f,.007f),Piping);
            // A folded leather pocket on the rear of each front seat.
            s.Box(P(.44f,.768f,-.401f),new(.435f,.195f,.032f),0x673724);
            s.Rod(P(.23f,.865f,-.417f),P(.65f,.865f,-.417f),.007f,Piping);
        }
        // Chrome collars and ridged grip on the gear lever.
        for(int i=0;i<4;i++)
            s.Rod(new(.079f,.746f+i*.006f,.206f),new(.079f,.748f+i*.006f,.206f),.032f+i*.0013f,i==0?Alloy:0x443428,24);
        for(int side=-1;side<=1;side+=2)
        {
            s.Rod(new(.079f+side*.105f,.646f,.137f),new(.079f+side*.105f,.646f,.376f),.004f,Alloy);
            for(int j=0;j<2;j++)
                s.Rod(new(.079f+side*.093f,.646f,.15f+j*.213f),new(.079f+side*.093f,.649f,.15f+j*.213f),.005f,Brass,10);
        }
    }

    void AnimateAccessories()
    {
        clockHand.localRotation=Quaternion.Euler(0,0,-6*(9+Mathf.Floor(time)));
        float swing=running ? 2.3f*Mathf.Sin(time*4.1f)+.7f*Mathf.Sin(time*7.8f) : 0;
        float brake=running ? (Mathf.SmoothStep(0,1,Mathf.InverseLerp(StopAt,StopAt+2,time))-
                             Mathf.SmoothStep(0,1,Mathf.InverseLerp(StopAt+3,StopAt+StopSeconds,time))) : 0;
        keyLoop.localRotation=Quaternion.Euler(-7*brake+swing,0,swing);
        float shade=Mathf.Clamp01(1-Mathf.Abs(distance-BridgeZ)*.19f);
        float sun=Mathf.SmoothStep(0,1,Mathf.InverseLerp(40,102,distance));
        cabin.SetVector("_Morning",new Vector4(shade,sun,Mathf.Sin(distance*.62f),0));
    }
}
