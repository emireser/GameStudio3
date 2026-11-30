using UnityEngine;

public class ContactHazard : MonoBehaviour
{
    [SerializeField, Min(0f)] private float damage = 15f;
    [SerializeField] private Sprite pulseFrame;
    [SerializeField] private Vector2 swimRange;

    private SpriteRenderer visual;
    private Sprite idleFrame;
    private Rigidbody body;
    private Vector3 origin;
    private float phase;

    void Awake()
    {
        if (pulseFrame == null) return;

        visual = GetComponent<SpriteRenderer>();
        idleFrame = visual.sprite;
        body = GetComponent<Rigidbody>();
        origin = transform.position;
        phase = Random.Range(0f, Mathf.PI * 2f);
    }

    void FixedUpdate()
    {
        if (pulseFrame == null) return;

        float cycle = Time.fixedTime * 2.8f + phase;
        Vector3 drift = new Vector3(Mathf.Sin(cycle * 0.5f) * swimRange.x, Mathf.Cos(cycle) * swimRange.y, 0f);
        body.MovePosition(origin + drift);
        visual.sprite = Mathf.Sin(cycle) > 0f ? pulseFrame : idleFrame;
    }

    void OnTriggerEnter(Collider other) => TryHurt(other);

    void OnTriggerStay(Collider other) => TryHurt(other);

    void TryHurt(Collider other)
    {
        if (other.TryGetComponent(out PlayerMovement player) && player.HasDived)
            player.TakeHit(damage, transform.position);
    }
}
