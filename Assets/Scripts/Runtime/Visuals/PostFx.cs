using UnityEngine;

namespace Epacenur.Runtime
{
    /// What's done to the finished picture: soft shade where things meet (corners, under eaves, round roots), a glow
    /// round what's very bright (the sun, flames, lit windows), and colours eased into the range a screen can show, the
    /// way film does. Left out where it can't run: without the Post shader, or in a gamma-space project.
    public sealed class PostFx : MonoBehaviour
    {
        const int Glows = 5;  // sizes of glow, each twice as wide as the last

        Camera cam;
        Material mat;
        readonly RenderTexture[] down = new RenderTexture[Glows];

        public static void On(Camera cam)
        {
            var shader = Visuals.OwnShader("Post");
            bool can = shader != null && QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR);
            var fx = cam.GetComponent<PostFx>();
            if (!can || fx != null)
                return;
            fx = cam.gameObject.AddComponent<PostFx>();
            fx.cam = cam;
            fx.mat = new Material(shader);
            cam.allowHDR = true;
            cam.allowMSAA = true;
            cam.depthTextureMode |= DepthTextureMode.Depth;
        }

        void OnRenderImage(RenderTexture source, RenderTexture target)
        {
            int w = source.width, h = source.height;
            // A plain copy first: with antialiasing the picture may be stored upside down, and copying puts it right.
            var picture = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.DefaultHDR);
            Graphics.Blit(source, picture);

            float tan = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            mat.SetVector("_Ray", new Vector4(tan * cam.aspect, tan, h / (2f * tan), 0f));
            mat.SetVector("_Pixels", new Vector4(w, h, 1f / w, 1f / h));
            var shade = RenderTexture.GetTemporary(w / 2, h / 2, 0, RenderTextureFormat.ARGB32);
            var soft = RenderTexture.GetTemporary(w / 2, h / 2, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(picture, shade, mat, 0);
            Graphics.Blit(shade, soft, mat, 1);

            // Smaller and smaller copies of what's bright, then back up, adding each to the next.
            RenderTexture from = picture;
            for (int i = 0; i < Glows; i++)
            {
                w = Mathf.Max(2, w / 2);
                h = Mathf.Max(2, h / 2);
                down[i] = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.DefaultHDR);
                Graphics.Blit(from, down[i], mat, i == 0 ? 2 : 3);
                from = down[i];
            }
            for (int i = Glows - 1; i > 0; i--)
                Graphics.Blit(down[i], down[i - 1], mat, 4);

            mat.SetTexture("_Glow", down[0]);
            mat.SetTexture("_Shade", soft);
            Graphics.Blit(picture, target, mat, 5);

            for (int i = 0; i < Glows; i++)
                RenderTexture.ReleaseTemporary(down[i]);
            RenderTexture.ReleaseTemporary(shade);
            RenderTexture.ReleaseTemporary(soft);
            RenderTexture.ReleaseTemporary(picture);
        }

        void OnDestroy()
        {
            if (mat != null)
                Destroy(mat);
        }
    }
}
