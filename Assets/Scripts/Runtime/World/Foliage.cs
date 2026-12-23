using System.Collections.Generic;
using Epacenur.Core;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// Grass, flowers and bushes over a chunk's open ground, by biome: tufts of grass everywhere grass grows, thicker
    /// and taller in some places than others (tall reeds in marshes, dry and sparse in the wasteland), flowers in clumps
    /// (most in meadows), and the odd bush (most in woodland). All of a chunk's grass and flowers are one mesh, its
    /// bushes another; you walk through them. They're drawn only fairly near (World.DetailLayer), and the grass casts
    /// no shadows.
    public static class Foliage
    {
        static readonly Color[] FlowerColours =
        {
            new Color(0.98f, 0.85f, 0.2f), new Color(0.95f, 0.95f, 0.92f), new Color(0.7f, 0.4f, 0.9f),
            new Color(0.95f, 0.3f, 0.3f), new Color(0.4f, 0.55f, 0.95f), new Color(1f, 0.6f, 0.75f),
        };

        /// The grass's corners, as the Grass shader wants them.
        sealed class Builder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();    // where on the blades' texture (x under 0: none); y: how freely it sways (0 rooted, 1 a tip)
            public readonly List<Vector2> Tall = new List<Vector2>();  // x: how far above the ground
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<int> Tris = new List<int>();

            int Add(Vector3 v, Vector3 n, float u, float free, float tall, Color c)
            {
                Verts.Add(v);
                Normals.Add(n);
                Uv.Add(new Vector2(u, free));
                Tall.Add(new Vector2(tall, 0f));
                Colours.Add(c);
                return Verts.Count - 1;
            }

            /// A tuft of blades on a card: `side` is half its width, `up` from its foot to its top.
            public void Tuft(Vector3 foot, Vector3 side, Vector3 up, Color c, float u0, float u1)
            {
                // Lit nearly as the ground is, so it doesn't stand out from it.
                var n = (Vector3.up * 1.6f + up.normalized).normalized;
                int i = Add(foot - side, n, u0, 0f, 0f, c);
                Add(foot + side, n, u1, 0f, 0f, c);
                Add(foot - side * 1.1f + up, n, u0, 1f, up.y, c);
                Add(foot + side * 1.1f + up, n, u1, 1f, up.y, c);
                Tris.Add(i); Tris.Add(i + 2); Tris.Add(i + 1);
                Tris.Add(i + 1); Tris.Add(i + 2); Tris.Add(i + 3);
            }

            /// A flower: a thin stalk, five petals round it a little cupped, and a yellow eye.
            public void Flower(Vector3 foot, float h, float r, float turn, Color stalk, Color petals)
            {
                var head = foot + new Vector3(0f, h, 0f);
                int i = Add(foot + new Vector3(-0.01f, 0f, 0f), Vector3.up, -1f, 0f, 0f, stalk);
                Add(foot + new Vector3(0.01f, 0f, 0f), Vector3.up, -1f, 0f, 0f, stalk);
                Add(head, Vector3.up, -1f, 1f, h, stalk);
                Tris.Add(i); Tris.Add(i + 2); Tris.Add(i + 1);
                for (int k = 0; k < 5; k++)
                {
                    float a = turn + k * 1.2566f;
                    var outward = new Vector3(Mathf.Cos(a), 0.35f, Mathf.Sin(a)) * r;
                    var side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * (r * 0.42f);
                    var n = new Vector3(Mathf.Cos(a) * 0.4f, 1f, Mathf.Sin(a) * 0.4f).normalized;
                    i = Add(head, Vector3.up, -1f, 1f, h, petals * 0.75f);
                    Add(head + outward * 0.7f - side, n, -1f, 1f, h, petals);
                    Add(head + outward * 0.7f + side, n, -1f, 1f, h, petals);
                    Add(head + outward * 1.1f, n, -1f, 1f, h, petals);
                    Tris.Add(i); Tris.Add(i + 1); Tris.Add(i + 2);
                    Tris.Add(i + 1); Tris.Add(i + 3); Tris.Add(i + 2);
                }
                var eye = Visuals.Working(new Color(0.9f, 0.7f, 0.15f));
                float e = r * 0.28f;
                i = Add(head + new Vector3(-e, r * 0.2f, -e), Vector3.up, -1f, 1f, h, eye);
                Add(head + new Vector3(-e, r * 0.2f, e), Vector3.up, -1f, 1f, h, eye);
                Add(head + new Vector3(e, r * 0.2f, -e), Vector3.up, -1f, 1f, h, eye);
                Add(head + new Vector3(e, r * 0.2f, e), Vector3.up, -1f, 1f, h, eye);
                Tris.Add(i); Tris.Add(i + 1); Tris.Add(i + 2);
                Tris.Add(i + 2); Tris.Add(i + 1); Tris.Add(i + 3);
            }
        }

        const float GrassSway = 0.2f, BushSway = 0.04f;  // how far the wind bends them (tiles, in a full gale)

        public static void Build(Overworld ow, Terrain[,] terrain, int x0, int z0, GroundBlend land, Transform root, System.Random rng)
        {
            int size = terrain.GetLength(0), n = size + 1;
            var grass = new Builder();
            var bushes = new Dictionary<Finish, ModelBuilder.Batch>();
            var heights = land.Heights;
            for (int x = 0; x < size; x++)
                for (int z = 0; z < size; z++)
                {
                    var t = new Tile(x0 + x, z0 + z);
                    if (terrain[x, z] != Terrain.Grass)
                        continue;
                    var plan = ow.PlanAt(t);
                    if (plan.Blocked.Contains(t))
                        continue;
                    int k = x * n + z;
                    var ground = ow.GroundAt(t, heights[k], heights[k + n], heights[k + 1], heights[k + n + 1]);
                    if (ground == Core.Ground.Rock || ground == Core.Ground.Snow)
                        continue;
                    var biome = ow.BiomeAt(t);
                    bool town = plan.Kind == RegionKind.Town, levelled = plan.KeepsClear(t);
                    var baseColour = World.GroundColour(biome, World.DangerBand(ow.Danger(t)));

                    // How many tufts, how tall and how wide: more and taller in some patches than others.
                    int tufts = ground == Core.Ground.Earth ? 1 + rng.Next(2) : biome == Biome.Wasteland ? 2 : biome == Biome.Meadow || biome == Biome.Marsh ? 9 : 7;
                    float tall = biome == Biome.Marsh ? 0.85f : biome == Biome.Meadow ? 0.44f : biome == Biome.Woodland ? 0.36f : 0.3f;
                    if (town)
                        tall *= 0.55f;  // kept short in town
                    for (int i = 0; i < tufts; i++)
                    {
                        float px = t.X + (float)rng.NextDouble() - 0.5f, pz = t.Z + (float)rng.NextDouble() - 0.5f;
                        float lush = DirtPaths.Fbm2(px * 0.23f + 7.3f, pz * 0.23f - 3.1f);
                        if (lush < 0.34f && rng.NextDouble() < 0.6)
                            continue;
                        var foot = new Vector3(px, HeightAt(heights, n, x0, z0, px, pz) - 0.03f, pz);
                        float ang = (float)rng.NextDouble() * Mathf.PI * 2f, h = tall * (0.5f + lush * 0.9f) * (0.75f + (float)rng.NextDouble() * 0.5f);
                        float wide = 0.2f + (float)rng.NextDouble() * 0.12f, u = (float)rng.NextDouble() * 0.55f;
                        var side = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * wide;
                        var lean = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * (h * ((float)rng.NextDouble() - 0.5f) * 0.9f);
                        var c = TintAt(land, px, pz) * (0.86f + (float)rng.NextDouble() * 0.2f);
                        if (biome == Biome.Wasteland)
                            c = Color.Lerp(c, new Color(0.62f, 0.55f, 0.36f), 0.6f);
                        else if (biome == Biome.Marsh && rng.NextDouble() < 0.3)
                            c = Color.Lerp(c, new Color(0.6f, 0.56f, 0.32f), 0.5f);  // dead reeds among the green
                        grass.Tuft(foot, side, lean + new Vector3(0f, h, 0f), Visuals.Working(c), u, u + 0.45f);
                    }

                    // Flowers, in clumps of one colour.
                    double flowerChance = biome == Biome.Meadow ? 0.26 : biome == Biome.Highlands ? 0.12 : biome == Biome.Marsh ? 0.1
                        : biome == Biome.Woodland ? 0.08 : 0;
                    if (ground == Core.Ground.Grass && rng.NextDouble() < flowerChance)
                    {
                        var colour = Visuals.Working(biome == Biome.Highlands ? FlowerColours[2] : biome == Biome.Marsh ? FlowerColours[rng.Next(2)]
                            : FlowerColours[rng.Next(FlowerColours.Length)]);
                        var stalk = Visuals.Working(baseColour * 0.9f);
                        int count = 3 + rng.Next(5);
                        for (int i = 0; i < count; i++)
                        {
                            float px = t.X + (float)rng.NextDouble() * 1.2f - 0.6f, pz = t.Z + (float)rng.NextDouble() * 1.2f - 0.6f;
                            var foot = new Vector3(px, HeightAt(heights, n, x0, z0, px, pz) - 0.02f, pz);
                            grass.Flower(foot, (0.18f + (float)rng.NextDouble() * 0.2f) * (town ? 0.7f : 1f), 0.045f + (float)rng.NextDouble() * 0.025f,
                                (float)rng.NextDouble() * 6.28f, stalk, colour);
                        }
                    }

                    // The odd bush, out in the country: a mound of leaves, some in berry or in flower.
                    double bushChance = biome == Biome.Woodland ? 0.07 : biome == Biome.Highlands ? 0.04 : biome == Biome.Meadow || biome == Biome.Marsh ? 0.03 : 0.02;
                    if (!town && !levelled && rng.NextDouble() < bushChance)
                    {
                        var green = biome == Biome.Wasteland ? new Color(0.42f, 0.37f, 0.22f) : baseColour * 0.92f;
                        float px = t.X + (float)rng.NextDouble() * 0.4f - 0.2f, pz = t.Z + (float)rng.NextDouble() * 0.4f - 0.2f;
                        float y = HeightAt(heights, n, x0, z0, px, pz), s = 0.75f + (float)rng.NextDouble() * 0.6f, turn = (float)rng.NextDouble() * 6.28f;
                        int low = 4 + rng.Next(2);
                        for (int i = 0; i <= low; i++)
                        {
                            // A ring of clumps and one on top.
                            bool crown = i == low;
                            float ang = turn + i * 6.28f / low + (float)rng.NextDouble() * 0.4f, ring = crown ? 0f : 0.34f * s;
                            float w = s * (crown ? 0.85f : 0.72f) * (0.85f + (float)rng.NextDouble() * 0.3f);
                            Lump(bushes, Shape.Leaves, Finish.Leaf, rng, green * (crown ? 1.12f : 0.95f), new Vector3(px + Mathf.Cos(ang) * ring, y + (crown ? 0.5f : 0.24f) * s, pz + Mathf.Sin(ang) * ring),
                                new Vector3(w, w * 0.85f, w));
                        }
                        // In berry (red, purple or blue) or in flower (white, yellow or pink), now and then.
                        if (biome != Biome.Wasteland && rng.NextDouble() < 0.35)
                        {
                            var dot = BushDots[rng.Next(BushDots.Length)];
                            int dots = 9 + rng.Next(8);
                            for (int i = 0; i < dots; i++)
                            {
                                float ang = (float)rng.NextDouble() * 6.28f, rise = 0.1f + (float)rng.NextDouble() * 0.9f;  // up the dome
                                float r = Mathf.Cos(rise * 1.2f) * 0.6f * s, h = (0.15f + Mathf.Sin(rise * 1.2f) * 0.66f) * s, d = 0.06f + (float)rng.NextDouble() * 0.03f;
                                Lump(bushes, Shape.Sphere, Finish.Plain, rng, dot, new Vector3(px + Mathf.Cos(ang) * r, y + h, pz + Mathf.Sin(ang) * r), new Vector3(d, d, d));
                            }
                        }
                    }
                }
            if (grass.Verts.Count > 0)
                MakeGrass(grass, root);
            if (bushes.Count > 0)
                MakeBushes(bushes, root);
        }

        /// The ground's height at a point in the chunk, from its corner heights.
        static float HeightAt(float[] heights, int n, int x0, int z0, float px, float pz)
        {
            float u = px - (x0 - 0.5f), v = pz - (z0 - 0.5f);
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 2), j = Mathf.Clamp(Mathf.FloorToInt(v), 0, n - 2);
            float fu = Mathf.Clamp01(u - i), fv = Mathf.Clamp01(v - j);
            float a = heights[i * n + j], b = heights[(i + 1) * n + j], c = heights[i * n + j + 1], d = heights[(i + 1) * n + j + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, fu), Mathf.Lerp(c, d, fu), fv);
        }

        /// The grass's colour at a point in the chunk, blended between its corners as the ground's is.
        static Color TintAt(GroundBlend land, float px, float pz)
        {
            int n = land.N;
            float u = px - (land.X0 - 0.5f), v = pz - (land.Z0 - 0.5f);
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 2), j = Mathf.Clamp(Mathf.FloorToInt(v), 0, n - 2);
            float fu = Mathf.Clamp01(u - i), fv = Mathf.Clamp01(v - j);
            return Color.Lerp(Color.Lerp(land.Tint[i * n + j], land.Tint[(i + 1) * n + j], fu), Color.Lerp(land.Tint[i * n + j + 1], land.Tint[(i + 1) * n + j + 1], fu), fv);
        }

        static Material grassMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => grassMat = null;

        static void MakeGrass(Builder b, Transform root)
        {
            if (grassMat == null)
            {
                var shader = Visuals.OwnShader("Grass");
                if (shader == null)
                    return;  // the ground does without
                grassMat = new Material(shader) { mainTexture = Textures.Get(Textures.Kind.Blades) };
                grassMat.SetFloat("_Sway", GrassSway);
                grassMat.SetFloat("_Near", World.DetailCullDistance * 0.55f);
                grassMat.SetFloat("_Far", World.DetailCullDistance * 0.9f);
            }
            var mesh = new Mesh { name = "Grass", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = b.Verts.ToArray();
            mesh.normals = b.Normals.ToArray();
            mesh.uv = b.Uv.ToArray();
            mesh.uv2 = b.Tall.ToArray();
            mesh.colors = b.Colours.ToArray();
            mesh.triangles = b.Tris.ToArray();
            mesh.RecalculateBounds();
            Show("Grass", mesh, new[] { grassMat }, root).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static readonly Color[] BushDots =
        {
            new Color(0.8f, 0.12f, 0.12f), new Color(0.45f, 0.15f, 0.5f), new Color(0.25f, 0.3f, 0.75f),
            new Color(0.95f, 0.95f, 0.9f), new Color(0.95f, 0.85f, 0.25f), new Color(0.95f, 0.55f, 0.7f),
        };

        /// One piece of a bush (a clump of leaves, a berry or a flower), turned some random way.
        static void Lump(Dictionary<Finish, ModelBuilder.Batch> bushes, Shape shape, Finish finish, System.Random rng, Color c, Vector3 at, Vector3 size)
        {
            if (!bushes.TryGetValue(finish, out var batch))
                bushes[finish] = batch = new ModelBuilder.Batch();
            var turn = Quaternion.Euler(shape == Shape.Leaves ? 0f : rng.Next(360), rng.Next(360), 0f);
            ModelBuilder.AddForm(batch, shape == Shape.Sphere ? Shapes.Bead : Shapes.Get(shape, rng.Next(Shapes.Variants)), shape, finish, c, size, Matrix4x4.TRS(at, turn, size));
        }

        static void MakeBushes(Dictionary<Finish, ModelBuilder.Batch> bushes, Transform root)
        {
            var mesh = ModelBuilder.ToMesh(bushes, "Bushes", BushSway, out var mats);
            Show("Bushes", mesh, mats, root);
        }

        static MeshRenderer Show(string name, Mesh mesh, Material[] mats, Transform root)
        {
            var go = new GameObject(name);
            go.layer = World.DetailLayer;
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            go.AddComponent<OwnedMesh>().Mesh = mesh;
            return r;
        }
    }
}
