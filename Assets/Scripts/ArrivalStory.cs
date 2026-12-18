using UnityEngine;

// The drive into town follows the detective's voice; the interview waits for the player.
internal sealed class ArrivalStory
{
    internal enum Beat { Arrival, RoadStop, Greeting, Question, Answer, BirdWatch, Witness, Decision, Reply, FreePlay }
    internal enum Move { None, Park, Replay, StepAshore, Bird, Ground, Town }
    internal Beat Stage { get; private set; } = Beat.FreePlay;
    internal string Outcome { get; private set; }
    internal int NextStation { get; private set; } = 1;
    internal bool Active => Stage != Beat.FreePlay;
    internal int NarrationIndex => (Stage == Beat.Arrival || Stage == Beat.RoadStop) ? spokenLine : -1;

    readonly FlightInstruments instruments;
    readonly ArrivalSet set;
    readonly bool inVR;
    readonly AudioSource narrator;
    readonly AudioClip[] voiceClips;
    const float SilentPageSeconds = 8.5f;
    int spokenLine;
    float remaining;
    bool voiceStarted, voicePaused;
    int captionPage;
    int question, decision, stopChoice;
    const int LastDriveLine=4;
    float watchSeconds;
    Vector3 firstClothPosition;
    bool sawWipe;
    bool captionVisible, interviewFinished, showPullIn;

    static readonly string[] Crossing = { "00_Interview", "01_FirstCrossing", "02_TheCall", "03_TheAssignment",
        "04_MileEnd", "05_Morning", "06_Early", "07_Kettle", "08_Tea" };
    // Seconds within each edited performance. Keep each subtitle to two short lines.
    static readonly (float at, string first, string second)[][] Captions = {
        new[] { (0f, "Start from the beginning.", "") },
        new[] {
            (0f, "The beginning? Right.", ""),
            (2.72f, "I was sent to Spindle Quay", "to look for Martin Bell."),
            (5.91f, "Forty-six. Missing a week.", "")
        },
        new[] { (0f, "Did anything strike you as odd?", "") },
        new[] {
            (0f, "No. Fifth missing person that year.", ""),
            (3.58f, "The other four had all walked back", "through their own front doors."),
            (7.18f, "I thought Martin would too.", "")
        },
        new[] {
            (0f,"It was just getting light","when I pulled up at the Mile End."),
            (3.47f,"I'd booked a room for two nights.","")
        },
        new[] { (0f,"Morning. You're early.","") },
        new[] { (0f,"Sorry. Is that a problem?","") },
        new[] {
            (0f,"No, your room's ready.",""),
            (1.91f,"I was just making tea.","Would you like some?")
        },
        new[] { (0f,"Oh, I'd love a cup. Thank you.","") }
    };

    static readonly string[] Questions = {
        "Who else can open the ferry cabin?",
        "When did you last see Martin?",
        "Can you see the landing from your desk?"
    };
    static readonly string[] Answers = {
        "Only two made. I wear mine on a chain.",
        "Before last Thursday. He asked me for a match.",
        "Only the near steps. The cabin blocks the rest."
    };
    static readonly string[] AnswerEnds = {
        "Martin had the other. Always did.",
        "He never smoked. Couldn't stand the smell.",
        "Come round here. You can see for yourself."
    };
    static readonly string[] Decisions = {
        "Tell the porter about the hand.",
        "Ask to see the ferry book first.",
        "Keep the hand to yourself. Deliver the cake."
    };
    static readonly string[] Replies = {
        "My sister rubs a window like that.",
        "Take the book. My father kept it in pencil.",
        "Oven Row, then. Mind that corner."
    };
    static readonly string[] ReplyEnds = {
        "She keeps the bell. I'll take you up.",
        "If he crossed last Thursday, his name will be here.",
        "The icing's still soft where his name is."
    };
    static readonly string[] Leads = {
        "Arden recognized his sister's gesture. Visit the bell keeper.",
        "The ferry book may put Martin on the morning crossing.",
        "Kept the hand private. Took Martin's cake to Oven Row."
    };
    static readonly int[] Stations = { 2, 1, 0 };

    internal ArrivalStory(ArrivalSet set, FlightInstruments instruments, bool inVR, AudioSource narrator)
    {
        this.set = set;
        this.instruments = instruments;
        this.inVR = inVR;
        this.narrator = narrator;
        narrator.playOnAwake = false;
        narrator.spatialBlend = 0;
        narrator.priority = 8;
        voiceClips = new AudioClip[Crossing.Length];
        for (int i = 0; i < Crossing.Length; i++)
            voiceClips[i] = Resources.Load<AudioClip>((i<4 ? "Arrival/Narration/" : "Arrival/HotelVoice/") + Crossing[i]);
    }

