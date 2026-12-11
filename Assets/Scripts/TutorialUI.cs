using UnityEngine;
using UnityEngine.UI;

// Tutorial cards on the team's blank sign art (Resources/MenuUI/panel_blank): the pickups, the dangers and how
// to clear the level. Opens from the menu's Tutorial button, and by itself on the very first dive (Level 1):
// the game pauses in the water and simply carries on afterwards, no need to go back up.
// A / Y (or a click) = next card; ESC skips on a keyboard. PlayerPrefs "TutorialSeen" stops the automatic one repeating.
public class TutorialUI : MonoBehaviour
{
    const string SeenKey = "TutorialSeen";

    static TutorialUI instance;
    static int closedFrame = -10;
    private int openFrame;

    // True while the cards are up (and on the frame they close, so that key press doesn't also dash)
    public static bool IsOpen => instance != null || Time.frameCount <= closedFrame + 1;

    static readonly Color Ink = new Color32(18, 30, 52, 255);       // Dark navy text on the sandy sign
    static readonly Color Title = new Color32(26, 74, 120, 255);
    static readonly Color Pearl = new Color32(237, 247, 241, 255);

    struct Page
    {
        public string title, body;
        public Sprite[] icons;
    }

    private Page[] pages;
    private int index;
    private Text title, body, footer;
    private Image[] iconSlots;
    private RectTransform card;
    private float popTimer;
    private float savedTimeScale = 1f;

    public static void ShowIfFirstTime()
    {
        if (PlayerPrefs.GetInt(SeenKey, 0) == 1) return;
        Show();
    }

    // From the menu's Tutorial button: always
    public static void Show()
    {
        if (instance != null) return;
        new GameObject("Tutorial").AddComponent<TutorialUI>();
    }

    void Awake()
    {
        instance = this;
        openFrame = Time.frameCount;   // The key press that opened it doesn't also turn the first page
        savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        Sprite pearl = Resources.Load<Sprite>("HUD/pearl");
        Sprite tank = Resources.Load<Sprite>("Tutorial/oxygen");
        Sprite jelly = Resources.Load<Sprite>("Tutorial/jellyfish");
        Sprite urchin = Resources.Load<Sprite>("Tutorial/urchin");
        Sprite[] puffer = Resources.LoadAll<Sprite>("BGPufferFish");

        pages = new[]
        {
            new Page { title = "CONTROLS", icons = new Sprite[0],
                body = "Swim with the JOYSTICK.\nA: throw your harpoon        Y: dash\nThe circles bottom-left show how long\nuntil you can throw or dash again." },
            new Page { title = "PEARLS", icons = new[] { pearl },
                body = "Collect the pearls in their shells.\nThey fill the pearl bar (top right).\nAt 10 pearls the boss appears!" },
            new Page { title = "OXYGEN", icons = new[] { tank },
                body = "Oxygen (top left) runs down as you\ndive, faster the deeper you go.\nGrab oxygen tanks to refill it!" },
            new Page { title = "WATCH OUT", icons = new[] { jelly, urchin, puffer.Length > 0 ? puffer[0] : null },
                body = "Jellyfish, sea urchins and pufferfish\nhurt you. Swim around them or dash\npast them. Mind the rocks too!" },
            new Page { title = "CLEAR THE LEVEL", icons = new[] { pearl },
                body = "Collect 10 pearls, then beat the boss\nwith your harpoon. Swim through the\nrock passage to the next level!" },
        };
        Build();
        Show(0);
    }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1074f, 604f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();

        var dim = ArcadeUI.Rect("Dim", transform, Vector2.zero, Vector2.zero, Vector2.zero);
        dim.anchorMax = Vector2.one;
        Image dimImg = ArcadeUI.Fill(dim, new Color32(2, 14, 24, 120));
        dimImg.raycastTarget = true;
        var click = dim.gameObject.AddComponent<Button>();
        click.transition = Selectable.Transition.None;
        click.onClick.AddListener(Next);

        // The sign, not too big: title, then the pictures, then the text, all in the clear sand in the middle
        // (the bubbles, rocks, starfish and coral at its ends and the water strip along the bottom stay free)
        Sprite sign = Resources.Load<Sprite>("MenuUI/panel_blank");
        const float W = 560f;
        float H = sign != null ? W * sign.rect.height / sign.rect.width : 290f;
        card = ArcadeUI.Rect("Card", dim, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(W, H));
        Image bg = ArcadeUI.Fill(card, sign != null ? Color.white : new Color32(232, 205, 170, 255));
        if (sign != null) bg.sprite = sign;

        title = ArcadeUI.Label(ArcadeUI.Rect("Title", card, new Vector2(0.5f, 0.5f), new Vector2(0f, 56f), new Vector2(300f, 30f)),
            "", 22, Title, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;

        iconSlots = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var r = ArcadeUI.Rect("Icon" + i, card, new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(32f, 32f));
            iconSlots[i] = ArcadeUI.Fill(r, Color.white);
            iconSlots[i].preserveAspect = true;
        }

        body = ArcadeUI.Label(ArcadeUI.Rect("Body", card, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(300f, 60f)),
            "", 14, Ink, TextAnchor.MiddleCenter);
        body.lineSpacing = 1.05f;

        footer = ArcadeUI.Label(ArcadeUI.Rect("Footer", dim, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f - H * 0.5f - 18f), new Vector2(560f, 24f)),
            "", 15, Pearl, TextAnchor.MiddleCenter);
        var shadow = footer.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
    }

    void Show(int i)
    {
        index = i;
        Page p = pages[i];
        title.text = p.title;
        body.text = p.body;
        bool last = i == pages.Length - 1;
        footer.text = (last ? "A / Y: start diving" : "A / Y: next") + "      " + (i + 1) + " / " + pages.Length;

        int n = 0;
        foreach (Sprite sp in p.icons) if (sp != null) n++;
        const float size = 32f;
        int k = 0;
        for (int s = 0; s < iconSlots.Length; s++)
        {
            Sprite sp = s < p.icons.Length ? p.icons[s] : null;
            iconSlots[s].enabled = sp != null;
            if (sp == null) continue;
            iconSlots[s].sprite = sp;
            iconSlots[s].rectTransform.sizeDelta = new Vector2(size, size);
            iconSlots[s].rectTransform.anchoredPosition = new Vector2((k - (n - 1) * 0.5f) * (size + 8f), 24f);
            k++;
        }
        // Without pictures the text moves up into their place
        title.rectTransform.anchoredPosition = new Vector2(0f, n > 0 ? 56f : 50f);
        body.rectTransform.anchoredPosition = new Vector2(0f, n > 0 ? -14f : 0f);
        body.rectTransform.sizeDelta = new Vector2(300f, n > 0 ? 60f : 76f);
        popTimer = 0.18f;
    }

    void Update()
    {
        if (popTimer > 0f)
        {
            popTimer -= Time.unscaledDeltaTime;
            card.localScale = Vector3.one * (1f + Mathf.Max(0f, popTimer) * 0.35f);
        }
        if (Time.frameCount == openFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetButtonDown("Jump") || Input.GetButtonDown("Fire1") || Input.GetButtonDown("Submit")) Next();
    }

    void Next()
    {
        if (index + 1 < pages.Length) Show(index + 1);
        else Close();
    }

    void Close()
    {
        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
        Time.timeScale = savedTimeScale;
        closedFrame = Time.frameCount;
        instance = null;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; Time.timeScale = savedTimeScale; }
    }
}
