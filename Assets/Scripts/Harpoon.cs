using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Harpoon : MonoBehaviour
{
    public float speed = 15f;
    public float lifeTime = 3f;
    public Vector3 direction = Vector3.up;
    public GameObject hitEffectPrefab; // Optional: explosion / bubble burst particle
    private Rigidbody body;
    private BossAI target;
    private bool spent;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        Destroy(gameObject, lifeTime);
    }

    public void Launch(Vector3 aim, BossAI boss)
    {
        direction = aim;
        target = boss;
    }

    void FixedUpdate()
    {
        if (spent) return;

        Vector3 position = body.position;
        position.z = 0f;
        float step = speed * Time.fixedDeltaTime;
        if (target != null && target.IsTargetable)
        {
            Vector3 toBoss = target.AimPoint - position;
            toBoss.z = 0f;
            float distance = toBoss.magnitude;
            if (distance > 0.0001f)
            {
                direction = toBoss / distance;
                float angle = Mathf.Atan2(-direction.x, direction.y) * Mathf.Rad2Deg;
                body.MoveRotation(Quaternion.Euler(0f, 0f, angle));
            }
            step = Mathf.Min(step, distance);
        }

        body.MovePosition(position + direction * step);
    }

    void OnTriggerEnter(Collider other)
    {
        if (spent) return;

        if (other.CompareTag("Enemy"))
        {
            spent = true;
            GameObject enemy = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;

            // Pufferfish bursts with its own animation and blast
            PufferEnemy puffer = enemy.GetComponentInParent<PufferEnemy>();
            if (puffer != null)
            {
                puffer.Burst();
                Destroy(gameObject);
                return;
            }

            if (hitEffectPrefab != null) Instantiate(hitEffectPrefab, enemy.transform.position, Quaternion.identity);
            AudioManager.PlaySfx(Sfx.EnemyExplode);
            Destroy(enemy);
            Destroy(gameObject);
        }
        else if (other.CompareTag("Boss"))
        {
            spent = true;
            BossAI boss = other.GetComponentInParent<BossAI>();
            if (boss != null) boss.TakeHarpoonHit();
            Destroy(gameObject);
        }
    }
}
