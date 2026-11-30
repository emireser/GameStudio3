using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SolidRock : MonoBehaviour
{
    void Awake()
    {
        float facing = GetComponent<SpriteRenderer>().flipX ? -1f : 1f;

        // Three overlapping sections follow the wide base and narrower crown of the rock sprite.
        AddSection(-0.018f * facing, -0.225f, 0.89f, 0.24f);
        AddSection(-0.008f * facing, -0.082f, 0.63f, 0.18f);
        AddSection(0.014f * facing, 0.062f, 0.38f, 0.19f);
    }

    void AddSection(float x, float y, float width, float height)
    {
        var section = gameObject.AddComponent<BoxCollider>();
        section.center = new Vector3(x, y, 0f);
        section.size = new Vector3(width, height, 1.5f);
    }
}
