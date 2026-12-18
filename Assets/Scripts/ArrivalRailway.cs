using UnityEngine;
using System.Collections.Generic;

internal sealed partial class ArrivalDrive
{
    Material woodland, enamel, steam;
    Transform express;
    AudioSource railwaySound;
    bool railPaused;
    readonly List<(Transform hub,float radius)> axles=new();
    const float RailHeight=14.36f, TrainSpeed=8.7f;

    Transform Scenery(string asset,Material finish)
    {
        var model=Object.Instantiate(Resources.Load<GameObject>("Arrival/"+asset),road,false);
        model.name=asset;
        foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterial=finish;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            if(!r.name.StartsWith("Axle_")) continue;
            var hub=Node("Wheelset",model.transform,Vector3.zero);
            hub.position=r.bounds.center;
            axles.Add((hub,r.bounds.extents.y));
            r.transform.SetParent(hub,true);
        }
        return model.transform;
    }

    void BuildUpperLine(Shape land)
    {
        woodland=new Material(Resources.Load<Shader>("Arrival/Valley"));
        enamel=new Material(woodland);
        enamel.SetFloat("_Rail",1);
        Scenery("CutoffWoods",woodland);
        Scenery("TrackBed",enamel).localPosition=new(Bend(BridgeZ),14.285f,BridgeZ);
        express=Scenery("ValleyExpress",enamel);
        railwaySound=express.gameObject.AddComponent<AudioSource>();
        railwaySound.playOnAwake=false;
        railwaySound.spatialBlend=.88f;
        railwaySound.dopplerLevel=0;
        railwaySound.minDistance=28;
        railwaySound.volume=.21f;
        railwaySound.clip=Resources.Load<AudioClip>("Arrival/UpperLine");
        steam=new Material(Resources.Load<Shader>("Arrival/Steam"));
        // Each quad carries its own emission phase. The vertex shader rewinds with the drive.
        const int count=40;
        var vertices=new Vector3[4*count];
        var triangles=new int[6*count];
        for(int i=0;i<count;i++)
        {
            int j=4*i;
            for(int k=0;k<4;k++) vertices[j+k]=new(k==0||k==3?-1:1,k<2?-1:1,i/(float)count);
            triangles[6*i]=j; triangles[6*i+1]=j+1; triangles[6*i+2]=j+2;
            triangles[6*i+3]=j; triangles[6*i+4]=j+2; triangles[6*i+5]=j+3;
        }
        var plume=new Mesh {name="Stack exhaust",vertices=vertices,triangles=triangles};
        plume.bounds=new Bounds(new Vector3(-15,3,0),new Vector3(40,14,12));
        meshes.Add(plume);
        var stack=Node("Chimney",express,new(2.03f,3.59f,0));
        stack.gameObject.AddComponent<MeshFilter>().sharedMesh=plume;
        stack.gameObject.AddComponent<MeshRenderer>().sharedMaterial=steam;

        // The rail line disappears into wooded banks beyond the outer arches.
        for(int side=-1;side<=1;side+=2)
        {
            float x=Bend(BridgeZ)+side*65;
            land.Oval(new(x,-2,BridgeZ),new(32,22,25),0x40524A);
            land.Oval(new(x+side*9,-4,BridgeZ-16),new(36,20,22),0x364F44);
        }

        // Staggered runs of weathered post and rail along the two verges.
        foreach(int start in new[]{-117,-76,-40,-11,14,47,68})
        {
            int side=start%2==0?1:-1;
            Vector3 previous=default;
            for(int i=0;i<=8;i++)
            {
                float z=start+i*2.35f;
                var p=new Vector3(1+Bend(z)+side*4.3f,0,z);
                land.Box(p+Vector3.up*.49f,new(.15f,1.09f,.15f),0x674737);
                land.Box(p+Vector3.up*1.045f,new(.16f,.032f,.16f),0xB6926D);
                if(i>0) for(int k=0;k<2;k++)
                {
                    Vector3 offset=new(-side*.081f,.42f+k*.44f,0);
                    land.Rod(previous+offset,p+offset,.073f,k==0?0x79533D:0x93694C,5);
                }
                previous=p;
            }
        }
    }
    void MoveUpperLine()
    {
        float travel=(time-3)*TrainSpeed;
        bool visible=travel<74 && distance<PullIn;
        if(express.gameObject.activeSelf!=visible) express.gameObject.SetActive(visible);
        if(!visible) return;
        express.localPosition=new(Bend(BridgeZ)+travel,RailHeight,BridgeZ);
        foreach(var axle in axles)
            axle.hub.localRotation=Quaternion.AngleAxis(-travel/axle.radius*Mathf.Rad2Deg,Vector3.forward);
        steam.SetFloat("_Elapsed",time);
    }
}
