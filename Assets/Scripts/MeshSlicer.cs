using System.Collections.Generic;
using UnityEngine;

public static class MeshSlicer
{
    struct Vert
    {
        public Vector3 pos, normal;
        public Vector2 uv;
    }

    // Menampung hasil mesh untuk satu sisi potongan
    class Side
    {
        public List<Vector3> vertices = new();
        public List<Vector3> normals = new();
        public List<Vector2> uvs = new();
        public List<int> triangles = new();

        // Poligon cembung (3 atau 4 titik) -> triangle fan
        public void AddPolygon(List<Vert> poly)
        {
            int start = vertices.Count;
            foreach (var v in poly)
            {
                vertices.Add(v.pos);
                normals.Add(v.normal);
                uvs.Add(v.uv);
            }
            for (int i = 1; i < poly.Count - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + i);
                triangles.Add(start + i + 1);
            }
        }

        public Mesh ToMesh()
        {
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(vertices);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(triangles, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <param name="plane">Bidang potong dalam LOCAL space mesh</param>
    public static bool Slice(Mesh src, Plane plane, out Mesh upper, out Mesh lower)
    {
        upper = lower = null;

        Vector3[] verts = src.vertices;
        Vector3[] norms = src.normals;
        Vector2[] uvs = src.uv;
        int[] tris = src.triangles;

        var up = new Side();
        var down = new Side();
        var cutPoints = new List<Vector3>();
        var polyUp = new List<Vert>(4);
        var polyDown = new List<Vert>(4);

        Vert Get(int i) => new Vert
        {
            pos = verts[i],
            normal = norms.Length == verts.Length ? norms[i] : Vector3.up,
            uv = uvs.Length == verts.Length ? uvs[i] : Vector2.zero
        };

        for (int i = 0; i < tris.Length; i += 3)
        {
            polyUp.Clear();
            polyDown.Clear();

            for (int k = 0; k < 3; k++)
            {
                Vert cur = Get(tris[i + k]);
                Vert next = Get(tris[i + (k + 1) % 3]);

                bool curUp = plane.GetSide(cur.pos);
                bool nextUp = plane.GetSide(next.pos);

                (curUp ? polyUp : polyDown).Add(cur);

                // Sisi segitiga ini menyeberangi bidang -> titik potong
                if (curUp != nextUp)
                {
                    Vert mid = Intersect(cur, next, plane);
                    polyUp.Add(mid);
                    polyDown.Add(mid);
                    cutPoints.Add(mid.pos);
                }
            }

            if (polyUp.Count >= 3) up.AddPolygon(polyUp);
            if (polyDown.Count >= 3) down.AddPolygon(polyDown);
        }

        if (up.triangles.Count == 0 || down.triangles.Count == 0)
            return false; // bidang tidak benar-benar memotong mesh

        AddCap(cutPoints, plane, up, down);

        upper = up.ToMesh();
        lower = down.ToMesh();
        return true;
    }

    static Vert Intersect(Vert a, Vert b, Plane plane)
    {
        float da = plane.GetDistanceToPoint(a.pos);
        float db = plane.GetDistanceToPoint(b.pos);
        float t = da / (da - db); // posisi titik potong di sepanjang sisi a->b

        return new Vert
        {
            pos = Vector3.Lerp(a.pos, b.pos, t),
            normal = Vector3.Lerp(a.normal, b.normal, t).normalized,
            uv = Vector2.Lerp(a.uv, b.uv, t)
        };
    }

    // Menutup lubang potongan (cocok untuk bentuk cembung seperti cube/sphere)
    static void AddCap(List<Vector3> cut, Plane plane, Side up, Side down)
    {
        // 1. Buang titik kembar
        var pts = new List<Vector3>();
        foreach (var p in cut)
            if (!pts.Exists(q => (q - p).sqrMagnitude < 1e-8f))
                pts.Add(p);
        if (pts.Count < 3) return;

        // 2. Pusat + sumbu 2D di atas bidang
        Vector3 center = Vector3.zero;
        foreach (var p in pts) center += p;
        center /= pts.Count;

        Vector3 n = plane.normal;
        Vector3 u = (pts[0] - center).normalized;
        Vector3 w = Vector3.Cross(n, u);

        // 3. Urutkan berdasarkan sudut mengelilingi pusat
        pts.Sort((p, q) => Angle(p).CompareTo(Angle(q)));
        float Angle(Vector3 p) =>
            Mathf.Atan2(Vector3.Dot(p - center, w), Vector3.Dot(p - center, u));

        Vert Make(Vector3 p, Vector3 normal) => new Vert
        {
            pos = p,
            normal = normal,
            uv = new Vector2(Vector3.Dot(p - center, u), Vector3.Dot(p - center, w)) + Vector2.one * 0.5f
        };

        // 4. Triangle fan. Sisi bawah menghadap +n, sisi atas menghadap -n
        var tri = new List<Vert>(3);
        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 a = pts[i];
            Vector3 b = pts[(i + 1) % pts.Count];

            tri.Clear();
            tri.Add(Make(center, n)); tri.Add(Make(a, n)); tri.Add(Make(b, n));
            down.AddPolygon(tri);

            tri.Clear();
            tri.Add(Make(center, -n)); tri.Add(Make(b, -n)); tri.Add(Make(a, -n));
            up.AddPolygon(tri);
        }
    }
}