using UnityEngine;

public sealed partial class FlightLandscape
{
    MeshRenderer commandField;
    MaterialPropertyBlock commandProperties;
    static readonly int HoldId = Shader.PropertyToID("_Hold");
    static readonly int WaveFrontId = Shader.PropertyToID("_WaveFront");
    static readonly int WaveRadiusId = Shader.PropertyToID("_WaveRadius");
    static readonly int VoiceId = Shader.PropertyToID("_Voice");
    static readonly int ResonanceId = Shader.PropertyToID("_Resonance");
    static readonly int VoiceColorId = Shader.PropertyToID("_VoiceColor");

    Material LandscapeMaterial(string resource, string label)
    {
        var material = new Material(Resources.Load<Shader>("FlightLandscape/" + resource)) { name = label };
        generatedAssets.Add(material);
        return material;
    }

    void BuildValleyCurrents()
    {
        var terrain = new Geometry();
        var waterAndWind = new Geometry();
        var random = new System.Random(59241);
        // The tiered twin cataract faces the opening flight. Smaller headlands
        // along the rim keep the valley recognizable after a bird transfer.
        void Headland(float x, float y, float z, float width, float depth, float drop, float yaw)
        {
            y += 13f;
            var centre = OuterRim(new Vector3(x, y, z));
            width *= 1.16f;
            depth *= 1.12f;
            var rotation = Quaternion.Euler(0, yaw, 0);
            Vector3 downstream = rotation * Vector3.forward;
            Vector3 across = rotation * Vector3.right;
            var contour = Outline(16, random, .11f);
            var cap = Ring(centre, contour, width, depth);
            var sod = Ring(centre + Vector3.down * 1.25f, contour, width * 1.02f, depth * 1.03f);
            var umber = Ring(centre + Vector3.down * drop * .25f, contour, width * .87f, depth * .87f);
            var shelf = Ring(centre + Vector3.down * (drop * .25f + 1.25f), contour, width * .97f, depth * .96f);
            var toe = Ring(centre - downstream * 1.6f + Vector3.down * drop * .72f, contour, width * .53f, depth * .48f);
            var root = Ring(centre - downstream * 3f + Vector3.down * drop, contour, width * .17f, depth * .13f);
            for (int i = 0; i < contour.Length; i++)
            {
                float tilt = .07f * width * contour[i].x;
                shelf[i].y += tilt;
                umber[i].y += tilt;
                toe[i].y += Range(random, -2f, 2f);
                terrain.Face(centre, cap[(i + 1) % cap.Length], cap[i],
                    Color.Lerp(Hex(0x7CA34F), Hex(0xA3BA68), Range(random, 0, 1)));
            }
            terrain.Band(sod, cap, Hex(0x587646), .28f);
            terrain.Band(umber, sod, Hex(0xAA795D), .43f);
            terrain.Band(shelf, umber, Hex(0xE3B480), .18f);
            PaintEscarpment(terrain, centre, cap, sod, umber, shelf, toe);
            terrain.Band(root, toe, Hex(0x665E64), .46f);

            // The stream starts in a quartz-blue spring and follows the actual
            // outline to its lip. Its footprint remains on the tableland.
            var pool = centre - downstream * 1.5f + Vector3.up * .10f;
            var rim = Ring(pool, Outline(13, random, .12f), width * .34f, depth * .34f);
            for (int i = 0; i < rim.Length; i++)
                terrain.Face(pool, rim[(i + 1) % rim.Length], rim[i], Hex(0x429E9A));
            Vector3 edge = centre;
            float maxDistance = float.MinValue;
            for (int i = 0; i < cap.Length; i++)
            {
                var point = (cap[i] + cap[(i + 1) % cap.Length]) * .5f;
                float distance = Vector3.Dot(point - centre, downstream);
                if (distance > maxDistance) { edge = point; maxDistance = distance; }
            }
            AddFall(waterAndWind, pool, edge + downstream * .6f + Vector3.up * .14f,
                downstream, across, width * .15f, Mathf.Max(20, y + 23f), (float)random.NextDouble());
            var spray = new System.Random((int)(x * x + z));
            Vector3 plunge = edge + downstream * 3.9f + across * 1.8f;
            plunge.y = -20f;
            for (int mist = -1; mist <= 1; mist++)
            {
                Vector3 drift = across * (width * .18f * mist) + downstream * Mathf.Abs(mist) * 1.8f;
                var plume = new Vector3(width * .25f, mist == 0 ? 5f : 3.1f, width * .17f);
                CloudLobe(terrain, plunge + drift, plume, spray);
            }
            for (int i = 0; i < 11; i++)
            {
                float angle = (i + Range(random, -.25f, .25f)) * Tau / 11f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * width, 0, Mathf.Sin(angle) * depth) * Range(random, .52f, .76f);
                if (Vector3.Dot(offset, downstream) > 0f && Mathf.Abs(Vector3.Dot(offset, across)) < width * .35f) continue;
                CanopyTree(terrain, random, centre + offset, Range(random, 3.1f, 6.8f) * Mathf.Clamp(width / 15f, .75f, 1.35f));
            }
        }

