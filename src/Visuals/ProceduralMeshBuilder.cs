using System;
using System.Collections.Generic;
using Godot;

namespace WizardsChess.Visuals;

public static class ProceduralMeshBuilder
{
    /// <summary>
    /// Equivalent of Three.js LatheGeometry(points, segments).
    /// Points are (radius, y) profiles revolved around the Y axis.
    /// </summary>
    public static ArrayMesh CreateLatheMesh(Vector2[] profile, int segments = 24)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(0);

        float maxY = 0.001f;
        for (int i = 0; i < profile.Length; i++)
        {
            if (profile[i].Y > maxY) maxY = profile[i].Y;
        }

        for (int s = 0; s < segments; s++)
        {
            float u0 = (float)s / segments;
            float u1 = (float)(s + 1) / segments;
            float a0 = u0 * Mathf.Tau;
            float a1 = u1 * Mathf.Tau;

            float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
            float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

            for (int i = 0; i < profile.Length - 1; i++)
            {
                float r0 = profile[i].X;
                float y0 = profile[i].Y;
                float r1 = profile[i + 1].X;
                float y1 = profile[i + 1].Y;

                var v00 = new Vector3(r0 * c0, y0, r0 * s0);
                var v10 = new Vector3(r0 * c1, y0, r0 * s1);
                var v11 = new Vector3(r1 * c1, y1, r1 * s1);
                var v01 = new Vector3(r1 * c0, y1, r1 * s0);

                var uv00 = new Vector2(u0, y0 / maxY);
                var uv10 = new Vector2(u1, y0 / maxY);
                var uv11 = new Vector2(u1, y1 / maxY);
                var uv01 = new Vector2(u0, y1 / maxY);

                if (r0 > 0.0001f)
                {
                    st.SetUV(uv00); st.AddVertex(v00);
                    st.SetUV(uv10); st.AddVertex(v10);
                    st.SetUV(uv11); st.AddVertex(v11);
                }

                if (r1 > 0.0001f)
                {
                    st.SetUV(uv00); st.AddVertex(v00);
                    st.SetUV(uv11); st.AddVertex(v11);
                    st.SetUV(uv01); st.AddVertex(v01);
                }
            }
        }

        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>
    /// Equivalent of Three.js ExtrudeGeometry for the stylized Gothic destrier horse head.
    /// </summary>
    public static ArrayMesh CreateExtrudedKnightMesh(float depth = 0.22f)
    {
        Vector2[] poly =
        {
            new(-0.18f, 0.38f),
            new( 0.18f, 0.38f),
            new( 0.22f, 0.72f),
            new( 0.12f, 0.92f),
            new( 0.26f, 1.02f), // Muzzle tip
            new( 0.22f, 1.14f),
            new( 0.06f, 1.22f),
            new( 0.02f, 1.36f), // Ear tip
            new(-0.12f, 1.24f),
            new(-0.24f, 0.95f)  // Armored mane
        };

        // Center polygon vertically around 0 so we can place at y = 0.85 like Three.js extrudeGeo.center()
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < poly.Length; i++)
        {
            if (poly[i].X < minX) minX = poly[i].X;
            if (poly[i].X > maxX) maxX = poly[i].X;
            if (poly[i].Y < minY) minY = poly[i].Y;
            if (poly[i].Y > maxY) maxY = poly[i].Y;
        }
        var center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        var centered = new Vector2[poly.Length];
        for (int i = 0; i < poly.Length; i++) centered[i] = poly[i] - center;

        int[] tris = Geometry2D.TriangulatePolygon(centered);
        float halfZ = depth * 0.5f;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Front face (+Z)
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector2 a = centered[tris[i]];
            Vector2 b = centered[tris[i + 1]];
            Vector2 c = centered[tris[i + 2]];

