using UnityEngine;

// One smooth, round bubble look for every bubble particle (breathing, dash, splash).
// The scenes used Unity's built-in default particle material, which rendered as hard squares.
// This builds the pixel-art bubble used in the HUD's oxygen bar, at runtime.
public static class BubbleFX
{
    private static Material material;
    private static Texture2D texture;

    public static Material Material
    {
        get
        {
            if (material != null) return material;
            // Sprites/Default is always included in builds, supports vertex colour (particle tint/fade) and alpha blending
            material = new Material(Shader.Find("Sprites/Default")) { name = "Bubble (runtime)" };
            material.mainTexture = Texture();
            return material;
        }
    }

    public static void Apply(ParticleSystemRenderer renderer)
    {
        if (renderer == null) return;
        renderer.sharedMaterial = Material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        // The scenes' bubbles had a texture-sheet animation on: it would cut the 7x7 bubble into broken tiles
        ParticleSystem ps = renderer.GetComponent<ParticleSystem>();
        if (ps != null)
        {
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = false;
        }
    }

    // The same 7x7 pixel-art bubble as inside the oxygen bar (HudBarFX), so the diver's bubbles match it
    public static readonly string[] PixelRows =
    {
        "..ooo..",
        ".oWW.o.",
        "oW...ao",
        "o....ao",
        "o...aao",
        ".oaaao.",
        "..ooo..",
    };

    public static Color PixelColor(char ch)
    {
        switch (ch)
        {
            case 'o': return new Color(0.85f, 0.97f, 1f, 1f);
            case 'W': return Color.white;
            case 'a': return new Color(0.85f, 0.97f, 1f, 0.35f);
            case '.': return new Color(0.7f, 0.9f, 1f, 0.08f);
            default: return new Color(0f, 0f, 0f, 0f);
        }
    }

    public static Texture2D Texture()
    {
        if (texture != null) return texture;
        int h = PixelRows.Length, w = PixelRows[0].Length;
        texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point,
            name = "Bubble (runtime)"
        };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            texture.SetPixel(x, y, PixelColor(PixelRows[h - 1 - y][x]));
        texture.Apply();
        return texture;
    }
}
