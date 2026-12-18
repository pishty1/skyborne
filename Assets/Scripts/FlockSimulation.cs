using System;
using UnityEngine;

// All positions are in metres. The simulation keeps every bird live, including the
// ones behind the rider. Rendering distance never changes the forces on a bird.
internal sealed class FlockSimulation
{
    internal const int Count = 1000;
    internal const float Step = 1f / 30f;
    const float WaveSpeed = 30f;
    const float PhaseDuration = 32f;
    const float CellWidth = 13f;
    const float ValleyCentreZ = 27f, FlightRadius = 155f;
    const int CellsX = 30, CellsY = 12, CellsZ = 30;
    const int Row = CellsX, Slab = CellsX * CellsY;
    internal const int WellCount = GravityTrio.Count;
    readonly GravityTrio trio = new();
    static readonly Vector3[] thermalBases = { new(-93, 10, 23), new(64, 10, 108), new(64, 10, -58) };
    static readonly float[] thermalRadii = { 28, 34, 26 };
    enum Flight { Skimmer, Soarer, Migrant, Orbiter }
    readonly Flight[] flights = new Flight[Count];
    internal BirdMarks Marks(int bird) => new(Sizes[bird], (int)flights[bird]);
    readonly Vector3[] home = new Vector3[Count];
    readonly Vector3[] migrationAxis = new Vector3[Count];
    readonly float[] crossingLeg = new float[Count];
    readonly int[] streams = new int[Count], thermal = new int[Count];
    readonly float[] releaseParticipation = new float[Count];
    readonly float[] waveArrival = new float[Count];
    internal int ThermalCount => thermalBases.Length;
    internal Vector3 ThermalPosition(int index) => thermalBases[index];
    internal float ThermalRadius(int index) => thermalRadii[index];
    internal readonly Vector3[] Positions = new Vector3[Count];
    internal readonly Vector3[] Previous = new Vector3[Count];
    internal readonly Vector3[] Velocities = new Vector3[Count];
    internal readonly Vector3[] PreviousVelocities = new Vector3[Count];
    internal readonly float[] Banks = new float[Count];
    internal readonly float[] PreviousBanks = new float[Count];
    internal readonly float[] Sizes = new float[Count];

    readonly int[] heads = new int[CellsX * CellsY * CellsZ], next = new int[Count], cells = new int[Count];
    readonly Vector3[] steering = new Vector3[Count];
    readonly float[] airspeeds = new float[Count], radii = new float[Count], heights = new float[Count];
    readonly float[] senses = new float[Count], phases = new float[Count];
    readonly float[] lateralAcceleration = new float[Count];
    internal bool Gathering { get; private set; }
    internal int GatherWell { get; private set; } = -1;
    internal float GatherStrength { get; private set; }
    internal float ReleaseWave { get; private set; }
    internal float ReleaseRadius { get; private set; }
    internal Vector3 ReleaseOrigin { get; private set; }
    internal float ReleaseTime { get; private set; }
    internal int RespondingCount { get; private set; }
    float releaseInitial;
    float GatherReach => 48f + 13f * GatherStrength;
    internal bool IsReleaseParticipant(int index) => ReleaseWave > 0 && releaseParticipation[index] > 0f;
    internal static float WaveFront(float age) => 2.4f + WaveSpeed * age;
    internal float TimeSinceArrival(int bird, float time) =>
        IsReleaseParticipant(bird) && waveArrival[bird] >= 0 ? time - waveArrival[bird] : -1f;

