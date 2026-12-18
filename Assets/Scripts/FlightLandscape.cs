using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Builds the cloud sea, floating basalt shelves and visible gravity wells.</summary>
public sealed partial class FlightLandscape : MonoBehaviour
{
    static readonly Vector3 ValleyCenter = new Vector3(0, 0, 27);
    const float Tau = 2f * Mathf.PI;
    public static readonly Vector3 PerchEye = new Vector3(-7f, 29.5f, -69f);

    sealed class Geometry
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector2> Data = new List<Vector2>();
        public readonly List<Color32> Colors = new List<Color32>();
        public readonly List<int> Indices = new List<int>();

        public void Face(Vector3 a, Vector3 b, Vector3 c, Color color, float light = 0f)
        {
            if (light > 0)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                float amount = .63f + .22f * normal.y;
                color *= Mathf.Lerp(1f - light, 1f + light * .24f, amount);
            }
            color.a = 1;
            Triangle(a, b, c, color, color, color);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color32 ca, Color32 cb, Color32 cc)
        {
            int start = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
            Colors.Add(ca); Colors.Add(cb); Colors.Add(cc);
            Indices.Add(start); Indices.Add(start + 1); Indices.Add(start + 2);
        }

        public int Vertex(Vector3 point, Color32 tint)
        {
            int index = Vertices.Count;
            Vertices.Add(point);
            Colors.Add(tint);
            return index;
        }

        public void Quad(int a, int b, int c, int d)
        {
            Indices.Add(a); Indices.Add(b); Indices.Add(c);
            Indices.Add(a); Indices.Add(c); Indices.Add(d);
        }

        public void Band(Vector3[] low, Vector3[] high, Color color, float light = 0f)
        {
            for (int i = 0; i < low.Length; i++)
            {
                int j = (i + 1) % low.Length;
                Face(low[i], high[i], high[j], color, light);
                Face(low[i], high[j], low[j], color, light);
            }
        }
    }

    sealed class WellMotion
    {
        public Transform Root;
        public Transform Crystal;
        public Transform Orbit;
        public Transform Stream;
        public MeshRenderer Tide;
        public readonly MaterialPropertyBlock TideProperties = new MaterialPropertyBlock();
        public float Strength, Phase;
    }

    readonly List<UnityEngine.Object> generatedAssets = new List<UnityEngine.Object>();
    readonly List<WellMotion> motion = new List<WellMotion>();
    FlockWorld flock;
    Material painted, cloudMaterial, crystalMaterial, sky, tideMaterial, wakeMaterial;
    OrbitWakes wakes;
    bool initialized;
    float elapsed;

    public void Initialize(FlockWorld simulation)
    {
        if (initialized || simulation == null) return;
        flock = simulation;
        var landShader = Resources.Load<Shader>("FlightLandscape/PaintedLand");
        var skyShader = Resources.Load<Shader>("FlightLandscape/FirstLight");
        var lightShader = Resources.Load<Shader>("FlightLandscape/GravityTide");
        var wakeShader = Resources.Load<Shader>("FlightLandscape/OrbitalWake");
        if (!landShader || !skyShader || !lightShader || !wakeShader)
        {
            Debug.LogError("Flight landscape shaders are missing.");
            return;
        }

        initialized = true;
        painted = new Material(landShader) { name = "Painted basalt and cloud" };
        cloudMaterial = new Material(painted) { name = "Cloud sea in sunlight" };
        cloudMaterial.SetFloat("_CloudSea", 1f);
        crystalMaterial = new Material(painted) { name = "Luminous gravity cores" };
        crystalMaterial.EnableKeyword("SKYBORNE_STAR_FADE");
        crystalMaterial.SetFloat("_SelfLit", .84f);
        generatedAssets.Add(cloudMaterial);
        generatedAssets.Add(crystalMaterial);
        sky = new Material(skyShader) { name = "Caldera sky" };
        var cirrus = Cirrus();
        sky.SetTexture("_Cirrus", cirrus);
        sky.SetTexture("_SkyAtlas", Resources.Load<Texture2D>("FlightLandscape/ValleySkyAtlas"));
        sky.SetTexture("_StarCatalog", Resources.Load<Texture2D>("FlightLandscape/StarCatalog"));
        generatedAssets.Add(cirrus);
        generatedAssets.Add(painted);
        tideMaterial = new Material(lightShader) { name = "Gravity induction light" };
        generatedAssets.Add(tideMaterial);
        wakeMaterial = new Material(wakeShader) { name = "Orbital light" };
        generatedAssets.Add(wakeMaterial);
        generatedAssets.Add(sky);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .0028f;

        if (!RenderSettings.sun)
        {
            var sunlight = new GameObject("Caldera sun").AddComponent<Light>();
            sunlight.transform.SetParent(transform, false);
            sunlight.type = LightType.Directional;
            sunlight.shadows = LightShadows.None;
            RenderSettings.sun = sunlight;
        }
        keyLight = RenderSettings.sun;
        SetDayFraction(OpeningPhase);

        var random = new System.Random(8719);
        BuildCloudSea(random);
        BuildRanges(random);
        BuildIslands(random);
        BuildCaldera(random);
        BuildValleyCurrents();
        BuildHighlands();
        for (int i = 0; i < flock.WellCount; i++) BuildWell(i, flock.WellPosition(i));
        BuildTide();
        BuildGripField();
        wakes = new OrbitWakes(transform, flock, wakeMaterial);
        generatedAssets.Add(wakes.Mesh);
        AnimateWells(0);
    }

    void Update()
    {
        if (!initialized) return;
        float dt = Mathf.Min(Time.deltaTime, .1f);
        elapsed += dt;
        AdvanceDay(dt);
        UpdateTown();
        AnimateWells(dt);
        wakes.Update(dt);
    }

    void AnimateWells(float dt)
    {
        UpdateGripField();
        for (int i = 0; i < motion.Count; i++)
        {
            var well = motion[i];
            Vector3 velocity = flock.WellVelocity(i);
            well.Root.position = flock.WellPosition(i);
            float angle = elapsed * (8f + i);
            bool active = i == flock.ActiveWell;
            float target = active && !(i == flock.GatherWell && (flock.Gathering || flock.ReleaseWave > 0f)) ? flock.Surge : 0f;
            well.Strength = Mathf.MoveTowards(well.Strength, target, dt * .8f);
            if (active) well.Phase = flock.PhaseProgress;
            else well.Phase += dt / 32f;
            float strength = well.Strength;
            well.Tide.enabled = strength > .005f;
            if (well.Tide.enabled)
            {
                var lean = Quaternion.FromToRotation(Vector3.up, Vector3.up - velocity * .05f);
                well.Tide.transform.localRotation = lean * Quaternion.Euler(0, elapsed * 6f, 0);
                well.TideProperties.SetFloat(SurgeId, strength);
                well.TideProperties.SetFloat(PhaseId, well.Phase);
                well.Tide.SetPropertyBlock(well.TideProperties);
            }
            float grip = i == flock.GatherWell && flock.Gathering ? flock.GatherStrength : 0f;
            well.Crystal.localScale = Vector3.one * (1.02f + strength * .36f + grip * .58f);
            well.Orbit.localScale = Vector3.one * (.85f + strength * .05f - grip * .12f);
            well.Crystal.localRotation = Quaternion.Euler(5, angle + i * 94f, -7);
            well.Crystal.localPosition = Vector3.up * (.14f * Mathf.Sin(elapsed * .68f + i));
            well.Orbit.localRotation = Quaternion.Euler(18f + i * 13f, angle * .48f + 52f * i, 20f - i * 12f);
            well.Stream.localRotation = Quaternion.Euler(0, -angle * .72f + i * 95f, 0);
        }
    }

    void BuildCloudSea(System.Random random)
    {
        var clouds = new Geometry();
        const int cells = 48;
        const float step = 17;
        var points = new Vector3[cells + 1, cells + 1];
        for (int z = 0; z <= cells; z++)
        for (int x = 0; x <= cells; x++)
        {
            float px = (x - cells / 2) * step + Range(random, -5, 5);
            float pz = (z - cells / 2) * step + Range(random, -5, 5);
            float y = -22 + 6.7f * Noise(px * .011f, pz * .016f) + 2.1f * Noise(px * .025f, pz * .047f);
            points[x, z] = new Vector3(px, y, pz) + ValleyCenter;
        }
        for (int z = 0; z < cells; z++)
        for (int x = 0; x < cells; x++)
        {
            var a = points[x, z];
            var b = points[x, z + 1];
            var c = points[x + 1, z + 1];
            var d = points[x + 1, z];
            CloudFace(clouds, a, b, c);
            CloudFace(clouds, a, c, d);
        }

        // Overlapping billows form long cloud streets on the windward side of the valley.
        for (int i = 0; i < 55; i++)
        {
            var center = new Vector3(Range(random, -225, 210), Range(random, -25, -20), Range(random, -190, 230));
            int lobes = random.Next(3, 7);
            float height = Range(random, 4.5f, 7.8f);
            for (int j = 0; j < lobes; j++)
            {
                float size = Mathf.Lerp(.56f, 1, Mathf.Sin(Mathf.PI * (j + .5f) / lobes));
                var width = new Vector3(Range(random, 10, 20), height, Range(random, 7, 12)) * size;
                CloudLobe(clouds, center, width, random);
                center += new Vector3(width.x * .75f, Range(random, -.6f, .6f), Range(random, -4, 2));
            }
        }
        MakeMesh("Cloud sea", clouds, transform, cloudMaterial);
    }

    static void CloudFace(Geometry geo, Vector3 a, Vector3 b, Vector3 c)
    {
        Color Tint(Vector3 p) => Color.Lerp(Hex(0x9DADBD), Hex(0xEBE2D3), Mathf.InverseLerp(-28, -15, p.y));
        geo.Triangle(a, b, c, Tint(a), Tint(b), Tint(c));
    }

    // Move whole landforms, including their waterfalls and trees, onto the outer
    // rim. Keep the overlook and the three gravity stars in the inner valley.
    static Vector3 OuterRim(Vector3 point)
    {
        Vector3 outward = new Vector3(point.x, 0, point.z - ValleyCenter.z).normalized;
        return point + outward * 104f;
    }

    static void CloudLobe(Geometry geo, Vector3 p, Vector3 size, System.Random random)
    {
        const int n = 9;
        var shape = Outline(n, random, .08f);
        int[] previous = null;
        for (int row = 0; row <= 4; row++)
        {
            float latitude = Mathf.Lerp(-.84f, Mathf.PI * .5f, row / 4f);
            float radius = Mathf.Cos(latitude), height = Mathf.Sin(latitude);
            var ring = Ring(p + Vector3.up * (height * size.y), shape, size.x * radius, size.z * radius);
            var indices = new int[n];
            for (int i = 0; i < n; i++)
            {
                float pigment = .48f + .32f * height;
                indices[i] = geo.Vertex(ring[i], Color.Lerp(Hex(0xA4B5C5), Hex(0xF6E8D4), pigment));
            }
            if (previous != null)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    geo.Quad(previous[i], indices[i], indices[j], previous[j]);
                }
            previous = indices;
        }
    }

    static Texture2D Cirrus()
    {
        const int n = 128;
        var texture = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "Wind-stretched cirrus", wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = x / (float)n, v = y / (float)n;
            float Tile(float f)
            {
                float N(float a, float b) => Mathf.PerlinNoise(42f + a * f, 62f + b * f);
                return Mathf.Lerp(Mathf.Lerp(N(u, v), N(u - 1, v), u), Mathf.Lerp(N(u, v - 1), N(u - 1, v - 1), u), v);
            }
            byte grey = (byte)Mathf.Clamp(255f * (.63f * Tile(5) + .26f * Tile(13) + .11f * Tile(27)), 0, 255);
            pixels[x + y * n] = new Color32(grey, grey, grey, 255);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    void BuildRanges(System.Random random)
    {
        var hills = new Geometry();
        // Two closed mountain ranges keep a readable horizon around the entire flight area.
        for (int layer = 0; layer < 2; layer++)
        {
            int n = layer == 0 ? 134 : 103;
            float radius = layer == 0 ? 416 : 296;
            Vector3[] foot = new Vector3[n], ridge = new Vector3[n], crest = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float angle = Tau * i / n + .016f * layer;
                var direction = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                float ridges = Mathf.PerlinNoise(12f + direction.x * 3.3f + layer * 24f, 19f + direction.z * 3.3f);
                float altitude = layer == 0 ? 6f + ridges * 63f : -18f + ridges * 52f;
                crest[i] = ValleyCenter + direction * (radius + Range(random, -13, 13)) + Vector3.up * (altitude + Range(random, -4, 6));
                ridge[i] = ValleyCenter + direction * (radius * Range(random, .78f, .91f)) + Vector3.up * (altitude * .28f - Range(random, 5, 20));
                foot[i] = ValleyCenter + direction * (radius * .61f) + Vector3.down * 42f;
            }
            Color shade = layer == 0 ? Hex(0x9B8499) : Hex(0x586C80);
            hills.Band(foot, ridge, shade, .28f);
            hills.Band(ridge, crest, layer == 0 ? Hex(0xAC929D) : Hex(0x788698), .28f);
        }
        MakeMesh("Distant escarpments", hills, transform);
    }

    void BuildIslands(System.Random random)
    {
        var rocks = new Geometry();
        Vector3[] centers = {
            new Vector3(-100, 4, 39), new Vector3(100, -2, 55), new Vector3(49, 6, 138),
            new Vector3(-18, 1, -86), new Vector3(103, 10, -47), new Vector3(-98, -4, -59),
            new Vector3(-91, 10, 117), new Vector3(132, 17, 98), new Vector3(-133, 10, 42)
        };
        for (int i = 0; i < centers.Length; i++)
        {
            var center = OuterRim(centers[i]);
            float width = Range(random, 9, 16), depth = width * Range(random, .7f, 1.2f);
            Island(rocks, random, center, width, depth, Range(random, 15, 27));
            int trees = random.Next(5, 13);
            for (int j = 0; j < trees; j++)
            {
                var position = center + new Vector3(Range(random, -.55f, .55f) * width, .45f, Range(random, -.5f, .5f) * depth);
                Pine(rocks, random, position, Range(random, 2, 5));
            }
            
            for (int j = 0; j < 3; j++)
            {
                float angle = Range(random, 0, Tau);
                var shard = center + new Vector3(Mathf.Cos(angle) * (width + j * 3), Range(random, -15, -5), Mathf.Sin(angle) * (depth + j * 4));
                float w = Range(random, 1.1f, 3.4f);
                Island(rocks, random, shard, w, w * .71f, w * 2.3f);
            }
        }
        // A level slab gives the stationary viewing perch a nearby reference underfoot.
        Vector3 top = PerchEye + Vector3.down * 1.5f - Vector3.forward;
        var ledge = Outline(12, random, .10f);
        var rim = Ring(top, ledge, 4.8f, 3.5f);
        var lip = Ring(top + Vector3.down * .48f, ledge, 5.1f, 3.8f);
        var seam = Ring(top + Vector3.down * 1.1f, ledge, 4.8f, 3.5f);
        var heel = Ring(top + new Vector3(-.8f, -4.5f, -.6f), ledge, 3.4f, 2.8f);
        var toe = Ring(top + new Vector3(-1.1f, -9.5f, -1.3f), ledge, .27f, .27f);
        for (int i = 0; i < rim.Length; i++)
            rocks.Face(top, rim[(i + 1) % rim.Length], rim[i], Hex(i % 4 == 1 ? 0x899A96 : 0x879892));
        rocks.Band(lip, rim, Hex(0x738787), .25f);
        rocks.Band(seam, lip, Hex(0xB08B79), .25f);
        rocks.Band(heel, seam, Hex(0x657688), .38f);
        rocks.Band(toe, heel, Hex(0x43596B), .40f);
        MakeMesh("Basalt islands and highland pines", rocks, transform);
    }

    static void Island(Geometry geo, System.Random random, Vector3 p, float w, float d, float depth)
    {
        var shape = Outline(12, random, .22f);
        var tip = Ring(p + new Vector3(w * .13f, -depth, d * .05f), shape, w * .07f, d * .10f);
        var heel = Ring(p + Vector3.down * depth * .55f, shape, w * .66f, d * .7f);
        var wall = Ring(p + Vector3.down * depth * .23f, shape, w * .91f, d * .91f);
        var lowerSeam = Ring(p + Vector3.down * depth * .17f, shape, w * .92f, d * .93f);
        var lip = Ring(p + Vector3.down * depth * .065f, shape, w, d);
        var rim = Ring(p, shape, w * .96f, d * .96f);
        for (int i = 0; i < shape.Length; i++)
        {
            float seam = shape[i].x * .065f + Range(random, -.022f, .022f);
            wall[i].y += seam * depth;
            lowerSeam[i].y += seam * depth;
            heel[i] += new Vector3(w * .12f, Range(random, -.09f, .09f) * depth, -d * .11f);
            rim[i].y += Range(random, -.035f, .025f) * w;
        }
        geo.Band(tip, heel, Hex(0x506678), .32f);
        geo.Band(heel, wall, Hex(0x647687), .32f);
        geo.Band(wall, lowerSeam, Hex(0xBD9281), .28f);
        geo.Band(lowerSeam, lip, Hex(0x75838C), .32f);
        geo.Band(lip, rim, Hex(0x97A79D), .25f);
        for (int j = 0; j < rim.Length; j++)
            geo.Face(p + Vector3.up * w * .053f, rim[(j + 1) % rim.Length], rim[j], Hex(0x91AC99), .19f);
    }

    static void Pine(Geometry geo, System.Random random, Vector3 p, float height)
    {
        var shape = Outline(5, random, .09f);
        var ring = Ring(p, shape, height * .25f, height * .24f);
        var shoulder = Ring(p + Vector3.up * height * .3f, shape, height * .15f, height * .14f);
        geo.Band(ring, shoulder, Hex(0x345F62), .22f);
        var bough = Ring(p + Vector3.up * height * .32f, shape, height * .2f, height * .19f);
        var tip = p + Vector3.up * height;
        for (int i = 0; i < bough.Length; i++)
            geo.Face(bough[i], tip, bough[(i + 1) % bough.Length], Hex(0x467471), .3f);
    }

    void BuildCaldera(System.Random random)
    {
        var stone = new Geometry();
        // The ring silhouettes stay outside the flight volume from every riding position.
        BrokenHalo(stone, OuterRim(new Vector3(-29, 37, 160)), new Vector3(-8, 8, -12), 67, 0);
        BrokenHalo(stone, OuterRim(new Vector3(-161, 16, 6)), new Vector3(19, 79, 13), 46, 1);
        BrokenHalo(stone, OuterRim(new Vector3(31, 7, -157)), new Vector3(9, 163, -23), 54, 2);
        var buttresses = new[] {
            new Vector3(-97,-32,104), new Vector3(110,-32,101),
            new Vector3(132,-32,-8), new Vector3(-112,-32,-88),
            new Vector3(-50,-32,-152), new Vector3(79,-32,182)
        };
        for (int g = 0; g < buttresses.Length; g++)
        {
            Vector3 basePoint = OuterRim(buttresses[g]);
            // A family of narrow, leaning columns makes each outcrop read as a single ridge.
            for (int i = 0; i < 7; i++)
            {
                float u = i / 6f;
                float height = 24f + (1f - u) * (g % 2 == 0 ? 57f : 39f);
                Vector3 along = new Vector3((g % 2 == 0 ? -1 : 1) * i * 4.6f, 0, i * 3.2f);
                Spire(stone, random, basePoint + along, height * Range(random, .83f, 1.03f), Range(random, 3.6f, 7.4f));
            }
        }
        MakeMesh("The broken caldera", stone, transform);
    }

    static void BrokenHalo(Geometry geo, Vector3 centre, Vector3 tilt, float radius, int variant)
    {
        var rotation = Quaternion.Euler(tilt);
        const int blocks = 33;
        float unit = radius / 54f;
        for (int i = 0; i < blocks; i++)
        {
            int key = (i + variant * 7) % blocks;
            if (key == 5 || key == 6 || key == 15 || key == 25) continue;
            bool drifting = key == 4 || key == 7 || key == 24;
            float a0 = Tau * (i + .025f) / blocks;
            float a1 = Tau * (i + .975f) / blocks;
            float outer = radius + unit * ((i % 4 == 0) ? 2.5f : 1f);
            float inner = radius - unit * (i % 4 == 0 ? 9.1f : 7.6f);
            float extrusion = unit * (i % 4 == 0 ? 4.8f : 3.7f);
            float rise = drifting ? unit * (key == 4 ? 4.5f : 2f) : 0;
            Vector3 Point(float a, float r, float z)
            {
                float shift = drifting ? (a - a0) / (a1 - a0) * 1.6f * unit : 0;
                return centre + rotation * new Vector3(Mathf.Cos(a) * (r + rise),
                    Mathf.Sin(a) * (r + rise) + shift, z + (drifting ? .9f * rise : 0));
            }
            float bevel = 1.1f * unit;
            Vector2[] profile = {
                new Vector2(inner, -extrusion + bevel), new Vector2(inner + bevel, -extrusion),
                new Vector2(outer - bevel, -extrusion), new Vector2(outer, -extrusion + bevel),
                new Vector2(outer, extrusion - bevel), new Vector2(outer - bevel, extrusion),
                new Vector2(inner + bevel, extrusion), new Vector2(inner, extrusion - bevel)
            };
            Color face = Color.Lerp(Hex(0x586179), Hex(0x9A8A86), (i % 5) * .17f);
            Color[] tones = { Hex(0xCF9D80), face, Hex(0xB5A29A), Hex(0x7B8392),
                Hex(0x9F9592), Hex(0x797C8A), Hex(0x9B8A83), Hex(0x35475D) };
            for (int j = 0; j < profile.Length; j++)
            {
                var u = profile[j]; var v = profile[(j + 1) % profile.Length];
                Surface(geo, Point(a0,u.x,u.y), Point(a1,u.x,u.y),
                    Point(a1,v.x,v.y), Point(a0,v.x,v.y), tones[j], .17f);
                if (j > 0 && j < 7)
                {
                    geo.Face(Point(a0,profile[0].x,profile[0].y), Point(a0,u.x,u.y), Point(a0,v.x,v.y), Hex(0x405067), .1f);
                    geo.Face(Point(a1,profile[0].x,profile[0].y), Point(a1,v.x,v.y), Point(a1,u.x,u.y), Hex(0x45546C), .1f);
                }
            }
            // Recessed bronze trim catches sunset along the concave edge of each block.
            float t0 = Mathf.Lerp(a0, a1, .055f), t1 = Mathf.Lerp(a0, a1, .945f);
            float front = -extrusion - .035f * unit;
            Surface(geo, Point(t0,inner+1.65f*unit,front), Point(t1,inner+1.65f*unit,front),
                Point(t1,inner+2.12f*unit,front), Point(t0,inner+2.12f*unit,front), Hex(0xE8C488), 0);
        }
    }

    static void Surface(Geometry g, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float light)
    {
        g.Face(a,b,c,color,light);
        g.Face(c,d,a,color,light);
    }

    static void Spire(Geometry geo, System.Random random, Vector3 p, float h, float w)
    {
        var shape = Outline(6, random, .16f);
        var root = Ring(p, shape, w * 1.8f, w * 1.45f);
        var joint = Ring(p + new Vector3(h * .055f, h * .48f, 0), shape, w * .88f, w * .8f);
        var seam = Ring(p + new Vector3(h * .06f, h * .49f, 0), shape, w * .9f, w * .82f);
        var crown = Ring(p + new Vector3(h * .105f, h * .92f, -w * .20f), shape, w * .69f, w * .49f);
        for (int i = 0; i < shape.Length; i++) crown[i].y += h * .055f * shape[i].x;
        geo.Band(root, joint, Hex(0x455368), .43f);
        geo.Band(joint, seam, Hex(0xA9938B), .32f);
        geo.Band(seam, crown, Hex(0x667082), .40f);
        Vector3 tip = p + new Vector3(h*.105f+w*.40f, h, -w*.18f);
        for (int i = 0; i < shape.Length; i++)
            geo.Face(crown[i],tip,crown[(i+1)%shape.Length],Hex(0xC4A499),.21f);
    }

    static readonly int SurgeId = Shader.PropertyToID("_Surge");
    static readonly int PhaseId = Shader.PropertyToID("_Phase");
    static readonly int TideColorId = Shader.PropertyToID("_TideColor");
    static readonly Color[] TideColors = { Hex(0x62E3CD), Hex(0xFFBC6B), Hex(0xAD91F0) };
    internal static Color StarColor(int well) => TideColors[well];

    void BuildTide()
    {
        // All three tides share one static mesh. Inactive wells skip this draw.
        var g = new Geometry();
        const int steps = 80;
        int Vertex(Vector3 p, Vector2 data, float opacity)
        {
            int index = g.Vertex(p, new Color(1,1,1,opacity));
            g.Data.Add(data);
            return index;
        }
        void Ribbon(Vector3 p, Vector3 halfWidth, Vector2 data, float opacity, int step)
        {
            int a = Vertex(p - halfWidth, data, 0);
            Vertex(p, data, opacity);
            Vertex(p + halfWidth, data, 0);
            if (step > 0)
            {
                g.Quad(a-3,a,a+1,a-2);
                g.Quad(a-2,a+1,a+2,a-1);
            }
        }

        for (int arm = 0; arm < 4; arm++)
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float angle = Tau * (arm / 4f + .93f * t) + .34f * Mathf.Sin(t * 8f + arm);
            Vector3 radial = new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
            float radius = 1.25f + 12f * t * t + Mathf.Sin(t * Mathf.PI) * 2.2f;
            Vector3 centre = radial * radius + Vector3.up * (1 + 43f * t);
            float width = .23f + .52f * t;
            float strength = Mathf.SmoothStep(0,1, t * 12f) * Mathf.SmoothStep(0,1,(1f-t)*6f);
            Ribbon(centre,(radial + Vector3.up*.17f)*width,new Vector2(t,0),strength,i);
        }
        for (int wave = 1; wave <= 2; wave++)
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float angle = t * Tau;
            var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var centre = radial + Vector3.up * (.56f * Mathf.Sin(3f*angle + wave));
            Ribbon(centre,Vector3.up * .45f,new Vector2(t,wave),.92f,i);
        }
        var first = MakeMesh("Gravity tide", g, motion[0].Root);
        var mesh = first.GetComponent<MeshFilter>().sharedMesh;
        for (int i = 0; i < motion.Count; i++)
        {
            var well = motion[i];
            if (i == 0) well.Tide = first.GetComponent<MeshRenderer>();
            else
            {
                var other = new GameObject("Gravity tide");
                other.transform.SetParent(well.Root, false);
                other.AddComponent<MeshFilter>().sharedMesh = mesh;
                well.Tide = other.AddComponent<MeshRenderer>();
            }
            ConfigureRenderer(well.Tide, tideMaterial);
            well.Tide.localBounds = new Bounds(Vector3.up * 18, new Vector3(102, 68, 102));
            well.TideProperties.SetColor(TideColorId, TideColors[i % TideColors.Length]);
            well.Tide.enabled = false;
        }
    }

    // A single shared mesh joins samples of each well's actual flight path.
    // Newly-launched games grow their ribbons from the first measured position.
    sealed class OrbitWakes
    {
        const int Samples = 72;
        const float Interval = .1f;
        static readonly int PassWeights = Shader.PropertyToID("_PassWeights");
        readonly FlockWorld world;
        readonly Material material;
        readonly Vector3[,] history, directions;
        readonly Vector3[] points, tangents;
        int newest;
        float accumulator;
        public Mesh Mesh { get; }

        public OrbitWakes(Transform parent, FlockWorld world, Material material)
        {
            this.world = world;
            this.material = material;
            int count = world.WellCount;
            history = new Vector3[count, Samples];
            directions = new Vector3[count, Samples];
            int vertices = count * (Samples + 1) * 2;
            points = new Vector3[vertices];
            tangents = new Vector3[vertices];
            var uv = new Vector2[vertices];
            var colors = new Color32[vertices];
            var triangles = new int[count * Samples * 6];
            int index = 0;
            for (int well = 0; well < count; well++)
            {
                Vector3 p = world.WellPosition(well), v = world.WellVelocity(well).normalized;
                Color tint = TideColors[well];
                tint.a = well * .5f; // Selects one component of the three-body encounter weight.
                for (int i = 0; i <= Samples; i++)
                {
                    int a = (well * (Samples + 1) + i) * 2;
                    if (i < Samples)
                    {
                        history[well, i] = p;
                        directions[well, i] = v;
                    }
                    float age = i / (float)Samples;
                    uv[a] = new Vector2(-1, age);
                    uv[a + 1] = new Vector2(1, age);
                    colors[a] = colors[a + 1] = tint;
                    points[a] = points[a + 1] = p;
                    tangents[a] = tangents[a + 1] = v;
                    if (i == 0) continue;
                    triangles[index++] = a - 2; triangles[index++] = a; triangles[index++] = a - 1;
                    triangles[index++] = a - 1; triangles[index++] = a; triangles[index++] = a + 1;
                }
            }
            Mesh = new Mesh { name = "Orbital wakes" };
            Mesh.MarkDynamic();
            Mesh.vertices = points;
            Mesh.normals = tangents;
            Mesh.colors32 = colors;
            Mesh.uv = uv;
            Mesh.SetTriangles(triangles, 0, false);
            Mesh.bounds = new Bounds(new Vector3(0,35,26), new Vector3(240,140,260));
            var root = new GameObject(Mesh.name);
            root.transform.SetParent(parent, false);
            root.AddComponent<MeshFilter>().sharedMesh = Mesh;
            ConfigureRenderer(root.AddComponent<MeshRenderer>(), material);
        }

        public void Update(float dt)
        {
            accumulator += dt;
            bool sample = accumulator >= Interval;
            if (sample)
            {
                accumulator -= Interval;
                newest = (newest + 1) % Samples;
            }
            for (int well = 0; well < world.WellCount; well++)
            {
                int vertex = well * (Samples + 1) * 2;
                Vector3 p = world.WellPosition(well);
                Vector3 v = world.WellVelocity(well);
                Vector3 direction = v.normalized;
                points[vertex] = points[vertex + 1] = p;
                tangents[vertex] = tangents[vertex + 1] = direction;
                if (!sample) continue;

                // Residual frame time is usually a few ms. Back up to the exact
                // sample time so the wake does not bunch up at variable frame rates.
                history[well, newest] = p - v * accumulator;
                directions[well, newest] = direction;
                int slot = newest;
                for (int i = 1; i <= Samples; i++)
                {
                    vertex += 2;
                    points[vertex] = points[vertex + 1] = history[well, slot];
                    tangents[vertex] = tangents[vertex + 1] = directions[well, slot];
                    if (--slot < 0) slot = Samples - 1;
                }
            }
            var flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            Mesh.SetVertices(points, 0, points.Length, flags);
            Mesh.SetNormals(tangents, 0, tangents.Length, flags);

            float d01 = Vector3.Distance(world.WellPosition(0), world.WellPosition(1));
            float d12 = Vector3.Distance(world.WellPosition(1), world.WellPosition(2));
            float d20 = Vector3.Distance(world.WellPosition(2), world.WellPosition(0));
            float closest = Mathf.Min(d01, Mathf.Min(d12, d20));
            float PairLight(float d) => world.Encounter * (1f - Mathf.SmoothStep(0, 1, (d - closest) / 16f));
            material.SetVector(PassWeights, new Vector4(PairLight(Mathf.Min(d01, d20)),
                PairLight(Mathf.Min(d01, d12)), PairLight(Mathf.Min(d12, d20)), 0));
        }
    }

    void BuildWell(int id, Vector3 position)
    {
        var holder = new GameObject("Gravity well " + (id + 1)).transform;
        holder.SetParent(transform, false);
        holder.localPosition = position;
        Color[] main = { Hex(0x168D90), Hex(0xB96639), Hex(0x666A9C) };
        Color[] edge = { Hex(0x9EF7DF), Hex(0xFFE09C), Hex(0xE0D5FF) };
        Color pigment = main[id % main.Length], glow = edge[id % edge.Length];

        var core = new Geometry();
        // Silhouette as well as color distinguishes the long spindle, broad lens
        // and squared crystal when the wells pass in front of one another.
        int sides = id == 0 ? 6 : id == 1 ? 10 : 4;
        float coreWidth = id == 0 ? .85f : id == 1 ? 1.34f : 1.07f;
        float height = id == 0 ? 1.62f : id == 1 ? .83f : 1.25f;
        var shape = Outline(sides, new System.Random(83 + id), .08f);
        var waist = Ring(Vector3.down * .12f, shape, coreWidth, coreWidth);
        var crown = Ring(Vector3.up * (height * .26f), shape, coreWidth * .74f, coreWidth * .74f);
        for (int j = 0; j < shape.Length; j++)
        {
            int next = (j + 1) % shape.Length;
            Color glint = Color.Lerp(pigment, glow, (j % 3) * .26f);
            core.Face(Vector3.down * height, waist[j], waist[next], pigment, .57f);
            core.Face(waist[j], crown[j], crown[next], glint, .38f);
            core.Face(waist[j], crown[next], waist[next], glint, .38f);
            core.Face(crown[j], Vector3.up * height, crown[next], Color.Lerp(glint, glow, .25f), .36f);
        }
        var crystal = MakeMesh("Faceted heart", core, holder, crystalMaterial);

        var orbit = new Geometry();
        for (int j = 0; j < 3; j++)
        {
            Arc(orbit, 2.55f, .12f, j * 120 + 4, j * 120 + 104, pigment);
            Arc(orbit, 2.55f, .12f, j * 120 + 104, j * 120 + 112, glow);
        }
        var orbitTransform = MakeMesh("Broken orbit", orbit, holder, crystalMaterial);

        var stream = new Geometry();
        // Short tapered strokes turn inward around the crystal, making the pull visible in flight.
        for (int arm = 0; arm < 2; arm++)
        for (int stroke = 0; stroke < 4; stroke++)
        {
            float t0 = stroke / 4f, t1 = t0 + .12f + .013f * stroke;
            Vector3 lastLeft = default, lastRight = default;
            for (int j = 0; j <= 9; j++)
            {
                float t = Mathf.Lerp(t0, t1, j / 9f);
                float a = arm * Mathf.PI + t * 4.5f;
                float r = Mathf.Lerp(5.4f, 1.9f, t);
                var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var center = radial * r + Vector3.up * (t - .5f) * .85f;
                float streamWidth = .018f + .052f * Mathf.Sin(Mathf.PI * j / 9f);
                var left = center - radial * streamWidth;
                var right = center + radial * streamWidth;
                if (j > 0)
                {
                    Color ink = Color.Lerp(pigment, glow, .28f + t * .52f);
                    stream.Face(lastLeft, left, right, ink);
                    stream.Face(lastLeft, right, lastRight, ink);
                }
                lastLeft = left; lastRight = right;
            }
        }
        var streamTransform = MakeMesh("Infalling currents", stream, holder, crystalMaterial);
        motion.Add(new WellMotion { Root = holder, Crystal = crystal, Orbit = orbitTransform, Stream = streamTransform });
        // Place rings at an inclination before the first rendered frame.
        orbitTransform.localRotation = Quaternion.Euler(18f + id * 13f, id * 52f, 20f - id * 12f);
    }

    static void Arc(Geometry geo, float radius, float width, float start, float end, Color pigment)
    {
        int steps = Mathf.CeilToInt((end - start) / 7f);
        var shape = new Vector3[4];
        Vector3[] previous = null;
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(start, end, i / (float)steps) * Mathf.Deg2Rad;
            var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var middle = radial * radius;
            shape[0] = middle + radial * width;
            shape[1] = middle + Vector3.up * width * .55f;
            shape[2] = middle - radial * width;
            shape[3] = middle - Vector3.up * width * .55f;
            if (previous != null) geo.Band(previous, shape, pigment, .34f);
            previous = (Vector3[])shape.Clone();
        }
    }

    Transform MakeMesh(string objectName, Geometry geo, Transform parent, Material material = null, bool blocksSight = false)
    {
        var child = new GameObject(objectName);
        child.transform.SetParent(parent, false);
        var mesh = new Mesh { name = objectName };
        mesh.SetVertices(geo.Vertices);
        mesh.SetColors(geo.Colors);
        if (geo.Data.Count > 0) mesh.SetUVs(0, geo.Data);
        mesh.SetTriangles(geo.Indices, 0);
        mesh.RecalculateNormals();
        if (blocksSight) child.AddComponent<MeshCollider>().sharedMesh = mesh;
        mesh.UploadMeshData(true);
        generatedAssets.Add(mesh);
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        ConfigureRenderer(child.AddComponent<MeshRenderer>(), material ? material : painted);
        return child.transform;
    }

    static void ConfigureRenderer(MeshRenderer renderer, Material material)
    {
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    static Vector2[] Outline(int segments, System.Random random, float jitter)
    {
        var points = new Vector2[segments];
        for (int j = 0; j < segments; j++)
        {
            float angle = Tau * (j + Range(random, -.15f, .15f)) / segments;
            float r = Range(random, 1f - jitter, 1f + jitter);
            points[j] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
        }
        return points;
    }

    static Vector3[] Ring(Vector3 center, Vector2[] outline, float width, float depth)
    {
        var points = new Vector3[outline.Length];
        for (int i = 0; i < outline.Length; i++)
            points[i] = center + new Vector3(outline[i].x * width, 0, outline[i].y * depth);
        return points;
    }

    static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    static float Range(System.Random random, float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
    static float Noise(float x, float z) => 2f * Mathf.PerlinNoise(43.3f + x, 71.1f + z) - 1f;

    void OnDestroy()
    {
        if (RenderSettings.skybox == sky) RenderSettings.skybox = null;
        foreach (var item in generatedAssets)
            if (item) Destroy(item);
    }
}
