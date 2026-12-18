using UnityEngine;

public sealed partial class FlightLandscape
{
    // Bearing, rise above the foothills, and angular half-width of each massif.
    static readonly (float bearing, float rise, float width)[] Summits = {
        (-173, 96, 25), (-154, 137, 25), (-141, 94, 15), (-112, 142, 24),
        (-99, 99, 18), (-77, 87, 21), (-62, 135, 22), (-49, 77, 13),
        (-9, 84, 17), (7, 138, 24), (19, 108, 19), (44, 83, 24),
        (68, 146, 26), (80, 113, 16), (108, 91, 19), (121, 110, 21), (178, 102, 20)
    };

    void BuildHighlands()
    {
        var g = new Geometry();
        AlpineRange(g);
        // Mid alpha selects the sediment pattern. Masonry uses full alpha
        // and lantern panes use zero. All three surfaces remain opaque.
        for (int i = 0; i < g.Colors.Count; ++i)
        {
            var pigment = g.Colors[i];
            pigment.a = 128;
            g.Colors[i] = pigment;
        }
        var random = new System.Random(20471);
        // Low wooded spurs sit between the snow line and the hanging gardens.
        // Separate bearings and profiles leave gaps through to the far range.
        foreach (var spur in new (float bearing, float width, float height)[] {
            (-107f, 55f, 36f), (-9f, 44f, 30f), (62f, 63f, 39f),
            (99f, 38f, 26f), (177f, 56f, 31f), (-146f, 46f, 42f)
        })
        {
            int first = g.Vertices.Count;
            ForestedSpur(g, random, spur.width, 27f, spur.height);
            PlaceOnRim(g, first, spur.bearing, 291f);
        }
        int start = g.Vertices.Count;
        ObservatoryCauseway(g, random);
        PlaceOnRim(g, start, -63f, 265f);
        start = g.Vertices.Count;
        CliffVillage(g, random);
        PlaceOnRim(g, start, 116f, 273f);

        var material = LandscapeMaterial("Highlands", "Highland stone, snow and lantern glass");
        material.SetTexture("_RockGrain", sky.GetTexture("_Cirrus"));
        MakeMesh("Outer highlands", g, transform, material);
        BuildTown(material);
    }

    static void PlaceOnRim(Geometry g, int first, float bearing, float distance)
    {
        Quaternion rotation = Quaternion.Euler(0, bearing, 0);
        Vector3 origin = ValleyCenter + rotation * (Vector3.forward * distance);
        for (int i = first; i < g.Vertices.Count; ++i)
            g.Vertices[i] = origin + rotation * g.Vertices[i];
    }

