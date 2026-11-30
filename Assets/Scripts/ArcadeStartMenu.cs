using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class ArcadeStartMenu : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Canvas gameplayCanvas;

    private static readonly Color Ink = new Color32(8, 27, 38, 255);
    private static readonly Color Slate = new Color32(20, 49, 61, 255);
    private static readonly Color Pearl = new Color32(237, 247, 241, 255);
    private static readonly Color Gold = new Color32(255, 209, 115, 255);

    private RectTransform overlay;
    private RectTransform backdrop;
    private GameObject diveHint;
    private Image playFocus;
    private Image exitFocus;
    private bool waitingForDive;
    private bool exitSelected;
    private bool stickHeld;

    void Awake()
    {
        if (player == null || gameplayCanvas == null)
        {
            enabled = false;
            return;
        }

        player.SetDiveMenuOpen(true);
        gameplayCanvas.enabled = false;
        BuildOverlay();
        UpdateSelection();
    }

    void Update()
    {
        if (waitingForDive) return;

        float vertical = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(vertical) < 0.25f)
        {
            stickHeld = false;
        }
        else if (!stickHeld && Mathf.Abs(vertical) > 0.5f)
        {
            stickHeld = true;
            exitSelected = vertical < 0f;
            UpdateSelection();
        }

        if (!Input.GetButtonDown("Jump")) return;
        if (exitSelected) Exit();
        else Play();
    }

    void LateUpdate()
    {
        if (!waitingForDive || !player.HasDived) return;

        waitingForDive = false;
        gameplayCanvas.enabled = true;
        overlay.gameObject.SetActive(false);
        enabled = false;
    }

    void Play()
    {
        if (waitingForDive) return;

        waitingForDive = true;
        backdrop.gameObject.SetActive(false);
        diveHint.SetActive(true);
        player.SetDiveMenuOpen(false);
    }

    static void Exit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void UpdateSelection()
    {
        playFocus.color = exitSelected ? Slate : Pearl;
        exitFocus.color = exitSelected ? Gold : Slate;
    }

    void BuildOverlay()
    {
        overlay = ArcadeUI.Rect("Arcade Overlay", null, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Canvas canvas = overlay.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = overlay.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1074f, 604f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        overlay.gameObject.AddComponent<GraphicRaycaster>();

        backdrop = ArcadeUI.Rect("Dim", overlay, Vector2.zero, Vector2.zero, Vector2.zero);
        backdrop.anchorMax = Vector2.one;
        ArcadeUI.Fill(backdrop, new Color32(4, 24, 37, 100)).raycastTarget = true;
        var panel = AddPanel(backdrop, "Menu", new Vector2(264f, 148f));
        playFocus = AddButton(panel, "Play", 14, Gold, Ink, Play);
        exitFocus = AddButton(panel, "Exit", 78, Slate, Pearl, Exit);

        var hint = ArcadeUI.Rect("Dive Tutorial", overlay, new Vector2(0.5f, 0f),
            new Vector2(0f, 52f), new Vector2(416f, 50f));
        ArcadeUI.Fill(hint, new Color32(8, 27, 38, 245));
        ArcadeUI.Fill(At(hint, "Accent", 0, 0, 4, 50), Gold);
        ArcadeUI.Label(At(hint, "Dive Instructions", 12, 0, 392, 50),
            "Press the Dive button to jump in and start.", 19, Pearl, TextAnchor.MiddleCenter);
        diveHint = hint.gameObject;
        diveHint.SetActive(false);
    }

    static RectTransform AddPanel(Transform parent, string name, Vector2 size)
    {
        var panel = ArcadeUI.Rect(name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        ArcadeUI.Fill(At(panel, "Shadow", 5, 5, size.x, size.y), new Color32(2, 13, 23, 116));
        ArcadeUI.Fill(At(panel, "Panel", 0, 0, size.x, size.y), Ink);
        return panel;
    }

    static Image AddButton(RectTransform panel, string label, int top, Color fill, Color text, UnityAction onClick)
    {
        float innerWidth = panel.sizeDelta.x - 42f;
        var frame = At(panel, label + " Focus", 18, top, innerWidth + 6f, 56);
        Image focus = ArcadeUI.Fill(frame, Slate);
        var hitArea = At(frame, label, 3, 3, innerWidth, 50);
        Image face = ArcadeUI.Fill(hitArea, fill);
        face.raycastTarget = true;
        var button = hitArea.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.88f, 0.88f, 0.88f);
        button.colors = colors;
        button.onClick.AddListener(onClick);

        var caption = ArcadeUI.Label(At(hitArea, "Label", 0, 0, innerWidth, 50),
            label, 23, text, TextAnchor.MiddleCenter);
        caption.fontStyle = FontStyle.Bold;
        return focus;
    }

    static RectTransform At(Transform parent, string name, float left, float top, float width, float height)
    {
        RectTransform rect = ArcadeUI.Rect(name, parent, Vector2.up, new Vector2(left, -top), new Vector2(width, height));
        rect.pivot = Vector2.up;
        return rect;
    }
}
