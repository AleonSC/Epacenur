using System.Collections.Generic;
using UnityEngine;

namespace Epacenur.Runtime
{
    /// What drifts in the air: smoke over chimneys and fires, and pollen round you by day. All of it moves in
    /// the shaders, so there's nothing to run each frame. Without the shaders there's just none.
    public static class Airborne
    {
        const int Puffs = 12, Motes = 260;
        static Mesh puffs;
        static readonly Dictionary<float, Material> smokes = new Dictionary<float, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            puffs = null;
            smokes.Clear();
        }

        /// Smoke rising from a spot: `size` 1 for a house's chimney.
        public static void Smoke(Transform parent, Vector3 at, float size)
        {
            var shader = Visuals.OwnShader("Smoke");
            if (shader == null)
                return;
            if (puffs == null)
            {
                puffs = Quads("Smoke", Puffs, i => Vector3.zero, i => new Vector2(i / (float)Puffs, i * 0.618f % 1f));
                puffs.bounds = new Bounds(new Vector3(0f, 4f, 0f), new Vector3(20f, 12f, 20f));  // room for the biggest
            }
            if (!smokes.TryGetValue(size, out var mat) || mat == null)
            {
                mat = smokes[size] = new Material(shader) { color = new Color(0.9f, 0.89f, 0.87f, 0.8f) };
                mat.SetFloat("_Rise", 7f * size);
                mat.SetFloat("_Wide", 0.55f * size);
                mat.SetFloat("_Cycle", 9f * Mathf.Sqrt(size));
            }
            Show("Smoke", puffs, mat, parent).transform.localPosition = at;
        }

        /// The motes round the camera (wherever it is: once is enough).
        public static void Drift(Transform parent)
        {
            var shader = Visuals.OwnShader("Motes");
            if (shader == null)
                return;
            var rng = new System.Random(5);
            System.Func<float> next = () => (float)rng.NextDouble();
            var mesh = Quads("Motes", Motes, i => new Vector3(next(), next(), next()), i => new Vector2(next(), next()));
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            Show("Motes", mesh, new Material(shader), parent).layer = World.FarLayer;  // (not left out for being far away)
        }

        static GameObject Show(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static Mesh Quads(string name, int count, System.Func<int, Vector3> at, System.Func<int, Vector2> who)
        {
            var verts = new Vector3[count * 4];
            var corner = new Vector2[count * 4];
            var own = new Vector2[count * 4];
            var tris = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var p = at(i);
                var w = who(i);
                for (int k = 0; k < 4; k++)
                {
                    verts[i * 4 + k] = p;
                    corner[i * 4 + k] = new Vector2(k % 2, k / 2);
                    own[i * 4 + k] = w;
                }
                tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 2; tris[i * 6 + 2] = i * 4 + 1;
                tris[i * 6 + 3] = i * 4 + 1; tris[i * 6 + 4] = i * 4 + 2; tris[i * 6 + 5] = i * 4 + 3;
            }
            return new Mesh { name = name, vertices = verts, uv = corner, uv2 = own, triangles = tris };
        }
    }
}
