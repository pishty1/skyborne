using UnityEngine;

/// <summary>Artist-placed actors, interactive parts and viewpoints of the Spindle Quay opening.</summary>
[DisallowMultipleComponent]
public sealed class ArrivalLayout : MonoBehaviour
{
    [Header("Inbound passenger ferry")]
    public Transform ferry;
    public Transform ferryEye;
    public Transform portGate;
    public Transform starboardGate;

    [Header("Waiting at the first crossing")]
    public Transform company;
    public Transform passenger;
    public Transform shearwater;
    public Transform carrier;
    public Transform leftShin;
    public Transform rightShin;

    [Header("Rear cabin window")]
    public Transform shoulder;
    public Transform clothTarget;
    public Renderer foggedSash;

    [Header("Sightlines and sound")]
    public Transform groundEye;
    public Transform birdEye;
    public Transform witnessTarget;
    public AudioSource platformBell;
}