    internal void Begin()
    {
        question = decision = stopChoice = 0;
        Interrupt();
        captionVisible = true;
        interviewFinished = showPullIn = false;
        set.SetStoryActive(true);
        set.SetDriving(true);
        set.SetBirdView(false);
        set.SetCarrying(false);
        StopVoice();
        spokenLine = 0;
        captionPage = 0;
        remaining = 1.15f;
        set.StartEngine();
        Enter(Beat.Arrival);
    }

    internal void TickNarration(float dt, bool canListen)
    {
        if (Stage != Beat.Arrival && Stage != Beat.RoadStop) return;
        int last = Stage==Beat.Arrival ? LastDriveLine : Crossing.Length-1;
        if (!canListen)
        {
            PauseVoice();
            return;
        }
        // Loading the scene can take longer than the opening silence.
        dt = Mathf.Min(dt,.1f);
        if (voicePaused)
        {
            narrator.UnPause();
            voicePaused = false;
        }
        if(Stage==Beat.RoadStop) set.Welcome(narrator,spokenLine==5 || spokenLine==7,dt);
        if (interviewFinished)
        {
            if (Stage==Beat.Arrival && !showPullIn && set.NearHotel)
            {
                showPullIn = true;
                Draw();
            }
            return;
        }
        if (voiceStarted)
        {
            var pages = Captions[spokenLine];
            float playhead = narrator.clip ? narrator.time : SilentPageSeconds - remaining;
            while (captionPage + 1 < pages.Length && playhead >= pages[captionPage+1].at)
            {
                captionPage++;
                Draw();
            }
            float end = captionPage+1 < pages.Length ? pages[captionPage+1].at :
                (narrator.clip ? narrator.clip.length : SilentPageSeconds);
            float edge = Mathf.Min(playhead-pages[captionPage].at,end-playhead);
            instruments.FadeDialogue(Mathf.SmoothStep(0,1,edge/.14f));
            if (spokenLine==3 && narrator.clip && !narrator.isPlaying) instruments.HideArrivalCaption();
            if (spokenLine == last && remaining <= 0 && !narrator.isPlaying)
            {
                interviewFinished = true;
                Draw();
                return;
            }
        }
        remaining -= dt;
        if (remaining > 0 || narrator.isPlaying || spokenLine == last) return;
        if (voiceStarted) spokenLine++;
        captionPage = 0;
        voiceStarted = true;
        Draw();
        instruments.FadeDialogue(0);
        var clip = voiceClips[spokenLine];
        if (clip)
        {
            narrator.clip = clip;
            narrator.Play();
        }
        // Retain readable subtitles even with the device speaker disabled.
        // Let the car and forest carry the pause before the hotel comes into view.
        float gap=spokenLine==3 ? 3.2f : spokenLine>=LastDriveLine ? .03f : .36f;
        remaining = clip ? clip.length + gap : SilentPageSeconds;
        Debug.Log($"Skyborne drive narration | {spokenLine + 1}/{Crossing.Length}");
    }

    internal void PauseVoice()
    {
        if (!narrator || !narrator.isPlaying) return;
        narrator.Pause();
        voicePaused = true;
    }

    internal void StopVoice()
    {
        narrator.Stop();
        narrator.clip = null;
        voiceStarted = voicePaused = false;
    }

    internal void Park()
    {
        set.Park();
        spokenLine=LastDriveLine+1;
        captionPage=stopChoice=0;
        interviewFinished=showPullIn=false;
        remaining=.57f;
        Enter(Beat.RoadStop);
    }

    internal void StepAshore()
    {
        set.SetDriving(false);
        Enter(Beat.Greeting);
    }

    internal void Finish(bool skip)
    {
        if (skip) NextStation = 1;
        StopVoice();
        instruments.HideArrivalCaption();
        set.SetStoryActive(false);
        Enter(Beat.FreePlay);
    }

    internal void ToggleCaption()
    {
        captionVisible = !captionVisible;
        Draw();
    }

    internal void Cycle()
    {
        if (Stage == Beat.RoadStop && interviewFinished) stopChoice = 1-stopChoice;
        else if (Stage == Beat.Question) question = (question + 1) % Questions.Length;
        else if (Stage == Beat.Decision) decision = (decision + 1) % Decisions.Length;
        else return;
        Draw();
    }

