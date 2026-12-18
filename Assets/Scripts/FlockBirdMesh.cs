using System.Collections.Generic;
using UnityEngine;

// UV.x selects the coloured scapular band. UV.y distinguishes the inner wing,
// outer feathers and tail in all three meshes shared by the flock.
internal sealed class FlockBirdMesh
{
    static readonly Color32 Pearl = new Color32(238, 234, 207, 255);
    static readonly Color32 Ivory = new Color32(255, 246, 218, 255);
    static readonly Color32 Silver = new Color32(183, 199, 187, 255);
    static readonly Color32 Mist = new Color32(149, 176, 174, 255);
    static readonly Color32 Slate = new Color32(66, 99, 113, 255);
    static readonly Color32 Ink = new Color32(27, 52, 68, 255);
    static readonly Color32 Black = new Color32(16, 35, 43, 255);
    static readonly Color32 Amber = new Color32(242, 159, 67, 255);
    static readonly Color32 White = new Color32(255, 255, 255, 255);

    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector3> normals = new List<Vector3>();
    readonly List<Color32> colors = new List<Color32>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<int> triangles = new List<int>();

    internal static Mesh Create()
    {
        var bird = new FlockBirdMesh();
        bird.Body();
        bird.Wing(-1);
        bird.Wing(1);
        bird.Tail(-1);
        bird.Tail(1);
        return bird.Bake("Fork-tailed shearwater");
    }

    // The two lighter meshes retain the full span, folded primaries and a solid
    // underside, so they remain recognizable from any other mounted bird.
    internal static Mesh CreateGlider(bool distant)
    {
        var bird = new FlockBirdMesh();
        Vector3 front = new Vector3(0,.16f,1.02f), tail = new Vector3(0,.055f,-.78f);
        Vector3 top = new Vector3(0,.255f,.10f), keel = new Vector3(0,-.14f,0);
        for (int side = -1; side <= 1; side += 2)
        {
            var flank = new Vector3(.216f * side,.04f,.18f);
            bird.Triangle(front,top,flank,Vector3.up,Ivory);
            bird.Triangle(flank,top,tail,Vector3.up,Pearl);
            bird.Triangle(front,keel,flank,Vector3.down,Silver);
            bird.Triangle(flank,keel,tail,Vector3.down,Mist);
            var shoulder = new Vector3(.13f * side,.10f,.34f);
            var trailing = new Vector3(.13f * side,.09f,-.53f);
            var elbow = new Vector3(1.08f * side,.20f,.18f);
            var notch = new Vector3(1.06f * side,.12f,-.64f);
            var tip = new Vector3(2.14f * side,.014f,-.36f);
            var secondary = new Vector3(1.52f * side,.07f,-.65f);
            bird.Quad(shoulder,elbow,notch,trailing,Vector3.up,distant ? Mist : Pearl,0,1);
            bird.Quad(shoulder,elbow,notch,trailing,Vector3.down,Silver,0,1);
            bird.Quad(elbow,tip,secondary,notch,Vector3.up,Ink,0,1);
            bird.Quad(elbow,tip,secondary,notch,Vector3.down,Slate,0,1);
            if (!distant)
            {
                var edge = new Vector3(.9f * side, .207f, .213f);
                var edgeBack = new Vector3(.9f * side,.151f,-.565f);
                bird.Quad(edge,elbow + Vector3.up * .014f,notch + Vector3.up * .015f,edgeBack,Vector3.up,White,1,1);
            }
            bird.Tail(side);
        }
        return bird.Bake(distant ? "Shearwater silhouette" : "Shearwater glider");
    }

    Mesh Bake(string meshName)
    {
        var mesh = new Mesh { name = meshName };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        // The vertex shader can lift or lower the outer primaries as they flap.
        mesh.bounds = new Bounds(new Vector3(0, .08f, -.02f), new Vector3(4.8f, 2.4f, 2.6f));
        mesh.UploadMeshData(true);
        return mesh;
    }

