using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

[DefaultExecutionOrder(100)]
public sealed class SkyborneRide : MonoBehaviour
{
    const float BlinkOut = .12f;
    const float BlinkIn = .20f;
    const float EyeHeight = 1f;
    FlockWorld flock;
    FlightLandscape landscape;
    FlightInstruments instruments;
    ArrivalSet arrivalSet;
    ArrivalStory arrival;
    FlightSound soundscape;
    Transform seat;
    Transform trackingSpace;
    Camera eyes;
    InputAction aimedJump, nextJump, guide, callWell, togglePerch, stickAhead, faceStarKey, faceCourse;
    InputAction visitSunrise, visitSunset;
    InputAction eyePosition, eyeRotation, eyeTracking;
    int mount = -1;
    int target = -1;
    int destination = -1;
    float cover;
    bool moved;
    bool calibrated, seated;
    bool perched;
    enum ViewTurn { None, Board, Return, Star, Course, Sunrise, Sunset, NextStation, ArrivalParking, ArrivalLanding, ArrivalBird, ArrivalGround, ArrivalTown, ArrivalSkip, ArrivalReplay }
    ViewTurn pendingView;
    bool Changing => pendingView != ViewTurn.None;
    bool gripBlocked, gripHandLost, reopenNotes, chargeFelt, stickBlocked, glideNeedsRelease = true;
    bool appFocused = true, appPaused;
    bool arrivalButtonsBlocked;
    float guidePressedAt = -1f;
    int viewStar;
    int hintedStar = -1;
    int scoutOnGrip = -1;
    XRControllerWithRumble gripHand, waveHand;
    float desktopYaw, desktopPitch;
    float returnBearing;
    float nextAimCheck;
    readonly FlightJournal journal = new();
    // Retain the resident's station while borrowing a bird's view.
    int townSite;
    bool InTown => perched && townSite >= 0;
    string sighting;
    float clearSightingAt, nextNoteUpdate;
    public string ArrivalStage => arrival?.Stage.ToString();
    public string ArrivalOutcome => arrival?.Outcome;
    public int ArrivalNarrationIndex => arrival?.NarrationIndex ?? -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BeginFlight()
    {
        if (FindAnyObjectByType<SkyborneRide>() != null) return;
        var oldCamera = Camera.main;
        if (oldCamera != null) oldCamera.gameObject.SetActive(false);
        new GameObject("Skyborne").AddComponent<SkyborneRide>();
    }

    void Awake()
    {
        flock = gameObject.AddComponent<FlockWorld>();
        flock.Initialize();
        landscape = gameObject.AddComponent<FlightLandscape>();
        landscape.Initialize(flock);
        seat = MakeChild("Level flight deck", transform);
        trackingSpace = MakeChild("Tracking origin", seat);
        eyes = MakeChild("Rider's eyes", trackingSpace).gameObject.AddComponent<Camera>();
        eyes.tag = "MainCamera";
        eyes.clearFlags = CameraClearFlags.Skybox;
        eyes.nearClipPlane = .055f;
        eyes.farClipPlane = 700f;
        eyes.fieldOfView = 72f;
        eyes.stereoTargetEye = StereoTargetEyeMask.Both;
        eyes.gameObject.AddComponent<AudioListener>();
        soundscape = eyes.gameObject.AddComponent<FlightSound>();
        soundscape.Initialize(flock, landscape);
        soundscape.ReplyStarted += flock.LightAnsweringBird;
        instruments = new FlightInstruments(seat, eyes, flock.Count);
        aimedJump = Button("Ride indicated bird", "triggerPressed", "<Mouse>/leftButton");
        aimedJump.AddBinding("<Keyboard>/enter");
        nextJump = Button("Ride next bird", "primaryButton", "<Keyboard>/space");
        guide = Button("Flight guide", "secondaryButton", "<Keyboard>/h");
        callWell = Button("Gather and release birds", "gripPressed", "<Keyboard>/g");
        togglePerch = Button("Borrow a view or return home", "thumbstickClicked", "<Keyboard>/c");
        stickAhead = Button("Face a star on foot or hold to glide", "thumbstick/up", "<Keyboard>/w");
        faceStarKey = new InputAction("Face a star", InputActionType.Button, "<Keyboard>/f");
        faceStarKey.Enable();
        faceCourse = Button("Face forward along the flight", "thumbstick/down", "<Keyboard>/v");
        visitSunrise = Button("Watch sunrise from the overlook", "thumbstick/left", "<Keyboard>/leftBracket");
        visitSunset = Button("Watch sunset from the overlook", "thumbstick/right", "<Keyboard>/rightBracket");
        if (HeadsetMode) EnableHeadTracking();
        arrivalSet = new ArrivalSet(landscape.transform);
        var narrator = MakeChild("Road interview", eyes.transform).gameObject.AddComponent<AudioSource>();
        arrival = new ArrivalStory(arrivalSet, instruments, HeadsetMode, narrator);
        BeginArrival();
        Application.targetFrameRate = HeadsetMode ? 72 : 60;
        Debug.Log($"Skyborne flight ready | {flock.Count} birds | {flock.WellCount} gravity wells");
    }

