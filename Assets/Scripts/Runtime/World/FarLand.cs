using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Epacenur.Core;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// The land past the loaded chunks, out to where the air hides it: the same hills, forests and towns, drawn
    /// simply (a coarse ground, a flat picture for each tree, a box and a roof for each house), so there's always a
    /// horizon to walk towards. Its own threads work it out in pieces, nearest first, at the lowest priority; the main
    /// thread only hands the finished meshes to Unity, one a frame. Where a chunk is loaded the ground here dips out
    /// of sight and the trees and houses vanish (a small picture of which chunks are loaded, _EpNear, tells the shaders),
    /// so chunks coming and going leaves no gaps and rebuilds nothing.
    public sealed class FarLand
    {
        const int Size = 128, Step = 4, N = Size / Step;  // tiles across a piece; tiles between its ground's corners
        const int Reach = 720;                           // how far out it goes, in tiles
        const int Marks = 128;                           // chunks across the picture of what's loaded (it repeats: 2048 tiles)

        /// One square of far land.
        sealed class Piece
        {
            public int X, Z;                   // its corner, in tiles
            public GameObject Root;
            public MeshRenderer Land;
            public float[] Heights;            // once its land's worked out
            public bool LandTaken, StandingTaken;
            public volatile bool Dropped;
        }

        /// A finished mesh's corners, on their way to the main thread.
        sealed class Work
        {
            public Piece Piece;
            public bool Standing;              // trees and houses (or else the ground)
            public readonly List<Vector3> Verts = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<Vector2> Uv = new List<Vector2>(), Uv2 = new List<Vector2>(), Uv3 = new List<Vector2>();
            public readonly List<int> Tris = new List<int>();
        }

        /// How a kind of tree looks from afar.
        struct TreeLook { public int Picture; public Color Colour; public float Half, Height; }

        readonly Overworld ow;
        readonly Transform root;
        readonly Material land, standing;
        readonly bool linear;                  // the colours the shaders work in (asked for on the main thread)
        readonly Dictionary<NodeDef, TreeLook> looks = new Dictionary<NodeDef, TreeLook>();
        readonly Dictionary<long, Piece> pieces = new Dictionary<long, Piece>();
        readonly object gate = new object();
        readonly List<Piece> wanted = new List<Piece>();  // still to work out, nearest first
        readonly ConcurrentQueue<Work> done = new ConcurrentQueue<Work>();
        readonly Texture2D near;
        readonly Color32[] marks = new Color32[Marks * Marks];
        readonly HashSet<long> loaded = new HashSet<long>();
        Tile around = new Tile(int.MinValue, 0);
        bool marksChanged = true;
        int working;
        volatile bool stop;

        /// Whether there's any of it still to come.
        public bool Busy
        {
            get
            {
                lock (gate)
                    return wanted.Count > 0 || working > 0 || !done.IsEmpty;
            }
        }

        /// The far land, or null if its shaders are missing.
        public static FarLand Create(Overworld ow, Transform parent, Material ground)
        {
            var trees = Visuals.OwnShader("FarTrees");
            return trees == null || ground == null ? null : new FarLand(ow, parent, ground, trees);
        }

        FarLand(Overworld ow, Transform parent, Material ground, Shader trees)
        {
            this.ow = ow;
            root = new GameObject("Far land").transform;
            root.SetParent(parent, false);
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            land = new Material(ground) { renderQueue = 2010 };  // after what's nearby, which hides most of it
            land.SetFloat("_Sink", 16f);
            standing = new Material(trees) { mainTexture = Textures.Get(Textures.Kind.FarTrees) };
            near = new Texture2D(Marks, Marks, TextureFormat.RGBA32, false, true) { name = "Loaded chunks", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            foreach (var n in ContentDb.Current.Nodes)
                if (n.Look == NodeLook.Tree)
                    looks[n] = LookOf(n);
            int threads = Mathf.Clamp(SystemInfo.processorCount - 2, 1, 3);
            for (int i = 0; i < threads; i++)
                new Thread(Loop) { IsBackground = true, Name = "Far land", Priority = System.Threading.ThreadPriority.Lowest }.Start();
        }

        public void Stop()
        {
            stop = true;
            lock (gate)
                Monitor.PulseAll(gate);
            foreach (var p in pieces.Values)
                Drop(p);
            pieces.Clear();
            UnityEngine.Object.Destroy(near);
            UnityEngine.Object.Destroy(land);
            UnityEngine.Object.Destroy(standing);
        }

        public void Show(bool on) => root.gameObject.SetActive(on);

        // ---- On the main thread ----

        static int Mark(int chunk) => ((chunk % Marks) + Marks) % Marks;

        /// A chunk's been loaded or unloaded.
        public void Loaded(int cx, int cz, bool on)
        {
            if (on)
                loaded.Add(ChunkedGrid.Key(cx, cz));
            else
                loaded.Remove(ChunkedGrid.Key(cx, cz));
            byte b = on ? (byte)255 : (byte)0;
            marks[Mark(cz) * Marks + Mark(cx)] = new Color32(b, b, b, b);
            marksChanged = true;
        }

        /// Every frame: keeps the land round `at` coming, and shows what's finished.
        public void Update(Tile at)
        {
            var here = new Tile(Mathf.FloorToInt(at.X / 32f), Mathf.FloorToInt(at.Z / 32f));
            if (here != around)
            {
                around = here;
                Ask(at);
            }
            if (done.TryDequeue(out var work) && !work.Piece.Dropped)
                Finish(work);
            if (!marksChanged)
                return;
            marksChanged = false;
            near.SetPixels32(marks);
            near.Apply(false);
            Shader.SetGlobalTexture("_EpNear", near);
            foreach (var p in pieces.Values)
                if (p.Land != null)
                    p.Land.enabled = !Covered(p);
        }

        /// Whether a piece is all under loaded chunks, with one more all round (so none of it shows).
        bool Covered(Piece p)
        {
            int cx = Mathf.FloorToInt(p.X / (float)Overworld.ChunkSize), cz = Mathf.FloorToInt(p.Z / (float)Overworld.ChunkSize), n = Size / Overworld.ChunkSize;
            for (int x = -1; x <= n; x++)
                for (int z = -1; z <= n; z++)
                    if (!loaded.Contains(ChunkedGrid.Key(cx + x, cz + z)))
                        return false;
            return true;
        }

        static float DistanceTo(Piece p, Tile at)
        {
            float dx = Mathf.Max(0f, Mathf.Max(p.X - at.X, at.X - p.X - Size)), dz = Mathf.Max(0f, Mathf.Max(p.Z - at.Z, at.Z - p.Z - Size));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void Ask(Tile at)
        {
            List<long> far = null;
            foreach (var pair in pieces)
                if (DistanceTo(pair.Value, at) > Reach + Size / 2)
                    (far ?? (far = new List<long>())).Add(pair.Key);
            if (far != null)
                foreach (var key in far)
                {
                    Drop(pieces[key]);
                    pieces.Remove(key);
                }
            var fresh = new List<Piece>();
            int r = Reach / Size + 1, px = Mathf.FloorToInt(at.X / (float)Size), pz = Mathf.FloorToInt(at.Z / (float)Size);
            for (int x = px - r; x <= px + r; x++)
                for (int z = pz - r; z <= pz + r; z++)
                {
                    long key = ChunkedGrid.Key(x, z);
                    var p = new Piece { X = x * Size, Z = z * Size };
                    if (pieces.ContainsKey(key) || DistanceTo(p, at) > Reach)
                        continue;
                    pieces[key] = p;
                    fresh.Add(p);
                }
            lock (gate)
            {
                wanted.RemoveAll(p => p.Dropped);
                wanted.AddRange(fresh);
                wanted.Sort((a, b) => DistanceTo(a, at).CompareTo(DistanceTo(b, at)));
                Monitor.PulseAll(gate);
            }
        }

        static void Drop(Piece p)
        {
            p.Dropped = true;
            if (p.Root == null)
                return;
            foreach (var f in p.Root.GetComponentsInChildren<MeshFilter>())
                UnityEngine.Object.Destroy(f.sharedMesh);
            UnityEngine.Object.Destroy(p.Root);
        }

        void Finish(Work w)
        {
            var p = w.Piece;
            if (p.Root == null)
            {
                p.Root = new GameObject("Far " + p.X + ", " + p.Z);
                p.Root.transform.SetParent(root, false);
                p.Root.transform.localPosition = new Vector3(p.X - 0.5f, 0f, p.Z - 0.5f);
            }
            if (w.Verts.Count == 0)
                return;
            var mesh = new Mesh { name = w.Standing ? "Far trees" : "Far ground" };
            mesh.SetVertices(w.Verts);
            mesh.SetNormals(w.Normals);
            mesh.SetColors(w.Colours);
            mesh.SetUVs(0, w.Uv);
            mesh.SetUVs(1, w.Uv2);
            if (w.Standing)
                mesh.SetUVs(2, w.Uv3);
            mesh.SetTriangles(w.Tris, 0);
            var b = mesh.bounds;
            b.Expand(new Vector3(8f, 24f, 8f));  // the shaders move its corners
            mesh.bounds = b;
            mesh.UploadMeshData(true);
            var go = new GameObject(mesh.name) { layer = World.FarLayer };  // drawn right out to the far clip
            go.transform.SetParent(p.Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = w.Standing ? standing : land;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (w.Standing)
                return;
            p.Land = r;
            r.enabled = !Covered(p);
        }

        // ---- How things look from afar (worked out once, on the main thread) ----

        const int Round = 0, Pine = 1, Willow = 2, Bare = 3;

        static TreeLook LookOf(NodeDef def)
        {
            float half = 0.5f, top = 1f, weight = 0f;
            float r = 0f, g = 0f, b = 0f;
            int boughs = 0, fronds = 0, leaves = 0;
            Action<Model, Vec3> look = null;
            look = (m, at) =>
            {
                foreach (var p in m.Parts)
                {
                    bool leafy = p.Shape == Shape.Leaves || p.Shape == Shape.Boughs || p.Shape == Shape.Fronds;
                    if (p.Shape == Shape.Boughs) boughs++;
                    if (p.Shape == Shape.Fronds) fronds++;
                    if (p.Shape == Shape.Leaves) leaves++;
                    float x = Mathf.Abs((float)(at.X + p.Position.X)), y = (float)(at.Y + p.Position.Y), z = Mathf.Abs((float)(at.Z + p.Position.Z));
                    top = Mathf.Max(top, y + (float)p.Scale.Y * (p.Shape == Shape.Cylinder || p.Shape == Shape.Capsule ? 0.9f : 0.42f));
                    half = Mathf.Max(half, Mathf.Max(x, z) + (leafy ? (float)p.Scale.X * 0.42f : 0.2f));
                    float w = leafy ? 1000f : 1f;  // the bark's colour only counts with no leaves
                    r += p.Colour.R * w;
                    g += p.Colour.G * w;
                    b += p.Colour.B * w;
                    weight += w;
                }
                foreach (var c in m.Children)
                    look(c.Model, new Vec3(at.X + c.Position.X, at.Y + c.Position.Y, at.Z + c.Position.Z));
            };
            look(def.Model, new Vec3(0f, 0f, 0f));
            int picture = boughs > 0 ? Pine : fronds > 0 ? Willow : leaves > 0 ? Round : Bare;
            return new TreeLook { Picture = picture, Half = half, Height = top, Colour = Visuals.Working(new Color(r / weight, g / weight, b / weight)) };
        }

        // ---- On its own threads ----

        void Loop()
        {
            while (!stop)
            {
                Piece piece = null;
                bool stand = false;
                lock (gate)
                {
                    while (!stop && piece == null)
                    {
                        // All the ground first, then what stands on it.
                        foreach (var p in wanted)
                            if (!p.LandTaken)
                            {
                                piece = p;
                                p.LandTaken = true;
                                break;
                            }
                        if (piece == null)
                            foreach (var p in wanted)
                                if (!p.StandingTaken && p.Heights != null)
                                {
                                    piece = p;
                                    stand = p.StandingTaken = true;
                                    break;
                                }
                        if (piece == null)
                            Monitor.Wait(gate);
                    }
                    if (stop)
                        return;
                    if (stand)
                        wanted.Remove(piece);
                    working++;
                }
                try
                {
                    var w = new Work { Piece = piece, Standing = stand };
                    if (stand)
                        Stand(w);
                    else
                        Lay(w);
                    if (!stop)
                        done.Enqueue(w);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Far land: " + e);
                }
                lock (gate)
                {
                    working--;
                    Monitor.PulseAll(gate);
                }
            }
        }

        Color Working(Color c) => linear ? c.linear : c;

        /// The ground: a corner every few tiles, with the same colours and cover the chunks' ground has (GroundBlend).
        void Lay(Work w)
        {
            var p = w.Piece;
            const int M = N + 3;  // with one more corner all round, for the slopes
            var h = new float[M * M];
            for (int i = 0; i < M; i++)
                for (int j = 0; j < M; j++)
                    h[i * M + j] = (float)ow.FarElevation(p.X - 0.5 + (i - 1) * Step, p.Z - 0.5 + (j - 1) * Step);
            var kept = new float[(N + 1) * (N + 1)];
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= N; j++)
                {
                    int k = (i + 1) * M + j + 1;
                    float y = h[k], gx = (h[k + M] - h[k - M]) / (2f * Step), gz = (h[k + 1] - h[k - 1]) / (2f * Step);
                    kept[i * (N + 1) + j] = y;
                    var t = new Tile(p.X + i * Step, p.Z + j * Step);
                    w.Verts.Add(new Vector3(i * Step, y, j * Step));
                    w.Normals.Add(new Vector3(-gx, 1f, -gz).normalized);
                    // Coarse slopes are gentler than the real ones: count them for a bit more.
                    float slope = (Mathf.Abs(gx) + Mathf.Abs(gz)) * 1.25f, jitter = ((float)ow.Hash(t.X, t.Z, 91) - 0.5f) * 3f;
                    float snow = Smooth((y - ((float)Overworld.SnowLine - 1f + jitter)) / 4f);
                    float rocky = Mathf.Max(Smooth((slope - 0.95f) / 0.35f), Smooth((y - ((float)Overworld.RockLine - 1f + jitter)) / 4f));
                    float earth = Smooth((slope - 0.5f) / 0.3f) * (1f - rocky) * (1f - snow);
                    var c = Working(World.GroundTint(Ground.Grass, ow.BiomeAt(t), World.DangerBand(ow.Danger(t))));
                    c *= 1f - 0.45f * (float)ow.FarWoods(t);  // in the trees' shade
                    w.Colours.Add(new Color(c.r, c.g, c.b, snow));
                    w.Uv2.Add(new Vector2(earth, rocky * (1f - snow)));
                    ow.FarWater(t.X - 0.5, t.Z - 0.5, out double river, out double pond);
                    w.Uv.Add(new Vector2((float)river, (float)pond));
                    if (i == N || j == N)
                        continue;
                    int v = i * (N + 1) + j;
                    // Split each square the way that follows the ground best.
                    if (Mathf.Abs(h[k] - h[k + M + 1]) < Mathf.Abs(h[k + M] - h[k + 1]))
                        Add(w.Tris, v, v + 1, v + N + 2, v, v + N + 2, v + N + 1);
                    else
                        Add(w.Tris, v, v + 1, v + N + 1, v + 1, v + N + 2, v + N + 1);
                }
            p.Heights = kept;
        }

        static void Add(List<int> list, int a, int b, int c, int d, int e, int f)
        {
            list.Add(a); list.Add(b); list.Add(c);
            list.Add(d); list.Add(e); list.Add(f);
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// The far ground's height at a spot in a piece.
        static float HeightIn(Piece p, float x, float z)
        {
            float gx = Mathf.Clamp(x / Step, 0f, N - 0.001f), gz = Mathf.Clamp(z / Step, 0f, N - 0.001f);
            int i = (int)gx, j = (int)gz, k = i * (N + 1) + j;
            float fx = gx - i, fz = gz - j;
            var h = p.Heights;
            return Mathf.Lerp(Mathf.Lerp(h[k], h[k + N + 1], fx), Mathf.Lerp(h[k + 1], h[k + N + 2], fx), fz);
        }

        /// The trees and the towns' houses and walls.
        void Stand(Work w)
        {
            var p = w.Piece;
            int x0 = FloorDiv(p.X, 3), x1 = FloorDiv(p.X + Size - 1, 3), z0 = FloorDiv(p.Z, 3), z1 = FloorDiv(p.Z + Size - 1, 3);
            for (int cx = x0; cx <= x1 && !p.Dropped; cx++)
                for (int cz = z0; cz <= z1; cz++)
                {
                    if (!ow.FarTree(cx, cz, out var t) || t.X < p.X || t.Z < p.Z || t.X >= p.X + Size || t.Z >= p.Z + Size)
                        continue;
                    var def = Spawning.NodeAt(ow, t, Terrain.Tree);
                    if (def != null && looks.TryGetValue(def, out var look))
                        Tree(w, t, look);
                }
            const int per = Size / Overworld.RegionSize;
            int rx = Overworld.RegionOf(p.X), rz = Overworld.RegionOf(p.Z);
            for (int i = 0; i < per; i++)
                for (int j = 0; j < per; j++)
                {
                    var plan = ow.Plan(rx + i, rz + j);
                    if (plan.Kind == RegionKind.Town)
                        Town(w, plan);
                }
        }

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a + 1) / b - 1;

        void Tree(Work w, Tile t, TreeLook look)
        {
            float x = t.X - w.Piece.X + 0.5f, z = t.Z - w.Piece.Z + 0.5f, size = 0.92f + (float)ow.Hash(t.X, t.Z, 92) * 0.16f;
            var at = new Vector3(x, HeightIn(w.Piece, x, z) - 0.15f, z);
            float half = look.Half * size, high = look.Height * size, u = (look.Picture % 2) * 0.5f, v = (look.Picture / 2) * 0.5f;
            float wide = look.Picture == Bare ? 0.44f : 0.5f;
            if (ow.Hash(t.X, t.Z, 93) < 0.5)
            {
                u += wide;
                wide = -wide;
            }
            int k = w.Verts.Count;
            for (int i = 0; i < 4; i++)
            {
                w.Verts.Add(at);
                w.Normals.Add(Vector3.zero);  // no way of its own: the shader stands it up facing the camera
                w.Colours.Add(look.Colour);
                w.Uv.Add(new Vector2(u + (i % 2) * wide, v + (i / 2) * 0.5f));
                w.Uv2.Add(new Vector2(i % 2 == 0 ? -half : half, i / 2 * high));
                w.Uv3.Add(Vector2.zero);
            }
            Add(w.Tris, k, k + 2, k + 1, k + 1, k + 2, k + 3);
        }

        static readonly Color Slates = new Color(0.23f, 0.26f, 0.32f), RedTiles = new Color(0.5f, 0.2f, 0.13f), Straw = new Color(0.6f, 0.49f, 0.27f);
        static readonly Color Lime = new Color(0.66f, 0.62f, 0.52f), Masonry = new Color(0.45f, 0.43f, 0.39f), Timber = new Color(0.36f, 0.25f, 0.16f);

        /// A town: a box with a roof on for each building, and its ring of walls.
        void Town(Work w, RegionPlan plan)
        {
            int n = 0;
            foreach (var b in plan.Buildings)
            {
                n++;
                var a = b.Footprint;
                float y = (float)ow.PadHeight(plan, b), wide = a.Width * 0.5f - 0.1f, deep = a.Height * 0.5f - 0.1f;
                var mid = new Vector3(a.X + (a.Width - 1) * 0.5f, y - 0.5f, a.Z + (a.Height - 1) * 0.5f);
                double roll = ow.Hash(plan.RX * 31 + n, plan.RZ, 94);
                var roof = Working(roll < 0.55 ? Slates : roll < 0.8 ? RedTiles : Straw);
                var wall = Working(roll < 0.3 ? Masonry : roll < 0.7 ? Lime : Timber);
                House(w, mid, wide, deep, 2.9f, Mathf.Min(wide, deep) * 0.8f, wall, roof);
            }
            if (plan.Walls.Width <= 0)
                return;
            var r = plan.Walls;
            var stone = Working(plan.StoneWalls ? Masonry : Timber);
            float high = plan.StoneWalls ? 2.8f : 1.7f;
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                int len = alongX ? r.Width : r.Height;
                for (int i = 0; i < len; i += 6)
                {
                    float l = Mathf.Min(6, len - i), at = i + l * 0.5f - 0.5f;
                    float x = alongX ? r.X + at : side == 2 ? r.X : r.XMax - 1, z = alongX ? (side == 0 ? r.Z : r.ZMax - 1) : r.Z + at;
                    House(w, new Vector3(x, (float)ow.Elevation(Mathf.Round(x), Mathf.Round(z)) - 1f, z), alongX ? l * 0.5f : 0.4f, alongX ? 0.4f : l * 0.5f, high + 1f, 0f, stone, stone);
                }
            }
        }

        /// A box from the ground up to `high`, with a ridged roof rising `rise` over it (or a flat top), about a spot.
        void House(Work w, Vector3 mid, float wide, float deep, float high, float rise, Color wall, Color roof)
        {
            mid -= new Vector3(w.Piece.X - 0.5f, 0f, w.Piece.Z - 0.5f);
            float eave = rise > 0f ? 0.35f : 0f;
            Func<float, float, float, Vector3> at = (x, y, z) => new Vector3(x * wide, y, z * deep);
            Face(w, mid, wall, at(-1, 0, -1), at(-1, high, -1), at(1, high, -1), at(1, 0, -1));
            Face(w, mid, wall, at(1, 0, 1), at(1, high, 1), at(-1, high, 1), at(-1, 0, 1));
            Face(w, mid, wall, at(-1, 0, 1), at(-1, high, 1), at(-1, high, -1), at(-1, 0, -1));
            Face(w, mid, wall, at(1, 0, -1), at(1, high, -1), at(1, high, 1), at(1, 0, 1));
            if (rise <= 0f)
            {
                Face(w, mid, roof, at(-1, high, -1), at(-1, high, 1), at(1, high, 1), at(1, high, -1));
                return;
            }
            // The ridge runs along the longer side.
            bool alongX = wide >= deep;
            float a = (alongX ? wide : deep) + eave, c = (alongX ? deep : wide) + eave, low = high - rise * eave / c;
            Func<float, float, float, Vector3> r = (l, y, s) => alongX ? new Vector3(l * a, y, s * c) : new Vector3(-s * c, y, l * a);
            Face(w, mid, roof, r(-1, low, -1), r(-1, high + rise, 0), r(1, high + rise, 0), r(1, low, -1));
            Face(w, mid, roof, r(1, low, 1), r(1, high + rise, 0), r(-1, high + rise, 0), r(-1, low, 1));
            float e = (a - eave) / a, f = (c - eave) / c;
            Face(w, mid, wall, r(-e, high, f), r(-e, high + rise * 0.96f, 0), r(-e, high + rise * 0.96f, 0), r(-e, high, -f));
            Face(w, mid, wall, r(e, high, -f), r(e, high + rise * 0.96f, 0), r(e, high + rise * 0.96f, 0), r(e, high, f));
        }

        static readonly Vector2 Plain = new Vector2(0.97f, 0.75f);  // the solid patch in the trees' picture

        /// A flat face about `mid` (clockwise from its front).
        static void Face(Work w, Vector3 mid, Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var n = Vector3.Cross(b - a, d - a).normalized;
            int k = w.Verts.Count;
            for (int i = 0; i < 4; i++)
            {
                var v = i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
                w.Verts.Add(mid + v);
                w.Normals.Add(n);
                w.Colours.Add(colour);
                w.Uv.Add(Plain);
                w.Uv2.Add(Vector2.zero);
                w.Uv3.Add(new Vector2(-v.x, -v.z));  // back to its middle, which says whether it shows
            }
            Add(w.Tris, k, k + 1, k + 2, k, k + 2, k + 3);
        }
    }
}
