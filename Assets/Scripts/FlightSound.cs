using UnityEngine;

internal sealed class FlightSound : MonoBehaviour
{
    public event System.Action<int, int> ReplyStarted;

    FlockWorld flock;
    FlightLandscape sky;
    AudioSource air, choir, signal, call, chorusReply, transfer, conjunction, release;
    AudioSource familiar;
    int recognizedBird = -1;
    AudioClip shearwater, dawnCall, duskCall;
    AudioSource[] wellVoices, resonances;
    bool[] resonating;
    AudioClip[] answerClips;
    readonly Answer[] answers = { new(), new() };
    static readonly float[] Tuning = { 1f, 1.5f, 2.25f };
    static readonly string[] StarNames = { "Jade", "Amber", "Violet" };
    bool inEncounter;
    int lastWell, callingBird = -1, chorusBird = -1, twilightVoice;
    bool chorusPending;
    float nextCall, chorusDue, nextAnswerAllowed;
    readonly System.Random random = new(477);

    sealed class Answer
    {
        internal AudioSource voice;
        internal int bird = -1, well;
        internal bool pending;
    }

    public void Initialize(FlockWorld world, FlightLandscape landscape)
    {
        flock = world;
        sky = landscape;
        air = Voice(gameObject, "CalderaAir");
        choir = Voice(gameObject, "GravityChoir");
        transfer = Voice(gameObject, "Perch");
        signal = WorldVoice("Gravity well echo", "WellCall", 25, 240);
        call = WorldVoice("Passing shearwater", "Shearwater", 9, 65);
        chorusReply = WorldVoice("Twilight shearwater", null, 9, 72);
        shearwater = call.clip;
        dawnCall = Resources.Load<AudioClip>("FlightAudio/FirstLightCall");
        duskCall = Resources.Load<AudioClip>("FlightAudio/LastLightCall");
        familiar = WorldVoice("Familiar shearwater", null, 20, 395);
        familiar.volume = .27f;
        conjunction = WorldVoice("Orbital crossing", "Conjunction", 22, 180);
        release = WorldVoice("Gravity release", "StarRelease", 24, 200);
        // Keep the original grip attack present even on the far side of the caldera.
        signal.spatialBlend = release.spatialBlend = .88f;
        conjunction.volume = .20f;
        air.loop = choir.loop = true;
        air.volume = .18f;
        choir.volume = 0f;
        transfer.volume = .16f;
        // Both stems share a 32-second score. Keep their downbeats aligned while
        // the gravity field controls the mix independently of the music clock.
        double downbeat = AudioSettings.dspTime + .20;
        air.PlayScheduled(downbeat);
        choir.PlayScheduled(downbeat);
        wellVoices = new AudioSource[world.WellCount];
        resonances = new AudioSource[world.WellCount];
        resonating = new bool[world.WellCount];
        answerClips = new AudioClip[world.WellCount];
        for (int i = 0; i < wellVoices.Length; i++)
        {
            var voice = WorldVoice("Orbital voice " + (i + 1), "OrbitalGlass", 8, 80);
            voice.transform.position = world.WellPosition(i);
            voice.pitch = Tuning[i];
            voice.volume = .018f;
            voice.loop = true;
            voice.PlayScheduled(downbeat);
            wellVoices[i] = voice;
            var resonance = WorldVoice(StarNames[i] + " resonator", StarNames[i] + "Resonance", 23, 280);
            resonance.loop = true;
            resonance.volume = 0;
            resonance.spatialBlend = .90f;
            resonances[i] = resonance;
            answerClips[i] = Resources.Load<AudioClip>("FlightAudio/" + StarNames[i] + "Answer");
        }
        foreach (var answer in answers)
            answer.voice = WorldVoice("Singing shearwater", null, 12, 260);
        lastWell = world.ActiveWell;
        nextCall = Time.time + 3f;
    }

