using System.Collections.Generic;
using Epacenur.Core;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// The meshes models are put together from: Unity's primitives with far fewer corners (a rounder ball costs as
    /// much as a whole tree), and shapes Unity hasn't got (Core: Shape). ModelBuilder
    /// works out their texture coordinates for the size they're drawn at, so bark and planks aren't stretched.
    public static class Shapes
    {
        /// A mesh as plain arrays. `Uv`: 0..1 across a leaf card, or how far round and along it a corner is.
        public sealed class Form
        {
            public Vector3[] Verts, Normals;
            public Vector2[] Uv;
            public int[] Tris;
            /// How light each corner is (deep in a ball of leaves is dark), or null.
            public float[] Shade;
        }

        static readonly Dictionary<int, Form> made = new Dictionary<int, Form>();
        public const int Variants = 4;  // boulders and balls of leaves come in this many shapes

        public static Form Get(Shape shape, int variant)
        {
            bool varies = shape == Shape.Boulder || shape == Shape.Leaves;
            int key = (int)shape * Variants + (varies ? variant % Variants : 0);
            if (!made.TryGetValue(key, out var f))
                made[key] = f = Make(shape, varies ? variant % Variants : 0);
            return f;
        }

        static Form Make(Shape shape, int variant)
        {
            switch (shape)
            {
                case Shape.Sphere: return Ball(12, 8, 0f);
                case Shape.Capsule: return Ball(12, 8, 0.5f);
                case Shape.Cylinder: return Drum(14, 1f, 1f);
                case Shape.Cone: return Drum(12, 0f, 0.5f);
                case Shape.Boulder: return Boulder(variant);
                case Shape.Leaves: return Leaves(variant);
                case Shape.Boughs: return Boughs();
                case Shape.Fronds: return Fronds();
                default: return Box();
            }
        }

        /// The least there can be to something round: for berries and the like, by the dozen.
        public static readonly Form Bead = MakeBead();

        static Form MakeBead()
        {
            var m = new Maker();
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.forward, Vector3.left, Vector3.back })
                m.Add(n * 0.5f, n, Vector2.zero);
            for (int i = 0; i < 4; i++)
            {
                int a = 2 + i, b = 2 + (i + 1) % 4;
                m.T.Add(0); m.T.Add(b); m.T.Add(a);
                m.T.Add(1); m.T.Add(a); m.T.Add(b);
            }
            return m.Done();
        }

        /// Puts a mesh together, corner by corner.
        public sealed class Maker
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public readonly List<float> S = new List<float>();

            public int Add(Vector3 v, Vector3 n, Vector2 u, float shade = 1f)
            {
                V.Add(v);
                N.Add(n);
                U.Add(u);
                S.Add(shade);
                return V.Count - 1;
            }

            /// Two triangles from four corners (a, b along one edge; c, d along the opposite one).
            public void Quad(int a, int b, int c, int d)
            {
                T.Add(a); T.Add(b); T.Add(c);
                T.Add(c); T.Add(b); T.Add(d);
            }

            public Form Done(bool shaded = false) => new Form { Verts = V.ToArray(), Normals = N.ToArray(), Uv = U.ToArray(), Tris = T.ToArray(), Shade = shaded ? S.ToArray() : null };
        }

        static Form Box()
        {
            var m = new Maker();
            var axes = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in axes)
            {
                var up = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(n, up);
                int a = m.Add((n - right - up) * 0.5f, n, new Vector2(0f, 0f)), b = m.Add((n - right + up) * 0.5f, n, new Vector2(0f, 1f));
                int c = m.Add((n + right - up) * 0.5f, n, new Vector2(1f, 0f)), d = m.Add((n + right + up) * 0.5f, n, new Vector2(1f, 1f));
                m.Quad(a, b, c, d);
            }
            return m.Done();
        }

        /// A ball half a tile round, or (`stretch` 0.5) a capsule: its two halves pulled apart, 2 tall.
        static Form Ball(int around, int down, float stretch)
        {
            var m = new Maker();
            for (int j = 0; j <= down; j++)
            {
                float p = j * Mathf.PI / down, y = Mathf.Cos(p), r = Mathf.Sin(p);
                // A capsule's middle ring is there twice: once for each half.
                int copies = stretch > 0f && j == down / 2 ? 2 : 1;
                for (int k = 0; k < copies; k++)
                    for (int i = 0; i <= around; i++)
                    {
                        float a = i * Mathf.PI * 2f / around;
                        var n = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                        float lift = stretch > 0f ? (j < down / 2 || j == down / 2 && k == 0 ? stretch : -stretch) : 0f;
                        m.Add(n * 0.5f + new Vector3(0f, lift, 0f), n, new Vector2(i / (float)around, y * 0.5f + lift));
                    }
            }
            int rings = m.V.Count / (around + 1);
            for (int j = 0; j + 1 < rings; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    if (j > 0)
                    {
                        m.T.Add(a); m.T.Add(b); m.T.Add(c);
                    }
                    if (j < rings - 2)
                    {
                        m.T.Add(c); m.T.Add(b); m.T.Add(d);
                    }
                }
            return m.Done();
        }

        /// A cylinder (`top` 1) or a cone (0), `half` its height, half a tile round at the bottom.
        static Form Drum(int around, float top, float half)
        {
            var m = new Maker();
            float lean = (1f - top) * 0.5f / (half * 2f);
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var n = (side + Vector3.up * lean).normalized;
                m.Add(side * 0.5f - Vector3.up * half, n, new Vector2(i / (float)around, -half));
                m.Add(side * 0.5f * top + Vector3.up * half, n, new Vector2(i / (float)around, half));
            }
            for (int i = 0; i < around; i++)
                m.Quad(i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 3);
            for (int end = -1; end <= 1; end += 2)
            {
                if (end > 0 && top <= 0f)
                    break;
                int mid = m.Add(Vector3.up * half * end, Vector3.up * end, new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    m.Add(new Vector3(Mathf.Cos(a) * 0.5f, half * end, Mathf.Sin(a) * 0.5f), Vector3.up * end, new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < around; i++)
                {
                    m.T.Add(mid);
                    m.T.Add(end > 0 ? mid + i + 2 : mid + i + 1);
                    m.T.Add(end > 0 ? mid + i + 1 : mid + i + 2);
                }
            }
            return m.Done();
        }

        /// A rough boulder: a ball cut flat by a handful of planes, so it has faces and edges like broken rock.
        static Form Boulder(int variant)
        {
            var rng = new System.Random(variant * 31 + 7);
            var cuts = new List<Vector4>();
            for (int i = 0; i < 13; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / 13f, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f + (float)rng.NextDouble() * 0.9f;
                var n = new Vector3(Mathf.Cos(a) * r, y + ((float)rng.NextDouble() - 0.5f) * 0.4f, Mathf.Sin(a) * r).normalized;
                cuts.Add(new Vector4(n.x, n.y, n.z, 0.34f + (float)rng.NextDouble() * 0.11f));
            }
            Icosphere(2, out var points, out var tris);
            for (int i = 0; i < points.Length; i++)
            {
                var d = points[i];
                float reach = 0.54f;
                foreach (var c in cuts)
                {
                    float facing = d.x * c.x + d.y * c.y + d.z * c.z;
                    if (facing > 0.2f)
                        reach = Mathf.Min(reach, c.w / facing);
                }
                points[i] = d * reach;
            }
            // Each face (what one plane cut) is smooth, and the edges between them aren't. A corner's normal leans a
            // little to its neighbours', so they're worn rather than sharp.
            var smooth = new Vector3[points.Length];
            for (int i = 0; i < tris.Length; i += 3)
            {
                var n = Vector3.Cross(points[tris[i + 1]] - points[tris[i]], points[tris[i + 2]] - points[tris[i]]);
                for (int k = 0; k < 3; k++)
                    smooth[tris[i + k]] += n;
            }
            var m = new Maker();
            var corners = new Dictionary<int, int>();  // by point and face
            for (int i = 0; i < tris.Length; i += 3)
            {
                var n = Vector3.Cross(points[tris[i + 1]] - points[tris[i]], points[tris[i + 2]] - points[tris[i]]).normalized;
                int face = 0;
                for (int k = 1; k < cuts.Count; k++)
                    if (n.x * cuts[k].x + n.y * cuts[k].y + n.z * cuts[k].z > n.x * cuts[face].x + n.y * cuts[face].y + n.z * cuts[face].z)
                        face = k;
                n = new Vector3(cuts[face].x, cuts[face].y, cuts[face].z);
                for (int k = 0; k < 3; k++)
                {
                    int key = tris[i + k] * cuts.Count + face;
                    if (!corners.TryGetValue(key, out int at))
                    {
                        var p = points[tris[i + k]];
                        // Flat on, from whichever side it faces most.
                        var uv = Mathf.Abs(n.y) > 0.6f ? new Vector2(p.x, p.z) : Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                        corners[key] = at = m.Add(p, (n + smooth[tris[i + k]].normalized * 0.45f).normalized, uv);
                    }
                    m.T.Add(at);
                }
            }
            return m.Done();
        }

        /// A ball of triangles all about the same size: an icosahedron, each face split in four `times` times.
        static void Icosphere(int times, out Vector3[] points, out int[] tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t),
                new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < p.Count; i++)
                p[i] = p[i].normalized;
            var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int s = 0; s < times; s++)
            {
                var mids = new Dictionary<long, int>();
                System.Func<int, int, int> mid = (a, b) =>
                {
                    long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                    if (mids.TryGetValue(key, out int at))
                        return at;
                    p.Add(((p[a] + p[b]) * 0.5f).normalized);
                    return mids[key] = p.Count - 1;
                };
                var next = new List<int>();
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2], ab = mid(a, b), bc = mid(b, c), ca = mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            points = p.ToArray();
            tris = f.ToArray();
        }

        // ---- Leaves ----

        /// A ball of leaves: cards standing out all round it, lit as the ball would be (their normals point out from
        /// its middle), so together they read as one soft round mass. Darker underneath.
        static Form Leaves(int variant)
        {
            var rng = new System.Random(variant * 101 + 9);
            var m = new Maker();
            const int cards = 14;
            for (int i = 0; i < cards; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / cards, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f + (float)rng.NextDouble() * 0.5f;
                var outward = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                // Turned to face out, then tipped well over some random way, so there's no angle it looks thin from.
                var tip = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 1.5f;
                var face = (outward + tip).normalized;
                var right = Vector3.Cross(Mathf.Abs(face.y) > 0.9f ? Vector3.right : Vector3.up, face).normalized;
                var up = Vector3.Cross(face, right);
                float turn = (float)rng.NextDouble() * 6.283f, c = Mathf.Cos(turn), s = Mathf.Sin(turn), size = 0.34f + (float)rng.NextDouble() * 0.07f;
                var u = (right * c + up * s) * size;
                var v = (up * c - right * s) * size;
                Card(m, outward * 0.3f, u, v, 0.55f);
            }
            return m.Done(true);
        }

        /// A leaf card about `at`, `u` and `v` half its width and height, lit as part of the ball round the origin.
        static void Card(Maker m, Vector3 at, Vector3 u, Vector3 v, float dark)
        {
            int first = m.V.Count;
            for (int k = 0; k < 4; k++)
            {
                float x = k % 2 * 2f - 1f, y = k / 2 * 2f - 1f;
                var p = at + u * x + v * y;
                var n = (p.normalized + Vector3.up * 0.25f).normalized;
                m.Add(p, n, new Vector2(x * 0.5f + 0.5f, y * 0.5f + 0.5f), Mathf.Lerp(dark, 1f, Mathf.Clamp01(p.y + 0.6f)));
            }
            m.Quad(first, first + 2, first + 1, first + 3);
        }

        /// A pine's tier: boughs all round, from its stem out and down to its edge, drooping.
        static Form Boughs()
        {
            var m = new Maker();
            const int boughs = 9;
            for (int i = 0; i < boughs; i++)
            {
                float a = i * Mathf.PI * 2f / boughs, rise = i % 2 * 0.14f, reach = 0.52f - i % 3 * 0.035f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.27f;
                // Bent at half way: each half a card, the tip's lower.
                float[] along = { 0.02f, 0.55f, 1f }, drop = { 0.42f, 0.12f, -0.5f };
                int first = m.V.Count;
                for (int k = 0; k < 3; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var p = outward * (along[k] * reach) + Vector3.up * (drop[k] + rise) + side * s;
                        p.y -= 0.1f * along[k];
                        var n = (outward * 0.75f + Vector3.up * 0.75f + side * s * 0.8f).normalized;
                        m.Add(p, n, new Vector2(s * 0.5f + 0.5f, along[k]), Mathf.Lerp(0.42f, 1f, along[k]));
                    }
                for (int k = 0; k < 2; k++)
                    m.Quad(first + k * 2, first + k * 2 + 1, first + k * 2 + 2, first + k * 2 + 3);
            }
            return m.Done(true);
        }

        /// A willow's hanging strands: cards all round, hanging from the top, a little further out at the foot.
        static Form Fronds()
        {
            var m = new Maker();
            const int cards = 12;
            for (int i = 0; i < cards; i++)
            {
                float a = i * Mathf.PI * 2f / cards, r = i % 2 == 0 ? 0.5f : 0.38f, foot = i % 3 * 0.12f;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.17f;
                int first = m.V.Count;
                for (int k = 0; k < 2; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var p = outward * r * (k == 0 ? 1f : 0.86f) + Vector3.up * (k == 0 ? -0.5f + foot : 0.5f) + side * s;
                        m.Add(p, (outward + Vector3.up * (0.2f + k * 0.5f) + side * s * 1.5f).normalized, new Vector2(s * 0.5f + 0.5f, k), k == 0 ? 0.8f : 0.95f);
                    }
                m.Quad(first, first + 1, first + 2, first + 3);
            }
            return m.Done(true);
        }
    }
}
