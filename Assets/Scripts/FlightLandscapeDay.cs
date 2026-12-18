using UnityEngine;

public sealed partial class FlightLandscape
{
    const float DaySeconds = 480f;
    const float OpeningPhase = -.006f;
    // Dawn is ahead of the opening rider. The tilted orbit reaches 58° at noon.
    static readonly Vector3 SunriseBearing = new Vector3(-.48f, 0, .877f).normalized;
    static readonly Vector3 NoonBearing = Vector3.Cross(Vector3.up, SunriseBearing) * .53f +
        Vector3.up * Mathf.Sqrt(1f - .53f * .53f);
    static readonly int SkySunId = Shader.PropertyToID("_SkySun");
    static readonly int SkyCycleId = Shader.PropertyToID("_SkyCycle");
    static readonly int SkyWindId = Shader.PropertyToID("_SkyWind");
    static readonly int HorizonId = Shader.PropertyToID("_SkyHorizon");
    static readonly int MidId = Shader.PropertyToID("_SkyMid");
    static readonly int ZenithId = Shader.PropertyToID("_SkyZenith");
    static readonly int SunColorId = Shader.PropertyToID("_SkySunColor");
    static readonly int AmbientId = Shader.PropertyToID("_ValleyAmbient");
    static readonly int SunlightId = Shader.PropertyToID("_ValleySunlight");
    static readonly int HazeId = Shader.PropertyToID("_ValleyHaze");
    Light keyLight;
    double daySeconds;
    float sincePalette;
    internal float DayFraction => (float)(daySeconds / DaySeconds);
    internal Vector3 SunDirection { get; private set; }
    internal float Dawn { get; private set; }
    internal float Dusk { get; private set; }

    readonly struct LightKey
    {
        public readonly float phase;
        public readonly Color zenith, middle, horizon, solarDisc, ambient, direct, haze;

        public LightKey(float at, int top, int mid, int rim, int disc, int shade, int sunlit, int mist)
        {
            phase = at;
            zenith = Hex(top);
            middle = Hex(mid);
            horizon = Hex(rim);
            solarDisc = Hex(disc);
            ambient = Hex(shade);
            direct = Hex(sunlit);
            haze = Hex(mist);
        }
    }

    // Display-space pigments. The eastern morning passes through rose and
    // honey into turquoise; the western evening passes through copper and plum.
    static readonly LightKey[] Daylight = {
        // phase   zenith    mid-sky   horizon   sun disc  shadow    sunlit    haze
        new(0f,    0x25345D, 0xA27E9E, 0xF9AA83, 0xFFDE91, 0x806E91, 0xFFA064, 0xBA90A2),
        new(.033f, 0x18576F, 0x97BBC0, 0xFFD197, 0xFFF1B4, 0x958598, 0xFFCE81, 0xDDAD9E),
        new(.095f, 0x195E87, 0x7FBFCB, 0xF5DFBA, 0xFFF6D0, 0xB7BBC1, 0xFFE2AA, 0xC6C7BC),
        new(.25f,  0x164678, 0x78B3D7, 0xCBE1EC, 0xFFF8DC, 0xC9DBED, 0xFFF2D5, 0xACBDCE),
        new(.39f,  0x344B80, 0x98A7BD, 0xF6CFAB, 0xFFF0B6, 0xB5AAC1, 0xFFCD96, 0xD0B0A9),
        new(.465f, 0x472C69, 0xB26787, 0xFF9963, 0xFFE49B, 0x99768F, 0xFF9853, 0xC68F98),
        new(.505f, 0x2A2152, 0x925381, 0xF16C5A, 0xFFB072, 0x795E84, 0xF57763, 0xA16D8D),
        new(.55f,  0x161A3F, 0x494574, 0xA25C7C, 0xEE917A, 0x504C73, 0x865674, 0x6C587D),
        new(.63f,  0x0B1029, 0x202E50, 0x465977, 0xDDADAD, 0x374463, 0x3A4770, 0x3F526E),
        new(.80f,  0x090F27, 0x1E2E51, 0x425976, 0xD2ACBA, 0x354665, 0x38486C, 0x3D506B),
        new(.925f, 0x131E43, 0x48547A, 0x9A839E, 0xF3BD9F, 0x505A7A, 0x67688B, 0x68738B),
        new(.97f,  0x20294F, 0x76698D, 0xE8A197, 0xFFD08E, 0x746784, 0xC68882, 0xA18599),
        // The last segment interpolates back to the first key across sunrise.
    };

