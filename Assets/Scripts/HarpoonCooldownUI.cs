using UnityEngine;
using UnityEngine.UI;

// Bottom-left cooldowns: two small circles, the dash and the harpoon. While one recharges a dark wedge
// sweeps round it (like a clock) and the seconds left count down in the middle; when it's ready the icon
// lights up cyan and the circle pops.
// Builds itself under the Canvas (PlayerMovement calls Create in Start), so it works in every level
// without editing the scenes.
public class HarpoonCooldownUI : MonoBehaviour
{
    public PlayerMovement player;
    public Vector2 margin = new Vector2(30f, 30f);
    public float size = 50f;
    public float gap = 12f;

    static readonly Color ReadyColor = new Color(0.25f, 0.95f, 1f, 1f);
    static readonly Color WaitColor = new Color(1f, 0.62f, 0.25f, 1f);
    static readonly Color BackColor = new Color(0.03f, 0.07f, 0.12f, 0.85f);
    static readonly Color IdleIcon = new Color(0.5f, 0.57f, 0.66f, 1f);

    class Slot
    {
        public RectTransform root;
        public Image ring, sweep;
        public Image[] icon;
        public Text count;
        public bool wasReady = true;
        public float pop;
    }

    private Slot dash, harpoon;
    private const float PopTime = 0.3f;
    private static Sprite disc, ringSprite;

    public static HarpoonCooldownUI Create(PlayerMovement owner)
    {
        HarpoonCooldownUI existing = FindFirstObjectByType<HarpoonCooldownUI>();
        if (existing != null) { existing.player = owner; return existing; }

        Canvas canvas = owner.oxygenSlider != null ? owner.oxygenSlider.GetComponentInParent<Canvas>() : null;
        if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return null;
        canvas = canvas.rootCanvas;

        GameObject go = new GameObject("Cooldowns", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetAsFirstSibling(); // Behind menus and banners
        HarpoonCooldownUI ui = go.AddComponent<HarpoonCooldownUI>();
        ui.player = owner;
        return ui;
    }

    void Start()
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = margin;
        rect.sizeDelta = new Vector2(size * 2f + gap, size);

        dash = BuildSlot("Dash", rect, size * 0.5f);
        dash.icon = DashIcon(dash.root);
        harpoon = BuildSlot("Harpoon", rect, size * 1.5f + gap);
        harpoon.icon = SpearIcon(harpoon.root);
        dash.count.transform.SetAsLastSibling();
        harpoon.count.transform.SetAsLastSibling();
    }