        Headland(58, 41, 151, 23, 15, 48, 206);
        Headland(38, 22, 136, 16, 10, 35, 197);
        Headland(-75, 31, 142, 17, 12, 43, 150);
        Headland(-109, 35, 43, 19, 14, 56, 90);
        Headland(-102, 15, 24, 12, 9, 27, 95);
        Headland(119, 30, -32, 18, 13, 44, 294);
        Headland(-35, 32, -132, 20, 12, 54, 19);
        Headland(-48, 14, -120, 12, 8, 29, 26);
        MakeMesh("Spring terraces and umbrella groves", terrain, transform);

        for (int i = 0; i < flock.ThermalCount; i++)
            AddThermal(waterAndWind, flock.ThermalPosition(i), flock.ThermalRadius(i), i);
        var flow = MakeMesh("Falling water and rising thermal seeds", waterAndWind, transform).GetComponent<MeshRenderer>();
        ConfigureRenderer(flow, LandscapeMaterial("ValleyFlow", "Waterfalls and thermal seeds"));
    }

    static void PaintEscarpment(Geometry g, Vector3 centre, Vector3[] cap, Vector3[] sod,
        Vector3[] upperFoot, Vector3[] ledge, Vector3[] toe)
    {
        var detail = new System.Random((int)(centre.x * centre.z));
        var vein = new Vector3[cap.Length];
        var lower = new Vector3[cap.Length];
        for (int i = 0; i < cap.Length; i++)
        {
            float bedding = .38f + .16f * Mathf.Sin(i * .68f);
            vein[i] = Vector3.Lerp(ledge[i], toe[i], bedding);
            lower[i] = Vector3.Lerp(ledge[i], toe[i], bedding + Range(detail, .035f, .105f));
        }
        g.Band(toe, lower, Hex(0x886F69), .51f);
        g.Band(lower, vein, Hex(0xD4AB85), .27f);
        g.Band(vein, ledge, Hex(0xBE8E71), .43f);
        for (int i = 0; i < cap.Length; i++)
        {
            int j = (i + 1) % cap.Length;
            Vector3 outwards = (cap[i] + cap[j]) * .5f - centre;
            outwards.y = 0;
            outwards.Normalize();
            if (i % 3 != 1)
            {
                Vector3 shoulder = Vector3.Lerp(ledge[i], ledge[j], .62f);
                Vector3 heel = Vector3.Lerp(toe[i], toe[j], .42f);
                Vector3 ridge = Vector3.Lerp(shoulder, heel, .26f) + outwards * Range(detail, 1.5f, 3.6f);
                g.Face(ledge[i], shoulder, ridge, Hex(0xD9A781), .35f);
                g.Face(ledge[i], ridge, heel, Hex(0xAE836F), .45f);
                g.Face(shoulder, heel, ridge, Hex(0x8B7168), .48f);
            }
            // Roots and ivy hang off the grass cap, with occasional long
            // tails following the receding surface of the upper bluff.
            int clumps = detail.Next(1, 4);
            for (int k = 0; k < clumps; k++)
            {
                float u = Range(detail, .13f, .87f), span = Range(detail, .05f, .135f);
                Vector3 left = Vector3.Lerp(sod[i], sod[j], u - span) + outwards * .12f;
                Vector3 right = Vector3.Lerp(sod[i], sod[j], u + span) + outwards * .12f;
                Vector3 bottom = Vector3.Lerp(upperFoot[i], upperFoot[j], u + span * .4f);
                Vector3 tail = Vector3.Lerp((left + right) * .5f, bottom, Range(detail, .24f, .93f)) + outwards * .25f;
                Vector3 top = Vector3.Lerp(cap[i], cap[j], u) + Vector3.up * .08f;
                top += outwards * .13f;
                var leaf = Hex(k % 2 == 0 ? 0x6A9555 : 0x79954F);
                g.Face(left, right, top, leaf);
                g.Face(left, tail, right, leaf, .16f);
            }
        }
    }

    static void CanopyTree(Geometry g, System.Random random, Vector3 foot, float height)
    {
        var outline = Outline(6, random, .13f);
        Vector3 lean = new Vector3(.20f, 0, .09f) * height;
        var trunk = Ring(foot, outline, height * .074f, height * .07f);
        var elbow = Ring(foot + lean * .28f + Vector3.up * height * .4f, outline, height * .045f, height * .04f);
        var fork = Ring(foot + lean + Vector3.up * height * .73f, outline, height * .04f, height * .038f);
        g.Band(trunk, elbow, Hex(0x755743), .34f);
        g.Band(elbow, fork, Hex(0x805F44), .25f);
        for (int lobe = 0; lobe < 2; lobe++)
        {
            float size = height * (lobe == 0 ? 1 : .65f);
            Vector3 pivot = foot + lean + Vector3.up * height * .76f;
            if (lobe == 1) pivot += new Vector3(-.36f, -.13f, .04f) * height;
            var lower = Ring(pivot, outline, size * .21f, size * .18f);
            var crown = Ring(pivot + Vector3.up * size * .10f, outline, size * .50f, size * .33f);
            g.Band(lower, crown, Hex(0x335F51), .19f);
            Vector3 peak = pivot + new Vector3(.12f, .25f, 0) * size;
            for (int j = 0; j < crown.Length; j++)
                g.Face(crown[j], peak, crown[(j + 1) % crown.Length], Hex(lobe == 0 ? 0x579051 : 0x79A34F), .37f);
        }
    }

    static int FlowVertex(Geometry g, Vector3 p, Color tint, float x, float y)
    {
        int index = g.Vertex(p, tint);
        g.Data.Add(new Vector2(x, y));
        return index;
    }

    static void AddFall(Geometry g, Vector3 pool, Vector3 edge, Vector3 downstream,
        Vector3 across, float width, float drop, float seed)
    {
        const int strips = 9, rows = 16;
        int start = g.Vertices.Count;
        for (int j = 0; j <= rows; j++)
        {
            float t = Mathf.Max(0, j - 1) / (float)(rows - 1);
            for (int i = 0; i <= strips; i++)
            {
                float u = i / (float)strips;
                float side = u * 2f - 1f;
                float fluting = Mathf.Sin(u * 17f + seed * 6f);
                Vector3 centre = j == 0 ? pool : edge + downstream * (3.3f * (1 - Mathf.Exp(-t * 7f)) + fluting * .24f * t);
                centre += across * (side * width * (1f + t * .26f) + t * t * 1.8f);
                centre.y -= t * t * drop * (1f - .065f * fluting);
                Color tint = Color.Lerp(Hex(0x42ADAD), Hex(0xDEFFDF), .39f + .29f * fluting + .19f * t);
                tint.a = (j == rows ? 0f : .91f) * (i == 0 || i == strips ? .47f : 1f);
                FlowVertex(g, centre, tint, u, t);
                if (i > 0 && j > 0)
                {
                    int k = start + j * (strips + 1) + i;
                    g.Quad(k - strips - 2, k - 1, k, k - strips - 1);
                }
            }
        }
    }

    static void AddThermal(Geometry g, Vector3 basePoint, float radius, int index)
    {
        // Sparse windborne seeds describe the edge of the rising air. The
        // flight paths themselves remain clear and the traces fade near the eye.
        const int steps = 52;
        for (int strand = 0; strand < 3; strand++)
        for (int j = 0; j <= steps; j++)
        {
            float t = j / (float)steps;
            float angle = Tau * (strand / 3f + t * .85f + index * .19f);
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 centre = basePoint + radial * radius * (.38f + .37f * t) + Vector3.up * (2f + t * 65f);
            Vector3 half = (radial * .72f + Vector3.up) * (.105f + t * .045f);
            Color seed = Hex(0xFFEAB4);
            seed.a = .74f * Mathf.Clamp01(t * 9f) * Mathf.Clamp01((1f - t) * 7f);
            int k = FlowVertex(g, centre - half, seed, strand + index * .41f, 2f + t);
            FlowVertex(g, centre + half, seed, strand + index * .41f, 2f + t);
            if (j > 0) g.Quad(k - 2, k, k + 1, k - 1);
        }
    }

    void BuildGripField()
    {
        commandProperties = new MaterialPropertyBlock();
        var g = new Geometry();
        // Cambered streamers angle into the selected crystal. An amber edge
        // surrounds each ivory filament so it reads against cloud and basalt.
        for (int arm = 0; arm < 5; arm++)
        for (int n = 0; n <= 36; n++)
        {
            float t = n / 36f;
            float angle = Tau * arm / 5f + t * 3.2f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 centre = radial * Mathf.Lerp(16f, 1.2f, t) + Vector3.up *
                ((arm % 2 == 0 ? 1 : -1) * (1f - t) * 3.5f + Mathf.Sin(t * Mathf.PI) * 1.4f);
            Vector3 half = (Vector3.up * .7f + radial) * (.18f + .29f * Mathf.Sin(t * Mathf.PI));
            Color rim = Hex(0xD6843D), core = Hex(0xFFF2B5);
            rim.a = .68f;
            int k = FlowVertex(g, centre - half, rim, t, 0);
            FlowVertex(g, centre, core, t, 0);
            FlowVertex(g, centre + half, rim, t, 0);
            if (n > 0) { g.Quad(k - 3, k, k + 1, k - 2); g.Quad(k - 2, k + 1, k + 2, k - 1); }
        }
        for (int n = 0; n <= 96; n++)
        {
            float a = Tau * n / 96f;
            var axis = new Vector3(Mathf.Cos(a), .16f * Mathf.Sin(a + .25f), Mathf.Sin(a));
            var rim = Hex(0xDD8849);
            rim.a = .54f;
            int k = FlowVertex(g, axis, rim, -1f, 1);
            FlowVertex(g, axis, Hex(0xFFF3BF), 0f, 1);
            FlowVertex(g, axis, rim, 1f, 1);
            if (n > 0) { g.Quad(k - 3, k, k + 1, k - 2); g.Quad(k - 2, k + 1, k + 2, k - 1); }
        }
        // Each star's harmonic traces a different closed curve around its core.
        // Build all three once and show the one that belongs to the audible star.
        const int notes = 96;
        for (int well = 0; well < flock.WellCount; ++well)
        for (int n = 0; n <= notes; ++n)
        {
            float t = n / (float)notes, a = Tau * t;
            float harmonic = a * (3 + well);
            Vector3 radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Vector3 centre = radial * (4.3f + 1.35f * Mathf.Cos(harmonic)) +
                Vector3.up * (2.65f * Mathf.Sin(harmonic) + 1.1f * Mathf.Sin(a));
            Vector3 half = (radial * .75f + Vector3.up) * .18f;
            Color edge = Color.white;
            edge.a = .14f;
            int k = FlowVertex(g, centre - half, edge, t, 2 + well);
            FlowVertex(g, centre, Color.white, t, 2 + well);
            FlowVertex(g, centre + half, edge, t, 2 + well);
            if (n == 0) continue;
            g.Quad(k - 3, k, k + 1, k - 2);
            g.Quad(k - 2, k + 1, k + 2, k - 1);
        }
        commandField = MakeMesh("Grip intake and release wave", g, transform).GetComponent<MeshRenderer>();
        ConfigureRenderer(commandField, LandscapeMaterial("WellCommand", "Gravity star wave"));
        commandField.localBounds = new Bounds(Vector3.zero, new Vector3(172, 40, 172));
        commandField.enabled = false;
    }

    void UpdateGripField()
    {
        bool gathering = flock.Gathering;
        float front = flock.WaveFront;
        commandField.enabled = gathering || (flock.ReleaseWave > 0 && front < flock.ReleaseRadius + 20f);
        if (!commandField.enabled) return;
        int well = flock.GatherWell;
        commandField.transform.position = gathering ? flock.WellPosition(well) : flock.ReleaseOrigin;
        commandProperties.SetFloat(HoldId, gathering ? Mathf.Lerp(.22f, 1f, flock.GatherStrength) : 0f);
        commandProperties.SetFloat(WaveFrontId, gathering ? -1f : front);
        commandProperties.SetFloat(WaveRadiusId, flock.ReleaseRadius);
        commandProperties.SetFloat(VoiceId, well);
        commandProperties.SetColor(VoiceColorId, StarColor(well));
        commandProperties.SetFloat(ResonanceId, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .95f, flock.GatherStrength)));
        commandField.SetPropertyBlock(commandProperties);
    }
}