    static AudioSource Voice(GameObject owner, string clip)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        if (clip != null) source.clip = Resources.Load<AudioClip>("FlightAudio/" + clip);
        return source;
    }

    AudioSource WorldVoice(string name, string clip, float near, float far)
    {
        var owner = new GameObject(name);
        owner.transform.SetParent(flock.transform, false);
        var source = Voice(owner, clip);
        source.spatialBlend = 1f;
        source.minDistance = near;
        source.maxDistance = far;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        return source;
    }

    void Update()
    {
        if (!flock) return;
        if (recognizedBird >= 0 && familiar.isPlaying) familiar.transform.position = flock.Position(recognizedBird);
        int well = flock.ActiveWell;
        Vector3 centre = flock.WellPosition(well);
        signal.transform.position = centre;
        if (well != lastWell)
        {
            signal.volume = .32f;
            signal.pitch = well == 0 ? 1f : well == 1 ? 1.12246f : 1.49831f;
            signal.Play();
            lastWell = well;
        }
        float closeness = 1f - Mathf.Clamp01(Vector3.Distance(transform.position, centre) / 150f);
        float encounter = flock.Encounter;
        float mix = (.065f + flock.Surge * .18f + encounter * .08f) * (.55f + .45f * closeness);
        choir.volume = Mathf.MoveTowards(choir.volume, mix, Time.deltaTime * .15f);
        PlayOrbits(encounter, well);
        UpdateAnswers();
        PlayBirdsong();
    }

    void PlayBirdsong()
    {
        if (callingBird >= 0 && call.isPlaying) call.transform.position = flock.Position(callingBird);
        if (chorusBird >= 0 && chorusReply.isPlaying) chorusReply.transform.position = flock.Position(chorusBird);
        int voice = sky.Dawn > .34f ? 1 : sky.Dusk > .34f ? -1 : 0;
        if (voice != twilightVoice)
        {
            twilightVoice = voice;
            chorusPending = false;
            if (voice != 0) nextCall = Mathf.Min(nextCall, Time.time + 1.4f);
        }
        if (flock.Gathering || flock.ReleaseWave > 0) return;
        if (chorusPending && Time.time >= chorusDue)
        {
            chorusPending = false;
            chorusReply.transform.position = flock.Position(chorusBird);
            chorusReply.Play();
        }
        if (Time.time < nextCall) return;
        bool night = sky.SunDirection.y < -.3f;
        float interval = voice > 0 ? 4.4f : voice < 0 ? 6.3f : night ? 10.5f : 5.7f;
        nextCall = Time.time + interval + (float)random.NextDouble() * 2.7f;
        int bird = NearbyCaller(-1);
        if (bird < 0) return;
        callingBird = bird;
        call.transform.position = flock.Position(bird);
        call.clip = voice > 0 ? dawnCall : voice < 0 ? duskCall : shearwater;
        call.pitch = .92f + (float)random.NextDouble() * .15f;
        call.volume = voice != 0 ? .23f : night ? .09f : .14f;
        call.Play();
        if (voice == 0) return;
        chorusBird = NearbyCaller(bird);
        if (chorusBird < 0) return;
        chorusReply.clip = call.clip;
        chorusReply.volume = .17f;
        chorusReply.pitch = call.pitch * (voice > 0 ? 1.125f : .89f);
        chorusDue = Time.time + (voice > 0 ? .92f : 1.4f);
        chorusPending = true;
    }

    int NearbyCaller(int partner)
    {
        Vector3 listener = transform.position;
        Vector3 from = partner < 0 ? Vector3.zero : (flock.Position(partner) - listener).normalized;
        int bird = random.Next(flock.Count);
        // Search once per phrase. A prime stride samples different flight groups.
        for (int i = 0; i < flock.Count; ++i, bird = (bird + 73) % flock.Count)
        {
            Vector3 offset = flock.Position(bird) - listener;
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared < 8f * 8f || distanceSquared > 40f * 40f) continue;
            if (partner < 0 || Vector3.Dot(from, offset) < .44f * Mathf.Sqrt(distanceSquared)) return bird;
        }
        return -1;
    }

    void PlayOrbits(float encounter, int active)
    {
        for (int i = 0; i < wellVoices.Length; ++i)
        {
            var voice = wellVoices[i];
            voice.transform.position = flock.WellPosition(i);
            float level = .018f + .05f * encounter + (i == active ? .022f * flock.Surge : 0f);
            float held = flock.Gathering && i == flock.GatherWell ? flock.GatherStrength : 0f;
            voice.pitch = Mathf.MoveTowards(voice.pitch, Tuning[i] * (1f + .24f * held), Time.deltaTime * .8f);
            voice.volume = Mathf.MoveTowards(voice.volume, level + .17f * held, Time.deltaTime * .42f);

            var resonance = resonances[i];
            resonance.transform.position = voice.transform.position;
            float bloom = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .95f, held));
            float proximity = 1f - Mathf.Clamp01(Vector3.Distance(transform.position, resonance.transform.position) / 100f);
            // At a close orbital crossing the same voices briefly surface in the open air.
            float crossing = flock.Gathering ? 0 : .037f * proximity * Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp(.60f, .95f, encounter));
            float target = .245f * bloom + crossing;
            resonance.volume = Mathf.MoveTowards(resonance.volume, target, Time.deltaTime * .38f);
            bool audible = resonance.volume > .0005f;
            if (resonating[i] != audible)
            {
                resonating[i] = audible;
                if (audible) resonance.Play();
                else resonance.Stop();
            }
        }

        if (encounter < .38f) inEncounter = false;
        if (inEncounter || encounter < .80f) return;
        inEncounter = true;
        int first = 0, second = 1;
        float closest = float.PositiveInfinity;
        for (int i = 0; i < wellVoices.Length; ++i)
        for (int j = i + 1; j < wellVoices.Length; ++j)
        {
            float distance = (flock.WellPosition(i) - flock.WellPosition(j)).sqrMagnitude;
            if (distance >= closest) continue;
            closest = distance;
            first = i;
            second = j;
        }
        conjunction.transform.position = .5f * (flock.WellPosition(first) + flock.WellPosition(second));
        conjunction.Play();
        Debug.Log($"Skyborne orbital encounter | wells {first + 1} and {second + 1}");
    }

    public void Transfer() => transfer.Play();

    public void Recognize(int bird)
    {
        recognizedBird = bird;
        familiar.transform.position = flock.Position(bird);
        familiar.PlayOneShot(dawnCall ? dawnCall : shearwater);
    }

    public void ScoutCall(int bird, int well)
    {
        recognizedBird = bird;
        familiar.Stop();
        familiar.transform.position = flock.Position(bird);
        familiar.PlayOneShot(answerClips[well]);
    }

    public void Gather(int well)
    {
        chorusPending = false;
        CancelAnswers();
        lastWell = well;
        signal.transform.position = flock.WellPosition(well);
        signal.pitch = .85f + .10f * well;
        signal.volume = .22f;
        signal.Play();
    }

    public void Release(int well, float strength)
    {
        signal.Stop();
        release.transform.position = flock.ReleaseOrigin;
        release.volume = .19f + .11f * strength;
        release.pitch = .94f + .09f * well;
        release.Play();
        CancelAnswers();
        if (flock.RespondingCount == 0) return;
        int first = FindSinger(-1);
        if (first < 0) return;
        QueueAnswer(0, first, well, strength);
        if (strength < .60f) return;
        int second = FindSinger(first);
        if (second >= 0) QueueAnswer(1, second, well, strength);
    }

    int FindSinger(int first)
    {
        Vector3 listener = transform.position;
        Vector3 firstDirection = first < 0 ? Vector3.zero : (flock.Position(first) - listener).normalized;
        float firstRadius = first < 0 ? 0 : Vector3.Distance(flock.Position(first), flock.ReleaseOrigin);
        int best = -1;
        float lowest = float.MaxValue;
        // Query once at release. Prefer a mid-distance first bird, then one in a
        // different direction so the second call carries through the valley.
        for (int i = 0; i < flock.Count; ++i)
        {
            if (i == first || !flock.IsReleaseParticipant(i)) continue;
            Vector3 offset = flock.Position(i) - listener;
            float distance = offset.magnitude;
            if (distance < 8f) continue;
            Vector3 direction = offset / distance;
            float score = Mathf.Abs(distance - (first < 0 ? 30f : 43f));
            float radius = Vector3.Distance(flock.Position(i), flock.ReleaseOrigin);
            score += 23f * Mathf.Max(0, .65f - Vector3.Dot(transform.forward, direction));
            if (first < 0) score += .65f * Mathf.Abs(radius - .45f * flock.ReleaseRadius);
            else score += 44f * Mathf.Max(0, .48f + Vector3.Dot(firstDirection, direction)) +
                          1.4f * Mathf.Max(0f, firstRadius + 17f - radius);
            if (score >= lowest) continue;
            lowest = score;
            best = i;
        }
        return best;
    }

    void QueueAnswer(int index, int bird, int well, float strength)
    {
        var answer = answers[index];
        answer.bird = bird;
        answer.well = well;
        answer.pending = true;
        answer.voice.clip = answerClips[well];
        answer.voice.pitch = index == 0 ? 1f : .75f;
        answer.voice.volume = (.17f + .13f * strength) * (index == 0 ? 1f : .82f);
    }

    void UpdateAnswers()
    {
        for (int i = 0; i < answers.Length; ++i)
        {
            var answer = answers[i];
            if (answer.bird < 0) continue;
            answer.voice.transform.position = flock.Position(answer.bird);
            if (answer.pending)
            {
                if (!flock.IsReleaseParticipant(answer.bird))
                {
                    answer.pending = false;
                    answer.bird = -1;
                    continue;
                }
                if (flock.TimeSinceWaveHit(answer.bird) < .10f || Time.time < nextAnswerAllowed ||
                    (i == 1 && answers[0].pending)) continue;
                answer.pending = false;
                answer.voice.Play();
                nextAnswerAllowed = Time.time + .8f;
                ReplyStarted?.Invoke(answer.bird, answer.well);
            }
            else if (!answer.voice.isPlaying) answer.bird = -1;
        }
    }

    void CancelAnswers()
    {
        foreach (var answer in answers)
        {
            answer.pending = false;
            answer.bird = -1;
            if (answer.voice) answer.voice.Stop();
        }
    }

    internal void InterruptGesture()
    {
        chorusPending = false;
        CancelAnswers();
        if (signal) signal.Stop();
        if (release) release.Stop();
        if (resonances == null) return;
        for (int i = 0; i < resonances.Length; ++i)
        {
            var voice = resonances[i];
            voice.volume = 0;
            voice.Stop();
            resonating[i] = false;
        }
    }

    void OnApplicationPause(bool paused) { if (paused) InterruptGesture(); }
    void OnApplicationFocus(bool focused) { if (!focused) InterruptGesture(); }
    void OnDisable() => InterruptGesture();
}
