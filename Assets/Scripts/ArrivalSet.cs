using UnityEngine;

// Staging is serialized in SpindleQuay.prefab. This class owns the running copy
// and the small actions that change what the detective can see.
internal sealed class ArrivalSet
{
    readonly ArrivalLayout layout;
    readonly MaterialPropertyBlock mist = new();
    readonly Quaternion trayRotation, birdRest, shoulderRest;
    readonly Vector3 trayPosition;
    readonly ArrivalDrive drive;
    static readonly int Cloth = Shader.PropertyToID("_Cloth");
    bool birdView, carrying;
    float elapsed, nextBell;

    internal bool NearHotel => drive.NearHotel;
    internal float RoofBlink => drive.RoofBlink;
    internal bool Seated => drive.Seated;
    internal Pose DriveShot => drive.Shot;
    internal Vector3 GroundEye => layout.groundEye.position;
    internal Vector3 GroundForward => layout.groundEye.forward;
    internal Vector3 BirdEye => layout.birdEye.position;
    internal Vector3 BirdForward => (layout.witnessTarget.position - BirdEye).normalized;
    internal Vector3 ClothPosition => layout.clothTarget.position;

    internal ArrivalSet(Transform landscape)
    {
        var prefab = Resources.Load<GameObject>("Arrival/SpindleQuay");
        layout = Object.Instantiate(prefab, landscape.Find("Spindle Quay")).GetComponent<ArrivalLayout>();
        layout.transform.SetLocalPositionAndRotation(new Vector3(-14,0,0),Quaternion.identity);
        birdRest = layout.shearwater.localRotation;
        shoulderRest = layout.shoulder.localRotation;
        trayPosition = layout.carrier.localPosition;
        trayRotation = layout.carrier.localRotation;
        layout.ferry.gameObject.SetActive(false);
        drive = new ArrivalDrive(layout.transform);
    }

    internal void SetDriving(bool active)
    {
        drive.Show(active);
        nextBell = elapsed + 2.5f;
    }

    internal void StartEngine() => drive.StartEngine();
    internal void Welcome(AudioSource voice,bool speaking,float dt) => drive.Welcome(voice,speaking,dt);
    internal void Park() => drive.Park();
    internal Vector3 HotelEye => drive.HotelEye;

    internal void SetStoryActive(bool active)
    {
        layout.company.gameObject.SetActive(active);
        layout.platformBell.Stop();
        elapsed = 0;
        nextBell = 2.5f;
        if (active) Animate(0);
        else SetDriving(false);
    }

    internal void SetCarrying(bool value)
    {
        carrying = value;
        if (value)
        {
            // Keep the tray in the detective's reach as they turn or lean to inspect it.
            var held = layout.groundEye.TransformPoint(new Vector3(-.16f,-.60f,.62f));
            var facing = layout.groundEye.rotation * Quaternion.Euler(0,180,0) * trayRotation;
            layout.carrier.SetPositionAndRotation(held,facing);
        }
        else layout.carrier.SetLocalPositionAndRotation(trayPosition,trayRotation);
        layout.carrier.gameObject.SetActive(!value || !birdView);
    }

    internal void SetBirdView(bool value)
    {
        birdView = value;
        layout.shearwater.gameObject.SetActive(!value);
        layout.carrier.gameObject.SetActive(!value || !carrying);
    }

    internal void Tick(bool advanceDrive)
    {
        elapsed += Time.deltaTime;
        if (drive.Active)
        {
            drive.Tick(Time.unscaledDeltaTime,advanceDrive);
        }
        else if (elapsed >= nextBell)
        {
            if (!birdView) layout.platformBell.Play();
            nextBell = elapsed + 34;
        }
        Animate(elapsed);
    }

    void Animate(float time)
    {
        layout.shearwater.localRotation = birdRest * Quaternion.Euler(0,4*Mathf.Sin(time*.84f),0);

        float cycle = Mathf.Repeat(time,5.6f);
        float stroke = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,1.7f,cycle)) -
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.0f,3.5f,cycle));
        layout.shoulder.localRotation = shoulderRest * Quaternion.AngleAxis(Mathf.Lerp(-22,36,stroke),Vector3.forward);
        Vector3 rag = layout.foggedSash.transform.InverseTransformPoint(ClothPosition);
        float clear = Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.6f,cycle)) *
            (1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.6f,5.45f,cycle)));
        mist.SetVector(Cloth, new Vector4(.5f+rag.x,.5f+rag.y,clear,.5f + Mathf.Lerp(rag.x,0,stroke*.64f)));
        layout.foggedSash.SetPropertyBlock(mist);
    }

    internal void Dispose() { drive.Dispose(); Object.Destroy(layout.gameObject); }
}