    Slot BuildSlot(string name, RectTransform parent, float x)
    {
        var s = new Slot();
        s.root = NewRect(name, parent);
        s.root.anchorMin = s.root.anchorMax = new Vector2(0f, 0.5f);
        s.root.anchoredPosition = new Vector2(x, 0f);
        s.root.sizeDelta = new Vector2(size, size);

        Image back = MakeImage("Back", s.root, BackColor, Disc());
        Stretch(back.rectTransform, 0f);
        s.ring = MakeImage("Ring", s.root, ReadyColor, Ring());
        Stretch(s.ring.rectTransform, 0f);
        s.ring.type = Image.Type.Filled;          // The ring fills round as it recharges
        s.ring.fillMethod = Image.FillMethod.Radial360;
        s.ring.fillOrigin = (int)Image.Origin360.Top;
        s.ring.fillClockwise = true;
        s.sweep = MakeImage("Sweep", s.root, new Color(0f, 0f, 0f, 0.45f), Disc());
        Stretch(s.sweep.rectTransform, 4f);
        s.sweep.type = Image.Type.Filled;         // Dark wedge over the icon: the part still to wait
        s.sweep.fillMethod = Image.FillMethod.Radial360;
        s.sweep.fillOrigin = (int)Image.Origin360.Top;
        s.sweep.fillClockwise = false;

        var t = new GameObject("Count", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(s.root, false);
        Stretch(t.rectTransform, 0f);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = Mathf.RoundToInt(size * 0.42f);
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        s.count = t;
        return s;
    }

    void Update()
    {
        if (player == null || dash == null) return;
        Refresh(dash, player.DashCharge, player.DashSecondsLeft);
        Refresh(harpoon, player.HarpoonCharge, player.HarpoonSecondsLeft);
    }

    void Refresh(Slot s, float charge, float secondsLeft)
    {
        bool ready = charge >= 0.999f || secondsLeft <= 0f;
        if (ready && !s.wasReady) s.pop = PopTime;
        s.wasReady = ready;

        s.ring.fillAmount = ready ? 1f : charge;
        s.sweep.fillAmount = ready ? 0f : 1f - charge;
        s.count.text = ready ? "" : secondsLeft.ToString("0.0");
        Color iconColor = ready ? ReadyColor : IdleIcon;
        Color ringColor = ready ? ReadyColor : Color.Lerp(WaitColor, ReadyColor, charge * charge);

        if (s.pop > 0f)
        {
            s.pop -= Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(s.pop / PopTime);
            s.root.localScale = Vector3.one * Mathf.Lerp(1f, 1.18f, k * k);
            ringColor = iconColor = Color.Lerp(ReadyColor, Color.white, k);
        }
        else s.root.localScale = Vector3.one;

        s.ring.color = ringColor;
        foreach (Image i in s.icon) i.color = iconColor;
    }

    // ---------- icons ----------
    Image[] SpearIcon(RectTransform parent)
    {
        float k = size * 0.6f;
        RectTransform icon = NewRect("Spear", parent);
        icon.sizeDelta = Vector2.zero;
        icon.localRotation = Quaternion.Euler(0f, 0f, -45f);
        Image shaft = MakeImage("Shaft", icon, Color.white, null);
        shaft.rectTransform.sizeDelta = new Vector2(k * 0.09f, k * 0.85f);
        Image tip = MakeImage("Tip", icon, Color.white, null);
        tip.rectTransform.anchoredPosition = new Vector2(0f, k * 0.4f);
        tip.rectTransform.sizeDelta = new Vector2(k * 0.24f, k * 0.24f);
        tip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image tail = MakeImage("Tail", icon, Color.white, null);
        tail.rectTransform.anchoredPosition = new Vector2(0f, -k * 0.36f);
        tail.rectTransform.sizeDelta = new Vector2(k * 0.32f, k * 0.07f);
        return new[] { shaft, tip, tail };
    }

    // Two chevrons ">>" for the dash
    Image[] DashIcon(RectTransform parent)
    {
        float k = size * 0.5f;
        RectTransform icon = NewRect("Dash", parent);
        icon.sizeDelta = Vector2.zero;
        var parts = new System.Collections.Generic.List<Image>();
        foreach (float x in new[] { -k * 0.22f, k * 0.2f })
        foreach (int up in new[] { 1, -1 })
        {
            Image bar = MakeImage("Chevron", icon, Color.white, null);
            bar.rectTransform.anchoredPosition = new Vector2(x, up * k * 0.17f);
            bar.rectTransform.sizeDelta = new Vector2(k * 0.5f, k * 0.14f);
            bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -up * 45f);
            parts.Add(bar);
        }
        return parts.ToArray();
    }

    // ---------- sprites ----------
    static Sprite Disc() => disc != null ? disc : disc = Circle(0f);
    static Sprite Ring() => ringSprite != null ? ringSprite : ringSprite = Circle(0.8f);

    // Smooth white circle (or ring from `inner` to the edge, as a fraction of the radius)
    static Sprite Circle(float inner)
    {
        const int n = 96;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n];
        float half = n * 0.5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float r = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
            float a = Mathf.Clamp01((1f - r) * half);                      // Anti-aliased outer edge
            if (inner > 0f) a *= Mathf.Clamp01((r - inner) * half);         // And inner edge for the ring
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // ---------- helpers ----------
    static RectTransform NewRect(string name, RectTransform parent)
    {
        RectTransform t = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        t.SetParent(parent, false);
        return t;
    }

    static Image MakeImage(string name, RectTransform parent, Color color, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static void Stretch(RectTransform t, float inset)
    {
        t.anchorMin = Vector2.zero;
        t.anchorMax = Vector2.one;
        t.offsetMin = new Vector2(inset, inset);
        t.offsetMax = new Vector2(-inset, -inset);
    }
}
