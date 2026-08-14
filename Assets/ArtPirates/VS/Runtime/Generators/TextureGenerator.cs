using UnityEngine;
using UnityEngine.Rendering;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Rasterizes a VectorShape to a Texture2D by rendering its mesh via the GPU.
    /// Hardware MSAA provides smooth anti-aliased edges.
    /// Used by the RawImage adapter.
    /// </summary>
    public static class TextureGenerator
    {
        private const int k_Padding = 2;
        private const int k_MSAASamples = 8;

        public static Texture2D Generate(VectorShape shape, int resolution = 256)
        {
            return Generate(shape, resolution, Color.white, null);
        }

        public static Texture2D Generate(VectorShape shape, int resolution, Color fillColor)
        {
            return Generate(shape, resolution, fillColor, null);
        }

        /// <summary>
        /// Rasterises the shape to a Texture2D.  When <paramref name="fixedViewport"/> is
        /// provided, the projection uses that rect (in shape-local coordinates) as the
        /// rendering bounds — so shape position WITHIN the viewport visibly affects the
        /// texture (parts clipped if outside).  When null, the projection auto-fits the
        /// shape's bounds (legacy behaviour: shape always fills the texture regardless
        /// of position).
        /// </summary>
        public static Texture2D Generate(VectorShape shape, int resolution, Color fillColor,
                                         Rect? fixedViewport)
        {
            if (shape == null || shape.PointCount < 3) return null;

            var mesh = VectorMeshGenerator.GenerateFilled(shape);
            if (mesh == null || mesh.vertexCount < 3)
            {
                if (mesh != null) Object.DestroyImmediate(mesh);
                return null;
            }

            Color32 fill32 = fillColor;
            var colors = new Color32[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = fill32;
            mesh.colors32 = colors;

            // Pick the projection rect: fixed viewport (rect-aware mode) or auto bounds.
            Vector2 min, max;
            bool useFixedViewport = fixedViewport.HasValue;
            if (useFixedViewport)
            {
                min = fixedViewport.Value.min;
                max = fixedViewport.Value.max;
            }
            else
            {
                Bounds bounds = mesh.bounds;
                min = bounds.min;
                max = bounds.max;
            }

            Vector2 size = new Vector2(max.x - min.x, max.y - min.y);

            if (size.x < 0.0001f || size.y < 0.0001f)
            {
                Object.DestroyImmediate(mesh);
                return null;
            }

            int texW, texH;
            if (size.x >= size.y)
            {
                texW = resolution;
                texH = Mathf.Max(1, Mathf.RoundToInt(resolution * size.y / size.x));
            }
            else
            {
                texH = resolution;
                texW = Mathf.Max(1, Mathf.RoundToInt(resolution * size.x / size.y));
            }

            // No edge padding when using fixed viewport — the viewport already defines
            // exact extent and we want pixel-accurate clipping at the edges.
            int padding = useFixedViewport ? 0 : k_Padding;
            texW += padding * 2;
            texH += padding * 2;

            float padX = padding > 0 ? size.x * padding / (texW - padding * 2) : 0f;
            float padY = padding > 0 ? size.y * padding / (texH - padding * 2) : 0f;

            var msaaDesc = new RenderTextureDescriptor(texW, texH, RenderTextureFormat.ARGB32, 0)
            {
                msaaSamples = k_MSAASamples,
                sRGB = true
            };
            var msaaRT = RenderTexture.GetTemporary(msaaDesc);

            // "Sprites/Default" is available in Built-in RP and URP.
            // "Hidden/Internal-Colored" is the universal fallback (vertex-coloured unlit,
            // included in every render pipeline including HDRP).
            var shader = Shader.Find("Sprites/Default")
                      ?? Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                Object.DestroyImmediate(mesh);
                return null;
            }
            var material = new Material(shader);

            var cmd = new CommandBuffer { name = "VectorShapeTextureGen" };
            cmd.SetRenderTarget(msaaRT);
            cmd.ClearRenderTarget(true, true, Color.clear);

            Matrix4x4 proj = Matrix4x4.Ortho(
                min.x - padX, max.x + padX,
                min.y - padY, max.y + padY,
                -1f, 1f
            );
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, proj);
            cmd.DrawMesh(mesh, Matrix4x4.identity, material, 0, 0);

            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();

            var resolvedDesc = new RenderTextureDescriptor(texW, texH, RenderTextureFormat.ARGB32, 0)
            {
                msaaSamples = 1,
                sRGB = true
            };
            var resolvedRT = RenderTexture.GetTemporary(resolvedDesc);
            Graphics.Blit(msaaRT, resolvedRT);

            var prevRT = RenderTexture.active;
            RenderTexture.active = resolvedRT;
            var texture = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.ReadPixels(new Rect(0, 0, texW, texH), 0, 0);
            texture.Apply();
            RenderTexture.active = prevRT;

            RenderTexture.ReleaseTemporary(msaaRT);
            RenderTexture.ReleaseTemporary(resolvedRT);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(mesh);

            return texture;
        }
    }
}
