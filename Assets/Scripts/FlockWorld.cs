using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(-100)]
public sealed class FlockWorld : MonoBehaviour
{
    // 128 transforms fits mobile instance constant buffers with room for stereo.
    const int BatchSize = 128;
    readonly Vector3[] positions = new Vector3[FlockSimulation.Count];
    readonly Vector3[] headings = new Vector3[FlockSimulation.Count];
    readonly Mesh[] levels = new Mesh[3];
    readonly Matrix4x4[][] matrices = {
        new Matrix4x4[BatchSize], new Matrix4x4[BatchSize], new Matrix4x4[BatchSize]
    };
    readonly float[][] wingResponses = { new float[BatchSize], new float[BatchSize], new float[BatchSize] };
    static readonly int WingResponseId = Shader.PropertyToID("_WingResponse");
    static readonly int WaveColorId = Shader.PropertyToID("_WaveColor");
    MaterialPropertyBlock wingProperties;
    readonly int[] counts = new int[3];
    FlockSimulation simulation;
    Material plumage;
    RenderParams draw;
    readonly Plane[] frustum = new Plane[6];
    float birdRadius;
    readonly int[] singingBirds = { -1, -1 };
    readonly float[] replyStarts = new float[2];
    static readonly int[] ReplyPosition = { Shader.PropertyToID("_ReplyA"), Shader.PropertyToID("_ReplyB") };
    static readonly int[] ReplyColor = { Shader.PropertyToID("_ReplyColorA"), Shader.PropertyToID("_ReplyColorB") };
    int nextReply;
    float accumulator;
    internal float FrameStep { get; private set; }

    public int Count => simulation == null ? 0 : FlockSimulation.Count;
    public int WellCount => FlockSimulation.WellCount;
    public Vector3 WellPosition(int index) => Vector3.LerpUnclamped(
        simulation.PreviousWellPosition(index), simulation.WellPosition(index), accumulator / FlockSimulation.Step);
    public Vector3 WellVelocity(int index) => simulation.WellVelocity(index);
    public float Encounter => simulation.Encounter;
    public Vector3 Position(int index) => positions[index];
    public Vector3 Heading(int index) => headings[index];
    internal BirdMarks Marks(int index) => simulation.Marks(index);
    public int ActiveWell => simulation.ActiveWell;
    public float PhaseProgress => simulation.PhaseProgress;
    public float Surge => simulation.Surge;
    public int ThermalCount => simulation.ThermalCount;
    public Vector3 ThermalPosition(int index) => simulation.ThermalPosition(index);
    public float ThermalRadius(int index) => simulation.ThermalRadius(index);
    public bool Gathering => simulation.Gathering;
    public int GatherWell => simulation.GatherWell;
    public float GatherStrength => simulation.GatherStrength;
    public float ReleaseWave => simulation.ReleaseWave;
    public float ReleaseRadius => simulation.ReleaseRadius;
    internal Vector3 ReleaseOrigin => simulation.ReleaseOrigin;
    float RenderReleaseTime => Mathf.Max(0f, simulation.ReleaseTime - FlockSimulation.Step + accumulator);
    internal float WaveFront => FlockSimulation.WaveFront(RenderReleaseTime);
    internal float TimeSinceWaveHit(int bird) => simulation.TimeSinceArrival(bird, RenderReleaseTime);
    public int RespondingCount => simulation.RespondingCount;
    public bool BeginGather(int well) => simulation.BeginGather(well);
    public bool EndGather()
    {
        if (!simulation.EndGather()) return false;
        plumage.SetColor(WaveColorId, FlightLandscape.StarColor(GatherWell));
        return true;
    }
    public bool IsReleaseParticipant(int bird) => simulation.IsReleaseParticipant(bird);
    internal bool IsAnsweringBird(int bird) => bird == singingBirds[0] || bird == singingBirds[1];
    public void CancelGather() => simulation.CancelGather();
    public void SetRider(int index)
    {
        simulation.SetRider(index);
        if (index < 0) return;
        positions[index] = simulation.Positions[index];
        headings[index] = simulation.RiderHeading;
    }

    internal bool Gliding => simulation.Gliding;
    internal float GlideFraction => simulation.GlideSpeed / FlockSimulation.MaxGlideSpeed;
    internal void BeginGlide(Vector3 direction) => simulation.BeginGlide(direction);
    internal void StopGlide()
    {
        if (simulation.Gliding) simulation.HoldRider(positions[simulation.Rider]);
    }

    internal void LightAnsweringBird(int bird, int well)
    {
        int slot = nextReply;
        nextReply = 1 - nextReply;
        singingBirds[slot] = bird;
        replyStarts[slot] = Time.time;
        plumage.SetColor(ReplyColor[slot], FlightLandscape.StarColor(well));
    }

    void UpdateReplyLights()
    {
        for (int slot = 0; slot < singingBirds.Length; ++slot)
        {
            if (singingBirds[slot] < 0) continue;
            float age = Time.time - replyStarts[slot];
            if (age >= 1.75f)
            {
                singingBirds[slot] = -1;
                plumage.SetVector(ReplyPosition[slot], Vector4.zero);
                continue;
            }
            var p = positions[singingBirds[slot]];
            float light = Mathf.SmoothStep(0, 1, age / .19f) * (1 - Mathf.SmoothStep(0, 1, age / 1.75f));
            plumage.SetVector(ReplyPosition[slot], new Vector4(p.x, p.y, p.z, light));
        }
    }