    internal float WingResponse(int bird, float time)
    {
        float age = TimeSinceArrival(bird, time);
        if (age <= 0 || age >= 1.45f) return 0;
        float glow = Mathf.SmoothStep(0, 1, age / .20f) *
            (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.37f, 1.45f, age)));
        return glow * releaseParticipation[bird] * (.56f + .44f * releaseInitial);
    }
    int rider = -1;
    internal const float MaxGlideSpeed = 1.4f;
    internal int Rider => rider;
    internal bool Gliding { get; private set; }
    internal float GlideSpeed { get; private set; }
    internal Vector3 RiderHeading { get; private set; } = Vector3.forward;
    Vector3 glideDirection;
    float elapsed, phaseTime = PhaseDuration * .10f;
    int tick;

    internal int ActiveWell { get; private set; }
    internal float PhaseProgress => phaseTime / PhaseDuration;
    internal float Surge { get; private set; }
    internal float Encounter => trio.Encounter;
    internal Vector3 WellPosition(int index) => trio.Positions[index];
    internal Vector3 PreviousWellPosition(int index) => trio.Previous[index];
    internal Vector3 WellVelocity(int index) => trio.Velocities[index];
    internal void SetRider(int index)
    {
        if (rider >= 0)
        {
            // A hovering bird needs a real forward vector to rejoin its flight.
            PreviousVelocities[rider] = Velocities[rider] = RiderHeading * Mathf.Max(1.2f, GlideSpeed);
        }
        rider = index;
        Gliding = false;
        GlideSpeed = 0;
        if (rider < 0) return;
        RiderHeading = Vector3.ProjectOnPlane(Velocities[rider], Vector3.up).normalized;
        if (RiderHeading.sqrMagnitude < .5f) RiderHeading = Vector3.forward;
        HoldRider(Positions[rider]);
        Banks[rider] = PreviousBanks[rider] = lateralAcceleration[rider] = 0;
    }

    internal void BeginGlide(Vector3 direction)
    {
        if (rider < 0 || Gliding) return;
        glideDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
        Gliding = glideDirection.sqrMagnitude > .5f;
    }

    internal void HoldRider(Vector3 anchor)
    {
        Gliding = false;
        GlideSpeed = 0;
        Previous[rider] = Positions[rider] = anchor;
        Velocities[rider] = PreviousVelocities[rider] = Vector3.zero;
    }

    void AdvanceGlide(Vector3 position)
    {
        if (!Gliding) return;
        // Slow to a stop at the rim or an approaching landmark. Looking
        // around, star gravity and banking never steer the borrowed view.
        Vector3 radial = new(position.x, 0, position.z - ValleyCentreZ);
        float room = Vector3.Dot(radial, glideDirection) > 0 ? FlightRadius - 1f - radial.magnitude : 10f;
        for (int i = 0; i <= WellCount; i++)
        {
            bool ledge = i == WellCount;
            Vector3 obstacle = (ledge ? new Vector3(-7,26,-70) : trio.Positions[i]) - position;
            if (Vector3.Dot(obstacle, glideDirection) > 0)
                room = Mathf.Min(room, obstacle.magnitude - (ledge ? 19f : 15f));
        }
        float speedLimit = MaxGlideSpeed * Mathf.SmoothStep(0, 1, Mathf.Clamp01(room / 3f));
        GlideSpeed = Mathf.Min(speedLimit, GlideSpeed + .75f * Step);
        Velocities[rider] = glideDirection * GlideSpeed;
        Positions[rider] = position + Velocities[rider] * Step;
        float yaw = Vector3.SignedAngle(RiderHeading, glideDirection, Vector3.up);
        RiderHeading = Quaternion.AngleAxis(Mathf.Clamp(yaw, -23f * Step, 23f * Step), Vector3.up) * RiderHeading;
    }

    internal FlockSimulation()
    {
        var random = new System.Random(8317);
        for (int i = 0; i < Count; ++i)
        {
            // Small flights share a route but have their own lanes, pace and turning radius.
            int group = i / 10;
            Flight flight = flights[i] = (Flight)(group % 4);
            streams[i] = group / 4 % WellCount;
            thermal[i] = (group / 4 + i % 3) % ThermalCount;
            float sense = senses[i] = (group / 3 % 2 == 0) ? 1f : -1f;
            phases[i] = Jitter(random, 3.14f);
            crossingLeg[i] = (group / 4 % 2 == 0) ? 1f : -1f;
            float bearing = group * 2.39996f;
            Vector3 axis = migrationAxis[i] = new Vector3(Mathf.Cos(bearing), 0, Mathf.Sin(bearing));
            Vector3 cross = new(-axis.z, 0, axis.x);
            // Each flight owns a different part of the valley. Crossing flights
            // pass on parallel tracks at different offsets from the gravity stars.
            float homeRadius = 38f + (group * 31 % 83);
            home[i] = new Vector3(0, 0, ValleyCentreZ) + axis * homeRadius +
                cross * Jitter(random, 11f) + axis * Jitter(random, 9f);
            radii[i] = flight == Flight.Orbiter ? 44f + group % 51 + Jitter(random, 10f) :
                26f + group % 29 + Jitter(random, 8f);
            heights[i] = flight switch {
                Flight.Skimmer => 19f + group % 24 + Jitter(random, 6),
                Flight.Soarer => 53f + group % 31 + Jitter(random, 7),
                Flight.Migrant => 53f + group % 36 + Jitter(random, 7),
                _ => 25f + group % 48 + Jitter(random, 8)
            };
            airspeeds[i] = flight switch {
                Flight.Skimmer => 9.1f + Jitter(random, 1.6f),
                Flight.Soarer => 5.8f + Jitter(random, 1.15f),
                Flight.Migrant => 11f + Jitter(random, 1.7f),
                _ => 7.5f + Jitter(random, 1.35f)
            };
            Sizes[i] = .88f + (float)random.NextDouble() * .25f;
            Vector3 initial, heading;
            if (i < 6)
            {
                int row = (i - 1) / 2;
                initial = i == 0 ? new Vector3(0, 18, -40) :
                    new Vector3((i % 2 == 0 ? 1 : -1) * (14f + row * 2.2f), 20f + row * 4.4f, -24f + row * 13f);
                Vector3 opening = trio.Positions[0] - initial;
                heading = new Vector3(opening.x, 0, opening.z).normalized;
            }
            else
            {
                float angle = group * 2.39996f + Jitter(random, .35f);
                heading = new Vector3(-Mathf.Sin(angle) * sense, Jitter(random, .1f), Mathf.Cos(angle) * sense).normalized;
                // Uniform area per flight, with centres offset in azimuth.
                float area = ((group * 37 % 100) + .5f) * .01f;
                float spawnRadius = 144f * Mathf.Sqrt(.025f + .975f * area);
                Vector3 formation = new(spawnRadius * Mathf.Cos(bearing),
                    flight == Flight.Soarer ? 47f + 23f * Mathf.Sin(bearing) : heights[i],
                    ValleyCentreZ + spawnRadius * Mathf.Sin(bearing));
                int attempts = 0;
                do
                {
                    // Expand the search where two formations cross. Never stack birds above the ceiling.
                    float width = Mathf.Min(42f, 19f + attempts++ * .9f);
                    initial = new Vector3(formation.x + Jitter(random, width),
                        Mathf.Clamp(formation.y + Jitter(random, width * .55f), 13, 96),
                        formation.z + Jitter(random, width));
                } while (HasSpawnNeighbor(initial, i));
                Vector3 radial = new(initial.x, 0, initial.z - ValleyCentreZ);
                if (radial.sqrMagnitude > 104f * 104f && Vector3.Dot(radial, heading) > 0)
                    heading = (new Vector3(radial.z, 0, -radial.x) * sense - radial * .27f).normalized;
            }
            Positions[i] = Previous[i] = initial;
            Velocities[i] = PreviousVelocities[i] = heading * (i == 0 ? 5.6f : airspeeds[i]);
        }
    }

    bool HasSpawnNeighbor(Vector3 position, int count)
    {
        float z = position.z - ValleyCentreZ;
        if (position.x * position.x + z * z > FlightRadius * FlightRadius) return true;
        if ((position - new Vector3(-7f, 26f, -70f)).sqrMagnitude < 26f * 26f) return true;
        if ((position - Positions[0]).sqrMagnitude < 21f * 21f) return true;
        for (int w = 0; w < WellCount; ++w)
            if ((position - trio.Positions[w]).sqrMagnitude < 18f * 18f) return true;
        for (int j = 0; j < count; ++j)
            if ((position - Positions[j]).sqrMagnitude < 8.8f * 8.8f) return true;
        return false;
    }

    internal bool BeginGather(int well)
    {
        if (Gathering || well < 0 || well >= WellCount) return false;
        GatherWell = ActiveWell = well;
        Gathering = true;
        GatherStrength = ReleaseWave = 0;
        phaseTime = 0;
        return true;
    }

    internal bool EndGather()
    {
        if (!Gathering) return false;
        Gathering = false;
        ReleaseTime = 0;
        ReleaseOrigin = WellPosition(GatherWell);
        ReleaseRadius = GatherReach;
        ReleaseWave = releaseInitial = Mathf.Max(.22f, GatherStrength);
        RespondingCount = 0;
        for (int i = 0; i < Count; ++i)
        {
            releaseParticipation[i] = ReachWeight((Positions[i] - ReleaseOrigin).magnitude, ReleaseRadius);
            waveArrival[i] = -1f;
            if (releaseParticipation[i] > 0) ++RespondingCount;
        }
        return true;
    }

    internal void CancelGather()
    {
        Gathering = false;
        GatherStrength = ReleaseWave = releaseInitial = 0f;
        RespondingCount = 0;
    }

    static float ReachWeight(float distance, float reach) => Mathf.Clamp01((reach - distance) / 9f);

    static float Jitter(System.Random random, float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;

    void AdvanceWell(float startPhase)
    {
        ActiveWell = (ActiveWell + 1) % WellCount;
        phaseTime = startPhase * PhaseDuration;
        UpdateSurge();
    }

    void UpdateSurge()
    {
        float t = PhaseProgress;
        Surge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.16f, .42f, t)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, .76f, t)));
    }

    internal void Advance()
    {
        elapsed += Step;
        phaseTime += Step;
        if (Gathering || ReleaseWave > 0) phaseTime = Mathf.Min(phaseTime, PhaseDuration * .42f);
        else if (phaseTime >= PhaseDuration) AdvanceWell(0);
        UpdateSurge();
        GatherStrength = Mathf.MoveTowards(GatherStrength, Gathering ? 1 : 0, Step * (Gathering ? .44f : .53f));
        if (!Gathering && ReleaseWave > 0)
        {
            ReleaseTime += Step;
            ReleaseWave = releaseInitial * (1f - Mathf.SmoothStep(0, 1, ReleaseTime / 5.5f));
        }
        trio.Advance(Step, ActiveWell, Surge + 2.5f * GatherStrength);
        RespondingCount = 0;
        Array.Clear(heads, 0, heads.Length);
        float front = WaveFront(ReleaseTime);
        float frontSquared = front * front;
        for (int i = 0; i < Count; ++i)
        {
            Vector3 p = Positions[i];
            if (Gathering && (p - WellPosition(GatherWell)).sqrMagnitude < GatherReach * GatherReach)
                ++RespondingCount;
            else if (IsReleaseParticipant(i))
            {
                ++RespondingCount;
                if (waveArrival[i] < 0 && (p - ReleaseOrigin).sqrMagnitude <= frontSquared)
                    waveArrival[i] = ReleaseTime;
            }
            int x = Mathf.Clamp((int)((p.x + 195f) / CellWidth), 1, CellsX - 2);
            int y = Mathf.Clamp((int)((p.y + 26f) / CellWidth), 1, CellsY - 2);
            int z = Mathf.Clamp((int)((p.z + 168f) / CellWidth), 1, CellsZ - 2);
            int cell = x + y * Row + z * Slab;
            cells[i] = cell;
            next[i] = heads[cell];
            heads[cell] = i + 1; // Zero terminates each cell's linked list.
        }

        // All birds integrate at 30 Hz. Alternating halves refresh their local
        // steering at 15 Hz, from the same pre-integration position/velocity snapshot.
        for (int i = tick & 1; i < Count; i += 2)
            if (i != rider) steering[i] = Steer(i);
        ++tick;
        for (int i = 0; i < Count; ++i)
        {
            Vector3 v = Velocities[i], p = Positions[i];
            Previous[i] = p; PreviousVelocities[i] = v; PreviousBanks[i] = Banks[i];
            if (i == rider)
            {
                AdvanceGlide(p);
                continue;
            }
            Vector3 fwd = new Vector3(v.x, 0, v.z).normalized;
            Vector3 side = new Vector3(fwd.z, 0, -fwd.x);
            float desiredTurn = Mathf.Clamp(Vector3.Dot(steering[i], side), -5.1f, 5.1f);
            float turn = lateralAcceleration[i] = Mathf.MoveTowards(lateralAcceleration[i], desiredTurn, Step * 15f);
            float targetSpeed = airspeeds[i] + Surge * .55f + Encounter * .45f;
            float speed = Mathf.MoveTowards(v.magnitude, targetSpeed, Step * .92f);
            float climbLimit = .32f * speed;
            float climb = Mathf.Clamp(v.y + Mathf.Clamp(steering[i].y, -3.8f, 3.8f) * Step, -climbLimit, climbLimit);
            float planar = Mathf.Sqrt(speed * speed - climb * climb);
            v = (fwd * planar + side * (turn * Step)).normalized * planar + Vector3.up * climb;
            Velocities[i] = v;
            Positions[i] = p + v * Step;
            Banks[i] += (Mathf.Clamp(-turn * 5.8f, -28, 28) - Banks[i]) * (Step * 3.2f);
        }
    }

    Vector3 RouteForce(int i, Vector3 p, Vector3 v)
    {
        Flight flight = flights[i];
        Vector3 centre = home[i];
        float radius = radii[i], stretch = 1f, height = heights[i];
        float lift = 0;
        float wave = Mathf.Sin(p.x * .045f + p.z * .033f + phases[i] - elapsed * .16f);
        switch (flight)
        {
            case Flight.Skimmer:
                stretch = .57f;
                break;
            case Flight.Migrant:
                // Follow a broad chord past a star, then cross on the return leg.
                // Each small flight has a different bearing and lateral offset.
                Vector3 line = migrationAxis[i];
                Vector3 cross = new(line.z, 0, -line.x);
                Vector3 well = WellPosition(streams[i]);
                Vector3 waypoint = new Vector3(well.x * .35f, 0, 26f + (well.z - 26f) * .35f) +
                    line * (crossingLeg[i] * (88f + radii[i] * .70f)) +
                    cross * (((i / 10 * 13 % 103) - 51f) + phases[i] * 3.5f);
                Vector3 course = new(waypoint.x - p.x, 0, waypoint.z - p.z);
                if (course.sqrMagnitude < 19f * 19f) crossingLeg[i] = -crossingLeg[i];
                Vector3 crossForce = (course.normalized * airspeeds[i] - v) * .88f;
                crossForce.y = (height + 7f * wave - p.y) * .39f - v.y * 1.2f;
                return crossForce;
            case Flight.Orbiter:
                centre = Vector3.Lerp(centre, WellPosition(streams[i]), .62f);
                radius += 5f * Encounter;
                break;
            case Flight.Soarer:
                int t = thermal[i];
                Vector3 column = thermalBases[t];
                float dx = p.x - column.x, dz = p.z - column.z;
                float horizontal = Mathf.Sqrt(dx * dx + dz * dz);
                if (horizontal < thermalRadii[t] && p.y > height)
                    thermal[i] = (t + (senses[i] > 0 ? 1 : 2)) % ThermalCount;
                centre = column;
                radius = thermalRadii[t] * (.35f + .036f * (i % 10));
                // Outside the updraft, glide down toward the next column. The lift
                // takes over progressively inside the column, until the bird crests.
                float inColumn = Mathf.Clamp01((thermalRadii[t] + 3f - horizontal) / 7f);
                float descent = Mathf.Clamp((19f + phases[i] - p.y) * .13f, -1.8f, .8f);
                lift = Mathf.Lerp(descent, 2.25f + .22f * phases[i], inColumn);
                break;
        }
        Vector3 inward = new(centre.x - p.x, 0, (centre.z - p.z) / stretch);
        float distance = inward.magnitude;
        inward /= Mathf.Max(.1f, distance);
        Vector3 tangent = new(inward.z, 0, -inward.x * stretch);
        // Cross-country flights enter along a chord; orbiters sweep around the well.
        float ingress = flight == Flight.Soarer ? .75f : .36f;
        Vector3 desired = tangent.normalized * (airspeeds[i] * senses[i]) +
            new Vector3(inward.x, 0, inward.z * stretch) * Mathf.Clamp((distance - radius) * ingress, -9, 18);
        Vector3 force = (desired - v) * .90f;
        force.y = flight == Flight.Soarer ? (lift - v.y) * 1.45f :
            (height + 3f * wave - p.y) * .39f - v.y * 1.2f;
        return force;
    }

    Vector3 Steer(int i)
    {
        Vector3 p = Positions[i], v = Velocities[i];
        Vector3 separate = Vector3.zero, match = Vector3.zero, gather = Vector3.zero;
        float weight = 0;
        for (int dz = -1; dz <= 1; ++dz)
        for (int dy = -1; dy <= 1; ++dy)
        {
            int row = cells[i] + dz * Slab + dy * Row;
            for (int dx = -1; dx <= 1; ++dx)
            for (int link = heads[row + dx]; link != 0; link = next[link - 1])
            {
                int j = link - 1;
                if (i == j) continue;
                Vector3 gap = Positions[j] - p;
                float d2 = gap.sqrMagnitude;
                if (d2 >= CellWidth * CellWidth || d2 < .000001f) continue;
                float d = Mathf.Sqrt(d2);
                Vector3 dv = Velocities[j] - v;
                float w = 1 - d2 / (CellWidth * CellWidth);
                // Crossing flights avoid one another, but align mainly with birds moving alongside them.
                float same = flights[j] == flights[i] && senses[j] == senses[i] ? w : w * .045f;
                weight += same;
                match += dv * same;
                gather += gap * same;
                float clearance = j == rider ? 13f : 11.7f;
                if (d < clearance) separate -= gap * ((clearance - d) / (clearance * d));
                float closing = -Vector3.Dot(gap, dv);
                if (closing > 0)
                {
                    Vector3 predicted = gap + dv * Mathf.Min(1.15f, closing / Mathf.Max(.1f, dv.sqrMagnitude));
                    float near2 = predicted.sqrMagnitude;
                    if (near2 < 4.25f * 4.25f && near2 > .0001f)
                        separate -= predicted * (1f / Mathf.Sqrt(near2) - 1f / 4.25f);
                }
            }
        }

        Vector3 force = RouteForce(i, p, v);
        if (Gathering || IsReleaseParticipant(i))
        {
            Vector3 delta = (Gathering ? WellPosition(GatherWell) : ReleaseOrigin) - p;
            Vector3 inward = new Vector3(delta.x, 0, delta.z).normalized;
            Vector3 across = new Vector3(inward.z, 0, -inward.x) * senses[i];
            // Keep each bird in its open lane until the wave overtakes it.
            float orbit = 21f + (i / 10 * 7 % 18) + (i % 5) * 1.2f;
            float horizontal = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
            Vector3 desired = inward * Mathf.Clamp((horizontal - orbit) * .84f, -9, 12) + across * 5.1f;
            float laneHeight = 1.5f + (i / 10 * 13 % 29) + phases[i] * .9f;
            desired.y = Mathf.Clamp((delta.y + laneHeight) * .23f, -2.6f, 2.6f);
            float strength;
            if (Gathering)
            {
                desired += WellVelocity(GatherWell);
                strength = GatherStrength * ReachWeight(delta.magnitude, GatherReach);
            }
            else
            {
                float age = TimeSinceArrival(i, ReleaseTime);
                strength = releaseInitial * releaseParticipation[i];
                if (age >= 0)
                {
                    Vector3 exit = GatherWell switch {
                        0 => -inward * 15f + across * 3.5f,
                        1 => -inward * 10f + across * 5f + Vector3.up * 5.8f,
                        _ => -inward * 7f + across * 14f + Vector3.up * (2.4f * senses[i])
                    };
                    desired = Vector3.LerpUnclamped(desired, exit, Mathf.SmoothStep(0, 1, age / .32f));
                    strength *= 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.80f, 2.35f, age));
                }
            }
            force = Vector3.Lerp(force, (desired - v) * 1.7f, strength);
        }
        force += separate * 20f;
        if (weight > .001f) force += (match * .32f + gather * .048f) / weight;

        for (int w = 0; w < WellCount; ++w)
        {
            Vector3 toWell = trio.Positions[w] - p;
            float d2 = toWell.sqrMagnitude, softened = d2 + 145f;
            float mass = w == ActiveWell ? 690f + 1500f * Surge + 1950f * GatherStrength : 310f;
            force += toWell * (mass / (softened * Mathf.Sqrt(softened)));
            // The cores have a solid silhouette. Closest-approach prediction starts
            // a turn before a rider on a fast glider could reach the crystal.
            if (d2 < 44f * 44f)
            {
                Vector3 relative = v - trio.Velocities[w];
                float closest = Mathf.Clamp(Vector3.Dot(toWell, relative) / Mathf.Max(.01f, relative.sqrMagnitude), 0, 3.6f);
                Vector3 miss = relative * closest - toWell;
                float clearance = miss.magnitude;
                const float margin = 17.5f;
                if (clearance < margin) force += miss * ((margin - clearance) * 2.2f / Mathf.Max(.2f, clearance));
                if (d2 < 18f * 18f)
                {
                    float distance = Mathf.Sqrt(d2);
                    force -= toWell * ((18f - distance) * 1.75f / Mathf.Max(.2f, distance));
                }
            }
        }
        // The stone overlook sits inside the expanded valley. Choose a side
        // before reaching the slab or the spectator, including head-on passes.
        Vector3 fromPerch = p - new Vector3(-7, 26, -70);
        if (fromPerch.sqrMagnitude < 58f * 58f)
        {
            float t = Mathf.Clamp(-Vector3.Dot(fromPerch, v) / Mathf.Max(.1f, v.sqrMagnitude), 0, 5.5f);
            Vector3 pass = fromPerch + v * t;
            float miss = pass.magnitude;
            if (miss < 26f)
            {
                Vector3 side = new Vector3(v.z, 0, -v.x).normalized;
                float turn = Vector3.Dot(pass, side) >= 0 ? 1f : -1f;
                Vector3 avert = pass * (21f / Mathf.Max(.3f, miss)) + side * (turn * 9f);
                force = Vector3.Lerp(force, avert, Mathf.Clamp01((26f - miss) * .11f));
            }
        }
        // A head-on approach can cross the entire local flocking grid in a second.
        // Incoming birds yield early around the seat, so the rider needn't dodge.
        if (rider >= 0 && i != rider)
        {
            Vector3 away = p - (Positions[rider] + Vector3.up * .58f);
            if (away.sqrMagnitude < 55f * 55f)
            {
                Vector3 relative = v - Velocities[rider];
                float time = Mathf.Clamp(-Vector3.Dot(away, relative) / Mathf.Max(.01f, relative.sqrMagnitude), 0, 4.6f);
                Vector3 passing = away + relative * time;
                float miss = passing.magnitude;
                if (miss < 17f)
                {
                    Vector3 side = new Vector3(v.z, 0, -v.x).normalized;
                    float direction = Vector3.Dot(passing, side) >= 0 ? 1f : -1f;
                    Vector3 avert = passing * (18f / Mathf.Max(.25f, miss)) + side * (direction * 5f);
                    force = Vector3.Lerp(force, avert, Mathf.Clamp01((17f - miss) * .15f));
                }
            }
        }
        // A constant-speed glider needs a real turn to clear a wall. A direct
        // restoring force disappears when it points exactly against the nose.
        const float turnCap = 5.1f;
        float planar = Mathf.Sqrt(v.x * v.x + v.z * v.z);
        Vector3 sideAxis = new Vector3(v.z, 0, -v.x) / Mathf.Max(.1f, planar);
        Vector3 radial = new(p.x, 0, p.z - ValleyCentreZ);
        if (Vector3.Dot(radial, v) > 0)
        {
            // Pick the turn circle closer to the centre. Its outermost point
            // bounds the rest of the arc, including a nearly head-on approach.
            float sense = Vector3.Dot(sideAxis, radial) > 0 ? -1f : 1f;
            float turningRadius = planar * planar / turnCap;
            float arcLimit = (radial + sideAxis * (sense * turningRadius)).magnitude + turningRadius;
            float risk = Mathf.Clamp01((arcLimit - FlightRadius + 10f) / 6f);
            force += sideAxis * ((sense * turnCap - Vector3.Dot(force, sideAxis)) * risk);
        }
        float futureHeight = p.y + v.y * 2.1f;
        if (futureHeight < 14f) force.y = Mathf.Lerp(force.y, 4.5f, (14f - futureHeight) * .42f);
        else if (futureHeight > 96f) force.y = Mathf.Lerp(force.y, -4.5f, (futureHeight - 96f) * .42f);
        return force;
    }
}
