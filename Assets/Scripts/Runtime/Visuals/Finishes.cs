using System.Collections.Generic;
using Epacenur.Core;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// What things are made of (Core: Finish): each finish's texture and shine, and the materials that wear them.
    /// Most things don't say, and are guessed from their colour.
    public static class Finishes
    {
        struct Look
        {
            public Textures.Kind? Texture;
            public float Size, Bump, Shade, Shine, Tight, Mirror;  // Size: tiles across the texture
            public bool Grain;  // its texture runs along things' longest side
            public bool Soaks;  // the rain wets it (what's found outdoors)
        }

        static readonly Dictionary<Finish, Look> looks = new Dictionary<Finish, Look>
        {
            { Finish.Plain, new Look { Texture = Textures.Kind.Cloth, Size = 0.5f, Bump = 0.1f, Shade = 0.35f, Shine = 0.05f, Tight = 0.1f } },
            { Finish.Cloth, new Look { Texture = Textures.Kind.Cloth, Size = 0.4f, Bump = 0.35f, Shade = 1f, Shine = 0.03f, Tight = 0.05f } },
            { Finish.Wood, new Look { Texture = Textures.Kind.Wood, Size = 1.2f, Bump = 0.6f, Shade = 0.9f, Shine = 0.08f, Tight = 0.15f, Grain = true } },
            { Finish.Planks, new Look { Texture = Textures.Kind.Planks, Size = 1f, Bump = 0.8f, Shade = 1f, Shine = 0.08f, Tight = 0.15f, Grain = true } },
            { Finish.Bark, new Look { Texture = Textures.Kind.Bark, Size = 1f, Bump = 1f, Shade = 1f } },
            { Finish.Stone, new Look { Texture = Textures.Kind.Stone, Size = 2f, Bump = 0.8f, Shade = 1f, Shine = 0.05f, Tight = 0.1f, Soaks = true } },
            { Finish.Rock, new Look { Texture = Textures.Kind.Rock, Size = 1.6f, Bump = 0.8f, Shade = 1f, Shine = 0.06f, Tight = 0.1f, Soaks = true } },
            { Finish.Earth, new Look { Texture = Textures.Kind.Earth, Size = 2.7f, Bump = 1f, Shade = 1f, Soaks = true } },
            { Finish.Gravel, new Look { Texture = Textures.Kind.Gravel, Size = 1.9f, Bump = 0.9f, Shade = 1f, Shine = 0.03f, Tight = 0.1f, Soaks = true } },
            { Finish.Plaster, new Look { Texture = Textures.Kind.Plaster, Size = 2f, Bump = 0.45f, Shade = 1f } },
            { Finish.Brick, new Look { Texture = Textures.Kind.Brick, Size = 1f, Bump = 0.8f, Shade = 1f, Shine = 0.03f, Tight = 0.1f, Soaks = true } },
            { Finish.Cobble, new Look { Texture = Textures.Kind.Cobble, Size = 2f, Bump = 0.9f, Shade = 1f, Shine = 0.08f, Tight = 0.12f, Soaks = true } },
            { Finish.Thatch, new Look { Texture = Textures.Kind.Thatch, Size = 1.6f, Bump = 1f, Shade = 1f, Soaks = true } },
            { Finish.Tiles, new Look { Texture = Textures.Kind.Tiles, Size = 1.6f, Bump = 1f, Shade = 1f, Shine = 0.08f, Tight = 0.15f, Soaks = true } },
            { Finish.Slate, new Look { Texture = Textures.Kind.Slate, Size = 1.6f, Bump = 0.9f, Shade = 1f, Shine = 0.16f, Tight = 0.2f, Soaks = true } },
            { Finish.Shingles, new Look { Texture = Textures.Kind.Shingles, Size = 1.6f, Bump = 0.9f, Shade = 1f, Shine = 0.04f, Tight = 0.1f, Soaks = true } },
            { Finish.Metal, new Look { Texture = Textures.Kind.Plaster, Size = 0.7f, Bump = 0.15f, Shade = 0.6f, Shine = 0.7f, Tight = 0.3f, Mirror = 0.35f } },
            { Finish.Glass, new Look { Texture = Textures.Kind.Plaster, Size = 1.4f, Bump = 0.12f, Shade = 0.4f, Shine = 0.8f, Tight = 0.8f, Mirror = 0.55f } },
            { Finish.Leaf, new Look { Texture = Textures.Kind.Leaf } },
            { Finish.Needle, new Look { Texture = Textures.Kind.Needle } },
            { Finish.Frond, new Look { Texture = Textures.Kind.Frond } },
            { Finish.Petal, new Look { Texture = Textures.Kind.Petal } },
        };

        /// How wide a finish's texture is, in tiles.
        public static float SizeOf(Finish f) => looks[f].Size;
        public static bool Grained(Finish f) => looks[f].Grain;
        /// Whether it's drawn as leaves on cut-out cards (its texture coordinates are 0..1 across a card).
        public static bool IsLeafy(Finish f) => f == Finish.Leaf || f == Finish.Needle || f == Finish.Frond || f == Finish.Petal;

        /// What something's made of, going by its colour: browns are wood, warm greys stone, cool ones metal, pale
        /// yellows plaster. Only boxes and cylinders (what's round is usually alive).
        public static Finish Guess(Color c, bool built)
        {
            if (!built)
                return Finish.Plain;
            float hi = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), lo = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            if (hi < 0.1f)
                return Finish.Plain;
            float strength = (hi - lo) / hi;
            if (strength < 0.18f)
                return c.b > c.r + 0.012f ? Finish.Metal : hi > 0.88f ? Finish.Plain : Finish.Rock;
            if (hi != c.r || c.g < c.b)
                return Finish.Plain;
            float hue = 60f * (c.g - c.b) / (hi - lo);  // 0 red, 60 yellow
            if (hue < 16f || hue > 50f)
                return Finish.Plain;
            if (strength > 0.72f && hi > 0.68f)
                return hue > 34f ? Finish.Metal : Finish.Plain;  // gold and brass
            return strength > 0.28f && hi < 0.78f ? Finish.Wood : hi >= 0.78f && strength < 0.34f ? Finish.Plaster : Finish.Plain;
        }

        static readonly Dictionary<long, Material> modelMats = new Dictionary<long, Material>();
        static readonly Dictionary<string, Material> colourMats = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            modelMats.Clear();
            colourMats.Clear();
        }

        /// The material for a model's parts of a finish: their colours are in their corners, and their texture
        /// coordinates in tiles. `sway`: how far the wind moves them. Null without the shader.
        public static Material ForModels(Finish f, float sway)
        {
            long key = (long)f * 1000 + Mathf.RoundToInt(sway * 1000f);
            if (modelMats.TryGetValue(key, out var m) && m != null)
                return m;
            var shader = Visuals.OwnShader(IsLeafy(f) ? "Leaves" : "Solid");
            if (shader == null)
                return null;
            m = new Material(shader) { name = f + " (models)", enableInstancing = true };
            if (IsLeafy(f))
            {
                m.mainTexture = Textures.Get(looks[f].Texture.Value);
                m.SetFloat("_Through", f == Finish.Needle ? 0.35f : f == Finish.Petal ? 0.9f : 0.8f);
            }
            else
                Dress(m, f, true);
            m.SetFloat("_Sway", sway);
            return modelMats[key] = m;
        }

        /// The material for boxes and other primitives of a colour and finish: the shader works their texture's
        /// coordinates out from their size. Null without the shader.
        public static Material ForColour(Color c, Finish f)
        {
            string key = (int)f + "/" + c.r + "," + c.g + "," + c.b + "," + c.a;
            if (colourMats.TryGetValue(key, out var m) && m != null)
                return m;
            var shader = Visuals.OwnShader("Solid");
            if (shader == null)
                return null;
            m = new Material(shader) { name = f.ToString(), color = c, enableInstancing = true };
            Dress(m, f, false);
            return colourMats[key] = m;
        }

        static void Dress(Material m, Finish f, bool baked)
        {
            var l = looks[f];
            m.mainTexture = Textures.Get(l.Texture.Value);
            m.SetFloat("_Size", l.Size);
            m.SetFloat("_Bump", l.Bump);
            m.SetFloat("_Shade", l.Shade);
            m.SetFloat("_Shine", l.Shine);
            m.SetFloat("_Tight", l.Tight);
            m.SetFloat("_Mirror", l.Mirror);
            m.SetFloat("_Lamplit", f == Finish.Glass ? 1f : 0f);
            m.SetFloat("_Grain", l.Grain ? 1f : 0f);
            m.SetFloat("_Soaks", l.Soaks ? 1f : 0f);
            m.SetFloat("_Baked", baked ? 1f : 0f);
        }
    }
}
