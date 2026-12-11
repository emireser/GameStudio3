using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

// Game over screen: fades in and pauses the game. On the team's blank sign (Resources/MenuUI/panel_blank):
// GAME OVER and two choices, PLAY AGAIN and MAIN MENU. Joystick up/down picks, A or Y (or a click) chooses.
public class GameOverUI : MonoBehaviour
{
    public CanvasGroup panelGroup;
    public RectTransform titleText;
    public CanvasGroup restartHint;

    public float fadeDuration = 0.5f;
    public float titleStartScale = 1.6f;

    private bool isShown = false;
    private Text[] options;
    private int choice;
    private bool stickHeld;
    static readonly Color OptionOn = new Color32(26, 74, 120, 255);
    static readonly Color OptionOff = new Color32(120, 110, 100, 255);

    void Awake()
    {
        if (panelGroup != null)
        {
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;
            panelGroup.gameObject.SetActive(false);
        }
    }

    public void Show()
    {
        if (isShown) return;
        isShown = true;
        shownTime = Time.unscaledTime;
        Time.timeScale = 0f;
        panelGroup.gameObject.SetActive(true);
        panelGroup.blocksRaycasts = true;
        BuildSign();
        StartCoroutine(ShowRoutine());
    }

    // Arcade cabinet: no keyboard. Either cabinet button restarts (after a short pause so a
    // button still held from gameplay doesn't skip the screen).
    public float inputDelay = 1.2f;
    private float shownTime;

    void Update()
    {
        if (!isShown || options == null || Time.unscaledTime - shownTime < inputDelay) return;

        float vertical = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(vertical) < 0.25f) stickHeld = false;
        else if (!stickHeld && Mathf.Abs(vertical) > 0.5f)
        {
            stickHeld = true;
            Select(vertical > 0f ? 0 : 1);
        }

        if (Input.GetButtonDown("Jump") || Input.GetButtonDown("Fire1") || Input.GetButtonDown("Submit")) Choose(choice);
    }

    void Choose(int i)
    {
        if (Time.unscaledTime - shownTime < inputDelay) return;
        Time.timeScale = 1f;
        if (i == 0)
        {
            // Straight back into the level (Level 1 skips the start menu and waits on the boat for the dive)
            ArcadeStartMenu.SkipMenuOnce = FindFirstObjectByType<ArcadeStartMenu>() != null;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        else SceneManager.LoadScene(0);   // The start menu (SampleScene)
    }

    void Select(int i)
    {
        choice = i;
        for (int k = 0; k < options.Length; k++)
        {
            bool on = k == i;
            options[k].color = on ? OptionOn : OptionOff;
            options[k].text = on ? "> " + Labels[k] + " <" : Labels[k];
            options[k].rectTransform.localScale = Vector3.one * (on ? 1.08f : 1f);
        }
    }

    static readonly string[] Labels = { "PLAY AGAIN", "MAIN MENU" };

    void BuildSign()
    {
        // The scene's own title and "press to restart" hint are replaced by the sign
        if (titleText != null) titleText.gameObject.SetActive(false);
        if (restartHint != null) restartHint.gameObject.SetActive(false);
        titleText = null;
        restartHint = null;

        Sprite art = Resources.Load<Sprite>("MenuUI/panel_blank");
        const float W = 520f;
        float H = art != null ? W * art.rect.height / art.rect.width : 200f;
        var sign = ArcadeUI.Rect("Game Over Sign", panelGroup.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        Image bg = ArcadeUI.Fill(sign, art != null ? Color.white : new Color32(232, 205, 170, 255));
        if (art != null) bg.sprite = art;
        titleText = sign;   // The whole sign pops in (ShowRoutine scales it)

        Text title = ArcadeUI.Label(ArcadeUI.Rect("Title", sign, new Vector2(0.5f, 0.5f), new Vector2(0f, H * 0.2f), new Vector2(W * 0.7f, 40f)),
            "GAME OVER", 30, new Color32(150, 30, 40, 255), TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;

        options = new Text[2];
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            var r = ArcadeUI.Rect(Labels[i], sign, new Vector2(0.5f, 0.5f), new Vector2(0f, H * 0.03f - i * 30f), new Vector2(W * 0.6f, 28f));
            Text t = ArcadeUI.Label(r, Labels[i], 21, OptionOff, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = true;
            var button = r.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Choose(index));
            var trigger = r.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => Select(index));
            trigger.triggers.Add(enter);
            options[i] = t;
        }
        Select(0);
    }

    IEnumerator ShowRoutine()
    {
        // Unscaled time because the game is paused
        float t = 0f;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / fadeDuration);
            panelGroup.alpha = k;
            if (titleText != null) titleText.localScale = Vector3.one * Mathf.Lerp(titleStartScale, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        panelGroup.alpha = 1f;
        if (titleText != null) titleText.localScale = Vector3.one;

        // Gently pulse the restart hint
        while (true)
        {
            if (restartHint != null) restartHint.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3f);
            yield return null;
        }
    }
}