    void Awake() => Initialize();

    public void Initialize()
    {
        if (simulation != null) return;
        simulation = new FlockSimulation();
        for (int i = 0; i < Count; ++i)
        {
            positions[i] = simulation.Positions[i];
            headings[i] = simulation.Velocities[i].normalized;
        }
        levels[0] = FlockBirdMesh.Create();
        levels[1] = FlockBirdMesh.CreateGlider(false);
        levels[2] = FlockBirdMesh.CreateGlider(true);
        // All three meshes share bounds padded for the animated wingtips.
        var bounds = levels[0].bounds;
        birdRadius = bounds.center.magnitude + bounds.extents.magnitude;
        plumage = new Material(Resources.Load<Shader>("FlockPlumage")) { name = "Migrating shearwaters", enableInstancing = true };
        wingProperties = new MaterialPropertyBlock();
        draw = new RenderParams(plumage) {
            worldBounds = new Bounds(new Vector3(0, 52, 27), new Vector3(380, 160, 380)),
            shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off,
            reflectionProbeUsage = ReflectionProbeUsage.Off, motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
        };
    }

    void Update()
    {
        FrameStep = Mathf.Min(Time.deltaTime, .10f);
        accumulator += FrameStep;
        while (accumulator >= FlockSimulation.Step)
        {
            simulation.Advance();
            accumulator -= FlockSimulation.Step;
        }
        float t = accumulator / FlockSimulation.Step;
        for (int i = 0; i < Count; ++i)
        {
            positions[i] = Vector3.LerpUnclamped(simulation.Previous[i], simulation.Positions[i], t);
            headings[i] = i == simulation.Rider ? simulation.RiderHeading :
                Vector3.LerpUnclamped(simulation.PreviousVelocities[i], simulation.Velocities[i], t).normalized;
        }
    }

    void LateUpdate() => UpdateReplyLights();

    void OnEnable() => Camera.onPreCull += RenderBirds;
    void OnDisable() => Camera.onPreCull -= RenderBirds;

    void RenderBirds(Camera eye)
    {
        if (simulation == null || !SystemInfo.supportsInstancing || (eye.cullingMask & (1 << draw.layer)) == 0) return;
        // The XR provider supplies a single culling volume enclosing both eyes.
        // Use the final pose for this camera, including manual renders and the Scene view.
        bool cull = eye.TryGetCullingParameters(eye.stereoEnabled, out var parameters);
        if (cull) GeometryUtility.CalculateFrustumPlanes(parameters.cullingMatrix, frustum);
        draw.camera = eye;
        float t = accumulator / FlockSimulation.Step;
        Vector3 viewer = eye.transform.position;
        bool releasing = ReleaseWave > 0;
        float waveTime = RenderReleaseTime;
        counts[0] = counts[1] = counts[2] = 0;
        for (int i = 0; i < Count; ++i)
        {
            Vector3 p = positions[i];
            float scale = simulation.Sizes[i];
            if (cull && OutsideFrustum(p, birdRadius * scale)) continue;
            Vector3 forward = headings[i];
            float distance = (p - viewer).sqrMagnitude;
            int level = distance < 15f * 15f ? 0 : distance < 39f * 39f ? 1 : 2;
            float bank = Mathf.LerpUnclamped(simulation.PreviousBanks[i], simulation.Banks[i], t) * Mathf.Deg2Rad;
            // Build the affine matrix directly from flight axes, avoiding per-bird
            // Transforms, GameObjects, skeletons, or native quaternion conversions.
            Vector3 right = new Vector3(forward.z, 0, -forward.x).normalized;
            Vector3 up = Vector3.Cross(forward, right);
            float sin = Mathf.Sin(bank) * scale, cos = Mathf.Cos(bank) * scale;
            Vector3 x = right * cos + up * sin, y = up * cos - right * sin, z = forward * scale;
            int slot = counts[level]++;
            ref Matrix4x4 m = ref matrices[level][slot];
            m.m00 = x.x; m.m10 = x.y; m.m20 = x.z;
            m.m01 = y.x; m.m11 = y.y; m.m21 = y.z;
            m.m02 = z.x; m.m12 = z.y; m.m22 = z.z;
            m.m03 = p.x; m.m13 = p.y; m.m23 = p.z; m.m33 = 1;
            if (releasing) wingResponses[level][slot] = simulation.WingResponse(i, waveTime);
            if (counts[level] == BatchSize) DrawBirds(level, releasing);
        }
        for (int level = 0; level < levels.Length; ++level)
            if (counts[level] > 0) DrawBirds(level, releasing);
    }

    bool OutsideFrustum(Vector3 centre, float radius)
    {
        foreach (var plane in frustum)
            if (plane.GetDistanceToPoint(centre) < -radius) return true;
        return false;
    }

    void DrawBirds(int level, bool releasing)
    {
        if (releasing) wingProperties.SetFloatArray(WingResponseId, wingResponses[level]);
        draw.matProps = releasing ? wingProperties : null;
        Graphics.RenderMeshInstanced(draw, levels[level], 0, matrices[level], counts[level]);
        counts[level] = 0;
    }

    void OnDestroy()
    {
        foreach (var mesh in levels) if (mesh) Destroy(mesh);
        if (plumage) Destroy(plumage);
    }
}