    internal static bool HeadsetMode => Application.platform == RuntimePlatform.Android || XRSettings.isDeviceActive;

    static Transform MakeChild(string name, Transform parent)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    static InputAction Button(string name, string control, string desktopBinding)
    {
        var action = new InputAction(name, InputActionType.Button);
        action.AddBinding("<OculusTouchController>/" + control);
        action.AddBinding("<QuestTouchPlusController>/" + control);
        action.AddBinding("<QuestProTouchController>/" + control);
        action.AddBinding(desktopBinding);
        action.Enable();
        return action;
    }

    void EnableHeadTracking()
    {
        var driver = eyes.gameObject.AddComponent<TrackedPoseDriver>();
        eyePosition = new InputAction("Head position", InputActionType.Value, "<XRHMD>/centerEyePosition");
        eyeRotation = new InputAction("Head rotation", InputActionType.Value, "<XRHMD>/centerEyeRotation");
        eyeTracking = new InputAction("Head tracking", InputActionType.Value, "<XRHMD>/trackingState");
        driver.positionInput = new InputActionProperty(eyePosition);
        driver.rotationInput = new InputActionProperty(eyeRotation);
        driver.trackingStateInput = new InputActionProperty(eyeTracking);
        driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
    }

    void LateUpdate()
    {
        if (HeadsetMode && !calibrated && (eyeTracking?.ReadValue<int>() & 3) == 3)
        {
            var initialLook = eyeRotation.ReadValue<Quaternion>() * Vector3.forward;
            float yaw = Mathf.Atan2(initialLook.x, initialLook.z) * Mathf.Rad2Deg;
            trackingSpace.localRotation = Quaternion.Euler(0, -yaw, 0);
            trackingSpace.localPosition = -(trackingSpace.localRotation * eyePosition.ReadValue<Vector3>());
            calibrated = true;
            Debug.Log("Skyborne head tracking calibrated");
        }
        if (!HeadsetMode) DesktopLook();
        var dt = Time.unscaledDeltaTime;
        ReadGlide();
        if (Changing)
        {
            cover = Mathf.MoveTowards(cover, moved ? 0f : 1f, dt / (moved ? BlinkIn : BlinkOut));
            instruments.Blink(Mathf.SmoothStep(0, 1, cover));
            if (!moved && cover >= 1f)
            {
                if (pendingView == ViewTurn.Board) MoveTo(destination);
                else if (pendingView == ViewTurn.Return) LandOnPerch(true);
                else if (pendingView == ViewTurn.ArrivalParking)
                {
                    arrival.Park();
                    PositionAtArrival(arrivalSet.HotelEye, Vector3.forward);
                }
                else if (pendingView == ViewTurn.ArrivalLanding)
                {
                    PositionAtArrival(arrivalSet.GroundEye, arrivalSet.GroundForward);
                    arrival.StepAshore();
                }
                else if (pendingView == ViewTurn.ArrivalBird || pendingView == ViewTurn.ArrivalGround)
                {
                    bool bird = pendingView == ViewTurn.ArrivalBird;
                    PositionAtArrival(bird ? arrivalSet.BirdEye : arrivalSet.GroundEye,
                        bird ? arrivalSet.BirdForward : arrivalSet.GroundForward, bird);
                    arrival.ArriveAtWindow(bird);
                }
                else if (pendingView == ViewTurn.ArrivalTown || pendingView == ViewTurn.ArrivalSkip)
                {
                    arrival.Finish(pendingView == ViewTurn.ArrivalSkip);
                    townSite = arrival.NextStation;
                    LandOnPerch();
                }
                else if (pendingView == ViewTurn.ArrivalReplay) BeginArrival();
                else Reframe();
                moved = true;
            }
            else if (moved && cover <= 0f)
            {
                pendingView = ViewTurn.None;
                destination = -1;
            }
        }

        bool canReadInput = appFocused && !appPaused;
        if (arrival.Active)
        {
            bool tracked = !HeadsetMode || (calibrated && (eyeTracking.ReadValue<int>() & 3) == 3);
            if (canReadInput) arrivalSet.Tick(tracked && !Changing);
            if (arrival.Stage == ArrivalStory.Beat.Arrival && !Changing) FrameDrive();
            arrival.TickNarration(dt, canReadInput && tracked && !Changing);
            if (!Changing && canReadInput) ReadArrival(dt);
            return;
        }
        if (Changing && (pendingView == ViewTurn.ArrivalTown || pendingView == ViewTurn.ArrivalSkip ||
            pendingView == ViewTurn.ArrivalReplay)) return;
        if (!perched) seat.position = flock.Position(mount) + Vector3.up * EyeHeight;
        instruments.ShadeGlide(flock.GlideFraction);
        bool jumpPressed = aimedJump.WasPressedThisFrame();
        if (jumpPressed || Time.unscaledTime >= nextAimCheck)
        {
            target = FindTarget();
            hintedStar = AimedWell();
            nextAimCheck = Time.unscaledTime + 1f / 24f;
        }
        instruments.Indicate(target >= 0 && !Changing && (!InTown || instruments.NotesOpen),
            target >= 0 ? flock.Position(target) : Vector3.zero);
        instruments.Tick();
        if (appPaused || !appFocused) return;
        if (InTown && townSite == 1 && !Changing && HeldGuide())
        {
            CancelGrip();
            BeginChange(ViewTurn.ArrivalReplay);
            return;
        }
        if (!InTown || townSite != 1 || Changing) guidePressedAt = -1f;
        if (reopenNotes && !flock.Gathering)
        {
            instruments.ShowGuide(HeadsetMode);
            UpdateNotes();
            reopenNotes = false;
        }
        ReadGrip();
        instruments.IndicateStar(!Changing ? hintedStar : -1,
            hintedStar < 0 ? Vector3.zero : flock.WellPosition(hintedStar), HeadsetMode);
        if (guide.WasPressedThisFrame())
        {
            instruments.ToggleGuide(HeadsetMode);
            nextNoteUpdate = 0;
        }
        if (InTown && instruments.NotesOpen && Time.unscaledTime >= nextNoteUpdate) UpdateNotes();
        ViewTurn requested = ReadViewTurn();
        if (togglePerch.WasPressedThisFrame())
        {
            if (!perched || (pendingView == ViewTurn.Board && !moved))
                StartJump(mount, toPerch: true);
            else if (!Changing)
            {
                int bird = InTown && journal.ScoutPage ? journal.Scout : mount >= 0 ? mount : journal.Scout;
                if (bird >= 0) StartJump(bird);
                else
                {
                    instruments.ShowGuide(HeadsetMode);
                    if (InTown) UpdateNotes();
                }
            }
            return;
        }
        if (Changing) return;
        if (requested != ViewTurn.None)
        {
            if (requested == ViewTurn.Star) viewStar = StarToFace();
            BeginChange(requested);
            return;
        }
        if (InTown)
        {
            if (jumpPressed)
            {
                if (journal.Found) StartJump(journal.Bird);
                else if (!instruments.NotesOpen)
                {
                    instruments.ShowGuide(HeadsetMode);
                    UpdateNotes();
                }
                else if (journal.ScoutPage)
                {
                    sighting = null;
                    if (target >= 0)
                    {
                        journal.Listen(target, flock);
                        flock.LightAnsweringBird(target, journal.HeardStar);
                        soundscape.ScoutCall(target, journal.HeardStar);
                    }
                    else ShowSighting("Look up until a bird has a gold chevron.");
                    instruments.ShowGuide(HeadsetMode);
                    UpdateNotes();
                }
                else
                {
                    ShowSighting(journal.Check(target, flock, eyes.transform.position));
                    if (journal.Found)
                    {
                        int well = FlightJournal.ReadSky(flock, journal.Bird, eyes.transform.position, out _, out _);
                        flock.LightAnsweringBird(journal.Bird, well);
                        soundscape.Recognize(journal.Bird);
                    }
                    instruments.ShowGuide(HeadsetMode);
                    UpdateNotes();
                }
            }
            else if (nextJump.WasPressedThisFrame())
            {
                journal.TurnPage();
                instruments.ResetNotes();
                sighting = null;
                instruments.ShowGuide(HeadsetMode);
                UpdateNotes();
            }
            return;
        }
        if (jumpPressed && target >= 0) StartJump(target);
        else if (nextJump.WasPressedThisFrame() && flock.Count > 1) StartJump((mount + 1) % flock.Count);
    }