    void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 exterior, Color32 color, float accent = 0, float wing = 0)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a);
        if (normal.sqrMagnitude < 1e-10f) return;
        if (Vector3.Dot(normal, exterior) < 0)
        {
            (b, c) = (c, b);
            normal = -normal;
        }
        int start = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        normal.Normalize();
        // Keep the outer feather panel a solid shape even on the silhouette mesh.
        float station = Mathf.Abs(a.x + b.x + c.x) / 3f;
        var data = new Vector2(accent, wing > 0 && station > 1.045f ? 2f : wing);
        for (int i = 0; i < 3; ++i)
        {
            triangles.Add(start + i);
            normals.Add(normal);
            colors.Add(color);
            uv.Add(data);
        }
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 exterior, Color32 color, float accent = 0, float wing = 0)
    {
        Triangle(a, b, c, exterior, color, accent, wing);
        Triangle(a, c, d, exterior, color, accent, wing);
    }

    void Body()
    {
        // Ring specifications are (longitudinal position, centre height, width, height).
        Vector4[] sections =
        {
            new Vector4(-.8f,.05f,.035f,.035f), new Vector4(-.48f,.045f,.15f,.12f),
            new Vector4(-.09f,.035f,.236f,.16f), new Vector4(.22f,.055f,.204f,.175f),
            new Vector4(.42f,.113f,.124f,.14f), new Vector4(.55f,.172f,.129f,.132f),
            new Vector4(.72f,.177f,.119f,.116f), new Vector4(.80f,.15f,.058f,.057f)
        };
        const int sides = 10;
        Vector3 RingPoint(Vector4 spec, int k)
        {
            float angle = 2 * Mathf.PI * k / sides;
            return new Vector3(Mathf.Sin(angle) * spec.z, spec.y + Mathf.Cos(angle) * spec.w, spec.x);
        }
        for (int row = 1; row < sections.Length; ++row)
        for (int k = 0; k < sides; ++k)
        {
            var a = RingPoint(sections[row - 1], k);
            var b = RingPoint(sections[row - 1], k + 1);
            var c = RingPoint(sections[row], k + 1);
            var d = RingPoint(sections[row], k);
            float angle = 2 * Mathf.PI * (k + .5f) / sides;
            Vector3 exterior = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0);
            bool cap = row >= 6 && exterior.y > .15f;
            Color32 color = cap ? Ink : exterior.y < -.22f ? Silver : exterior.y > .65f ? Ivory : Pearl;
            if (row <= 2 && exterior.y > .72f) color = Mist;
            Quad(a, b, c, d, exterior, color);
        }
        for (int i = 0; i < 2; ++i)
        {
            int s = i == 0 ? -1 : 1;
            Vector3 outward = Vector3.right * s;
            Vector3 upper = new Vector3(0, .207f, .767f);
            Vector3 side = new Vector3(.068f * s, .148f, .771f);
            Vector3 lower = new Vector3(0, .091f, .766f);
            Vector3 tip = new Vector3(0, .133f, 1.045f);
            Triangle(upper, side, tip, outward + Vector3.up, Amber);
            Triangle(lower, side, tip, outward + Vector3.down, Slate);
            // A pale iris and dark pupil read when looking down from the riding position.
            Vector3 eye = new Vector3(.117f * s, .202f, .673f);
            Vector3 diamondTop = eye + new Vector3(.008f * s, .022f, 0);
            Vector3 diamondBottom = eye - new Vector3(-.004f * s, .021f, 0);
            Vector3 diamondFront = eye + new Vector3(.008f * s, 0, .029f);
            Vector3 diamondBack = eye + new Vector3(.008f * s, 0, -.032f);
            Quad(diamondTop, diamondFront, diamondBottom, diamondBack, outward, Amber);
            var pupil = eye + outward * .012f;
            Quad(pupil + Vector3.up * .013f, pupil + Vector3.forward * .014f,
                pupil - Vector3.up * .013f, pupil - Vector3.forward * .014f, outward, Black);
        }
    }

    void Wing(int side)
    {
        // Each spanwise station stores span, leading edge, trailing edge and camber height.
        Vector4[] section =
        {
            new Vector4(.12f,.28f,-.51f,.09f), new Vector4(.5f,.34f,-.59f,.165f),
            new Vector4(.90f,.24f,-.57f,.21f), new Vector4(1.045f,.19f,-.54f,.218f),
            new Vector4(1.28f,.135f,-.50f,.19f), new Vector4(1.68f,-.025f,-.46f,.10f),
            new Vector4(2.14f,-.31f,-.37f,.014f)
        };
        Vector3 Point(Vector4 v, float chord, float dy) => new Vector3(v.x * side, v.w + dy, Mathf.Lerp(v.y, v.z, chord));
        var outward = Vector3.right * side;
        for (int i = 1; i < section.Length; ++i)
        {
            Vector4 a = section[i - 1], b = section[i];
            Vector3 la = Point(a, 0, -.03f), lb = Point(b, 0, -.03f);
            Vector3 ca = Point(a, .38f, .01f), cb = Point(b, .38f, .01f);
            Vector3 ta = Point(a, 1, -.068f), tb = Point(b, 1, -.068f);
            Vector3 ua = Point(a, .42f, -.072f), ub = Point(b, .42f, -.072f);
            Color32 leading = i <= 2 ? Pearl : i == 3 ? White : i == 4 ? Slate : Ink;
            Color32 trailing = i == 1 ? Silver : i == 2 ? Mist : i == 3 ? White : i == 4 ? Slate : Ink;
            float stripe = i == 3 ? 1 : 0;
            Quad(la, lb, cb, ca, Vector3.up, leading, stripe, 1);
            Quad(ca, cb, tb, ta, Vector3.up, trailing, stripe, 1);
            Quad(la, lb, ub, ua, Vector3.down, i < 4 ? Pearl : Slate, 0, 1);
            Quad(ua, ub, tb, ta, Vector3.down, i < 4 ? Silver : Ink, 0, 1);
            if (i == section.Length - 1) Quad(lb, cb, tb, ub, outward, Ink, 0, 1);
        }
        // The individual primaries create a stepped trailing silhouette in both directions.
        for (int f = 0; f < 5; ++f)
        {
            float t = f / 4f;
            var root = new Vector3((.96f + f * .166f) * side, .134f - t * .126f, -.32f - t * .013f);
            var front = root + new Vector3(.27f * side, -.007f, .065f);
            var tip = root + new Vector3((.245f + t * .12f) * side, -.062f, -.35f + t * .105f);
            var back = root + new Vector3(.015f * side, -.017f, -.106f);
            var ridge = Vector3.Lerp(root, tip, .55f) + Vector3.up * .016f;
            Color32 edge = f % 2 == 0 ? Slate : Ink;
            Triangle(root, front, ridge, Vector3.up, edge, 0, 1);
            Triangle(front, tip, ridge, Vector3.up, edge, 0, 1);
            Triangle(tip, back, ridge, Vector3.up, Ink, 0, 1);
            Triangle(back, root, ridge, Vector3.up, Ink, 0, 1);
            Quad(root, front, tip, back, Vector3.down, Ink, 0, 1);
        }
    }

    void Tail(int side)
    {
        var root = new Vector3(.02f * side, .049f, -.41f);
        var outer = new Vector3(.14f * side, .06f, -.50f);
        // Negative UV.y identifies the tail corners. The vertex shader opens
        // these same feathers into a fork, fan or point at every distance.
        var tip = new Vector3(.39f * side, .066f, -1.37f);
        var inner = new Vector3(0, .047f, -.85f);
        Quad(root, outer, tip, inner, Vector3.up, Pearl, 0, -1);
        Quad(root, outer, tip, inner, Vector3.down, Silver, 0, -1);
    }
}
