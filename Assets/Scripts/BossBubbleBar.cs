using UnityEngine;

// Boss health shown as a row of hearts floating over the boss's upper body (follows it everywhere).
// One heart per hit point: a hit pops the heart with a flash and leaves a dark empty heart. Below half health
// the remaining hearts glow hotter and throb. Replaces the old HUD panel.
public class BossBubbleBar : MonoBehaviour
{
    const float Spacing = 0.5f;         // World units between bubble centres
    const float BubbleSize = 0.44f;     // Heart width in world units
    const float PopTime = 0.28f;
    const int SortingOrder = 60;

    // The heart sprite is drawn in its own colours; these tint it
    private static readonly Color FullTint = Color.white;
    private static readonly Color RageTint = new Color(1f, 0.82f, 0.7f, 1f);       // Hotter, a touch orange
    private static readonly Color EmptyTint = new Color(0.22f, 0.22f, 0.3f, 0.6f); // Dark, see-through heart

    private static Sprite bubbleSprite;

    private BossAI boss;
    private SpriteRenderer[] bubbles;
    private float[] popTimer;
    private int shown;
    private float topOffset;
    private float hideTime = float.PositiveInfinity;

    public static BossBubbleBar Create(BossAI target)
    {
        var go = new GameObject("Boss Bubbles");
        var bar = go.AddComponent<BossBubbleBar>();
        bar.Init(target);
        return bar;
    }

    void Init(BossAI target)
    {
        boss = target;

        // Sit just above the top of the boss's body. The hitbox hugs the body; sprite bounds include
        // transparent padding and would float the bubbles far above the shark.
        float top = boss.transform.position.y + 1f;
        Collider col = boss.GetComponent<Collider>();
        if (col != null) top = col.bounds.max.y;
        else
        {
            SpriteRenderer sr = boss.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) top = sr.bounds.max.y;
        }
        topOffset = top - boss.transform.position.y + 0.2f;

        int n = Mathf.Max(1, boss.MaxHealth);
        bubbles = new SpriteRenderer[n];
        popTimer = new float[n];
        for (int i = 0; i < n; i++)
        {
            var b = new GameObject("Heart " + (i + 1));
            b.transform.SetParent(transform, false);
            var r = b.AddComponent<SpriteRenderer>();
            r.sprite = GetBubbleSprite();
            r.sortingOrder = SortingOrder;
            r.color = FullTint;
            float scale = BubbleSize / r.sprite.bounds.size.x;
            b.transform.localScale = Vector3.one * scale;
            bubbles[i] = r;
        }
        shown = n;
        Follow();
    }

    void LateUpdate()
    {
        if (boss == null) { Destroy(gameObject); return; }
        if (Time.time >= hideTime) { Destroy(gameObject); return; }

        int health = Mathf.Clamp(boss.health, 0, bubbles.Length);
        for (int i = health; i < shown; i++) popTimer[i] = PopTime;   // These just popped
        shown = Mathf.Min(shown, health);
        if (health == 0 && float.IsPositiveInfinity(hideTime)) hideTime = Time.time + 0.6f;

        Follow();

        bool rage = health * 2 <= bubbles.Length;
        float t = Time.time;
        float baseScale = BubbleSize / bubbles[0].sprite.bounds.size.x;
        for (int i = 0; i < bubbles.Length; i++)
        {
            SpriteRenderer r = bubbles[i];
            if (i < health)
            {
                float throb = rage ? 1f + Mathf.Sin(t * 9f + i) * 0.09f : 1f;
                r.color = rage ? RageTint : FullTint;
                r.transform.localScale = Vector3.one * (baseScale * throb);
            }
            else if (popTimer[i] > 0f)
            {
                popTimer[i] -= Time.deltaTime;
                float k = 1f - Mathf.Clamp01(popTimer[i] / PopTime);          // 0 -> 1 over the pop
                Color c = Color.Lerp(Color.white, EmptyTint, k);
                c.a = Mathf.Lerp(1f, EmptyTint.a, k);
                r.color = c;
                r.transform.localScale = Vector3.one * (baseScale * Mathf.Lerp(1f, 1.7f, Mathf.Sin(k * Mathf.PI * 0.5f)));
            }
            else
            {
                r.color = EmptyTint;
                r.transform.localScale = Vector3.one * (baseScale * 0.8f);
            }
        }
    }

    // Row hovers over the boss, each bubble bobbing a little and the row gently arched
    void Follow()
    {
        transform.position = boss.transform.position + Vector3.up * topOffset;
        int n = bubbles.Length;
        float t = Time.time;
        // One long row of hearts over the boss
        int perRow = n;
        for (int i = 0; i < n; i++)
        {
            int row = i / perRow, j = i % perRow;
            int inRow = Mathf.Min(perRow, n - row * perRow);
            float x = (j - (inRow - 1) * 0.5f) * Spacing;
            float norm = inRow > 1 ? (j - (inRow - 1) * 0.5f) / ((inRow - 1) * 0.5f) : 0f;
            float arch = (1f - norm * norm) * 0.12f;
            float bob = Mathf.Sin(t * 1.7f + i * 0.8f) * 0.045f;
            bubbles[i].transform.localPosition = new Vector3(x, arch + bob + row * Spacing * 0.95f, 0f);
        }
    }

    // Red heart: dark outline, lighter towards the top, white glint top-left. Drawn once, shared by all hearts.
    static Sprite GetBubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;

        const int size = 96;
        const int ss = 3;                                       // Supersampling for smooth edges
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        Color outline = new Color(0.28f, 0.03f, 0.09f);
        Color low = new Color(0.72f, 0.04f, 0.14f), high = new Color(1f, 0.33f, 0.38f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int outer = 0, inner = 0;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                    {
                        float X = ((x + (sx + 0.5f) / ss) / size * 2f - 1f) * 1.22f;
                        float Y = ((y + (sy + 0.5f) / ss) / size * 2f - 1f) * 1.22f + 0.08f;
                        if (InHeart(X, Y)) outer++;
                        if (InHeart(X / 0.84f, (Y - 0.1f) / 0.84f + 0.1f)) inner++;
                    }
                float a = (float)outer / (ss * ss);
                float fill = (float)inner / (ss * ss);
                float v = (float)y / size;
                Color body = Color.Lerp(low, high, Mathf.Clamp01((v - 0.15f) * 1.3f));

                // Glint: soft oval up on the left lobe
                float gx = (x / (float)size - 0.32f) / 0.09f, gy = (v - 0.68f) / 0.06f;
                float glint = Mathf.Clamp01(1.2f - Mathf.Sqrt(gx * gx + gy * gy)) * fill;
                body = Color.Lerp(body, Color.white, glint * 0.85f);

                Color c = Color.Lerp(outline, body, fill);
                c.a = a;
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        bubbleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        bubbleSprite.name = "BossHeart";
        return bubbleSprite;
    }

    // Classic heart curve: (x^2 + y^2 - 1)^3 - x^2 y^3 <= 0
    static bool InHeart(float x, float y)
    {
        float q = x * x + y * y - 1f;
        return q * q * q - x * x * y * y * y <= 0f;
    }
}
