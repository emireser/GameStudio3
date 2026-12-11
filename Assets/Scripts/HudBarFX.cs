using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Extra looks for the two HUD sliders (oxygen on the left, pearls on the right). The bars themselves stay as they
// are (OxygenBarUI still colours them, blinks, shows ticks and cells); this only adds on top:
// - the icon of what the bar counts (tank / pearl) sits fixed at the bottom of the bar instead of riding the fill
// - a glass frame with rounded ends around the bar
// - oxygen: the liquid gets a shaded surface line and bubbles; while it drains, bubbles break off the surface and
//   float up out of the tube; a gain sends up a burst
// - pearls: every lit cell holds a pearl; a new one pops in with a ring and a burst of sparkles
// Added automatically at runtime to PlayerMovement.oxygenSlider and pearlProgressBar. Everything is drawn in code.
public class HudBarFX : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Runs after the scene's Awake and before Start, so OxygenBarUI picks up iconFollowsFill = false
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return;
        Attach(player.oxygenSlider, false);
        Attach(player.pearlProgressBar, true);
    }

    static void Attach(Slider s, bool pearls)
    {
        if (s == null || s.GetComponent<HudBarFX>() != null) return;
        OxygenBarUI bar = s.GetComponent<OxygenBarUI>();
        if (bar != null) bar.iconFollowsFill = false;
        s.gameObject.AddComponent<HudBarFX>().pearlMode = pearls;
    }

    public bool pearlMode;

    class Particle
    {
        public RectTransform t;
        public Image img;
        public Vector2 pos, vel;
        public float life, maxLife, size, wobble, phase;
        public bool inside;                  // Inner bubble: stays under the liquid surface
    }

    private Slider slider;
    private RectTransform area, fx;
    private Image surface;
    private readonly List<Particle> particles = new();
    private float lastValue = -1f, emit;
    private Image[] pearlImgs;
    private float[] pearlPop;
    private int lastLit;
    private static Sprite bubbleSprite, sparkSprite, ringSprite, pearlSprite, frameSprite;

    void Start()
    {
        slider = GetComponent<Slider>();
        if (slider == null || slider.fillRect == null) { enabled = false; return; }
        area = (RectTransform)slider.fillRect.parent;
        RectTransform rect = (RectTransform)transform;

        // The icon: fixed at the bottom of the bar, overlapping its end a little
        Transform iconT = transform.Find("Image");
        if (iconT != null)
        {
            var icon = (RectTransform)iconT;
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = new Vector2(0f, -icon.rect.height * 0.5f + 4f);
            Image iconImg = icon.GetComponent<Image>();
            if (iconImg != null) iconImg.color = Color.white;
            icon.SetAsLastSibling();
        }

        // Glass frame around the bar's area (no shine stripe: it showed as a thin grey line)
        Image frame = NewImage("Glass Frame", transform, FrameSprite());
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 0.5f;   // Frame pixels drawn 2 UI units wide
        Match(frame.rectTransform, area, 4f);
        frame.color = pearlMode ? new Color(1f, 0.92f, 0.75f, 0.85f) : new Color(0.75f, 0.95f, 1f, 0.85f);


        // Effects layer over the bar (bubbles and sparkles may fly out of it)
        fx = new GameObject("FX", typeof(RectTransform)).GetComponent<RectTransform>();
        fx.SetParent(transform, false);
        Match(fx, area, 0f);

        if (!pearlMode)
        {
            // Bright surface line riding the top of the liquid
            surface = NewImage("Surface", fx, null);
            surface.rectTransform.anchorMin = surface.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            surface.rectTransform.sizeDelta = new Vector2(area.rect.width - 2f, 3f);
            surface.color = new Color(1f, 1f, 1f, 0.55f);
            for (int i = 0; i < 5; i++) SpawnBubble(true, Random.Range(0f, 1f));
        }

        if (iconT != null) iconT.SetAsLastSibling();
        lastValue = slider.normalizedValue;
    }

    void Update()
    {
        if (fx == null) return;
        float v = slider.normalizedValue;
        float dt = Time.unscaledDeltaTime;
        float w = area.rect.width, h = area.rect.height;
        float level = Mathf.Clamp01(v) * h;

        if (pearlMode) UpdatePearls(v, dt);
        else
        {
            surface.rectTransform.anchoredPosition = new Vector2(0f, level);
            surface.enabled = v > 0.01f;

            // Draining: bubbles keep breaking off the surface (more the faster it drops)
            if (lastValue >= 0f && v < lastValue && v > 0.005f)
            {
                float drop = (lastValue - v) / Mathf.Max(dt, 0.0001f);   // Fraction per second
                emit += dt * Mathf.Clamp(2.5f + drop * 60f, 2.5f, 14f);
            }
            // Gain (a tank was collected): a burst up through the liquid
            if (lastValue >= 0f && v > lastValue + 0.01f)
                for (int i = 0; i < 10; i++) SpawnBubble(true, Random.Range(0f, 0.3f), Random.Range(60f, 120f));
            while (emit >= 1f) { emit -= 1f; SpawnBubble(false, v); }
        }
        lastValue = v;

        // Particles
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i];
            p.life += dt;
            p.pos += p.vel * dt;
            if (!pearlMode) p.pos.x += Mathf.Sin(p.life * p.wobble + p.phase) * 10f * dt;
            float k = p.life / p.maxLife;

            if (p.inside)
            {
                // Inner bubbles loop inside the liquid
                if (p.pos.y > level - 2f)
                {
                    if (level < 6f) { p.img.enabled = false; p.pos.y = 0f; }
                    else { p.pos = new Vector2(Random.Range(3f, w - 3f), Random.Range(0f, 4f)); p.img.enabled = true; }
                }
                p.t.anchoredPosition = p.pos;
                continue;
            }

            if (k >= 1f)
            {
                Destroy(p.t.gameObject);
                particles.RemoveAt(i);
                continue;
            }
            Color c = p.img.color;
            c.a = (pearlMode ? 1f - k : Mathf.Min(1f, k * 6f) * (1f - k * k)) * 0.9f;
            p.img.color = c;
            float s = pearlMode && p.img.sprite == ringSprite ? p.size * (0.4f + k * 1.6f) : p.size * (pearlMode ? 1f - k * 0.5f : 1f + k * 0.4f);
            p.t.sizeDelta = new Vector2(s, s);
            if (pearlMode) p.vel *= Mathf.Exp(-3f * dt);
            p.t.anchoredPosition = p.pos;
        }
    }

    void SpawnBubble(bool inside, float v01, float speed = 0f)
    {
        float w = area.rect.width, h = area.rect.height;
        Particle p = NewParticle(BubbleSprite(), inside ? 5f : (Random.value < 0.6f ? 7f : 10f));
        p.inside = inside;
        p.pos = inside
            ? new Vector2(Random.Range(3f, w - 3f), v01 * h * 0.9f)
            : new Vector2(Random.Range(4f, w - 4f), v01 * h);
        p.vel = new Vector2(0f, speed > 0f ? speed : inside ? Random.Range(18f, 34f) : Random.Range(28f, 52f));
        p.maxLife = inside ? float.PositiveInfinity : Random.Range(1.6f, 2.6f);
        p.wobble = Random.Range(3f, 6f);
        p.phase = Random.Range(0f, 6.3f);
        p.img.color = new Color(0.85f, 0.97f, 1f, inside ? 0.6f : 0f);
        if (speed > 0f) { p.inside = false; p.maxLife = 0.9f; }   // Burst bubbles are one-offs
    }

    Particle NewParticle(Sprite sprite, float size)
    {
        Image img = NewImage("Particle", fx, sprite);
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = Vector2.zero;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        var p = new Particle { t = img.rectTransform, img = img, size = size };
        particles.Add(p);
        return p;
    }

    // ---------- Pearls ----------

    void UpdatePearls(float v, float dt)
    {
        if (pearlImgs == null && !FindCells()) return;
        int n = pearlImgs.Length;
        int lit = Mathf.Clamp(Mathf.RoundToInt(v * n), 0, n);
        for (int i = 0; i < n; i++)
        {
            bool on = i < lit;
            if (on && i >= lastLit) { pearlPop[i] = 1f; Burst(pearlImgs[i].rectTransform); }
            pearlImgs[i].enabled = on;
            if (pearlPop[i] > 0f)
            {
                pearlPop[i] = Mathf.Max(0f, pearlPop[i] - dt * 2.5f);
                float s = 1f + Mathf.Sin(pearlPop[i] * Mathf.PI) * 0.7f;
                pearlImgs[i].rectTransform.localScale = new Vector3(s, s, 1f);
                pearlImgs[i].color = Color.Lerp(Color.white, new Color(1.8f, 1.8f, 1.8f), pearlPop[i]);
            }
            else if (on)
            {
                // Soft shimmer running up the column of pearls
                float g = Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 2.2f - i * 0.6f)) * 0.25f;
                pearlImgs[i].color = Color.Lerp(Color.white, new Color(1.4f, 1.4f, 1.4f), g);
            }
        }
        lastLit = lit;
    }

    // OxygenBarUI builds its "Cell" boxes in its own Start: put a pearl in each once they exist
    bool FindCells()
    {
        var cells = new List<RectTransform>();
        for (int i = 0; ; i++)
        {
            Transform c = area.Find("Cell" + i);
            if (c == null) break;
            cells.Add((RectTransform)c);
        }
        if (cells.Count == 0) return false;
        pearlImgs = new Image[cells.Count];
        pearlPop = new float[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            // The same pearl-in-a-shell art as the pearls you collect (Resources/HUD/pearl = pngs/PEARL JAM.png)
            Sprite art = Resources.Load<Sprite>("HUD/pearl");
            Image img = NewImage("Pearl", cells[i], art != null ? art : PearlSprite());
            img.preserveAspect = true;
            float size = Mathf.Min(cells[i].rect.width, cells[i].rect.height) * (art != null ? 1.45f : 0.95f);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.enabled = false;
            pearlImgs[i] = img;
        }
        lastLit = Mathf.Clamp(Mathf.RoundToInt(slider.normalizedValue * cells.Count), 0, cells.Count);
        return true;
    }

    // Ring and sparkles around a new pearl
    void Burst(RectTransform cell)
    {
        Vector2 centre = fx.InverseTransformPoint(cell.position);
        centre -= fx.rect.min;                       // fx particles are anchored at its bottom-left
        Particle ring = NewParticle(RingSprite(), 34f);
        ring.pos = centre; ring.vel = Vector2.zero; ring.maxLife = 0.45f;
        ring.img.color = new Color(1f, 0.95f, 0.8f, 1f);
        for (int i = 0; i < 7; i++)
        {
            float a = i / 7f * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            Particle p = NewParticle(SparkSprite(), Random.Range(6f, 10f));
            p.pos = centre;
            p.vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(70f, 130f);
            p.maxLife = Random.Range(0.45f, 0.7f);
            p.img.color = i % 2 == 0 ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 0.9f, 0.6f, 1f);
        }
    }

    // ---------- Helpers ----------

    static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var t = go.GetComponent<RectTransform>();
        t.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    // Same place and size as target (a sibling-level rect), grown by `grow` on every side
    void Match(RectTransform t, RectTransform target, float grow)
    {
        t.anchorMin = target.anchorMin;
        t.anchorMax = target.anchorMax;
        t.pivot = target.pivot;
        t.offsetMin = target.offsetMin - new Vector2(grow, grow);
        t.offsetMax = target.offsetMax + new Vector2(grow, grow);
    }

    static Sprite Draw(string[] rows, Dictionary<char, Color> pal, Vector4 border = default)
    {
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            char ch = rows[h - 1 - y][x];
            tex.SetPixel(x, y, pal.TryGetValue(ch, out Color c) ? c : new Color(0f, 0f, 0f, 0f));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
    }

    static Sprite BubbleSprite()
    {
        if (bubbleSprite != null) return bubbleSprite;
        Texture2D tex = BubbleFX.Texture();
        return bubbleSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite SparkSprite()
    {
        if (sparkSprite != null) return sparkSprite;
        return sparkSprite = Draw(new[]
        {
            "..W..",
            "..W..",
            "WWWWW",
            "..W..",
            "..W..",
        }, new Dictionary<char, Color> { { 'W', Color.white } });
    }

    static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        return ringSprite = Draw(new[]
        {
            "....WWW....",
            "..WW...WW..",
            ".W.......W.",
            ".W.......W.",
            "W.........W",
            "W.........W",
            "W.........W",
            ".W.......W.",
            ".W.......W.",
            "..WW...WW..",
            "....WWW....",
        }, new Dictionary<char, Color> { { 'W', Color.white } });
    }

    static Sprite PearlSprite()
    {
        if (pearlSprite != null) return pearlSprite;
        return pearlSprite = Draw(new[]
        {
            "...ooooo...",
            "..oWWpppo..",
            ".oWWppppbo.",
            "oWWpppppppo",
            "oWppppppppo",
            "opppppppbbo",
            "oppppppbbbo",
            ".oppppbbbo.",
            ".obbbbbbbo.",
            "..obbbbbo..",
            "...ooooo...",
        }, new Dictionary<char, Color>
        {
            { 'o', new Color(0.2f, 0.22f, 0.38f) }, { 'W', Color.white },
            { 'p', new Color(0.93f, 0.95f, 1f) }, { 'b', new Color(0.72f, 0.76f, 0.95f) },
        });
    }

    // 9-sliced rounded glass outline (6 px corners)
    static Sprite FrameSprite()
    {
        if (frameSprite != null) return frameSprite;
        return frameSprite = Draw(new[]
        {
            "...oooooo...",
            ".ooHHHHHHoo.",
            ".oH......Ho.",
            "oH........Ho",
            "oH........Ho",
            "oH........Ho",
            "oH........Ho",
            "oH........Ho",
            "oH........Ho",
            ".oH......Ho.",
            ".ooHHHHHHoo.",
            "...oooooo...",
        }, new Dictionary<char, Color>
        {
            { 'o', new Color(0.1f, 0.13f, 0.2f, 1f) }, { 'H', Color.white },
        }, new Vector4(5, 5, 5, 5));
    }
}
