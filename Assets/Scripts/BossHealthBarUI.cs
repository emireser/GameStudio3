using UnityEngine;
using UnityEngine.UI;

public class BossHealthBarUI : MonoBehaviour
{
    private static readonly Color Filled = new Color32(255, 116, 103, 255);
    private static readonly Color Empty = new Color32(45, 63, 77, 255);

    private BossAI boss;
    private RectTransform panel;
    private Image[] boxes;
    private int displayedHealth = -1;
    private float hideTime = float.PositiveInfinity;

    public void Show(BossAI target)
    {
        boss = target;
        if (panel != null) Destroy(panel.gameObject);

        panel = ArcadeUI.Rect("Boss Health", transform, Vector2.up,
            new Vector2(16f, -16f), new Vector2(150f, 26f));
        panel.pivot = Vector2.up;
        panel.SetAsFirstSibling();
        ArcadeUI.Fill(panel, new Color32(8, 27, 38, 220));
        var title = ArcadeUI.Rect("Label", panel, new Vector2(0.5f, 0.5f),
            new Vector2(-44f, 0f), new Vector2(48f, 26f));
        ArcadeUI.Label(title, boss.healthBarLabel, 13, new Color32(237, 247, 241, 255),
            TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;

        boxes = new Image[boss.MaxHealth];
        float slotWidth = 86f / boxes.Length;
        float boxWidth = Mathf.Min(14f, slotWidth * 0.85f);
        float edge = Mathf.Min(1f, boxWidth * 0.15f);
        for (int i = 0; i < boxes.Length; i++)
        {
            float x = 24f + (i - (boxes.Length - 1) * 0.5f) * slotWidth;
            var frame = ArcadeUI.Rect("Hit " + (i + 1), panel, new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(boxWidth, 10f));
            ArcadeUI.Fill(frame, new Color32(104, 120, 131, 255));
            var box = ArcadeUI.Rect("Fill", frame, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(boxWidth - 2f * edge, 8f));
            boxes[i] = ArcadeUI.Fill(box, Filled);
        }

        displayedHealth = -1;
        hideTime = float.PositiveInfinity;
        enabled = true;
        LateUpdate();
    }

    void LateUpdate()
    {
        if (panel == null) return;
        if (boss == null || Time.time >= hideTime)
        {
            panel.gameObject.SetActive(false);
            enabled = false;
            return;
        }
        if (boss.health == displayedHealth) return;

        displayedHealth = boss.health;
        for (int i = 0; i < boxes.Length; i++)
            boxes[i].color = i < displayedHealth ? Filled : Empty;

        if (displayedHealth == 0) hideTime = Time.time + 0.55f;
    }
}
