using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class FlightInstruments
{
    readonly Color paper = new Color32(249, 244, 220, 255);
    readonly Color gold = new Color32(253, 195, 105, 255);
    readonly Camera eyes;
    readonly Transform guide, marker, gravityPanel, chargeFill, starTag;
    readonly Material subtitleInk;
    readonly Transform subtitles;
    readonly TextMesh subtitleHeading, subtitleFirst, subtitleSecond, subtitleCue;
    readonly Transform caseAddendum;
    readonly TextMesh leadNote, replayNote;
    readonly TextMesh starHint;
    int taggedStar = -1;
    bool taggedFromTown;
    readonly TextMesh title, district, instructions, gravityControl, focusControl, perchControl, shortcuts, memory;
    readonly string flockTitle;
    int townSite = -1;
    string rideMarks, returnPlace;
    readonly TextMesh wellLabel, gestureLabel, countLabel;
    static readonly string[] WellNames = { "Jade star", "Amber star", "Violet star" };
    static readonly string[] ReleaseNames = { "Fanning outward", "Catching the updraft", "Unwinding in spirals" };
    static readonly Color32[] WellColors = { new(157,246,223,255), new(255,222,151,255), new(224,213,255,255) };
    readonly Renderer blinkRenderer;
    readonly Material blinkMaterial, typeMaterial, guideType;
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    static readonly int GlideId = Shader.PropertyToID("_Glide");
    float blinkOpacity, glideShade;
    readonly List<Material> materials = new();
    readonly List<Mesh> meshes = new();
    readonly Font font;
    float hideAt, hideGravityAt, nextCountUpdate;
    int lastCount = -1;
    public bool Perched { get; set; }
    public bool NotesOpen => townSite >= 0 && guide.gameObject.activeSelf;

    public FlightInstruments(Transform seat, Camera camera, int birdCount)
    {
        eyes = camera;
        var ink = Resources.Load<Shader>("FlightInk");
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        typeMaterial = Ink(ink, Color.white, 3080);
        typeMaterial.mainTexture = font.material.mainTexture;
        var panel = Ink(ink, new Color32(18, 39, 51, 246), 3060);
        var amber = Ink(ink, gold, 3070);
        var guidePanel = Ink(ink, panel.color, 3090);
        var guideRule = Ink(ink, gold, 3091);
        guideType = Ink(ink, Color.white, 3092);
        guideType.mainTexture = font.material.mainTexture;
        // A close railing must never erase lines of text while the journal
        // is open. The bird chevron and star labels keep their scene depth.
        foreach (var layer in new[] {guidePanel,guideRule,guideType})
            layer.SetInt("_DepthTest", (int)CompareFunction.Always);
        var tag = Ink(ink, new Color32(255, 222, 151, 255), 3010);
        var tagOutline = Ink(ink, new Color32(32, 55, 62, 255), 3009);

        guide = Part("Flight guide", seat);
        guide.localPosition = new Vector3(0, -.43f, 2.55f);
        // The clipped corners keep the silhouette distinct against the bright cloud sea.
        Polygon("Guide face", guide, guidePanel, new[] {
            new Vector3(-.75f,-.60f), new Vector3(.69f,-.60f), new Vector3(.75f,-.54f),
            new Vector3(.75f,.265f), new Vector3(-.69f,.265f), new Vector3(-.75f,.205f) });
        Stripe("Guide rule", guide, guideRule, new Vector2(-.64f,.047f), new Vector2(.64f,.047f), .0045f);
        Stripe("Wing left", guide, guideRule, new Vector2(-.633f,.192f), new Vector2(-.562f,.124f), .015f);
        Stripe("Wing right", guide, guideRule, new Vector2(-.562f,.124f), new Vector2(-.464f,.188f), .015f);
        title = Label("Skyborne", new Vector2(-.412f,.152f), .11f, .65f, paper, FontStyle.Bold);
        flockTitle = birdCount.ToString("N0") + " in flight";
        district = Label(flockTitle, new Vector2(.29f,.15f), .057f, .38f, gold);
        instructions = Label("", new Vector2(-.64f,-.036f), .065f, 1.29f, paper);
        gravityControl = Label("", new Vector2(-.64f,-.13f), .065f, 1.29f, paper);
        focusControl = Label("", new Vector2(-.64f,-.225f), .065f, 1.29f, paper);
        perchControl = Label("", new Vector2(-.64f,-.32f), .065f, 1.29f, paper);
        shortcuts = Label("", new Vector2(-.64f,-.425f), .055f, 1.29f, gold);
        memory = Label("", new Vector2(-.64f,-.52f), .055f, 1.29f, paper);
        caseAddendum = Part("Casebook insert", guide);
        Polygon("Filed lead", caseAddendum, guidePanel, new Vector3[] { new(-.75f,-.79f),
            new(.69f,-.79f), new(.75f,-.73f), new(.75f,-.595f), new(-.75f,-.595f) });
        leadNote = Label("", new(-.64f,-.65f), .053f, 1.29f, paper, FontStyle.Normal, caseAddendum);
        replayNote = Label("", new(-.64f,-.73f), .050f, 1.29f, gold, FontStyle.Normal, caseAddendum);
        leadNote.GetComponent<MeshRenderer>().sharedMaterial = guideType;
        replayNote.GetComponent<MeshRenderer>().sharedMaterial = guideType;
        caseAddendum.gameObject.SetActive(false);

        subtitles = Part("Arrival subtitles", seat);
        subtitleInk = Ink(Resources.Load<Shader>("Dialogue"), Color.white, 3092);
        subtitleInk.mainTexture = font.material.mainTexture;
        subtitleInk.SetInt("_DepthTest", (int)CompareFunction.Always);
        TextMesh Subtitle(float y,Color tint)
        {
            var label = Label("",new(0,y),.05f,1.55f,tint,FontStyle.Bold,subtitles);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.GetComponent<MeshRenderer>().sharedMaterial = subtitleInk;
            return label;
        }
        subtitleHeading = Subtitle(.123f,gold);
        subtitleFirst = Subtitle(.042f,paper);
        subtitleSecond = Subtitle(-.034f,paper);
        subtitleCue = Subtitle(-.124f,gold);
        subtitles.gameObject.SetActive(false);

        gravityPanel = Part("Gravity response", seat);
        Polygon("Gravity readout", gravityPanel, panel, new[] {
            new Vector3(-.48f,-.18f), new Vector3(.43f,-.18f), new Vector3(.48f,-.13f),
            new Vector3(.48f,.19f), new Vector3(-.48f,.19f) });
        wellLabel = Label("", new(-.395f,.12f), .053f, .78f, gold, FontStyle.Bold, gravityPanel);
        gestureLabel = Label("", new(-.395f,.028f), .070f, .80f, paper, FontStyle.Bold, gravityPanel);
        countLabel = Label("", new(-.395f,-.069f), .051f, .80f, paper, FontStyle.Normal, gravityPanel);
        var track = Ink(ink, new Color32(88,105,109,255), 3067);
        Stripe("Charge track", gravityPanel, track, new(-.395f,-.13f), new(.395f,-.13f), .011f);
        chargeFill = Part("Gravity charge", gravityPanel);
        chargeFill.localPosition = new Vector3(-.395f,-.13f,-.001f);
        Stripe("Charge", chargeFill, amber, Vector2.zero, new(.79f,0), .016f);
        gravityPanel.gameObject.SetActive(false);

        marker = Part("Selected bird", seat.parent);
        // A double-stroked chevron remains visible over both clouds and dark stone.
        Vector2 left = new(-.21f,.095f), centre = new(0,-.04f), right = new(.21f,.095f);
        Stripe("Left outer", marker, tagOutline, left, centre, .054f);
        Stripe("Right outer", marker, tagOutline, centre, right, .054f);
        Stripe("Left inner", marker, tag, left, centre, .026f);
        Stripe("Right inner", marker, tag, centre, right, .026f);
        marker.gameObject.SetActive(false);

        starTag = Part("Gazed gravity star", seat.parent);
        Polygon("Star nameplate", starTag, panel, new[] { new Vector3(-.53f,-.073f),
            new Vector3(.53f,-.073f), new Vector3(.53f,.073f), new Vector3(-.53f,.073f) });
        starHint = Label("", new(-.46f, 0), .078f, .92f, paper, FontStyle.Bold, starTag);
        starTag.gameObject.SetActive(false);

        var blink = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        blink.name = "Transfer blink";
        Object.Destroy(blink.GetComponent<Collider>());
        blink.transform.SetParent(eyes.transform, false);
        blink.transform.localScale = Vector3.one * .65f;
        blinkMaterial = new Material(Resources.Load<Shader>("RideBlink"));
        materials.Add(blinkMaterial);
        blinkRenderer = blink.GetComponent<Renderer>();
        blinkRenderer.sharedMaterial = blinkMaterial;
        blinkRenderer.shadowCastingMode = ShadowCastingMode.Off;
        blinkRenderer.enabled = false;
    }

    Material Ink(Shader shader, Color color, int queue)
    {
        var material = new Material(shader) { color = color, renderQueue = queue };
        materials.Add(material);
        return material;
    }

    static Transform Part(string name, Transform parent)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    TextMesh Label(string content, Vector2 position, float height, float width, Color color, FontStyle style = FontStyle.Normal, Transform parent = null)
    {
        var label = Part("Flight type", parent ? parent : guide).gameObject.AddComponent<TextMesh>();
        label.font = font;
        label.fontStyle = style;
        label.fontSize = 80;
        label.characterSize = .1f;
        label.anchor = TextAnchor.MiddleLeft;
        label.color = color;
        label.transform.localPosition = new Vector3(position.x, position.y, -.003f);
        label.GetComponent<MeshRenderer>().sharedMaterial = parent ? typeMaterial : guideType;
        SetType(label, content, height, width);
        return label;
    }

    static void SetType(TextMesh label, string value, float height, float width)
    {
        label.text = value;
        var extent = label.GetComponent<MeshRenderer>().localBounds.size;
        float scale = Mathf.Min(height / Mathf.Max(.001f, extent.y), width / Mathf.Max(.001f, extent.x));
        label.transform.localScale = Vector3.one * scale;
    }

    void Polygon(string name, Transform parent, Material material, Vector3[] corners)
    {
        int[] triangles = new int[(corners.Length - 2) * 3];
        var colors = new Color32[corners.Length];
        for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        for (int i = 0; i < corners.Length - 2; i++)
        {
            triangles[3 * i] = 0;
            triangles[3 * i + 1] = i + 1;
            triangles[3 * i + 2] = i + 2;
        }
        var mesh = new Mesh { name = name, vertices = corners, colors32 = colors, triangles = triangles };
        mesh.RecalculateBounds();
        meshes.Add(mesh);
        var piece = Part(name, parent).gameObject;
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = piece.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    void Stripe(string name, Transform parent, Material material, Vector2 start, Vector2 end, float width)
    {
        var side = Vector2.Perpendicular(end - start).normalized * (width * .5f);
        Polygon(name, parent, material, new Vector3[] { start - side, end - side, end + side, start + side });
    }

    public void ShowGuide(bool inVR)
    {
        var gaze = eyes.transform.forward;
        var forward = Vector3.ProjectOnPlane(gaze, Vector3.up);
        if (forward.sqrMagnitude < .001f)
            forward = Vector3.Cross(eyes.transform.right, Vector3.up);
        if (forward.sqrMagnitude > .001f)
        {
            var facing = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 offset = new(0, -.43f, 2.55f);
            float size = 1f;
            if (townSite >= 0)
            {
                // Open the journal in reading range in front of the sill.
                // Its pose stays fixed until the reader explicitly calls it up.
                float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(gaze.y,-1,1)) * Mathf.Rad2Deg, -32f, 68f);
                facing *= Quaternion.Euler(-pitch,0,0);
                offset = new(0, -.22f, 1.48f);
                size = .78f;
            }
            guide.localScale = Vector3.one * size;
            guide.SetPositionAndRotation(eyes.transform.position + facing * offset, facing);
        }
        guide.gameObject.SetActive(true);
        hideAt = townSite >= 0 ? float.PositiveInfinity : Time.unscaledTime + 12f;
        if (townSite >= 0)
        {
            var place = FlightLandscape.TownViews[townSite];
            SetType(title, place.Name, .10f, .66f);
            SetType(district, place.Quarter, .061f, .38f);
            return;
        }
        SetType(title, Perched ? "Stone overlook" : "Bird's view", .11f, .65f);
        SetType(district, flockTitle, .057f, .38f);
        SetType(instructions, Perched ? (inVR ? "Look at a bird. Squeeze a trigger to borrow its view." : "Look at a bird. Click to borrow its view.") :
            "Your bird hovers here. Look around freely.", .065f, 1.29f);
        SetType(gravityControl, Perched ? (inVR ? "Look at a star. Hold and release a grip to call the flock." : "Aim at a star. Hold and release G to call the flock.") :
            (inVR ? "Hold a stick forward to glide. Release to stop." : "Hold W to glide. Release to stop."), .065f, 1.29f);
        SetType(focusControl, Perched ? (inVR ? "Pull a stick back to visit the baker's window." : "Press V to visit the baker's window.") :
            (inVR ? "Stick right    Face a star       Back    Face your bird's course" : "F    Face a star       V    Face your bird's course"), .065f, 1.29f);
        string returnAction = Perched ? (rideMarks == null ? "" : "Return to your last bird") : "Return to " + returnPlace;
        SetType(perchControl, returnAction.Length == 0 ? "" : (inVR ? "Click either stick    " : "C    ") + returnAction, .065f, 1.29f);
        SetType(shortcuts, inVR ? "A / X    Next bird       B / Y    Guide" : "Space    Next bird       H    Guide", .055f, 1.29f);
        SetType(memory, Perched ? (inVR ? "Stick left    Sunrise       Stick right    Sunset" : "[    Sunrise       ]    Sunset") : "Your bird    " + rideMarks, .055f, 1.29f);
    }

    public void SetStation(int site, string markings, int originSite)
    {
        townSite = site;
        caseAddendum.gameObject.SetActive(false);
        rideMarks = markings;
        returnPlace = originSite < 0 ? "the stone overlook" : FlightLandscape.TownViews[originSite].Name;
    }

    public void WriteScoutNotes(FlightJournal journal, string result, bool inVR, string caseNote)
    {
        bool listening = journal.Scout >= 0;
        string report = "Which star will light our lantern today?";
        if (listening)
        {
            var star = WellNames[journal.HeardStar];
            report = journal.Answered ? "The " + star + " answered your scout." : "Your scout heard the " + star + ".";
        }
        SetType(instructions, report, .065f, 1.29f);
        string aim = listening && !journal.Answered ? (inVR ? "Look at that star. Hold and release a grip to answer." :
            "Aim at that star. Hold and release G to answer.") :
            (inVR ? "Look up at a bird. Squeeze a trigger on its gold chevron." : "Look up at a bird. Click its gold chevron.");
        if (journal.Answered) aim = "The lamp in " + FlightLandscape.TownViews[journal.AnswerSite].Quarter + " glows. Ask another bird.";
        SetType(gravityControl, result ?? aim, .065f, 1.29f);
        SetType(focusControl, listening ? (inVR ? "Stick forward    Face the star" : "F    Face the star") :
            (inVR ? "Listen. Each bird hears the star closest to it." : "Drag with the right mouse button to look."), .065f, 1.29f);
        SetType(perchControl, listening ? (inVR ? "Click either stick to borrow your scout's still view." :
            "Press C to borrow your scout's still view.") : "", .063f, 1.29f);
        SetType(shortcuts, inVR ? "Stick back    Next place       B / Y    Close notes" : "V    Next place       H    Close notes", .055f, 1.29f);
        string footer = journal.Count > 0 ? (inVR ? "A / X    Read flight notes" : "Space    Read flight notes") :
            (inVR ? "Stick left    Sunrise       Stick right    Sunset" : "[    Sunrise       ]    Sunset");
        SetType(memory, footer, .055f, 1.29f);
        caseAddendum.gameObject.SetActive(caseNote != null || townSite == 1);
        SetType(leadNote, caseNote ?? "Casebook    /    Interview at Spindle Quay", .053f, 1.29f);
        SetType(replayNote, townSite == 1 ? (inVR ? "Hold B / Y" : "Hold H") + "    Reopen the quay interview" :
            "Interview filed    /    Spindle Quay", .050f, 1.29f);
    }

    static readonly string[] PageNames = { "Last ride", "Ride before", "Third back" };
    static readonly string[] Distances = { "", "about a fist", "about two fists", "farther out" };
    string previousMark, previousCandidate;
    int previousPage = -1, previousSky = -1;
    public void WriteNotes(FlightJournal journal, FlockWorld world, int candidate, int star, int hour,
        int band, string result, bool inVR)
    {
        caseAddendum.gameObject.SetActive(false);
        string expected = world.Marks(journal.Bird).Description;
        if (expected != previousMark || previousPage != journal.Page)
        {
            SetType(instructions, PageNames[journal.Page] + "    " + expected, .065f, 1.29f);
            SetType(shortcuts, inVR ? "A / X    Turn page       Stick forward    Face clue star" : "Space    Turn page       F    Face clue star", .055f, 1.29f);
            SetType(memory, inVR ? "Stick back    Next place       B / Y    Close notes" : "V    Next place       H    Close notes", .055f, 1.29f);
            previousPage = journal.Page;
            previousMark = expected;
        }
        string observed = candidate < 0 ? null : world.Marks(candidate).Description;
        if (gravityControl.text.Length == 0 || previousCandidate != observed)
        {
            SetType(gravityControl, observed == null ? "Look up and settle your gaze on a bird." : "In view    " + observed, .065f, 1.29f);
            previousCandidate = observed;
        }
        int sky = (star * 4 + band) * 13 + hour;
        if (previousSky != sky)
        {
            string hint = band == 0 ? "close to the star" : hour + " o'clock, " + Distances[band];
            SetType(focusControl, WellNames[star] + "    " + hint, .065f, 1.29f);
            previousSky = sky;
        }
        string action = journal.Found ? (inVR ? "Trigger    Rejoin your bird" : "Click    Rejoin your bird") :
            (inVR ? "Trigger    Check this bird" : "Click    Check this bird");
        string line = result ?? action;
        if (perchControl.text != line) SetType(perchControl, line, .063f, 1.29f);
    }

    public void ResetNotes()
    {
        previousMark = null;
        previousCandidate = "";
        previousPage = previousSky = -1;
    }

    public void HideGuide() => guide.gameObject.SetActive(false);

    public void PlaceDriveCaption(Pose shot)
    {
        subtitles.SetPositionAndRotation(shot.position + shot.rotation * new Vector3(0,.66f,2.05f),shot.rotation);
    }

    public void PlaceArrivalCaption(Vector3 eye, Vector3 forward, bool bird)
    {
        var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(forward, Vector3.up), Vector3.up);
        // The cabin window is below the perched bird, so its text goes above it.
        subtitles.SetPositionAndRotation(eye + facing * new Vector3(0, bird ? .27f : -.75f, 2.05f), facing);
    }

    public void ShowArrivalCaption(string heading, string first, string second, string cue)
    {
        subtitleInk.color = Color.white;
        subtitleFirst.transform.localPosition = new Vector3(0,second.Length==0 ? 0 : .038f,-.003f);
        SetType(subtitleHeading, heading, .046f, 1.5f);
        SetType(subtitleFirst, first, .075f, 1.77f);
        SetType(subtitleSecond, second, .075f, 1.77f);
        SetType(subtitleCue, cue, .054f, 1.55f);
        subtitles.gameObject.SetActive(true);
    }

    public void FadeDialogue(float alpha) => subtitleInk.color = new Color(1,1,1,alpha);

    public void HideArrivalCaption() => subtitles.gameObject.SetActive(false);

    public void ToggleGuide(bool inVR)
    {
        if (guide.gameObject.activeSelf) HideGuide();
        else ShowGuide(inVR);
    }

    public void Tick()
    {
        if (guide.gameObject.activeSelf && Time.unscaledTime > hideAt) HideGuide();
        if (gravityPanel.gameObject.activeSelf && Time.unscaledTime >= hideGravityAt) HideGravity();
    }

    public void GravityGesture(int well, bool held, float strength, int count)
    {
        HideGuide();
        var forward = Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up);
        var facing = forward.sqrMagnitude > .001f ? Quaternion.LookRotation(forward) : guide.rotation;
        gravityPanel.SetPositionAndRotation(eyes.transform.position + facing * new Vector3(0, -.61f, 2.3f), facing);
        wellLabel.color = WellColors[well];
        SetType(wellLabel, WellNames[well], .053f, .78f);
        SetType(gestureLabel, held ? "Drawing birds in" : ReleaseNames[well], .070f, .80f);
        gravityPanel.gameObject.SetActive(true);
        hideGravityAt = held ? float.PositiveInfinity : Time.unscaledTime + 2.3f;
        lastCount = -1;
        nextCountUpdate = 0f;
        UpdateCharge(strength, count);
    }

    public void UpdateCharge(float strength, int count)
    {
        chargeFill.localScale = new Vector3(Mathf.Clamp01(strength), 1, 1);
        if (count == lastCount || Time.unscaledTime < nextCountUpdate) return;
        SetType(countLabel, count == 1 ? "1 bird in range" : count + " birds in range", .051f, .80f);
        lastCount = count;
        nextCountUpdate = Time.unscaledTime + .20f;
    }

    public void HideGravity() => gravityPanel.gameObject.SetActive(false);

    public void IndicateStar(int well, Vector3 position, bool inVR)
    {
        bool inTown = townSite >= 0;
        bool visible = well >= 0 && !gravityPanel.gameObject.activeSelf && (inTown ?
            NotesOpen && Vector3.Dot((position - eyes.transform.position).normalized, eyes.transform.forward) > .993f :
            !guide.gameObject.activeSelf);
        if (starTag.gameObject.activeSelf != visible) starTag.gameObject.SetActive(visible);
        if (!visible) return;
        if (taggedStar != well || taggedFromTown != inTown)
        {
            taggedStar = well;
            taggedFromTown = inTown;
            starHint.color = WellColors[well];
            SetType(starHint, inTown ? WellNames[well] : WellNames[well] + (inVR ? "   Hold grip" : "   Hold G"), .078f, .92f);
        }
        float distance = Vector3.Distance(eyes.transform.position, position);
        float scale = Mathf.Clamp(distance * .12f, .7f, 19f);
        starTag.localScale = Vector3.one * scale;
        starTag.SetPositionAndRotation(position + Vector3.up * (2.4f + .1f * scale), eyes.transform.rotation);
    }

    public void Indicate(bool visible, Vector3 bird)
    {
        if (marker.gameObject.activeSelf != visible) marker.gameObject.SetActive(visible);
        if (!visible) return;
        float scale = Mathf.Clamp(Vector3.Distance(eyes.transform.position, bird) * .05f, .8f, 3f);
        marker.localScale = Vector3.one * scale;
        marker.SetPositionAndRotation(bird + Vector3.up * (.55f + .22f * scale), eyes.transform.rotation);
    }

    public void Blink(float opacity)
    {
        blinkOpacity = opacity;
        blinkMaterial.SetFloat(OpacityId, opacity);
        blinkRenderer.enabled = blinkOpacity > 0 || glideShade > 0;
    }

    public void ShadeGlide(float fraction)
    {
        if (glideShade == fraction) return;
        glideShade = fraction;
        blinkMaterial.SetFloat(GlideId, fraction);
        blinkRenderer.enabled = blinkOpacity > 0 || glideShade > 0;
    }

    public void Dispose()
    {
        foreach (var mesh in meshes) Object.Destroy(mesh);
        foreach (var material in materials) Object.Destroy(material);
    }
}
