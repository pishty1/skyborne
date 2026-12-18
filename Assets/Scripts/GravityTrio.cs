using UnityEngine;

// Fixed-step, softened three-body motion. A shallow restoring field represents the
// caldera and keeps an energetic flyby from ejecting a well from the playable world.
internal sealed class GravityTrio
{
    internal const int Count = 3;
    static readonly Vector3 Centre = new(0, 25, 33);
    static readonly float[] RestHeights = { 20, 27, 24 };
    static readonly float[] Mass = { 1.12f, .86f, 1.03f };
    internal readonly Vector3[] Positions = {
        new(-22, 20, 19), new(26, 24, 19), new(5, 31, 63)
    };
    internal readonly Vector3[] Previous = new Vector3[Count];
    internal readonly Vector3[] Velocities = {
        new(2.55f, .17f, .42f), new(-1.85f, .14f, 1.44f), new(-.93f, -.27f, -1.66f)
    };
    readonly Vector3[] acceleration = new Vector3[Count];
    readonly float[] fieldMass = new float[Count];
    internal float Encounter { get; private set; }

    internal GravityTrio()
    {
        for (int i = 0; i < Count; ++i)
        {
            fieldMass[i] = Mass[i];
            Previous[i] = Positions[i];
        }
        CalculateForces();
    }

    internal void Advance(float dt, int active, float surge)
    {
        // Kick-drift-kick keeps curved trajectories stable at this fixed step,
        // including the turn from a fast flyby of the two heavier wells.
        for (int i = 0; i < Count; ++i)
        {
            Previous[i] = Positions[i];
            fieldMass[i] += (Mass[i] * (1f + (i == active ? .45f * surge : 0)) - fieldMass[i]) * (dt * .80f);
            Velocities[i] += acceleration[i] * (.5f * dt);
            Positions[i] += Velocities[i] * dt;
        }
        CalculateForces();
        for (int i = 0; i < Count; ++i) Velocities[i] += acceleration[i] * (.5f * dt);
    }

    void CalculateForces()
    {
        float nearestSquared = float.PositiveInfinity;
        for (int i = 0; i < Count; ++i)
        {
            Vector3 p = Positions[i];
            Vector3 radial = new(p.x - Centre.x, 0, p.z - Centre.z);
            float r = radial.magnitude;
            acceleration[i] = radial * (-.003f - .30f * Mathf.Max(0, r - 35f) / Mathf.Max(1, r));
            acceleration[i].y = (RestHeights[i] - p.y) * .057f + (Mathf.Clamp(p.y, 16, 39) - p.y) * .40f;
            float speed = Velocities[i].magnitude;
            if (speed > 7.5f) acceleration[i] -= Velocities[i] * ((speed - 7.5f) * .3f / speed);
        }
        for (int i = 0; i < Count - 1; ++i)
        for (int j = i + 1; j < Count; ++j)
        {
            Vector3 delta = Positions[j] - Positions[i];
            float d2 = delta.sqrMagnitude;
            nearestSquared = Mathf.Min(nearestSquared, d2);
            float d = Mathf.Sqrt(d2), soft = d2 + 81f;
            // Short-range core pressure makes even an almost head-on encounter
            // a swing around solid crystal. Each pair feels the other's changing mass.
            float coefficient = 235f / (soft * Mathf.Sqrt(soft)) - 1.32f * Mathf.Max(0, 15f - d) / Mathf.Max(.1f, d);
            acceleration[i] += delta * (coefficient * fieldMass[j]);
            acceleration[j] -= delta * (coefficient * fieldMass[i]);
        }
        Encounter = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(29, 11, Mathf.Sqrt(nearestSquared)));
    }
}