    static void AlpineRange(Geometry g)
    {
        const int columns = 240, crestRow = 7, rows = crestRow + 2;
        var points = new (Vector3 p, float snow)[columns, rows];
        for (int i = 0; i < columns; ++i)
        {
            float a = Tau * i / columns, degrees = a * Mathf.Rad2Deg;
            float peak = 0;
            foreach (var summit in Summits)
            {
                float flank = Mathf.Max(0, 1f - Mathf.Abs(Mathf.DeltaAngle(degrees, summit.bearing)) / summit.width);
                peak = Mathf.Max(peak, summit.rise * flank);
            }
            // The morning and evening sun pass through two low saddles. Fold
            // everything periodically in azimuth so the 360-degree ridge closes.
            float passAngle = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(degrees, -32f)),
                                        Mathf.Abs(Mathf.DeltaAngle(degrees, 149f)));
            float pass = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8f, 25f, passAngle));
            float crag = Mathf.Sin(19f * a + 1.4f * Mathf.Sin(7f * a));
            float crest = 22f + pass * (17f + peak + 7.5f * crag + 3.8f * Mathf.Sin(51f * a));
            float summitRadius = 451f + 11f * Mathf.Sin(4f * a) + 7f * Mathf.Cos(9f * a);
            for (int j = 0; j < rows; ++j)
            {
                float t = Mathf.Min(j, crestRow) / (float)crestRow;
                float spur = Mathf.Sin(Mathf.PI * t);
                float rib = Mathf.Sin(23f * a + 1.6f * Mathf.Sin(8f * a) - t) * .69f +
                            Mathf.Cos(47f * a + t * 2.5f) * .31f;
                float azimuth = a + (.029f * Mathf.Cos(5f * a) + .013f * crag) * (1f - t);
                float radius = Mathf.Lerp(313f, summitRadius, t) - spur * (22f * rib + 9f);
                float y = Mathf.Lerp(-32f, crest, t * (.73f + .27f * t)) + spur * rib * (10f + peak * .09f);
                if (j > crestRow) { radius += 29f; y -= 32f + 9f * crag; }
                Vector3 direction = new(Mathf.Sin(azimuth), 0, Mathf.Cos(azimuth));
                // Snow comes farthest down the sheltered gullies. Cutting the
                // triangles at this contour keeps the tongues sharp in stereo.
                float gully = Mathf.Clamp01(-rib * 1.4f);
                float snow = y - (96f + 28f * rib + 11f * crag + 6f * Mathf.Cos(3f * a)) + 28f * gully * gully;
                points[i, j] = (ValleyCenter + direction * radius + Vector3.up * y, snow);
            }
        }
        for (int i = 0; i < columns; ++i)
        for (int j = 0; j + 1 < rows; ++j)
        {
            int next = (i + 1) % columns;
            var a = points[i, j]; var b = points[i, j + 1];
            var c = points[next, j + 1]; var d = points[next, j];
            if (((i + j) & 1) == 0) { AlpineFace(g, a, b, c); AlpineFace(g, a, c, d); }
            else { AlpineFace(g, a, b, d); AlpineFace(g, b, c, d); }
        }
    }

    static void AlpineFace(Geometry g, (Vector3 p, float snow) a, (Vector3 p, float snow) b, (Vector3 p, float snow) c)
    {
        Vector3 normal = Vector3.Cross(b.p - a.p, c.p - a.p).normalized;
        if (normal.y < 0) normal = -normal;
        float fold = Mathf.Clamp01(.50f + .43f * normal.x - .18f * normal.z);
        Color rock = Color.Lerp(Hex(0x42566C), Hex(0x9E928E), fold);
        Color ice = Color.Lerp(Hex(0x9DBECB), Hex(0xF3EDE1), Mathf.Clamp01(fold + normal.y * .30f));
        float snowline = Mathf.Max(0, .67f - normal.y) * 76f;
        bool sa = a.snow >= snowline, sb = b.snow >= snowline, sc = c.snow >= snowline;
        if (sa == sb && sb == sc) { g.Face(a.p, b.p, c.p, sa ? ice : rock); return; }
        // Rotate the isolated corner to A, preserving winding. The two
        // materials meet edge to edge, even when viewed from a high bird.
        if (sa == sb) { (a, b, c) = (c, a, b); sa = sc; }
        else if (sa == sc) { (a, b, c) = (b, c, a); sa = sb; }
        Vector3 ab = Vector3.LerpUnclamped(a.p, b.p, (snowline - a.snow) / (b.snow - a.snow));
        Vector3 ac = Vector3.LerpUnclamped(a.p, c.p, (snowline - a.snow) / (c.snow - a.snow));
        g.Face(a.p, ab, ac, sa ? ice : rock);
        Surface(g, ab, b.p, c.p, ac, sa ? rock : ice, 0);
    }

    static void ObservatoryCauseway(Geometry g, System.Random random)
    {
        ForestedSpur(g, random, 91f, 21f, 14f);
        Island(g, random, new Vector3(-62, 38, 2), 24, 21, 62);
        Island(g, random, new Vector3(58, 39, 3), 34, 25, 68);
        Island(g, random, new Vector3(77, 24, -11), 17, 17, 42);
        Viaduct(g, random);
        Observatory(g, new Vector3(57, 39, 4));
        Lodge(g, new Vector3(-60, 39, 4), 8, 5, 6, Hex(0x596F79));
        Lodge(g, new Vector3(77, 25, -11), 6, 3.6f, 4.6f, Hex(0x7A7974));
        for (int i = 0; i < 19; ++i)
        {
            float a = i * 2.40f;
            Vector3 foot = new Vector3(-62f + Mathf.Sin(a) * Range(random, 12, 17), 38.2f,
                                       4f + Mathf.Cos(a) * Range(random, 9, 14));
            if (foot.x < -55 || foot.z > 6f) Pine(g, random, foot, Range(random, 4.3f, 8f));
        }
    }

    static void Viaduct(Geometry g, System.Random random)
    {
        const int bays = 6, cuts = 10;
        const float pitch = 18f, half = pitch / 2f, open = 6.9f, spring = 20f, deck = 39.2f, depth = 3.0f;
        Color stone = Hex(0x927F75), reveal = Hex(0x5C666E), coping = Hex(0xD5BD96);
        for (int i = 0; i <= bays; ++i)
        {
            float x = (i - bays / 2f) * pitch;
            if (i > 0 && i < bays)
            {
                float top = 6.4f + 2.7f * Mathf.Sin(i * 2.1f);
                Island(g, random, new Vector3(x, top, 0), 5.9f, 7.3f, 48f);
                Block(g, new Vector3(x, top - .5f, 0), 3.5f, 4.4f, 2.2f, reveal);
            }
            Block(g, new Vector3(x, -42, 0), half - open, depth, spring + 42f, stone);
            Block(g, new Vector3(x, spring - 1.1f, 0), half - open + .65f, depth + .65f, 1.1f, coping);
            if (i == bays) continue;
            float cx = x + half;
            Vector3 Arch(float angle, float span, float rise) =>
                new(cx - Mathf.Cos(angle) * span, spring + Mathf.Sin(angle) * rise, -depth);
            Vector3 through = Vector3.forward * (2f * depth);
            for (int j = 0; j < cuts; ++j)
            {
                float a = Mathf.PI * j / cuts, b = Mathf.PI * (j + 1) / cuts;
                Vector3 p = Arch(a, open, 13.1f), q = Arch(b, open, 13.1f);
                Vector3 r = Arch(a, half, 15.1f), s = Arch(b, half, 15.1f);
                Vector3 topR = new(r.x, deck, -depth), topS = new(s.x, deck, -depth);
                Color voussoir = Color.Lerp(Hex(0xA39582), coping, (j * 7 % 9) / 9f);
                Surface(g, p, q, s, r, voussoir, .12f);
                Surface(g, r, s, topS, topR, stone, .10f);
                Surface(g, q + through, p + through, r + through, s + through, voussoir, .12f);
                Surface(g, s + through, r + through, topR + through, topS + through, stone, .10f);
                Surface(g, p + through, q + through, q, p, reveal, .15f);
            }
            // Low interruptions in the parapet expose the thin line of the deck.
            if (i != 2) Block(g, new Vector3(cx, deck + .85f, -depth), half - .75f, .62f, 1.4f, stone);
        }
        Block(g, new Vector3(0, deck, 0), half * bays + 1, depth + .85f, .90f, coping);
    }

    static void ForestedSpur(Geometry g, System.Random random, float width, float depth, float crestHeight)
    {
        const int sections = 16, rows = 6;
        var points = new Vector3[sections + 1, rows];
        var colors = new Color[sections + 1, rows];
        float phase = Range(random, 0, Tau);
        for (int i = 0; i <= sections; ++i)
        {
            float u = i / (float)sections;
            float taper = Mathf.Sin(Mathf.PI * u);
            float x = width * (2f * u - 1f);
            float ridge = .86f + .13f * Mathf.Sin(12f * u + phase) + .09f * Mathf.Cos(27f * u - phase);
            for (int j = 0; j < rows; ++j)
            {
                float v = j / (rows - 1f);
                float shoulder = Mathf.Sin(Mathf.PI * v);
                float y = -38f + (crestHeight + 38f) * Mathf.Pow(Mathf.Max(0, taper), .67f) * shoulder * ridge;
                float z = depth * (2f * v - 1f) + taper * (5f * Mathf.Sin(9f * u + phase) - 4f * shoulder);
                points[i, j] = new Vector3(x, y, z);
                float moss = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-9f, 18f, y));
                colors[i, j] = Color.Lerp(Hex(0x536A78), Color.Lerp(Hex(0x416A66), Hex(0x789075), u * .65f), moss);
            }
        }
        for (int i = 0; i < sections; ++i)
        for (int j = 0; j + 1 < rows; ++j)
        {
            var a = points[i, j]; var b = points[i, j + 1];
            var c = points[i + 1, j + 1]; var d = points[i + 1, j];
            g.Triangle(a, b, c, colors[i, j], colors[i, j + 1], colors[i + 1, j + 1]);
            g.Triangle(a, c, d, colors[i, j], colors[i + 1, j + 1], colors[i + 1, j]);
            if (j != 2 || (b.y + c.y) * .5f < 4f) continue;
            int trees = random.Next(2, 6);
            for (int t = 0; t < trees; ++t)
            {
                // Plant each group on the actual triangular surface of the crest.
                Vector3 foot = Vector3.Lerp(a, Vector3.Lerp(b, c, Range(random, .06f, .94f)), Range(random, .18f, .95f));
                Pine(g, random, foot, Range(random, 4.1f, 9.2f));
            }
        }
    }

    static void Observatory(Geometry g, Vector3 p)
    {
        const int n = 16;
        var circle = new Vector2[n];
        for (int i = 0; i < n; ++i)
        {
            float a = (i - .5f) * Tau / n;
            circle[i] = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
        }
        Vector3[] Rim(float y, float radius) => Ring(p + Vector3.up * y, circle, radius, radius);
        Color basalt = Hex(0x776F70), lime = Hex(0xD5C2A2), brass = Hex(0xBA9871);
        g.Band(Rim(-1, 15.5f), Rim(3.2f, 15.5f), basalt, .22f);
        g.Band(Rim(3.2f, 15.5f), Rim(4.6f, 13.4f), lime, .15f);
        var sill = Rim(4.6f, 13.4f);
        for (int i = 0; i < n; ++i)
            WindowBay(g, sill[i], sill[(i + 1) % n], 9.2f, lime);
        g.Band(Rim(13.8f, 13.4f), Rim(14.8f, 15.1f), basalt);
        g.Band(Rim(14.8f, 15.1f), Rim(16f, 15.1f), brass);

        // A recessed, dark inner shell is visible through the meridian slit.
        // Stepped copper gores catch different facets of the moving daylight.
        for (int shell = 0; shell < 2; ++shell)
        {
            float radius = shell == 0 ? 12.9f : 15.1f;
            var previous = Rim(16f, radius);
            for (int row = 1; row <= 5; ++row)
            {
                float latitude = row * Mathf.PI / 10f;
                var current = Rim(16f + radius * Mathf.Sin(latitude), Mathf.Max(0, radius * Mathf.Cos(latitude)));
                for (int i = 0; i < n; ++i)
                {
                    if (shell == 1 && (i == 0 || i == n / 2)) continue;
                    int next = (i + 1) % n;
                    Color metal = shell == 0 ? Hex(0x253C48) : Color.Lerp(Hex(0x528D86), Hex(0x99B1A0), (i * 5 % 11) * .070f);
                    if (shell == 1 && (i == 1 || i == n - 1)) metal = Hex(0xAE936D);
                    g.Face(previous[i], current[i], previous[next], metal);
                    if (row < 5) g.Face(previous[next], current[i], current[next], metal);
                }
                previous = current;
            }
        }
    }

    static void CliffVillage(Geometry g, System.Random random)
    {
        Vector3 high = new(-15, 49, 9), market = new(12, 35, -2), quay = new(31, 22, -12);
        Island(g, random, high, 28, 21, 69);
        Island(g, random, market, 25, 18, 53);
        Island(g, random, quay, 18, 13, 45);
        Lodge(g, high + new Vector3(-4, .6f, 1), 8.5f, 5.3f, 9f, Hex(0x506F76));
        Lodge(g, high + new Vector3(11, .6f, -1), 4.8f, 3.9f, 5.9f, Hex(0xA16D58));
        Lodge(g, market + new Vector3(1, .6f, -4), 7.4f, 4.2f, 7f, Hex(0xAC755B));
        Lodge(g, market + new Vector3(10, .6f, 4), 4.6f, 3.7f, 5.6f, Hex(0x647E7B));
        Lodge(g, quay + Vector3.up * .5f, 6.4f, 4.4f, 5.5f, Hex(0x65847E));
        for (int i = 0; i < 38; ++i)
        {
            Vector3 foot = i % 3 == 0 ? market : high;
            float a = i * 2.4f, width = Range(random, 15.5f, 20f);
            foot += new Vector3(Mathf.Sin(a) * width, .4f, Mathf.Cos(a) * width * .70f);
            if (foot.z > 0 || foot.x < -19f) Pine(g, random, foot, Range(random, 5.5f, 11f));
        }
    }

    static void Block(Geometry g, Vector3 foot, float halfWidth, float halfDepth, float height, Color stone)
    {
        Vector3 x = Vector3.right * halfWidth, z = Vector3.forward * halfDepth, rise = Vector3.up * height;
        Vector3 a = foot - x - z, b = foot + x - z, c = foot + x + z, d = foot - x + z;
        Surface(g, a, a + rise, b + rise, b, stone, .12f);
        Surface(g, b, b + rise, c + rise, c, stone, .12f);
        Surface(g, c, c + rise, d + rise, d, stone, .12f);
        Surface(g, d, d + rise, a + rise, a, stone, .12f);
        Surface(g, a + rise, d + rise, c + rise, b + rise, stone, .12f);
    }

    static void Lodge(Geometry g, Vector3 foot, float w, float d, float height, Color slate)
    {
        Vector3 x = Vector3.right * w, z = Vector3.forward * d, up = Vector3.up * height;
        Vector3 a = foot - x - z, b = foot + x - z, c = foot + x + z, e = foot - x + z;
        Color lime = Hex(0xC3AF98);
        WindowBay(g, a, foot - z, height, lime);
        WindowBay(g, foot - z, b, height, lime);
        WindowBay(g, b, c, height, lime);
        WindowBay(g, c, e, height, lime);
        WindowBay(g, e, a, height, lime);
        Vector3 crest = foot + up + Vector3.up * (d * .89f);
        Vector3 end = Vector3.right * (w - 1f);
        Vector3 left = Vector3.right * 1.2f, eave = Vector3.forward * 1.15f;
        Surface(g, a + up - left - eave, crest - end, crest + end, b + up + left - eave, slate, .18f);
        Surface(g, c + up + left + eave, crest + end, crest - end, e + up - left + eave, slate, .18f);
        g.Face(a + up - left - eave, e + up - left + eave, crest - end, slate, .15f);
        g.Face(b + up + left - eave, crest + end, c + up + left + eave, slate, .15f);
    }

    static void WindowBay(Geometry g, Vector3 left, Vector3 right, float height, Color stone)
    {
        Vector3 rise = Vector3.up * height, sill = rise * .23f, lintel = rise * .73f;
        Vector3 l = Vector3.Lerp(left, right, .24f), r = Vector3.Lerp(left, right, .76f);
        Surface(g, left, left + sill, right + sill, right, stone, .12f);
        Surface(g, left + lintel, left + rise, right + rise, right + lintel, stone, .12f);
        Surface(g, left + sill, left + lintel, l + lintel, l + sill, stone, .12f);
        Surface(g, r + sill, r + lintel, right + lintel, right + sill, stone, .12f);
        // Window panes fill the opening itself. Low vertex alpha marks lantern
        // glass on the opaque highland material and never changes depth writes.
        Color32 glass = new(46, 69, 76, 0);
        g.Triangle(l + sill, l + lintel, r + lintel, glass, glass, glass);
        g.Triangle(r + lintel, r + sill, l + sill, glass, glass, glass);
    }
}