    ViewTurn ReadViewTurn()
    {
        if (faceStarKey.WasPressedThisFrame()) return ViewTurn.Star;
        float forward = stickAhead.ReadValue<float>(), back = faceCourse.ReadValue<float>();
        float left = visitSunrise.ReadValue<float>(), right = visitSunset.ReadValue<float>();
        float vertical = Mathf.Max(forward, back), horizontal = Mathf.Max(left, right);
        float pressure = Mathf.Max(vertical, horizontal);
        if (pressure < .35f) stickBlocked = false;
        if (stickBlocked || pressure <= .70f) return ViewTurn.None;
        stickBlocked = true;
        if (horizontal > vertical)
        {
            if (!perched) return right > left ? ViewTurn.Star : ViewTurn.None;
            return left > right ? ViewTurn.Sunrise : ViewTurn.Sunset;
        }
        if (forward > back) return perched ? ViewTurn.Star : ViewTurn.None;
        return perched ? ViewTurn.NextStation : ViewTurn.Course;
    }

    void ReadGlide()
    {
        if (perched || Changing || appPaused || !appFocused ||
            (HeadsetMode && (!calibrated || (eyeTracking.ReadValue<int>() & 3) != 3)))
        {
            BlockGlide();
            return;
        }
        float forward = stickAhead.ReadValue<float>();
        float side = Mathf.Max(visitSunrise.ReadValue<float>(), visitSunset.ReadValue<float>());
        if (forward < .35f || side > forward)
        {
            flock.StopGlide();
            glideNeedsRelease = side > .35f || faceCourse.ReadValue<float>() > .35f;
        }
        else if (!glideNeedsRelease && !flock.Gliding && forward > .70f)
        {
            Vector3 direction = Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up);
            if (direction.sqrMagnitude < .015f) direction = Vector3.Cross(eyes.transform.right, Vector3.up);
            flock.BeginGlide(direction);
        }
    }

    void BlockGlide()
    {
        glideNeedsRelease = true;
        if (flock) flock.StopGlide();
    }

    void ShowSighting(string text)
    {
        sighting = text;
        clearSightingAt = Time.unscaledTime + 3.6f;
    }

    void UpdateNotes()
    {
        if (Time.unscaledTime >= clearSightingAt) sighting = null;
        if (journal.ScoutPage)
        {
            instruments.WriteScoutNotes(journal, sighting, HeadsetMode, arrival.Outcome);
            nextNoteUpdate = sighting == null ? float.PositiveInfinity : clearSightingAt;
            return;
        }
        int star = FlightJournal.ReadSky(flock, journal.Bird, eyes.transform.position, out int hour, out int band);
        instruments.WriteNotes(journal, flock, target, star, hour, band, sighting, HeadsetMode);
        nextNoteUpdate = Time.unscaledTime + .14f;
    }

    void ReadGrip()
    {
        if (waveHand != null)
        {
            if (Changing || perched || !waveHand.added || !flock.IsReleaseParticipant(mount)) waveHand = null;
            else if (flock.TimeSinceWaveHit(mount) >= 0)
            {
                waveHand.SendImpulse(.13f, .09f);
                waveHand = null;
            }
        }
        // A handover from left grip to right grip is one sustained gesture.
        bool held = false;
        foreach (var control in callWell.controls)
        {
            if (control is not ButtonControl button || !button.device.enabled || !button.isPressed) continue;
            if (gripHandLost && button.device == gripHand) continue;
            held = true;
            gripHand = button.device as XRControllerWithRumble;
            break;
        }
        if (gripHandLost)
        {
            gripHandLost = false;
            if (!held && flock.Gathering)
            {
                CancelGrip();
                return;
            }
        }
        if (gripBlocked)
        {
            if (!held) gripBlocked = false;
            return;
        }
        bool quickTap = !held && callWell.WasPressedThisFrame() && callWell.WasReleasedThisFrame();
        if ((held || quickTap) && !flock.Gathering && !Changing)
        {
            var well = AimedWell();
            scoutOnGrip = InTown && journal.ScoutPage && !journal.Answered && well >= 0 ? journal.Scout : -1;
            if (well < 0) well = flock.ActiveWell;
            if (!flock.BeginGather(well)) return;
            reopenNotes = InTown && instruments.NotesOpen;
            waveHand = null;
            viewStar = well;
            chargeFelt = false;
            instruments.GravityGesture(well, true, 0, flock.RespondingCount);
            soundscape.Gather(well);
            gripHand?.SendImpulse(.14f, .05f);
            Debug.Log($"Skyborne gathering | star {well + 1} | {flock.Count} birds");
        }
        if (held && flock.Gathering)
        {
            instruments.UpdateCharge(flock.GatherStrength, flock.RespondingCount);
            if (!chargeFelt && flock.GatherStrength >= .99f)
            {
                chargeFelt = true;
                gripHand?.SendImpulse(.20f, .045f);
            }
        }
        else if (!held && flock.Gathering && flock.EndGather())
        {
            instruments.GravityGesture(flock.GatherWell, false, flock.ReleaseWave, flock.RespondingCount);
            soundscape.Release(flock.GatherWell, flock.ReleaseWave);
            gripHand?.SendImpulse(.16f + .18f * flock.ReleaseWave, .075f);
            if (!perched && !Changing && flock.IsReleaseParticipant(mount)) waveHand = gripHand;
            if (InTown && journal.ScoutPage && !Changing && (reopenNotes || scoutOnGrip >= 0))
            {
                sighting = null;
                if (scoutOnGrip >= 0 && journal.Scout == scoutOnGrip)
                {
                    journal.Answer(flock.GatherWell, townSite);
                    if (journal.Answered)
                    {
                        landscape.LightScoutLamp(townSite, journal.HeardStar);
                        soundscape.Recognize(journal.Scout);
                    }
                    else ShowSighting("Listen again. Try the star named in your notes.");
                }
                else if (journal.Scout >= 0 && !journal.Answered)
                    ShowSighting("Look at the named star before you squeeze a grip.");
                instruments.HideGravity();
                instruments.ShowGuide(HeadsetMode);
                UpdateNotes();
            }
            reopenNotes = false;
            scoutOnGrip = -1;
            gripHand = null;
            Debug.Log($"Skyborne released | star {flock.GatherWell + 1} | {flock.RespondingCount} birds in range");
        }
    }

    int AimedWell()
    {
        int selected = -1;
        float best = Mathf.Cos(22f * Mathf.Deg2Rad);
        for (int i = 0; i < flock.WellCount; ++i)
        {
            Vector3 direction = (flock.WellPosition(i) - eyes.transform.position).normalized;
            float score = Vector3.Dot(eyes.transform.forward, direction);
            if (score <= best) continue;
            best = score;
            selected = i;
        }
        return selected;
    }

    void DesktopLook()
    {
        var mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            desktopYaw += delta.x * .18f;
            desktopPitch = Mathf.Clamp(desktopPitch - delta.y * .18f, -80f, 80f);
        }
        eyes.transform.localRotation = Quaternion.Euler(desktopPitch, desktopYaw, 0);
    }

    int FindTarget()
    {
        int best = -1;
        float bestScore = float.PositiveInfinity;
        Vector3 origin = eyes.transform.position;
        Vector3 forward = eyes.transform.forward;
        bool observing = InTown;
        float reach = observing ? 395f : 160f;
        for (int i = 0; i < flock.Count; i++)
        {
            if (!perched && i == mount) continue;
            Vector3 offset = flock.Position(i) - origin;
            float depth = Vector3.Dot(forward, offset);
            if (depth < 1.3f || depth > reach) continue;
            float missSquared = Mathf.Max(0f, offset.sqrMagnitude - depth * depth);
            bool singing = !observing && flock.IsAnsweringBird(i);
            float radius = observing ? .30f + depth * .034f :
                1.05f + depth * (singing ? .113f : i == target ? .095f : .066f);
            if (missSquared > radius * radius) continue;
            // Rank by angular miss, then favor the nearer silhouette when birds overlap.
            float score = missSquared / (depth * depth) + depth * (observing ? .00000004f : .000025f);
            if (i == target) score -= observing ? .000012f : .00042f;
            if (singing) score -= .0014f;
            if (score >= bestScore) continue;
            // A window frame can hide one bird while its neighbour is in clear view.
            if (observing && Physics.Linecast(origin, flock.Position(i))) continue;
            bestScore = score;
            best = i;
        }
        return best;
    }

    float MountBearing()
    {
        Vector3 heading = flock.Heading(mount);
        return Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
    }

    int StarToFace()
    {
        if (InTown && !journal.ScoutPage)
            return FlightJournal.ReadSky(flock, journal.Bird, eyes.transform.position, out _, out _);
        if (flock.Gathering) return flock.GatherWell;
        if ((InTown || (!perched && mount == journal.Scout)) && journal.HeardStar >= 0) return journal.HeardStar;
        return flock.ActiveWell;
    }

    void Reframe()
    {
        if (pendingView == ViewTurn.NextStation)
        {
            townSite++;
            if (townSite >= FlightLandscape.TownViews.Length) townSite = -1;
            LandOnPerch();
            return;
        }
        float yaw;
        if (pendingView == ViewTurn.Sunrise || pendingView == ViewTurn.Sunset)
        {
            landscape.SetDayFraction(pendingView == ViewTurn.Sunrise ? .008f : .473f);
            Vector3 sun = landscape.SunDirection;
            yaw = Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg;
        }
        else if (pendingView == ViewTurn.Course) yaw = MountBearing();
        else
        {
            Vector3 star = flock.WellPosition(viewStar) - eyes.transform.position;
            yaw = star.x * star.x + star.z * star.z < .01f ? seat.eulerAngles.y + HeadYawOnDeck() :
                Mathf.Atan2(star.x, star.z) * Mathf.Rad2Deg;
        }
        seat.rotation = Quaternion.Euler(0, yaw - HeadYawOnDeck(), 0);
        if (flock.Gathering)
            instruments.GravityGesture(flock.GatherWell, true, flock.GatherStrength, flock.RespondingCount);
        else if (InTown)
        {
            instruments.ShowGuide(HeadsetMode);
            UpdateNotes();
        }
    }

    float HeadYawOnDeck()
    {
        Vector3 forward = seat.InverseTransformDirection(eyes.transform.forward);
        if (forward.x * forward.x + forward.z * forward.z < .001f)
            forward = Vector3.Cross(seat.InverseTransformDirection(eyes.transform.right), Vector3.up);
        return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }

    void BeginArrival()
    {
        townSite = 1;
        perched = true;
        flock.SetRider(-1);
        target = -1;
        instruments.Perched = true;
        instruments.HideGuide();
        instruments.Indicate(false, Vector3.zero);
        instruments.IndicateStar(-1, Vector3.zero, HeadsetMode);
        instruments.HideGravity();
        landscape.SetDayFraction(.125f);
        seated = false;
        arrival.Begin();
        if (!HeadsetMode) desktopYaw = desktopPitch = 0;
        FrameDrive();
    }

    void FrameDrive()
    {
        var shot = arrivalSet.DriveShot;
        seat.SetPositionAndRotation(shot.position,shot.rotation);
        // Centre the live headset once at the roof blink. Subsequent leans remain one-to-one.
        if (!seated && arrivalSet.Seated)
        {
            seated = true;
            if (calibrated && (eyeTracking.ReadValue<int>() & 3) == 3)
                trackingSpace.localPosition = -(trackingSpace.localRotation * eyePosition.ReadValue<Vector3>());
        }
        if (!Changing) instruments.Blink(arrivalSet.RoofBlink);
        instruments.PlaceDriveCaption(shot);
    }

    void PositionAtArrival(Vector3 eye, Vector3 forward, bool bird = false)
    {
        float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        seat.SetPositionAndRotation(eye, Quaternion.Euler(0, yaw - HeadYawOnDeck(), 0));
        // A player leaning over the cake still lands at the bird, clear of the sash.
        if (calibrated && (eyeTracking.ReadValue<int>() & 3) == 3) seat.position += eye - eyes.transform.position;
        instruments.PlaceArrivalCaption(eye, forward, bird);
    }

    bool HeldGuide()
    {
        if (guide.WasPressedThisFrame()) guidePressedAt = Time.unscaledTime;
        if (!guide.IsPressed()) guidePressedAt = -1f;
        if (guidePressedAt < 0 || Time.unscaledTime - guidePressedAt < 1f) return false;
        guidePressedAt = -1f;
        return true;
    }

    void ReadArrival(float dt)
    {
        if (arrivalButtonsBlocked)
        {
            if (!guide.IsPressed() && !nextJump.IsPressed() && !aimedJump.IsPressed()) arrivalButtonsBlocked = false;
            return;
        }
        // A short press folds the notebook. A full hold always exits the chapter.
        bool wasHolding = guidePressedAt >= 0f || guide.WasPressedThisFrame();
        if (HeldGuide())
        {
            arrival.StopVoice();
            instruments.HideArrivalCaption();
            BeginChange(ViewTurn.ArrivalSkip);
            return;
        }
        if (wasHolding && guide.WasReleasedThisFrame()) arrival.ToggleCaption();
        if (nextJump.WasPressedThisFrame()) arrival.Cycle();
        if (HeadsetMode && (!calibrated || (eyeTracking.ReadValue<int>() & 3) != 3)) arrival.Interrupt();
        else arrival.Observe(eyes.transform, dt);
        if (!aimedJump.WasPressedThisFrame()) return;
        var move = arrival.Confirm();
        if (move == ArrivalStory.Move.None) return;
        instruments.HideArrivalCaption();
        if (move != ArrivalStory.Move.StepAshore && move != ArrivalStory.Move.Park) soundscape.Transfer();
        BeginChange(move switch {
            ArrivalStory.Move.Replay => ViewTurn.ArrivalReplay,
            ArrivalStory.Move.Park => ViewTurn.ArrivalParking,
            ArrivalStory.Move.StepAshore => ViewTurn.ArrivalLanding,
            ArrivalStory.Move.Bird => ViewTurn.ArrivalBird,
            ArrivalStory.Move.Ground => ViewTurn.ArrivalGround,
            _ => ViewTurn.ArrivalTown
        });
    }

    void BeginChange(ViewTurn view)
    {
        BlockGlide();
        pendingView = view;
        moved = false;
        reopenNotes = false;
        scoutOnGrip = -1;
        instruments.HideGuide();
    }

    void StartJump(int selected, bool toPerch = false)
    {
        destination = selected;
        if (perched && !Changing) returnBearing = seat.eulerAngles.y;
        BeginChange(toPerch ? ViewTurn.Return : ViewTurn.Board);
        soundscape.Transfer();
    }

    void MoveTo(int bird)
    {
        journal.Record(bird);
        mount = bird;
        flock.SetRider(bird);
        perched = false;
        instruments.Perched = false;
        instruments.SetStation(-1, flock.Marks(bird).Description, townSite);
        target = -1;
        nextAimCheck = 0;
        seat.position = flock.Position(bird) + Vector3.up * EyeHeight;
        instruments.ShowGuide(HeadsetMode);
        Debug.Log($"Skyborne mounted bird {bird + 1}");
    }

    void LandOnPerch(bool returning = false)
    {
        perched = true;
        flock.SetRider(-1);
        target = -1;
        nextAimCheck = 0;
        // Face the caldera at the blink midpoint. The seat then stays fixed in
        // world space. Real head turns and leans continue through the tracking origin.
        Vector3 eye = FlightLandscape.PerchEye;
        float yaw = 0f;
        if (InTown)
        {
            var site = FlightLandscape.TownViews[townSite];
            eye = site.Eye;
            yaw = site.Yaw;
        }
        seat.SetPositionAndRotation(eye, Quaternion.Euler(0, returning ? returnBearing : yaw - HeadYawOnDeck(), 0));
        instruments.Perched = true;
        instruments.SetStation(townSite, mount >= 0 ? flock.Marks(mount).Description : null, townSite);
        instruments.ResetNotes();
        sighting = null;
        instruments.ShowGuide(HeadsetMode);
        if (InTown) UpdateNotes();
        Debug.Log(InTown ? "Skyborne visiting " + FlightLandscape.TownViews[townSite].Quarter : "Skyborne landed on the overlook");
    }

    void OnApplicationPause(bool paused)
    {
        appPaused = paused;
        if (paused) InterruptInput();
    }

    void OnApplicationFocus(bool focused)
    {
        appFocused = focused;
        if (!focused) InterruptInput();
    }

    void OnEnable() => InputSystem.onDeviceChange += OnDeviceChange;

    void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        InterruptInput();
    }

    void OnDeviceChange(UnityEngine.InputSystem.InputDevice device, InputDeviceChange change)
    {
        if (device == gripHand && change is InputDeviceChange.Removed or InputDeviceChange.Disconnected
            or InputDeviceChange.Disabled or InputDeviceChange.SoftReset or InputDeviceChange.HardReset)
            gripHandLost = true;
    }

    void InterruptInput()
    {
        BlockGlide();
        stickBlocked = true;
        arrivalButtonsBlocked = true;
        guidePressedAt = -1f;
        arrival?.Interrupt();
        arrival?.PauseVoice();
        CancelGrip();
    }

    void CancelGrip()
    {
        scoutOnGrip = -1;
        if (flock && flock.Gathering)
        {
            flock.CancelGather();
            soundscape.InterruptGesture();
        }
        gripHandLost = false;
        gripHand = null;
        waveHand = null;
        gripBlocked = true;
        instruments?.HideGravity();
    }

    void OnDestroy()
    {
        if (soundscape && flock) soundscape.ReplyStarted -= flock.LightAnsweringBird;
        aimedJump?.Dispose();
        nextJump?.Dispose();
        guide?.Dispose();
        callWell?.Dispose();
        togglePerch?.Dispose();
        stickAhead?.Dispose();
        faceStarKey?.Dispose();
        faceCourse?.Dispose();
        visitSunrise?.Dispose();
        visitSunset?.Dispose();
        var pose = eyes ? eyes.GetComponent<TrackedPoseDriver>() : null;
        if (pose != null) pose.enabled = false;
        eyePosition?.Dispose();
        eyeRotation?.Dispose();
        eyeTracking?.Dispose();
        arrivalSet?.Dispose();
        instruments?.Dispose();
    }
}
