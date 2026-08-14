using UnityEngine;
using UnityEngine.Rendering;

namespace Dudy.VectorTool
{
    /// <summary>
    /// Generates a Sprite from a VectorShape by rendering its mesh to a texture via the GPU.
    /// Hardware MSAA provides smooth anti-aliased edges. Used by SpriteMask adapter.
    /// </summary>
    public static class SpriteGenerator
    {
        private const int k_Padding = 2;
        private const int k_MSAASamples = 8;

        public static Sprite Generate(VectorShape shape, float pixelsPerUnit = 512f)
        {
            if (shape == null || shape.PointCount < 3) return null;

            var mesh = VectorMeshGenerator.GenerateFilled(shape);
            if (mesh == null || mesh.vertexCount < 3)
            {
                if (mesh != null) Object.DestroyImmediate(mesh);
                return null;
            }

            var colors = new Color32[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = colors;

            Bounds bounds = mesh.bounds;
            Vector2 min = bounds.min;
            Vector2 max = bounds.max;
            Vector2 worldSize = new Vector2(max.x - min.x, max.y - min.y);

            if (worldSize.x < 0.0001f) worldSize.x = 0.01f;
            if (worldSize.y < 0.0001f) worldSize.y = 0.01f;

            float ppu = Mathf.Max(1f, pixelsPerUnit);
            int texW, texH;
            if (worldSize.x >= worldSize.y)
            {
                texW = Mathf.Clamp(Mathf.CeilToInt(worldSize.x * ppu), 4, 4096);
                texH = Mathf.Max(4, Mathf.CeilToInt(worldSize.y / worldSize.x * texW));
            }
            else
            {
                texH = Mathf.Clamp(Mathf.CeilToInt(worldSize.y * ppu), 4, 4096);
                texW = Mathf.Max(4, Mathf.CeilToInt(worldSize.x / worldSize.y * texH));
            }

            texW += k_Padding * 2;
            texH += k_Padding * 2;

            float effectivePpu = (float)(texW - k_Padding * 2) / worldSize.x;

            float padX = worldSize.x * k_Padding / (texW - k_Padding * 2);
            float padY = worldSize.y * k_Padding / (texH - k_Padding * 2);

            // Resolve the shader BEFORE acquiring the temporary RT so a stripped shader can't leak it.
            var spriteShader = Shader.Find("Sprites/Default") ?? Shader.Find("Hidden/Internal-Colored");
            if (spriteShader == null) { Object.DestroyImmediate(mesh); return null; }

            var msaaDesc = new RenderTextureDescriptor(texW, texH, RenderTextureFormat.ARGB32, 0)
            {
                msaaSamples = k_MSAASamples,
                sRGB = true
            };
            var msaaRT = RenderTexture.GetTemporary(msaaDesc);

            var material = new Material(spriteShader);

            var cmd = new CommandBuffer { name = "VectorShapeSpriteGen" };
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
            texture.name = "VectorShapeSprite";
            texture.filterMode = FilterMode.Bilinear;
            texture.ReadPixels(new Rect(0, 0, texW, texH), 0, 0);
            texture.Apply();
            RenderTexture.active = prevRT;

            RenderTexture.ReleaseTemporary(msaaRT);
            RenderTexture.ReleaseTemporary(resolvedRT);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(mesh);

            Vector2 pivot = new Vector2(
                Mathf.Clamp01((-min.x / worldSize.x * (texW - k_Padding * 2) + k_Padding) / texW),
                Mathf.Clamp01((-min.y / worldSize.y * (texH - k_Padding * 2) + k_Padding) / texH)
            );

            Rect rect = new Rect(0, 0, texW, texH);
            Sprite sprite = Sprite.Create(texture, rect, pivot, effectivePpu);
            sprite.name = "VectorShapeSprite";

            return sprite;
        }
    }
}
