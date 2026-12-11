using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Start menu over Level 1's boat: the Pearl Jam logo, then (once Level 2 has been reached) the LEVEL 1 / LEVEL 2
// picker, then the Tutorial, Start Game and Quit Game buttons. All buttons are the team's art in Resources/MenuUI.
// Up/down picks a button, left/right picks the level, the Dive button (Jump) or a click presses.
public class ArcadeStartMenu : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Canvas gameplayCanvas;

    private static readonly Color Ink = new Color32(8, 27, 38, 255);
    private static readonly Color Pearl = new Color32(237, 247, 241, 255);
    private static readonly Color Gold = new Color32(255, 209, 115, 255);
    private static readonly Color Dim = new Color(0.62f, 0.66f, 0.76f, 1f);

    // Level select: shown once Level 2 has been reached before (LevelSettings saves "LevelUnlocked")
    private static readonly string[] LevelScenes = { null, "Level2" };   // null = this scene (Level 1, from the boat)

    private RectTransform overlay;
    private RectTransform backdrop;
    private GameObject diveHint;
    private Image[] buttons;               // Tutorial, Start Game, Quit Game
    private UnityAction[] actions;
    private int selected = 1;              // Start Game
    private Image[] levelTabs;
    private int levelChoice;
    private bool waitingForDive;
    private bool stickHeld, sideHeld;

    // Set by the game over screen's PLAY AGAIN: the next load skips the menu and waits for the dive
    public static bool SkipMenuOnce;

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
        if (SkipMenuOnce)
        {
            SkipMenuOnce = false;
            Play();
        }
    }

    void Update()
    {
        if (waitingForDive || TutorialUI.IsOpen) return;

        if (levelTabs != null)
        {
            float horizontal = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(horizontal) < 0.25f) sideHeld = false;
            else if (!sideHeld && Mathf.Abs(horizontal) > 0.5f)
            {
                sideHeld = true;
                SelectLevel(Mathf.Clamp(levelChoice + (horizontal > 0f ? 1 : -1), 0, levelTabs.Length - 1));
            }
        }

        float vertical = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(vertical) < 0.25f) stickHeld = false;
        else if (!stickHeld && Mathf.Abs(vertical) > 0.5f)
        {
            stickHeld = true;
            selected = Mathf.Clamp(selected + (vertical < 0f ? 1 : -1), 0, buttons.Length - 1);
            UpdateSelection();
        }

        if (Input.GetButtonDown("Jump") || Input.GetButtonDown("Fire1")) actions[selected](); // A or Y on the cabinet
    }

    void LateUpdate()
    {
        if (!waitingForDive && buttons != null)
        {
            float pulse = 1.06f + Mathf.Sin(Time.unscaledTime * 5f) * 0.02f;
            for (int i = 0; i < buttons.Length; i++)
                buttons[i].rectTransform.localScale = Vector3.one * (i == selected ? pulse : 1f);
        }
        if (!waitingForDive || !player.HasDived) return;

        waitingForDive = false;
        gameplayCanvas.enabled = true;
        overlay.gameObject.SetActive(false);
        enabled = false;
    }

    void OpenTutorial()
    {
        if (waitingForDive || TutorialUI.IsOpen) return;
        TutorialUI.Show();
    }

    void Play()
    {
        if (waitingForDive || TutorialUI.IsOpen) return;

        string scene = levelTabs != null ? LevelScenes[levelChoice] : null;
        if (!string.IsNullOrEmpty(scene) && Application.CanStreamedLevelBeLoaded(scene))
        {
            Time.timeScale = 1f;
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene);   // Level 2 starts underwater, no boat
            return;
        }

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
        for (int i = 0; i < buttons.Length; i++) buttons[i].color = i == selected ? Color.white : Dim;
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

        int unlocked = Mathf.Clamp(PlayerPrefs.GetInt("LevelUnlocked", 1), 1, LevelScenes.Length);
        bool picker = unlocked > 1;

        Sprite logo = Resources.Load<Sprite>("MenuUI/logo");
        if (logo != null)
        {
            float lw = picker ? 500f : 540f;
            var logoRect = ArcadeUI.Rect("Logo", backdrop, new Vector2(0.5f, 0.5f), new Vector2(0f, picker ? 188f : 170f),
                new Vector2(lw, lw * logo.rect.height / logo.rect.width));
            ArcadeUI.Fill(logoRect, Color.white).sprite = logo;
        }
        if (picker) BuildLevelSelect(unlocked, 70f);

        buttons = new[]
        {
            AddArtButton(backdrop, "Tutorial", "MenuUI/btn_tutorial", picker ? -2f : 20f, 0),
            AddArtButton(backdrop, "Start Game", "MenuUI/btn_start", picker ? -84f : -62f, 1),
            AddArtButton(backdrop, "Quit Game", "MenuUI/btn_quit", picker ? -166f : -144f, 2),
        };
        actions = new UnityAction[] { OpenTutorial, Play, Exit };

        var hint = ArcadeUI.Rect("Dive Tutorial", overlay, new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(416f, 50f));
        ArcadeUI.Fill(hint, new Color32(8, 27, 38, 245));
        var accent = ArcadeUI.Rect("Accent", hint, new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(4f, 50f));
        ArcadeUI.Fill(accent, Gold);
        ArcadeUI.Label(ArcadeUI.Rect("Dive Instructions", hint, new Vector2(0.5f, 0.5f), new Vector2(6f, 0f), new Vector2(392f, 50f)),
            "Press the Dive button to jump in and start.", 19, Pearl, TextAnchor.MiddleCenter);
        diveHint = hint.gameObject;
        diveHint.SetActive(false);
    }

    // The LEVEL 1 / LEVEL 2 buttons, small and side by side under the logo: left/right (or a click) picks one
    void BuildLevelSelect(int count, float y)
    {
        levelTabs = new Image[count];
        const float w = 170f, gap = 16f;
        for (int i = 0; i < count; i++)
        {
            int level = i;
            Sprite art = Resources.Load<Sprite>("MenuUI/btn_level" + (i + 1));
            float h = art != null ? w * art.rect.height / art.rect.width : 46f;
            float x = (i - (count - 1) * 0.5f) * (w + gap);
            var rect = ArcadeUI.Rect("Level " + (i + 1), backdrop, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));
            Image face = ArcadeUI.Fill(rect, Color.white);
            if (art != null) face.sprite = art;
            else ArcadeUI.Label(ArcadeUI.Rect("Label", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h)),
                "LEVEL " + (i + 1), 20, Ink, TextAnchor.MiddleCenter);
            face.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => SelectLevel(level));
            levelTabs[i] = face;
        }
        SelectLevel(0);
    }

    void SelectLevel(int i)
    {
        levelChoice = i;
        for (int k = 0; k < levelTabs.Length; k++)
        {
            bool on = k == i;
            levelTabs[k].color = on ? Color.white : new Color(0.45f, 0.5f, 0.6f, 1f);
            levelTabs[k].rectTransform.localScale = Vector3.one * (on ? 1.08f : 0.94f);
        }
    }

    // A button drawn from the menu art; hovering it with the mouse selects it too
    Image AddArtButton(RectTransform parent, string label, string spritePath, float y, int index)
    {
        Sprite art = Resources.Load<Sprite>(spritePath);
        float w = 268f, h = art != null ? w * art.rect.height / art.rect.width : 74f;
        var rect = ArcadeUI.Rect(label, parent, new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(w, h));
        Image face = ArcadeUI.Fill(rect, Color.white);
        if (art != null) face.sprite = art;
        else ArcadeUI.Label(ArcadeUI.Rect("Label", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h)),
            label, 23, Ink, TextAnchor.MiddleCenter);
        face.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;   // UpdateSelection does the tint
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => { if (!TutorialUI.IsOpen) actions[index](); });
        var trigger = rect.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => { if (TutorialUI.IsOpen) return; selected = index; UpdateSelection(); });
        trigger.triggers.Add(enter);
        return face;
    }
}