    internal Move Confirm()
    {
        switch (Stage)
        {
            case Beat.Arrival:
                StopVoice();
                return Move.Park;
            case Beat.RoadStop:
                if (!interviewFinished) return Move.None;
                StopVoice();
                return stopChoice==0 ? Move.Replay : Move.StepAshore;
            case Beat.Greeting:
                set.SetCarrying(true);
                Enter(Beat.Question);
                break;
            case Beat.Question:
                Enter(Beat.Answer);
                break;
            case Beat.Answer: return Move.Bird;
            case Beat.Witness: return Move.Ground;
            case Beat.Decision:
                Outcome = Leads[decision];
                NextStation = Stations[decision];
                Enter(Beat.Reply);
                break;
            case Beat.Reply: return Move.Town;
        }
        return Move.None;
    }

    internal void ArriveAtWindow(bool bird)
    {
        set.SetBirdView(bird);
        Interrupt();
        Enter(bird ? Beat.BirdWatch : Beat.Decision);
    }

    internal void Observe(Transform eyes, float dt)
    {
        if (Stage != Beat.BirdWatch) return;
        Vector3 cloth = set.ClothPosition;
        Vector3 direction = (cloth - eyes.position).normalized;
        if (Vector3.Dot(eyes.forward, direction) < .865f)
        {
            Interrupt();
            return;
        }
        // A glance at the resting hand cannot identify a gesture. Start a new
        // observation when the player turns away or the headset loses focus.
        if (watchSeconds == 0) firstClothPosition = cloth;
        if ((cloth - firstClothPosition).sqrMagnitude >= .06f * .06f) sawWipe = true;
        watchSeconds += Mathf.Min(.1f, dt);
        if (watchSeconds >= 1.4f && sawWipe) Enter(Beat.Witness);
    }

    internal void Interrupt()
    {
        watchSeconds = 0;
        sawWipe = false;
    }

    void Enter(Beat next)
    {
        Stage = next;
        Debug.Log("Skyborne arrival | " + next);
        if (Active) Draw();
    }

    void Draw()
    {
        if (!captionVisible || ((Stage==Beat.Arrival || Stage==Beat.RoadStop) && !voiceStarted) ||
            (Stage==Beat.Arrival && interviewFinished && !showPullIn))
        {
            instruments.HideArrivalCaption();
            return;
        }
        string act = inVR ? "Trigger" : "Click / Enter";
        string cycle = inVR ? "A / X" : "Space";
        string pick = cycle + "  Change     " + act + "  Choose";
        string head, first, second, cue;
        switch (Stage)
        {
            case Beat.Arrival:
                head = cue = "";
                first = showPullIn ? act + "   ·   Check in" : Captions[spokenLine][captionPage].first;
                second = showPullIn ? "" : Captions[spokenLine][captionPage].second;
                break;
            case Beat.RoadStop:
                head = "";
                first = interviewFinished ? (stopChoice==0 ? "Replay the opening" : "Continue to the quay") : Captions[spokenLine][captionPage].first;
                second = interviewFinished ? "" : Captions[spokenLine][captionPage].second;
                cue = interviewFinished ? pick : "";
                break;
            case Beat.Greeting:
                head = "ARDEN   /   QUAY PORTER";
                first = "Detective? Hold this a minute. It's for Martin.";
                second = "I promised I'd keep it here till he comes back.";
                cue = act + "  Take the birthday cake";
                break;
            case Beat.Question:
                head = "INTERVIEW   /   " + (question + 1) + " OF 3";
                first = Questions[question];
                second = "";
                cue = pick;
                break;
            case Beat.Answer:
                head = "ARDEN   /   QUAY PORTER";
                first = Answers[question];
                second = AnswerEnds[question];
                cue = act + "  Look through the shearwater's eyes";
                break;
            case Beat.BirdWatch:
                head = "THE SHEARWATER   /   REAR OF CABIN";
                first = "The bird has a view of the other window.";
                second = "Watch the glass.";
                cue = inVR ? "Look toward the pane below" : "Hold right mouse and look down at the pane";
                break;
            case Beat.Witness:
                head = "CASEBOOK   /   OBSERVATION";
                first = "A hand wipes the glass from the inside.";
                second = "One bare patch. It fogs over again.";
                cue = act + "  Return to the porter";
                break;
            case Beat.Decision:
                head = "WHAT GOES ON RECORD?   /   " + (decision + 1) + " OF 3";
                first = Decisions[decision];
                second = "";
                cue = pick;
                break;
            case Beat.Reply:
                head = "ARDEN   /   QUAY PORTER";
                first = Replies[decision];
                second = ReplyEnds[decision];
                cue = act + "  Go to " + FlightLandscape.TownViews[NextStation].Quarter;
                break;
            default: return;
        }
        instruments.ShowArrivalCaption(head, first, second, cue);
    }
}