    internal void SetDayFraction(float phase)
    {
        daySeconds = Mathf.Repeat(phase, 1f) * DaySeconds;
        sincePalette = 0;
        SetSunPosition();
        ApplyDayPalette();
    }

    void AdvanceDay(float dt)
    {
        daySeconds += dt;
        if (daySeconds >= DaySeconds) daySeconds -= DaySeconds;
        SetSunPosition();
        sincePalette += dt;
        if (sincePalette < .08f) return;
        sincePalette = 0;
        ApplyDayPalette();
    }

    void SetSunPosition()
    {
        float phase = DayFraction, a = Tau * phase;
        float east = Mathf.Cos(a);
        SunDirection = SunriseBearing * east + NoonBearing * Mathf.Sin(a);
        float h = SunDirection.y;
        float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.12f, .26f, h));
        float night = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.34f, -.045f, h));
        float twilight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.36f, -.035f, h)) *
            (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.045f, .45f, h)));
        Dawn = east > 0 ? twilight : 0;
        Dusk = east < 0 ? twilight : 0;
        Shader.SetGlobalVector(SkySunId, new Vector4(SunDirection.x, h, SunDirection.z, day));
        Shader.SetGlobalVector(SkyCycleId, new Vector4(phase, Dawn, Dusk, night));
    }

    void ApplyDayPalette()
    {
        float drift = elapsed * (.05f * Mathf.Deg2Rad);
        Shader.SetGlobalVector(SkyWindId, new Vector4(Mathf.Cos(drift), Mathf.Sin(drift), 0, 0));
        float phase = DayFraction;
        int next = 1;
        while (next < Daylight.Length && phase >= Daylight[next].phase) ++next;
        LightKey low = Daylight[next - 1], high = Daylight[next % Daylight.Length];
        float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(low.phase, next == Daylight.Length ? 1f : high.phase, phase));
        Color top = Color.LerpUnclamped(low.zenith, high.zenith, t);
        Color shade = Color.LerpUnclamped(low.ambient, high.ambient, t);
        Color direct = Color.LerpUnclamped(low.direct, high.direct, t);
        Color haze = Color.LerpUnclamped(low.haze, high.haze, t);
        Shader.SetGlobalVector(ZenithId, top);
        Shader.SetGlobalVector(MidId, Color.LerpUnclamped(low.middle, high.middle, t));
        Shader.SetGlobalVector(HorizonId, Color.LerpUnclamped(low.horizon, high.horizon, t));
        Shader.SetGlobalVector(SunColorId, Color.LerpUnclamped(low.solarDisc, high.solarDisc, t));
        Shader.SetGlobalVector(AmbientId, shade);
        Shader.SetGlobalVector(SunlightId, direct);
        Shader.SetGlobalVector(HazeId, haze);
        RenderSettings.ambientSkyColor = shade;
        RenderSettings.ambientEquatorColor = haze;
        RenderSettings.ambientGroundColor = shade * .65f;
        RenderSettings.fogColor = haze;
        // Fade the daylight key below the horizon. The painted shaders supply
        // the soft residual night light without rotating a second scene light.
        keyLight.transform.rotation = Quaternion.LookRotation(-SunDirection, Vector3.up);
        keyLight.color = direct;
        keyLight.intensity = Mathf.SmoothStep(0, .95f, Mathf.InverseLerp(-.12f, .25f, SunDirection.y));
    }
}
