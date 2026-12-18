using UnityEngine;

// A page belongs to a real member of the flock. Several birds share each
// description, so the sky around the stars is the last piece of the sighting.
internal sealed class FlightJournal
{
    readonly int[] rides = { -1, -1, -1 };
    internal int Count { get; private set; }
    internal int Page { get; private set; }
    internal bool ScoutPage => Page == Count;
    internal int Bird => ScoutPage ? -1 : rides[Page];
    internal bool Found { get; private set; }
    internal int Scout { get; private set; } = -1;
    internal int HeardStar { get; private set; } = -1;
    internal int AnswerSite { get; private set; } = -1;
    internal bool Answered => AnswerSite >= 0;

    internal void Listen(int bird, FlockWorld world)
    {
        Scout = bird;
        AnswerSite = -1;
        float nearest = float.PositiveInfinity;
        for (int w = 0; w < world.WellCount; w++)
        {
            float range = (world.WellPosition(w) - world.Position(bird)).sqrMagnitude;
            if (range >= nearest) continue;
            nearest = range;
            HeardStar = w;
        }
    }

    internal void Answer(int star, int site)
    {
        if (HeardStar >= 0 && star == HeardStar) AnswerSite = site;
    }

    internal void Record(int bird)
    {
        int slot = System.Array.IndexOf(rides, bird);
        if (slot < 0)
        {
            Count = Mathf.Min(Count + 1, rides.Length);
            slot = Count - 1;
        }
        for (int i = slot; i > 0; i--) rides[i] = rides[i - 1];
        rides[0] = bird;
        Page = 0;
        Found = false;
    }

    internal void TurnPage()
    {
        Page = (Page + 1) % (Count + 1);
        Found = false;
    }

    internal string Check(int candidate, FlockWorld world, Vector3 eye)
    {
        if (candidate < 0) return "Look at a bird until the small gold chevron appears.";
        if (candidate == Bird)
        {
            Found = true;
            return "There you are!  Listen for the answering call.";
        }
        BirdMarks wanted = world.Marks(Bird), seen = world.Marks(candidate);
        if (wanted.Wing != seen.Wing) return "Check the wingtips. You remember " + wanted.Wings + ".";
        if (wanted.Tail != seen.Tail) return "The wings match. Look for " + wanted.TailDescription + ".";
        if (wanted.Route != seen.Route) return "The feathers match. Remember how yours flies.";

        // A lookalike should yield evidence the observer can actually use.
        var from = (world.Position(candidate) - eye).normalized;
        var to = (world.Position(Bird) - eye).normalized;
        var right = Vector3.Cross(Vector3.up, from).normalized;
        float dx = Vector3.Dot(to, right), dy = Vector3.Dot(to, Vector3.Cross(from, right));
        if (Vector3.Dot(from,to) > .99985f) return "Twins in silhouette. Watch them fly apart.";
        string direction = Mathf.Abs(dx) > Mathf.Abs(dy) ? (dx > 0 ? "right" : "left") : (dy > 0 ? "higher" : "lower");
        return "A lookalike. Look " + direction + " from this bird.";
    }

    internal static int ReadSky(FlockWorld world, int bird, Vector3 eye, out int clock, out int band)
    {
        Vector3 ray = (world.Position(bird) - eye).normalized;
        Vector3 axis = Vector3.forward;
        float best = -2f;
        int star = 0;
        for (int w = 0; w < world.WellCount; ++w)
        {
            Vector3 next = (world.WellPosition(w) - eye).normalized;
            float dot = Vector3.Dot(ray, next);
            if (dot <= best) continue;
            best = dot;
            star = w;
            axis = next;
        }
        Vector3 right = Vector3.Cross(Vector3.up, axis).normalized;
        Vector3 up = Vector3.Cross(axis, right);
        float angle = Mathf.Atan2(Vector3.Dot(ray, right), Vector3.Dot(ray, up));
        clock = (Mathf.RoundToInt(angle * (6f / Mathf.PI)) + 12) % 12;
        if (clock == 0) clock = 12;
        // At arm's length a fist spans about ten degrees.
        band = best > .99756f ? 0 : best > .96593f ? 1 : best > .90631f ? 2 : 3;
        return star;
    }
}

internal readonly struct BirdMarks
{
    static readonly string[] WingNames = { "ink tips", "a pale left tip", "a pale right tip", "two pale tips" };
    static readonly string[] TailNames = { "a forked tail", "a fan tail", "a pointed tail" };
    static readonly string[] Routes = { "skims low", "rides thermals", "crosses the valley", "circles stars" };
    static readonly string[] Descriptions = MakeDescriptions();
    internal readonly int Wing, Tail, Route;
    internal string Wings => WingNames[Wing];
    internal string TailDescription => TailNames[Tail];
    internal string Description => Descriptions[(Wing * 3 + Tail) * 4 + Route];

    internal BirdMarks(float size, int route)
    {
        // Shared with FlockPlumage. The instance scale survives every LOD swap.
        int plumage = Mathf.Clamp(Mathf.FloorToInt((size - .88f) / .25f * 12f), 0, 11);
        Wing = plumage / 3;
        Tail = plumage % 3;
        Route = route;
    }

    static string[] MakeDescriptions()
    {
        var descriptions = new string[WingNames.Length * TailNames.Length * Routes.Length];
        int id = 0;
        foreach (string wing in WingNames)
        foreach (string tail in TailNames)
        foreach (string route in Routes) descriptions[id++] = wing + "  ·  " + tail + "  ·  " + route;
        return descriptions;
    }
}
