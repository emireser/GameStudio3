using System.Collections.Generic;
using UnityEngine;

// Collision for one Level 1 cave wall piece (Resources/CaveShaft). Each piece has its outer edge on the LEFT of
// the picture: dark rock, then the column of boulders, then ledges sticking out into the water. Only the column
// is solid: the sprite is cut into horizontal bands and in each band a box runs from the outer edge to where the
// column ends. A band uses a low percentile of its rows, so thin ledges that stick out stay decoration and never
// block the passage. The right-hand wall is the same picture with flipX, and the boxes are mirrored with it.
// Needs a readable sprite and the SpriteRenderer's flipX set BEFORE this is added.
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class CaveShaftCollider : MonoBehaviour
{
    const int BandPx = 24;            // Rows per collision band (in sprite pixels)
    const int GapTolerance = 8;       // Transparent or dark pixels the column may have before it counts as ended
    const float LightLum = 0.33f;     // Brighter than this = front rock; darker = shadow / dark rock behind
    const float Percentile = 0.3f;    // Of the rows in a band: ledges poke out in few rows, so they are ignored
    const float Depth = 1.5f;

    static readonly Dictionary<Sprite, float[]> cache = new();   // Column reach per band, in pixels from the edge

    void Awake()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        Sprite sprite = sr.sprite;
        if (sprite == null || !sprite.texture.isReadable) return;
        float[] bands = Measure(sprite);
        float ppu = sprite.pixelsPerUnit;
        float flip = sr.flipX ? -1f : 1f;

        for (int i = 0; i < bands.Length; i++)
        {
            if (bands[i] < 2f) continue;
            float y0 = i * BandPx, y1 = Mathf.Min(sprite.rect.height, (i + 1) * BandPx);
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3((bands[i] * 0.5f - sprite.pivot.x) / ppu * flip, ((y0 + y1) * 0.5f - sprite.pivot.y) / ppu, 0f);
            box.size = new Vector3(bands[i] / ppu * 0.96f, (y1 - y0) / ppu + 0.01f, Depth);
        }
    }

    // The furthest the column reaches in from the outer edge anywhere in the piece (pixels): items stay clear of it
    public static float MaxReachPixels(Sprite sprite)
    {
        if (sprite == null) return 0f;
        if (!sprite.texture.isReadable) return sprite.rect.width * 0.6f;
        float m = 0f;
        foreach (float b in Measure(sprite)) m = Mathf.Max(m, b);
        return m;
    }

    // How far the column reaches in from the outer edge at a height in the piece (pixels from its bottom)
    public static float ReachAtPixelY(Sprite sprite, float yPx)
    {
        if (sprite == null || !sprite.texture.isReadable) return 0f;
        float[] bands = Measure(sprite);
        return bands[Mathf.Clamp(Mathf.FloorToInt(yPx / BandPx), 0, bands.Length - 1)];
    }

    // The glowing mushrooms / anemones painted on the piece (bright cyan pixels), as sprite-pixel positions
    // from the bottom-left. Used in the dark level to give each of them a halo.
    static readonly Dictionary<Sprite, List<Vector2>> glowCache = new();
    public static List<Vector2> GlowSpots(Sprite sprite)
    {
        if (sprite == null || !sprite.texture.isReadable) return new List<Vector2>();
        if (glowCache.TryGetValue(sprite, out List<Vector2> cached)) return cached;

        Rect rect = sprite.rect;
        int w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
        int ox = Mathf.RoundToInt(rect.x), oy = Mathf.RoundToInt(rect.y);
        Color32[] px = sprite.texture.GetPixels32();
        int texW = sprite.texture.width;
        const int Cell = 12;
        int cw = w / Cell + 1, ch = h / Cell + 1;
        var count = new int[cw * ch];
        var sumX = new float[cw * ch];
        var sumY = new float[cw * ch];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color32 c = px[(oy + y) * texW + ox + x];
            if (c.a < 128 || c.g < 180 || c.b < 170 || c.g - c.r < 70) continue;   // Bright cyan (not the pale rock)
            int i = (y / Cell) * cw + x / Cell;
            count[i]++; sumX[i] += x; sumY[i] += y;
        }
        var cells = new List<(int n, Vector2 p)>();
        for (int i = 0; i < count.Length; i++)
            if (count[i] >= 5) cells.Add((count[i], new Vector2(sumX[i] / count[i], sumY[i] / count[i])));
        cells.Sort((a, b) => b.n.CompareTo(a.n));
        var spots = new List<Vector2>();
        foreach (var c in cells)                       // Biggest first; one halo per group of glowing pixels
        {
            bool near = false;
            foreach (Vector2 sp in spots) if ((sp - c.p).sqrMagnitude < 30f * 30f) { near = true; break; }
            if (!near) spots.Add(c.p);
        }
        glowCache[sprite] = spots;
        return spots;
    }

    static float[] Measure(Sprite sprite)
    {
        if (cache.TryGetValue(sprite, out float[] cached)) return cached;

        Rect rect = sprite.rect;
        int w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
        int ox = Mathf.RoundToInt(rect.x), oy = Mathf.RoundToInt(rect.y);
        Color32[] px = sprite.texture.GetPixels32();
        int texW = sprite.texture.width;

        var rowReach = new float[h];
        for (int y = 0; y < h; y++) rowReach[y] = Reach(px, (oy + y) * texW + ox, w);

        int count = Mathf.CeilToInt(h / (float)BandPx);
        var bands = new float[count];
        var tmp = new List<float>();
        for (int i = 0; i < count; i++)
        {
            tmp.Clear();
            for (int y = i * BandPx; y < Mathf.Min(h, (i + 1) * BandPx); y++) tmp.Add(rowReach[y]);
            tmp.Sort();
            bands[i] = tmp.Count > 0 ? tmp[Mathf.Clamp(Mathf.FloorToInt(tmp.Count * Percentile), 0, tmp.Count - 1)] : 0f;
        }
        cache[sprite] = bands;
        return bands;
    }

    // Pixels from the outer (left) edge to the end of the rock column in one row
    static float Reach(Color32[] px, int row, int w)
    {
        int end = -1, miss = 0;
        bool inRock = false;
        for (int x = 0; x < w; x++)
        {
            Color32 c = px[row + x];
            bool solid = c.a >= 128 && (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f > LightLum;
            if (solid) { inRock = true; end = x; miss = 0; }
            else if (inRock && ++miss > GapTolerance) break;
        }
        return end + 1;                        // 0 = no rock in this row
    }
}
