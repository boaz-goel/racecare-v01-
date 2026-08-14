using UnityEngine;

namespace RacingProject.UI
{
    /// <summary>
    /// Optional hand-made UI art, loaded from Resources/UI at runtime. Every HUD keeps a
    /// code-drawn fallback, so the game looks fine with ZERO images — and automatically
    /// upgrades itself for each PNG Boaz drops into Assets/_Project/Resources/UI/.
    /// File list + generation prompts live in SPECS/UI_IMAGE_LIST.md.
    /// </summary>
    public static class UiSprites
    {
        private static readonly System.Collections.Generic.Dictionary<string, Texture2D> _cache = new();

        /// <summary>Null when the file doesn't exist — caller falls back to code-drawn UI.</summary>
        public static Texture2D Get(string name)
        {
            if (_cache.TryGetValue(name, out var tex)) return tex;
            tex = Resources.Load<Texture2D>("UI/" + name);
            _cache[name] = tex; // cache nulls too — no per-frame Resources.Load spam
            return tex;
        }

        public static Texture2D Logo => Get("rq_logo");
        public static Texture2D ButtonFace => Get("rq_button");
        public static Texture2D PanelFace => Get("rq_panel");
    }
}
