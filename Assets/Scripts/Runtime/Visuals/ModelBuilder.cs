using System.Collections.Generic;
using Epacenur.Core;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// Builds the models content describes (Core: Model) out of Unity's primitive shapes. Each model's solid
    /// parts are merged into one mesh (a sub-mesh per finish), worked out once per model and shared by everything
    /// built from it: one renderer instead of one per part, which is far cheaper with thousands of trees about.
    /// Glowing parts (flames: they flicker) and named children (a tree's crown: it shakes) stay objects of their own.
    public static class ModelBuilder
    {
        static readonly Dictionary<Color, Material> glowCache = new Dictionary<Color, Material>();
        static readonly Dictionary<Model, Baked> baked = new Dictionary<Model, Baked>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            glowCache.Clear();
            baked.Clear();
        }

        /// A model's solid parts merged: the mesh and a material for each of its sub-meshes (null mesh: none).
        sealed class Baked
        {
            public Mesh Mesh;
            public Material[] Materials;
        }

        public static Color ToColor(Rgb c) => new Color(c.R, c.G, c.B);
        public static Vector3 ToVector(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        /// Builds `model` as a new child of `parent` (or at the root when parent is null) and returns it.
        /// Nothing gets a collider: the caller adds one that suits it.
        /// `alive`: it's a creature, so its colours don't say what it's made of (a brown cow isn't wood).
        public static Transform Build(Model model, Transform parent, string name = "Model", bool alive = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            living = alive;
            if (model != null)
                Fill(model, root, false);
            living = false;
            return root;
        }

        static bool living;

        /// Children by this name sway in the wind (a tree's crown).
        public const string Swaying = "crown";
        const float CrownSway = 0.07f;

        static void Fill(Model model, Transform root, bool sway)
        {
            // The solid parts (with those of unnamed children): one shared, merged mesh.
            var b = Bake(model, sway);
            if (b.Mesh != null)
            {
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = b.Mesh;
                root.gameObject.AddComponent<MeshRenderer>().sharedMaterials = b.Materials;
            }
            AddGlows(model, root);
            // Named children stay objects of their own (they're found by name and moved).
            foreach (var c in model.Children)
            {
                if (c.Name == null)
                    continue;
                Fill(c.Model, ChildTransform(c, root), sway || c.Name == Swaying);
            }
        }

        static Transform ChildTransform(ModelChild c, Transform parent)
        {
            var child = new GameObject(c.Name ?? "Part").transform;
            child.SetParent(parent, false);
            child.localPosition = ToVector(c.Position);
            child.localRotation = Quaternion.Euler(ToVector(c.Rotation));
            child.localScale = Vector3.one * (c.Scale == 0f ? 1f : c.Scale);
            return child;
        }

        /// The glowing parts of a model and its unnamed children, each its own object named "Glow" (flames flicker).
        static void AddGlows(Model model, Transform root)
        {
            foreach (var p in model.Parts)
            {
                if (!p.Glow)
                    continue;
                var go = Visuals.Prim(ToPrimitive(p.Shape), root, ToVector(p.Position), ToVector(p.Scale), ToColor(p.Colour));
                go.transform.localRotation = Quaternion.Euler(ToVector(p.Rotation));
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = GlowMaterial(ToColor(p.Colour));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.name = "Glow";
            }
            foreach (var c in model.Children)
                if (c.Name == null && HasGlow(c.Model))
                    AddGlows(c.Model, ChildTransform(c, root));
        }

        static bool HasGlow(Model m)
        {
            foreach (var p in m.Parts)
                if (p.Glow)
                    return true;
            foreach (var c in m.Children)
                if (c.Name == null && HasGlow(c.Model))
                    return true;
            return false;
        }

        /// Frees the merged mesh made for a model that won't be built again (a dungeon's walls, once you leave).
        public static void Forget(Model model)
        {
            if (baked.TryGetValue(model, out var b))
            {
                if (b.Mesh != null)
                    Object.Destroy(b.Mesh);
                baked.Remove(model);
            }
        }

        /// What's being put together: the corners of all the parts of one finish.
        internal sealed class Batch
        {
            public readonly List<Vector3> Verts = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Color> Colours = new List<Color>();
            public readonly List<int> Tris = new List<int>();
        }

        /// The model's solid parts, and its unnamed children's, merged into one mesh with a sub-mesh per finish; their
        /// colours are in their corners.
        static Baked Bake(Model model, bool sway)
        {
            if (baked.TryGetValue(model, out var b))
                return b;
            var batches = new Dictionary<Finish, Batch>();
            int parts = 0;
            Collect(model, Matrix4x4.identity, batches, ref parts);
            b = new Baked();
            if (batches.Count > 0)
                b.Mesh = ToMesh(batches, "Model", sway ? CrownSway : 0f, out b.Materials);
            baked[model] = b;
            return b;
        }

        /// One mesh of all the batches, a sub-mesh each, and the materials they wear. `sway`: how far the wind moves them.
        internal static Mesh ToMesh(Dictionary<Finish, Batch> batches, string name, float sway, out Material[] mats)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var colours = new List<Color>();
            foreach (var kv in batches)
            {
                int start = verts.Count;
                for (int i = 0; i < kv.Value.Tris.Count; i++)
                    kv.Value.Tris[i] += start;
                verts.AddRange(kv.Value.Verts);
                normals.AddRange(kv.Value.Normals);
                uv.AddRange(kv.Value.Uv);
                colours.AddRange(kv.Value.Colours);
            }
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts.ToArray();
            mesh.normals = normals.ToArray();
            mesh.uv = uv.ToArray();
            mesh.colors = colours.ToArray();
            mesh.subMeshCount = batches.Count;
            mats = new Material[batches.Count];
            int part = 0;
            foreach (var kv in batches)
            {
                mesh.SetTriangles(kv.Value.Tris, part);
                // (Without the shaders: one plain colour for the lot.)
                mats[part++] = Finishes.ForModels(kv.Key, sway) ?? Visuals.Mat(kv.Value.Colours[0].gamma);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Collect(Model model, Matrix4x4 m, Dictionary<Finish, Batch> batches, ref int count)
        {
            foreach (var p in model.Parts)
            {
                if (p.Glow)
                    continue;
                var c = ToColor(p.Colour);
                var finish = p.Finish != Finish.Guess ? p.Finish : Finishes.Guess(c, !living && (p.Shape == Shape.Cube || p.Shape == Shape.Cylinder));
                if (!batches.TryGetValue(finish, out var b))
                    batches[finish] = b = new Batch();
                var size = ToVector(p.Scale);
                AddForm(b, Shapes.Get(p.Shape, count++), p.Shape, finish, c, size, m * Matrix4x4.TRS(ToVector(p.Position), Quaternion.Euler(ToVector(p.Rotation)), size));
            }
            foreach (var ch in model.Children)
            {
                if (ch.Name != null)
                    continue;
                float s = ch.Scale == 0f ? 1f : ch.Scale;
                Collect(ch.Model, m * Matrix4x4.TRS(ToVector(ch.Position), Quaternion.Euler(ToVector(ch.Rotation)), Vector3.one * s), batches, ref count);
            }
        }

        internal static void AddForm(Batch b, Shapes.Form form, Shape shape, Finish finish, Color colour, Vector3 size, Matrix4x4 m)
        {
            int start = b.Verts.Count;
            var turn = m.inverse.transpose;
            // Vertex colours aren't converted from gamma as material colours are.
            var c = Visuals.Working(colour);
            for (int i = 0; i < form.Verts.Length; i++)
            {
                b.Verts.Add(m.MultiplyPoint3x4(form.Verts[i]));
                b.Normals.Add(turn.MultiplyVector(form.Normals[i]).normalized);
                b.Uv.Add(Finishes.IsLeafy(finish) ? form.Uv[i] : InTiles(form, i, shape, finish, size));
                float shade = form.Shade != null ? form.Shade[i] : 1f;
                b.Colours.Add(new Color(c.r * shade, c.g * shade, c.b * shade, shade));
            }
            foreach (int t in form.Tris)
                b.Tris.Add(start + t);
        }

        /// A corner's texture coordinates in tiles, for a part `size` big: flat on to each side of a box, or round and
        /// along what's round. A grain runs along the longest side.
        static Vector2 InTiles(Shapes.Form form, int i, Shape shape, Finish finish, Vector3 size)
        {
            Vector3 n = form.Normals[i], p = Vector3.Scale(form.Verts[i], size);
            bool grain = Finishes.Grained(finish);
            if (shape == Shape.Cube)
            {
                if (grain && Mathf.Max(size.y, size.z) > size.x)
                {
                    p = size.y > size.z ? new Vector3(p.y, p.x, p.z) : new Vector3(p.z, p.y, p.x);
                    n = size.y > size.z ? new Vector3(n.y, n.x, n.z) : new Vector3(n.z, n.y, n.x);
                }
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                return az >= ax && az >= ay ? new Vector2(p.x, p.y) : ay >= ax ? new Vector2(p.x, p.z) : new Vector2(p.z, p.y);
            }
            float wide = (size.x + size.z) / 2f;
            var uv = form.Uv[i];
            if (shape == Shape.Boulder || (shape == Shape.Cylinder && Mathf.Abs(n.y) > 0.9f))
                return uv * wide;  // flat on
            // Round it, a whole number of textures (so it meets itself), and along it.
            float around = Mathf.Max(1f, Mathf.Round(wide * Mathf.PI / Finishes.SizeOf(finish))) * Finishes.SizeOf(finish);
            return grain ? new Vector2(uv.y * size.y, uv.x * around) : new Vector2(uv.x * around, uv.y * size.y);
        }

        /// A self-lit material (flames, a furnace's mouth).
        public static Material GlowMaterial(Color c)
        {
            if (glowCache.TryGetValue(c, out var m) && m != null)
                return m;
            m = new Material(Visuals.Mat(c));
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 1.8f);
            }
            glowCache[c] = m;
            return m;
        }

        static PrimitiveType ToPrimitive(Shape s)
        {
            switch (s)
            {
                case Shape.Sphere: return PrimitiveType.Sphere;
                case Shape.Cylinder: return PrimitiveType.Cylinder;
                case Shape.Capsule: return PrimitiveType.Capsule;
                default: return PrimitiveType.Cube;
            }
        }

        /// Merges every mesh under `root` into one on `root` itself (a sub-mesh per material), with a collider if
        /// asked, and takes the pieces away: a whole town wall drawn and hit as one.
        public static void Merge(Transform root, bool collider)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            var toLocal = root.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null)
                    continue;
                var mats = r.sharedMaterials;
                var m = toLocal * r.transform.localToWorldMatrix;
                for (int s = 0; s < mf.sharedMesh.subMeshCount && s < mats.Length; s++)
                {
                    if (!byMaterial.TryGetValue(mats[s], out var list))
                        byMaterial[mats[s]] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = m });
                }
            }
            for (int i = root.childCount - 1; i >= 0; i--)
                Object.Destroy(root.GetChild(i).gameObject);
            if (byMaterial.Count == 0)
                return;
            var parts = new CombineInstance[byMaterial.Count];
            var materials = new Material[byMaterial.Count];
            int k = 0;
            foreach (var kv in byMaterial)
            {
                var one = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                one.CombineMeshes(kv.Value.ToArray(), true, true);
                parts[k] = new CombineInstance { mesh = one, transform = Matrix4x4.identity };
                materials[k++] = kv.Key;
            }
            var mesh = new Mesh { name = root.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, false, false);
            mesh.RecalculateBounds();
            foreach (var p in parts)
                Object.Destroy(p.mesh);
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
            root.gameObject.AddComponent<OwnedMesh>().Mesh = mesh;
            if (collider)
                root.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// A child (at any depth) with this name, or null.
        public static Transform Find(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        /// The box a model fills, in its own space (roughly: turned parts count at their largest).
        public static void Bounds(Model model, out Vector3 min, out Vector3 max)
        {
            min = Vector3.one * float.MaxValue;
            max = Vector3.one * float.MinValue;
            Grow(model, Vector3.zero, 1f, ref min, ref max);
            if (min.x > max.x)
                min = max = Vector3.zero;
        }

        static void Grow(Model model, Vector3 offset, float scale, ref Vector3 min, ref Vector3 max)
        {
            if (model == null)
                return;
            foreach (var p in model.Parts)
            {
                // Unity's cylinder and capsule are 2 units tall at scale 1.
                Vector3 size = ToVector(p.Scale);
                if (p.Shape == Shape.Cylinder || p.Shape == Shape.Capsule)
                    size.y *= 2f;
                if (p.Rotation.X != 0f || p.Rotation.Y != 0f || p.Rotation.Z != 0f)
                    size = Vector3.one * Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                Vector3 c = offset + ToVector(p.Position) * scale;
                min = Vector3.Min(min, c - size * scale / 2f);
                max = Vector3.Max(max, c + size * scale / 2f);
            }
            foreach (var ch in model.Children)
                Grow(ch.Model, offset + ToVector(ch.Position) * scale, scale * (ch.Scale == 0f ? 1f : ch.Scale), ref min, ref max);
        }

        /// A box collider round a model (the caller decides whether it's a trigger).
        public static BoxCollider AddBox(GameObject go, Model model)
        {
            Bounds(model, out var min, out var max);
            var box = go.AddComponent<BoxCollider>();
            box.center = (min + max) / 2f;
            box.size = Vector3.Max(max - min, Vector3.one * 0.1f);
            return box;
        }
    }
}
