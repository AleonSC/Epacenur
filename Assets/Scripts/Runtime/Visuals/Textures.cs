using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// The textures everything wears, worked out from noise (there are no art assets). Each is a height map turned
    /// into what the shaders want: red and green say how the surface slopes (its bumps), blue how light it is (half:
    /// as its colour is), alpha how high. They all tile. The numbers are worked out on other threads from the start
    /// (Prepare), so making the textures when they're first wanted is quick.
    public static class Textures
    {
        public enum Kind { Noise, Grass, Earth, Rock, Snow, Plaster, Wood, Planks, Bark, Stone, Brick, Cobble, Thatch, Tiles, Slate, Shingles, Cloth, Gravel, Ripples, Leaf, Needle, Frond, Petal, Blades, FarTrees }

        const int Size = 256;

        sealed class Pixels
        {
            public Color32[] Data;
            public int W, H;
            public bool Clamp, CutOut;
        }

        static readonly Dictionary<Kind, Task<Pixels>> work = new Dictionary<Kind, Task<Pixels>>();
        static readonly Dictionary<Kind, Texture2D> made = new Dictionary<Kind, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => made.Clear();

        /// Starts working them all out (once; they're kept for as long as the game runs).
        public static void Prepare()
        {
            if (work.Count > 0)
                return;
            foreach (Kind k in Enum.GetValues(typeof(Kind)))
            {
                var kind = k;
                work[kind] = Task.Run(() => Paint(kind));
            }
        }

        public static Texture2D Get(Kind kind)
        {
            if (made.TryGetValue(kind, out var tex) && tex != null)
                return tex;
            Prepare();
            var p = work[kind].Result;
            tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true, true) { name = kind.ToString() };
            tex.wrapMode = p.Clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            if (p.CutOut)
                CutOutMips(tex, p);
            else
            {
                tex.SetPixels32(p.Data);
                tex.Apply();
            }
            return made[kind] = tex;
        }

        // ---- Noise ----

        /// Tiling value noise: `cells` lattice cells across, `octaves` of it, each half as strong. 0..1.
        static float[] Noise(int seed, int cells, int octaves, int cellsY = 0, float fall = 0.5f)
        {
            if (cellsY == 0)
                cellsY = cells;
            var sum = new float[Size * Size];
            var rng = new System.Random(seed);
            float strength = 1f, total = 0f;
            for (int o = 0; o < octaves; o++, cells *= 2, cellsY *= 2, strength *= fall)
            {
                if (cells > Size || cellsY > Size)
                    break;
                total += strength;
                var lattice = new float[cells * cellsY];
                for (int i = 0; i < lattice.Length; i++)
                    lattice[i] = (float)rng.NextDouble();
                for (int y = 0; y < Size; y++)
                {
                    float gy = y * cellsY / (float)Size;
                    int y0 = (int)gy, y1 = (y0 + 1) % cellsY;
                    float fy = gy - y0;
                    fy = fy * fy * (3f - 2f * fy);
                    for (int x = 0; x < Size; x++)
                    {
                        float gx = x * cells / (float)Size;
                        int x0 = (int)gx, x1 = (x0 + 1) % cells;
                        float fx = gx - x0;
                        fx = fx * fx * (3f - 2f * fx);
                        float a = lattice[y0 * cells + x0], b = lattice[y0 * cells + x1], c = lattice[y1 * cells + x0], d = lattice[y1 * cells + x1];
                        float low = a + (b - a) * fx, high = c + (d - c) * fx;
                        sum[y * Size + x] += (low + (high - low) * fy) * strength;
                    }
                }
            }
            for (int i = 0; i < sum.Length; i++)
                sum[i] /= total;
            return sum;
        }

        /// Tiling cells (one point in each of `cells` x `cellsY` squares): how far each spot is from its nearest
        /// point, how much further the next nearest is (0 on the line between two), and a number for its cell.
        static void Cells(int seed, int cells, int cellsY, float jitter, out float[] near, out float[] edge, out float[] id)
        {
            var rng = new System.Random(seed);
            int count = cells * cellsY;
            var px = new float[count];
            var py = new float[count];
            var num = new float[count];
            for (int i = 0; i < count; i++)
            {
                px[i] = 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter;
                py[i] = 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter;
                num[i] = (float)rng.NextDouble();
            }
            near = new float[Size * Size];
            edge = new float[Size * Size];
            id = new float[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float gx = x * cells / (float)Size, gy = y * cellsY / (float)Size;
                    int cx = (int)gx, cy = (int)gy;
                    float best = 9f, next = 9f, who = 0f;
                    for (int i = -1; i <= 1; i++)
                        for (int j = -1; j <= 1; j++)
                        {
                            int c = ((cy + j + cellsY) % cellsY) * cells + (cx + i + cells) % cells;
                            float dx = cx + i + px[c] - gx, dy = cy + j + py[c] - gy;
                            float d = dx * dx + dy * dy;
                            if (d < best)
                            {
                                next = best;
                                best = d;
                                who = num[c];
                            }
                            else if (d < next)
                                next = d;
                        }
                    int k = y * Size + x;
                    near[k] = Mathf.Sqrt(best);
                    edge[k] = Mathf.Sqrt(next) - near[k];
                    id[k] = who;
                }
        }

        static float Step(float from, float to, float x)
        {
            float t = (x - from) / (to - from);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        static byte Byte(float v) => (byte)(v <= 0f ? 0 : v >= 1f ? 255 : (int)(v * 255f + 0.5f));

        /// A height map and how light it is, as pixels. `bump`: how steep its slopes are.
        static Pixels Relief(float[] height, float[] shade, float bump)
        {
            var data = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int k = y * Size + x;
                    float dx = height[y * Size + (x + 1) % Size] - height[y * Size + (x + Size - 1) % Size];
                    float dy = height[((y + 1) % Size) * Size + x] - height[((y + Size - 1) % Size) * Size + x];
                    data[k] = new Color32(Byte(0.5f + dx * bump), Byte(0.5f + dy * bump), Byte(shade[k]), Byte(height[k]));
                }
            return new Pixels { Data = data, W = Size, H = Size };
        }

        static float[] Map(Func<int, float> f)
        {
            var a = new float[Size * Size];
            for (int i = 0; i < a.Length; i++)
                a[i] = f(i);
            return a;
        }

        /// Adds short strokes (blades, grit, straws) to a height map, wrapping round its edges.
        static void Strokes(float[] h, int seed, int count, int minLen, int maxLen, float lean, float width, float strength)
        {
            var rng = new System.Random(seed);
            for (int s = 0; s < count; s++)
            {
                float x = (float)rng.NextDouble() * Size, y = (float)rng.NextDouble() * Size;
                float a = ((float)rng.NextDouble() - 0.5f) * 2f * lean, dx = Mathf.Sin(a), dy = Mathf.Cos(a);
                int len = minLen + rng.Next(maxLen - minLen + 1);
                float lift = strength * (0.4f + 0.6f * (float)rng.NextDouble()) * (rng.Next(3) == 0 ? -1f : 1f);
                for (int i = 0; i < len; i++)
                {
                    float taper = 1f - i / (float)len, half = width * (0.4f + 0.6f * taper);
                    for (float w = -half; w <= half; w += 0.8f)
                    {
                        int px = (int)(x + dx * i + dy * w + Size * 4) % Size, py = (int)(y + dy * i - dx * w + Size * 4) % Size;
                        int k = py * Size + px;
                        float to = 0.5f + lift * (0.5f + 0.5f * taper);
                        h[k] += (to - h[k]) * 0.7f;
                    }
                }
            }
        }

        // ---- The textures ----

        static Pixels Paint(Kind kind)
        {
            switch (kind)
            {
                case Kind.Noise:
                {
                    var broad = Stretch(Noise(1, 4, 5));
                    var fine = Stretch(Noise(2, 16, 4));
                    Cells(3, 12, 12, 0.9f, out var near, out _, out _);
                    var grain = Noise(4, 128, 1);
                    var data = new Color32[Size * Size];
                    for (int i = 0; i < data.Length; i++)
                        data[i] = new Color32(Byte(broad[i]), Byte(fine[i]), Byte(near[i]), Byte(grain[i]));
                    return new Pixels { Data = data, W = Size, H = Size };
                }
                case Kind.Grass:
                {
                    var h = Noise(11, 16, 4);
                    var soft = Stretch(Noise(12, 8, 3));
                    Strokes(h, 13, 5200, 5, 14, 3.14f, 1f, 0.5f);
                    return Relief(h, Map(i => 0.5f + (h[i] - 0.5f) * 0.55f + (soft[i] - 0.5f) * 0.16f), 1.3f);
                }
                case Kind.Earth:
                {
                    var n = Stretch(Noise(21, 8, 5));
                    var fine = Noise(22, 64, 2);
                    Cells(23, 22, 22, 0.95f, out var near, out _, out var id);
                    var h = Map(i =>
                    {
                        // Clods and hollows, with a scatter of small stones.
                        float stone = id[i] > 0.72f ? Step(0.38f, 0.12f, near[i]) : 0f;
                        return n[i] * 0.45f + fine[i] * 0.2f + stone * 0.35f;
                    });
                    return Relief(h, Map(i => 0.4f + (n[i] - 0.5f) * 0.3f + (fine[i] - 0.5f) * 0.25f + (id[i] > 0.72f ? Step(0.34f, 0.14f, near[i]) * (0.08f + (id[i] - 0.72f) * 0.9f) : 0f)), 2f);
                }
                case Kind.Rock:
                {
                    // Broken layers: ledges running across, split by cracks that come and go, on faces tilted every way.
                    var n = Stretch(Noise(31, 4, 6));
                    var warp = Noise(32, 8, 3);
                    var layers = Stretch(Noise(34, 2, 4, 9, 0.6f));
                    var where = Stretch(Noise(35, 3, 2));
                    Cells(33, 4, 7, 0.98f, out _, out var edge, out var id);
                    Cells(36, 9, 17, 0.98f, out _, out var chips, out var chip);
                    var ridge = Map(i => 1f - Mathf.Abs(n[i] - 0.5f) * 2f);
                    var h = Map(i => 0.18f + layers[i] * 0.3f + ridge[i] * ridge[i] * 0.16f + (id[i] - 0.5f) * 0.14f + (chip[i] - 0.5f) * 0.09f + (n[i] - 0.5f) * 0.3f
                        + Mathf.Lerp(1f, Step(0f, 0.1f, edge[i] + (warp[i] - 0.5f) * 0.16f), Step(0.35f, 0.75f, where[i])) * 0.2f
                        + Mathf.Lerp(1f, Step(0f, 0.12f, chips[i]), Step(0.6f, 0.2f, where[i]) * 0.6f) * 0.12f);
                    return Relief(h, Map(i => 0.14f + h[i] * 0.62f + (warp[i] - 0.5f) * 0.16f), 2.6f);
                }
                case Kind.Snow:
                {
                    var n = Noise(41, 6, 4);
                    var grain = Noise(42, 128, 1);
                    return Relief(Map(i => n[i] * 0.8f + grain[i] * 0.05f), Map(i => 0.47f + (n[i] - 0.5f) * 0.1f + (grain[i] - 0.5f) * 0.05f), 1.2f);
                }
                case Kind.Gravel:
                {
                    Cells(51, 26, 26, 0.95f, out var near, out var edge, out var id);
                    var n = Noise(52, 16, 3);
                    var h = Map(i => Step(0f, 0.3f, edge[i]) * (0.55f + id[i] * 0.35f) + n[i] * 0.1f);
                    return Relief(h, Map(i => 0.24f + Step(0f, 0.22f, edge[i]) * (0.12f + id[i] * 0.28f) + (n[i] - 0.5f) * 0.12f), 1.4f);
                }
                case Kind.Cobble:
                {
                    // Rounded setts in rough rows, with earth between.
                    Cells(61, 11, 11, 0.55f, out var near, out var edge, out var id);
                    var n = Noise(62, 32, 3);
                    var h = Map(i => Step(0.02f, 0.34f, edge[i]) * 0.8f + (n[i] - 0.5f) * 0.12f);
                    return Relief(h, Map(i => 0.2f + Step(0.03f, 0.16f, edge[i]) * (0.2f + id[i] * 0.16f) + (n[i] - 0.5f) * 0.16f), 2f);
                }
                case Kind.Plaster:
                {
                    var n = Stretch(Noise(71, 4, 5));
                    var fine = Noise(72, 48, 2);
                    var h = Map(i => n[i] * 0.6f + fine[i] * 0.4f);
                    return Relief(h, Map(i => 0.47f + (n[i] - 0.5f) * 0.14f + (fine[i] - 0.5f) * 0.09f), 1.1f);
                }
                case Kind.Wood:
                case Kind.Planks:
                {
                    // Grain runs along x, in long wavering streaks; planks are boards of it, four to the texture.
                    bool planks = kind == Kind.Planks;
                    var streak = Noise(81, 3, 3, 48, 0.6f);
                    var fine = Noise(82, 6, 2, 128, 0.6f);
                    var bend = Noise(83, 4, 3);
                    var tone = new[] { 0.02f, -0.05f, 0.05f, -0.01f };
                    var h = Map(i =>
                    {
                        int x = i % Size, y = i / Size, y2 = (y + (int)((bend[i] - 0.5f) * 14f) + Size) % Size;
                        return streak[y2 * Size + x] * 0.6f + fine[y2 * Size + x] * 0.4f;
                    });
                    var shade = Map(i =>
                    {
                        int y = i / Size, b = y % 64;
                        float gap = planks && (b < 2 || b > 62) ? 0.42f : 1f;
                        return (0.46f + (h[i] - 0.5f) * 0.55f + (planks ? tone[y / 64] : 0f)) * gap;
                    });
                    return Relief(Map(i => planks && (i / Size % 64 < 2 || i / Size % 64 > 62) ? 0.15f : 0.4f + h[i] * 0.5f), shade, 1.1f);
                }
                case Kind.Bark:
                {
                    // Ridges run up it (y), split and wavering.
                    var bend = Noise(91, 4, 3);
                    var rid = Noise(92, 14, 3, 3, 0.55f);
                    var fine = Noise(93, 64, 2, 12);
                    var h = Map(i =>
                    {
                        int x = (i % Size + (int)((bend[i] - 0.5f) * 40f) + Size) % Size, y = i / Size;
                        float r = Mathf.Abs(rid[y * Size + x] - 0.5f) * 2f;
                        return Step(0f, 0.42f, r) * 0.7f + fine[y * Size + x] * 0.3f;
                    });
                    return Relief(h, Map(i => 0.14f + h[i] * 0.5f), 1.7f);
                }
                case Kind.Stone:
                {
                    // Dressed blocks in courses, four to the texture, each its own length and shade.
                    var n = Stretch(Noise(101, 8, 5));
                    return Blocks(102, 5, 3, 0.55f, 0.022f, n, 0.16f, 0.2f, 1.7f);
                }
                case Kind.Brick:
                {
                    var n = Noise(111, 32, 3);
                    return Blocks(112, 10, 4, 0f, 0.012f, n, 0.2f, 0.12f, 1.5f);
                }
                case Kind.Thatch:
                {
                    // Straw lying down the slope (y), laid in deep courses whose cut ends hang over the next.
                    var n = Noise(121, 128, 1, 8);
                    var bunch = Noise(122, 24, 2, 4);
                    var ragged = Noise(123, 32, 2, 2);
                    var h = Map(i =>
                    {
                        float v = i / Size / (float)Size * 3f + (ragged[i] - 0.5f) * 0.14f;
                        float f = v - Mathf.Floor(v);
                        return n[i] * 0.4f + bunch[i] * 0.35f + (1f - f) * 0.3f;
                    });
                    return Relief(h, Map(i =>
                    {
                        float v = i / Size / (float)Size * 3f + (ragged[i] - 0.5f) * 0.14f;
                        float f = v - Mathf.Floor(v);
                        return (0.32f + n[i] * 0.22f + (bunch[i] - 0.5f) * 0.24f) * (0.62f + 0.38f * Step(1f, 0.78f, f));
                    }), 1.6f);
                }
                case Kind.Tiles: return Courses(131, 6, 8, true);
                case Kind.Slate: return Courses(141, 7, 6, false);
                case Kind.Shingles: return Courses(151, 6, 9, false);
                case Kind.Cloth:
                {
                    var n = Noise(161, 8, 3);
                    var h = Map(i =>
                    {
                        int x = i % Size, y = i / Size;
                        float over = Mathf.Sin(x * 6.2831853f / 8f) * ((y / 4) % 2 == 0 ? 1f : -1f);
                        return 0.5f + over * 0.2f + (n[i] - 0.5f) * 0.4f;
                    });
                    return Relief(h, Map(i => 0.46f + (h[i] - 0.5f) * 0.16f), 0.6f);
                }
                case Kind.Ripples:
                {
                    // Small waves crossing: the red and green are all the water needs (their slopes); alpha places foam.
                    var a = Noise(171, 10, 3, 14);
                    var b = Noise(172, 14, 3, 10);
                    var foam = Stretch(Noise(173, 16, 3));
                    var h = Map(i => 1f - (Mathf.Abs(a[i] - 0.5f) + Mathf.Abs(b[i] - 0.5f)) * 1.6f);
                    var p = Relief(h, foam, 2.4f);
                    return p;
                }
                case Kind.Blades: return Blades();
                case Kind.FarTrees: return FarTrees();
                default: return Foliage(kind);
            }
        }

        /// Spreads a map over the whole of 0..1.
        static float[] Stretch(float[] a)
        {
            float lo = 9f, hi = -9f;
            foreach (var v in a)
            {
                lo = Mathf.Min(lo, v);
                hi = Mathf.Max(hi, v);
            }
            for (int i = 0; i < a.Length; i++)
                a[i] = (a[i] - lo) / (hi - lo);
            return a;
        }

        /// Courses of blocks: `rows` high, about `across` to a row, their lengths varying by `vary`, with joints
        /// `joint` wide (of the texture).
        static Pixels Blocks(int seed, int rows, int across, float vary, float joint, float[] rough, float roughness, float tones, float bump)
        {
            var rng = new System.Random(seed);
            var cuts = new float[rows][];
            var tone = new float[rows][];
            for (int r = 0; r < rows; r++)
            {
                cuts[r] = new float[across];
                tone[r] = new float[across];
                float shift = r % 2 * 0.5f / across;
                for (int c = 0; c < across; c++)
                {
                    cuts[r][c] = (c + 0.02f + ((float)rng.NextDouble() - 0.5f) * vary) / across + shift;
                    tone[r][c] = (float)rng.NextDouble() - 0.5f;
                }
            }
            var h = new float[Size * Size];
            var shade = new float[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int k = y * Size + x, r = y * rows / Size;
                    float v = y / (float)Size * rows - r, dy = Mathf.Min(v, 1f - v) / rows, u = x / (float)Size;
                    // The block it's in: the last cut before it (wrapping round), and how near its ends are.
                    int block = across - 1;
                    float left = cuts[r][across - 1] - 1f, right = cuts[r][0];
                    for (int c = 0; c < across; c++)
                        if (u >= cuts[r][c])
                        {
                            block = c;
                            left = cuts[r][c];
                            right = c + 1 < across ? cuts[r][c + 1] : cuts[r][0] + 1f;
                        }
                    if (u < cuts[r][0])
                    {
                        block = across - 1;
                        left = cuts[r][across - 1] - 1f;
                        right = cuts[r][0];
                    }
                    float d = Mathf.Min(dy, Mathf.Min(u - left, right - u)) + (rough[k] - 0.5f) * joint * 0.9f;
                    float face = Step(joint * 0.35f, joint * 1.1f, d);
                    h[k] = face * 0.6f + rough[k] * 0.3f;
                    shade[k] = Mathf.Lerp(0.33f, 0.47f + tone[r][block] * tones + (rough[k] - 0.5f) * roughness, face);
                }
            return Relief(h, shade, bump);
        }

        /// Roofing laid in overlapping courses (each hangs over the one below, down the slope: y), staggered.
        static Pixels Courses(int seed, int rows, int across, bool round)
        {
            var rng = new System.Random(seed);
            var tone = new float[rows * across];
            var drop = new float[rows * across];
            for (int i = 0; i < tone.Length; i++)
            {
                tone[i] = (float)rng.NextDouble() - 0.5f;
                drop[i] = (float)rng.NextDouble();
            }
            var rough = Noise(seed + 1, 32, 3);
            var h = new float[Size * Size];
            var shade = new float[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int k = y * Size + x;
                    float v = y / (float)Size * rows, u0 = x / (float)Size * across;
                    // A spot may be under the hanging end of the course above it.
                    float best = -1f, dark = 0.3f;
                    for (int over = 1; over >= 0; over--)
                    {
                        int row = (int)v + over;
                        float u = u0 + (row % 2) * 0.5f;
                        int col = (int)u % across, cell = row % rows * across + col;
                        float fu = u - Mathf.Floor(u), side = Mathf.Min(fu, 1f - fu);
                        float hang = round ? 0.42f * Mathf.Sqrt(Mathf.Max(0f, 1f - (fu * 2f - 1f) * (fu * 2f - 1f))) : 0.14f + drop[cell] * 0.12f;
                        float up = v - row + hang;      // how far up from the piece's lower end
                        if (up < 0f || side < 0.03f && over == 1)
                            continue;
                        float bulge = round ? 0.3f * Mathf.Sin(fu * 3.14159f) : 0f;
                        best = 0.85f - up * 0.42f + bulge * 0.4f + (rough[k] - 0.5f) * 0.12f;
                        dark = (0.47f + tone[cell] * 0.2f + (rough[k] - 0.5f) * 0.14f) * (0.6f + 0.4f * Step(0f, 0.07f, side)) * (0.72f + 0.28f * Step(1.1f, 0.55f, up));
                        break;
                    }
                    h[k] = Mathf.Clamp01(best);
                    shade[k] = dark;
                }
            return Relief(h, shade, 1.2f);
        }

        // ---- Leaves and grass (cut out by their alpha) ----

        /// Something to paint leaves on: a shade and a coverage a pixel.
        sealed class Canvas
        {
            public readonly int W, H;
            public readonly float[] Shade, Cover;

            public Canvas(int w, int h, float shade)
            {
                W = w;
                H = h;
                Shade = new float[w * h];
                Cover = new float[w * h];
                for (int i = 0; i < Shade.Length; i++)
                    Shade[i] = shade;
            }

            /// A leaf from (x, y), pointing along `angle`, `len` long and `wide` across at its widest, which is
            /// `belly` of the way along. Lighter on one side of its rib.
            public void Leaf(float x, float y, float angle, float len, float wide, float belly, float shade)
            {
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle), reach = len + wide;
                int x0 = Mathf.Max(0, (int)(x - reach)), x1 = Mathf.Min(W - 1, (int)(x + reach)), y0 = Mathf.Max(0, (int)(y - reach)), y1 = Mathf.Min(H - 1, (int)(y + reach));
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        float a = ((px - x) * dx + (py - y) * dy) / len, b = -(px - x) * dy + (py - y) * dx;
                        if (a < 0f || a > 1f)
                            continue;
                        float half = wide * 0.5f * (a < belly ? Mathf.Sin(a / belly * 1.5708f) : Mathf.Cos((a - belly) / (1f - belly) * 1.5708f));
                        float cover = Mathf.Clamp01(half - Mathf.Abs(b) + 0.5f);
                        if (cover <= 0f)
                            continue;
                        float rib = wide > 5f && Mathf.Abs(b) < 0.7f ? 0.07f : 0f;
                        float s = shade * (b > 0f ? 1.07f : 0.93f) * (0.86f + 0.2f * a) + rib;
                        int k = py * W + px;
                        Shade[k] = Mathf.Lerp(Shade[k], s, cover);
                        Cover[k] = Mathf.Max(Cover[k], cover);
                    }
            }

            public Pixels Done(bool clamp)
            {
                var data = new Color32[W * H];
                for (int i = 0; i < data.Length; i++)
                {
                    byte s = Byte(Shade[i]);
                    data[i] = new Color32(s, s, s, Byte(Cover[i]));
                }
                return new Pixels { Data = data, W = W, H = H, Clamp = clamp, CutOut = true };
            }
        }

        static Pixels Foliage(Kind kind)
        {
            var rng = new System.Random((int)kind * 77 + 5);
            var c = new Canvas(Size, Size, 0.4f);
            Func<float> Next = () => (float)rng.NextDouble();
            float mid = Size / 2f;
            switch (kind)
            {
                case Kind.Leaf:
                case Kind.Petal:
                    // A spray of leaves (or blossom) round the middle, the lowest painted first and darkest.
                    int leaves = kind == Kind.Leaf ? 150 : 190;
                    for (int i = 0; i < leaves; i++)
                    {
                        float up = i / (float)leaves, a = Next() * 6.283f, r = Mathf.Sqrt(Next()) * mid * 0.8f;
                        float x = mid + Mathf.Cos(a) * r, y = mid + Mathf.Sin(a) * r, turn = a + (Next() - 0.5f) * 2.4f;
                        float shade = 0.5f + up * 0.36f + (Next() - 0.5f) * 0.14f;
                        if (kind == Kind.Leaf)
                            c.Leaf(x, y, turn, 22f + Next() * 12f, 11f + Next() * 5f, 0.42f, shade);
                        else if (up < 0.25f)
                            c.Leaf(x, y, turn, 20f + Next() * 8f, 9f, 0.42f, shade * 0.62f);
                        else
                            for (int p = 0; p < 5; p++)
                                c.Leaf(x, y, turn + p * 1.2566f, 10f, 8f, 0.62f, shade * 1.06f);
                    }
                    break;
                case Kind.Needle:
                    // A flat bough: twigs either side of a stem that runs up the texture, thick with needles.
                    for (int side = 0; side < 2; side++)
                        for (int i = 0; i < 15; i++)
                        {
                            float y = 6f + i * 15.5f, len = (1f - i / 17f) * 112f, a = side == 0 ? 0.55f : 3.1416f - 0.55f;
                            a += (Next() - 0.5f) * 0.24f;
                            float dx = Mathf.Cos(a), dy = Mathf.Sin(a), tone = 0.6f + Next() * 0.16f;
                            for (float d = 2f; d < len; d += 3.1f)
                                for (int n = -1; n <= 1; n += 2)
                                    c.Leaf(mid + dx * d, y + dy * d, a + n * (0.62f + Next() * 0.3f), 13f + Next() * 7f, 3.4f, 0.4f, tone + d / 112f * 0.2f + (Next() - 0.5f) * 0.12f);
                        }
                    for (float y = 0f; y < Size - 8; y += 3f)
                        for (int n = -1; n <= 1; n += 2)
                            c.Leaf(mid, y, 1.5708f + n * 0.6f, 15f, 3.4f, 0.4f, 0.8f);
                    break;
                case Kind.Frond:
                    // Willow: long strands hanging down it (y runs up), with narrow leaves both sides.
                    for (int s = 0; s < 9; s++)
                    {
                        float x = 16f + s * 28f + (Next() - 0.5f) * 10f, end = Next() * 110f, sway = Next() * 6.283f, tone = 0.42f + Next() * 0.26f;
                        for (float y = Size - 1; y > end; y -= 7f)
                        {
                            float at = x + Mathf.Sin(sway + y * 0.02f) * 6f;
                            c.Leaf(at, y, -1.5708f, 9f, 2.4f, 0.5f, tone * 0.8f);
                            c.Leaf(at, y, -1.5708f + 0.5f + Next() * 0.25f, 18f, 5f, 0.4f, tone * 0.92f + Next() * 0.12f);
                            c.Leaf(at, y, -1.5708f - 0.5f - Next() * 0.25f, 18f, 5f, 0.4f, tone + Next() * 0.16f);
                        }
                    }
                    break;
            }
            return c.Done(true);
        }

        /// Whole trees as they look from far away, for FarLand: round (bottom left), pine (bottom right), willow (top
        /// left) and bare (top right), with a solid patch down the right-hand edge for its houses.
        static Pixels FarTrees()
        {
            var rng = new System.Random(77);
            var c = new Canvas(Size, Size, 0.35f);
            Func<float> Next = () => (float)rng.NextDouble();
            const float Up = 1.5708f, H = Size / 2;
            // Round and willow: a trunk, dark hollows, then leaves over them, lighter towards the top.
            for (int kind = 0; kind < 2; kind++)
            {
                float y0 = kind * H, mid = H / 2;
                c.Leaf(mid, y0 - 14f, Up, 90f, 13f, 0.3f, 0.24f);
                c.Leaf(mid, y0 + 32f, Up, 88f, 92f, 0.5f, 0.3f);
                for (int i = 0; i < 420; i++)
                {
                    float up = i / 420f, a = Next() * 6.283f, r = Mathf.Sqrt(Next());
                    float x = mid + Mathf.Cos(a) * r * 50f, y = y0 + 78f + Mathf.Sin(a) * r * 38f + Mathf.Sin(x * 0.17f + kind) * 5f;
                    float shade = 0.4f + (y - y0 - 36f) / 90f * 0.34f + (up - 0.5f) * 0.14f + (Next() - 0.5f) * 0.12f;
                    c.Leaf(x, y, a + (Next() - 0.5f) * 2f, 9f + Next() * 5f, 7f, 0.45f, shade);
                }
                if (kind == 1)
                    for (int i = 0; i < 90; i++)
                    {
                        float x = 7f + Next() * (H - 14f), top = y0 + 70f + Next() * 26f;
                        c.Leaf(x, top, -Up + (Next() - 0.5f) * 0.12f, 46f + Next() * 18f, 5f, 0.3f, 0.48f + Next() * 0.22f);
                    }
            }
            // Pine: a trunk and tiers of boughs, each narrower than the one below.
            {
                float mid = H * 1.5f;
                c.Leaf(mid, -14f, Up, 80f, 9f, 0.3f, 0.24f);
                for (int tier = 0; tier < 12; tier++)
                {
                    float y = 22f + tier * 8.6f, half = 52f * (1f - tier / 12.5f);
                    c.Leaf(mid, y - 6f, Up, 30f, half * 1.3f, 0.35f, 0.32f);
                    for (int i = 0; i < 16; i++)
                    {
                        float side = i % 2 == 0 ? 1f : -1f, along = Next();
                        float angle = side > 0f ? -0.3f - Next() * 0.35f : 3.1416f + 0.3f + Next() * 0.35f;
                        c.Leaf(mid + side * along * half * 0.45f, y + 7f - along * 3f, angle, half * (0.62f - along * 0.2f) + 5f, 7.5f, 0.35f, 0.44f + tier * 0.012f + Next() * 0.2f);
                    }
                }
            }
            // Bare: a trunk forking into crooked branches.
            {
                float mid = H + 56f;
                Action<float, float, float, float, float, int> branch = null;
                branch = (x, y, angle, len, wide, left) =>
                {
                    c.Leaf(x, y, angle, len * 1.12f, wide, 0.2f, 0.5f + Next() * 0.14f);
                    if (left == 0)
                        return;
                    for (int i = 0; i < 3; i++)
                    {
                        float t = 0.5f + i * 0.22f;
                        branch(x + Mathf.Cos(angle) * len * t, y + Mathf.Sin(angle) * len * t, angle + (i - 1) * 0.62f + (Next() - 0.5f) * 0.4f, len * 0.6f, wide * 0.6f, left - 1);
                    }
                };
                branch(mid, H, Up, 52f, 11f, 3);
                for (int y = (int)H; y < Size; y++)
                    for (int x = Size - 16; x < Size; x++)
                    {
                        c.Shade[y * Size + x] = 0.66f;
                        c.Cover[y * Size + x] = 1f;
                    }
            }
            return c.Done(true);
        }

        /// Blades of grass standing side by side, their feet along the bottom.
        static Pixels Blades()
        {
            var rng = new System.Random(501);
            var c = new Canvas(Size, Size / 2, 0.6f);
            for (int i = 0; i < 46; i++)
            {
                float up = i / 46f, x = 10f + (float)rng.NextDouble() * (Size - 20f), h = (0.96f - up * 0.5f) * c.H * (0.7f + (float)rng.NextDouble() * 0.3f);
                float lean = ((float)rng.NextDouble() - 0.5f) * 0.5f, wide = 4.2f + (float)rng.NextDouble() * 2.6f, shade = 0.62f + up * 0.24f + ((float)rng.NextDouble() - 0.5f) * 0.12f;
                for (int y = 0; y < (int)h; y++)
                {
                    float t = y / h, at = x + lean * t * t * h, half = wide * 0.5f * Mathf.Sqrt(1f - t * t * 0.98f);
                    for (int px = Mathf.Max(0, (int)(at - half - 1f)); px <= Mathf.Min(c.W - 1, (int)(at + half + 1f)); px++)
                    {
                        float cover = Mathf.Clamp01(half - Mathf.Abs(px - at) + 0.5f);
                        int k = y * c.W + px;
                        c.Shade[k] = Mathf.Lerp(c.Shade[k], shade * (px > at ? 1.06f : 0.94f), cover);
                        c.Cover[k] = Mathf.Max(c.Cover[k], cover);
                    }
                }
            }
            return c.Done(true);
        }

        /// A cut-out texture with smaller versions that keep as much of it showing: averaging thins leaves away,
        /// so far trees would go bald.
        static void CutOutMips(Texture2D tex, Pixels p)
        {
            var data = p.Data;
            int w = p.W, h = p.H;
            float want = Showing(data, 1f);
            tex.SetPixels32(data, 0);
            for (int level = 1; level < tex.mipmapCount; level++)
            {
                int w2 = Mathf.Max(1, w / 2), h2 = Mathf.Max(1, h / 2);
                var next = new Color32[w2 * h2];
                for (int y = 0; y < h2; y++)
                    for (int x = 0; x < w2; x++)
                    {
                        // The average, by how much of each shows (so what's cut away lends no colour).
                        float shade = 0f, plain = 0f, cover = 0f;
                        for (int j = 0; j < 2; j++)
                            for (int i = 0; i < 2; i++)
                            {
                                var c = data[Mathf.Min(h - 1, y * 2 + j) * w + Mathf.Min(w - 1, x * 2 + i)];
                                shade += c.r * (float)c.a;
                                plain += c.r;
                                cover += c.a;
                            }
                        byte s = (byte)(cover > 0f ? shade / cover : plain / 4f);
                        next[y * w2 + x] = new Color32(s, s, s, (byte)(cover / 4f));
                    }
                // Thicken it until as much shows as at full size.
                float lo = 0.5f, hi = 6f;
                for (int tries = 0; tries < 9; tries++)
                {
                    float at = (lo + hi) / 2f;
                    if (Showing(next, at) < want)
                        lo = at;
                    else
                        hi = at;
                }
                var shown = new Color32[next.Length];
                for (int i = 0; i < next.Length; i++)
                {
                    var c = next[i];
                    shown[i] = new Color32(c.r, c.g, c.b, (byte)Mathf.Min(255f, c.a * hi));
                }
                tex.SetPixels32(shown, level);
                data = next;
                w = w2;
                h = h2;
            }
            tex.Apply(false);
        }

        /// How much of a picture shows (is over half there) with its alpha times `by`.
        static float Showing(Color32[] data, float by)
        {
            int n = 0;
            foreach (var c in data)
                if (c.a * by > 127f)
                    n++;
            return n / (float)data.Length;
        }
    }
}