            st.SetNormal(Vector3.Back);
            st.SetUV(a + new Vector2(0.5f, 0.5f)); st.AddVertex(new Vector3(a.X, a.Y, halfZ));
            st.SetUV(c + new Vector2(0.5f, 0.5f)); st.AddVertex(new Vector3(c.X, c.Y, halfZ));
            st.SetUV(b + new Vector2(0.5f, 0.5f)); st.AddVertex(new Vector3(b.X, b.Y, halfZ));
        }

        // Back face (-Z)
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector2 a = centered[tris[i]];
            Vector2 b = centered[tris[i + 1]];
            Vector2 c = centered[tris[i + 2]];

            st.SetNormal(Vector3.Forward);
            st.SetUV(a + new Vector2(0.5f, 0.5f)); st.AddVertex(new Vector3(a.X, a.Y, -halfZ));
            st.SetUV(b + new Vector2(0.5f, 0.5f)); st.AddVertex(new Vector3(b.X, b.Y, -halfZ));
            st.SetUV(c + new Vector2(0.5f, 0.5f)); st.AddVertex(new Vector3(c.X, c.Y, -halfZ));
        }

        // Side walls
        for (int i = 0; i < centered.Length; i++)
        {
            Vector2 p0 = centered[i];
            Vector2 p1 = centered[(i + 1) % centered.Length];
            Vector2 edge = (p1 - p0).Normalized();
            var sideNormal = new Vector3(edge.Y, -edge.X, 0f).Normalized();

            var f0 = new Vector3(p0.X, p0.Y, halfZ);
            var f1 = new Vector3(p1.X, p1.Y, halfZ);
            var b1 = new Vector3(p1.X, p1.Y, -halfZ);
            var b0 = new Vector3(p0.X, p0.Y, -halfZ);

            st.SetNormal(sideNormal);
            st.SetUV(new Vector2(0, 0)); st.AddVertex(f0);
            st.SetUV(new Vector2(1, 0)); st.AddVertex(f1);
            st.SetUV(new Vector2(1, 1)); st.AddVertex(b1);

            st.SetUV(new Vector2(0, 0)); st.AddVertex(f0);
            st.SetUV(new Vector2(1, 1)); st.AddVertex(b1);
            st.SetUV(new Vector2(0, 1)); st.AddVertex(b0);
        }

        return st.Commit();
    }

    /// <summary>
    /// Flat ring lying on the XZ plane facing +Y.
    /// </summary>
    public static ArrayMesh CreateRingMesh(float innerRadius, float outerRadius, int segments = 32)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < segments; i++)
        {
            float a0 = (float)i / segments * Mathf.Tau;
            float a1 = (float)(i + 1) / segments * Mathf.Tau;

            var in0 = new Vector3(Mathf.Cos(a0) * innerRadius, 0f, Mathf.Sin(a0) * innerRadius);
            var out0 = new Vector3(Mathf.Cos(a0) * outerRadius, 0f, Mathf.Sin(a0) * outerRadius);
            var out1 = new Vector3(Mathf.Cos(a1) * outerRadius, 0f, Mathf.Sin(a1) * outerRadius);
            var in1 = new Vector3(Mathf.Cos(a1) * innerRadius, 0f, Mathf.Sin(a1) * innerRadius);

            st.SetNormal(Vector3.Up);
            st.AddVertex(in0);
            st.AddVertex(out0);
            st.AddVertex(out1);

            st.AddVertex(in0);
            st.AddVertex(out1);
            st.AddVertex(in1);
        }

        return st.Commit();
    }

    /// <summary>
    /// Flat circular disc lying on the XZ plane facing +Y.
    /// </summary>
    public static ArrayMesh CreateDiscMesh(float radius, int segments = 24)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var center = Vector3.Zero;
        for (int i = 0; i < segments; i++)
        {
            float a0 = (float)i / segments * Mathf.Tau;
            float a1 = (float)(i + 1) / segments * Mathf.Tau;

            var v0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
            var v1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);

            st.SetNormal(Vector3.Up);
            st.AddVertex(center);
            st.AddVertex(v0);
            st.AddVertex(v1);
        }

        return st.Commit();
    }

    public static ArrayMesh CreateOctahedronMesh(float radius)
    {
        Vector3 top = new(0, radius, 0);
        Vector3 bot = new(0, -radius, 0);
        Vector3 px = new(radius, 0, 0);
        Vector3 nx = new(-radius, 0, 0);
        Vector3 pz = new(0, 0, radius);
        Vector3 nz = new(0, 0, -radius);

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        AddFlatTriangle(st, top, pz, px);
        AddFlatTriangle(st, top, px, nz);
        AddFlatTriangle(st, top, nz, nx);
        AddFlatTriangle(st, top, nx, pz);

        AddFlatTriangle(st, bot, px, pz);
        AddFlatTriangle(st, bot, nz, px);
        AddFlatTriangle(st, bot, nx, nz);
        AddFlatTriangle(st, bot, pz, nx);

        return st.Commit();
    }

    public static ArrayMesh CreateTetrahedronMesh(float radius)
    {
        float a = radius / Mathf.Sqrt(3f);
        Vector3 v0 = new( a,  a,  a);
        Vector3 v1 = new(-a, -a,  a);
        Vector3 v2 = new(-a,  a, -a);
        Vector3 v3 = new( a, -a, -a);

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        AddFlatTriangle(st, v0, v2, v1);
        AddFlatTriangle(st, v0, v1, v3);
        AddFlatTriangle(st, v0, v3, v2);
        AddFlatTriangle(st, v1, v2, v3);

        return st.Commit();
    }

    private static void AddFlatTriangle(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 n = (c - a).Cross(b - a).Normalized();
        st.SetNormal(n);
        st.AddVertex(a);
        st.AddVertex(b);
        st.AddVertex(c);
    }
}
